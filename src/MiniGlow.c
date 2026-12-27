// MiniGlow for verified IT5570 timer layouts. See README for hardware assumptions.
#define _WIN32_WINNT 0x0a00
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <stdio.h>
#include <stdint.h>
#include <string.h>

#include <wchar.h>

// Retain the original SCM name so existing installations are recognized.
#define NAME "MiniGlow2025"
#define TIMER 0x03e1
#define BRIGHT 0x03e2
static const GUID displayId={0x6fe69556,0x704a,0x47a0,{0x8f,0x24,0xc2,0x8d,0x93,0x6f,0xda,0x47}};
static const GUID lidId={0xba3e0f4d,0xb817,0x4094,{0xa2,0xd1,0xd5,0x63,0x79,0xe6,0xa0,0xf3}};
static HANDLE bus,device,wake,quit;
static volatile LONG screen=-1,lid=1,sleeping;
static SERVICE_STATUS_HANDLE scm;
static SERVICE_STATUS state={.dwServiceType=SERVICE_WIN32_OWN_PROCESS};
static HRESULT (WINAPI *openIO)(HANDLE*);
static HRESULT (WINAPI *loadIO)(HANDLE,const BYTE*,SIZE_T);
static HRESULT (WINAPI *execute)(HANDLE,const char*,const UINT64*,SIZE_T,UINT64*,SIZE_T,SIZE_T*);
static HRESULT (WINAPI *closeIO)(HANDLE);
static int call(const char *op,int n,int a,int b,int count){
    UINT64 in[]={a,b},out=0;
    SIZE_T got=0;
    if(execute(device,op,in,n,&out,count,&got)!=S_OK || got!=(SIZE_T)count || out>255)return -1;
    return (int)out;
}
static BOOL outb(int index,int data){
    return call("ioctl_superio_outb",2,index,data,0)==0;
}
static BOOL selectByte(int addr){
    return outb(0x2e,0x11) && outb(0x2f,addr>>8) &&
           outb(0x2e,0x10) && outb(0x2f,addr&255) && outb(0x2e,0x12);
}
static int readByte(int addr){
    return selectByte(addr)?call("ioctl_superio_inb",1,0x2f,0,1):-1;
}
// Setup stores a successful capability test under the service key. A changed
// machine or firmware must be rechecked before accessing the EC at startup.
#define PROFILE L"SYSTEM\\CurrentControlSet\\Services\\MiniGlow2025\\Parameters"
static int revision=-1;
static BOOL sameField(const wchar_t *field){
    wchar_t current[256],saved[256];
    DWORD a=sizeof(current),b=sizeof(saved);
    return !RegGetValueW(HKEY_LOCAL_MACHINE,L"HARDWARE\\DESCRIPTION\\System\\BIOS",field,
                         RRF_RT_REG_SZ,NULL,current,&a)
        && !RegGetValueW(HKEY_LOCAL_MACHINE,PROFILE,field,RRF_RT_REG_SZ,NULL,saved,&b)
        && current[0] && !wcscmp(current,saved);
}
static BOOL loadProfile(void){
    DWORD value=0,size=sizeof(value);
    if(RegGetValueW(HKEY_LOCAL_MACHINE,PROFILE,L"ECRevision",RRF_RT_REG_DWORD,NULL,&value,&size)
       || value>=255 || !sameField(L"SystemManufacturer") || !sameField(L"SystemProductName")
       || !sameField(L"BIOSVersion"))return FALSE;
    revision=(int)value;
    return TRUE;
}
static BOOL connectIO(void){
    HMODULE lib=LoadLibraryExW(L"C:\\Program Files\\PawnIO\\PawnIOLib.dll",NULL,
                               LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR|LOAD_LIBRARY_SEARCH_SYSTEM32);
    if(!lib)return FALSE;
    openIO=(void*)GetProcAddress(lib,"pawnio_open");
    loadIO=(void*)GetProcAddress(lib,"pawnio_load");
    execute=(void*)GetProcAddress(lib,"pawnio_execute");
    closeIO=(void*)GetProcAddress(lib,"pawnio_close");
    if(!openIO||!loadIO||!execute||!closeIO)return FALSE;
    BYTE blob[18076]; DWORD got=0;
    HANDLE f=CreateFileW(L"C:\\Program Files\\MiniGlow2025\\LpcIO.bin",GENERIC_READ,
        FILE_SHARE_READ,NULL,OPEN_EXISTING,FILE_ATTRIBUTE_NORMAL,NULL);
    if(f==INVALID_HANDLE_VALUE)return FALSE;
    BOOL ok=GetFileSize(f,NULL)==sizeof(blob) && ReadFile(f,blob,sizeof(blob),&got,NULL) && got==sizeof(blob);
    CloseHandle(f);
    bus=CreateMutexA(NULL,FALSE,"Global\\Access_ISABUS.HTP.Method");
    return ok && bus && openIO(&device)==S_OK && loadIO(device,blob,got)==S_OK &&
           call("ioctl_select_slot",1,1,0,0)==0;
}
enum Action { OBSERVE, MAINTAIN, DARK, RESTORE };
static int plan(enum Action action,int t,int b){
    if(t<0 || t>30 || (b!=0 && b!=127 && b!=255))return -2;
    if(!b || action==OBSERVE)return -1;
    if(action==DARK)return t>0?0:-1;
    if(action==RESTORE)return t<30?30:-1;
    return t<=15?30:-1;
}
// A probe only selects addresses and reads data. No EC data writes.
// The IT5570 ID alone is insufficient: firmware assigns the RAM layout.
static BOOL sample(int *timer,int *brightness,int *rev){
    if(readByte(0x2000)!=0x55 || readByte(0x2001)!=0x70)return FALSE;
    *rev=readByte(0x2002);
    if(*rev<0 || *rev==255 || (revision>=0 && *rev!=revision))return FALSE;
    *timer=readByte(TIMER);
    *brightness=readByte(BRIGHT);
    return plan(OBSERVE,*timer,*brightness)==-1;
}
static BOOL followsTimer(int second,int timer,int previous){
    int target=second<30?30-second:0;
    return timer>=0 && timer<=30 && timer<=previous && timer>=target-1 && timer<=target+1
        && (second<31 || timer==0);
}
static int verifySample(int second,int previous,int *level){
    if(WaitForSingleObject(bus,400)!=WAIT_OBJECT_0)return -12;
    int t,b,rev;
    BOOL ok=sample(&t,&b,&rev);
    ReleaseMutex(bus);
    if(!ok)return -13;
    if(!b || (*level>=0 && *level!=b))return -14;
    if(!followsTimer(second,t,previous))return -15;
    *level=b;revision=rev;
    return t;
}
#ifndef MINIGLOW_TEST
static int probe(BOOL reset){
    HANDLE instance=CreateMutexA(NULL,FALSE,"Global\\MiniGlowG161702");
    if(!instance || WaitForSingleObject(instance,0)!=WAIT_OBJECT_0)return 10;
    if(!connectIO())return 11;
    int previous=30,level=-1;
    ULONGLONG start=GetTickCount64();
    for(int i=0;i<=(reset?0:32);++i){
        ULONGLONG target=start+1000u*i,now=GetTickCount64();
        if(now<target)Sleep((DWORD)(target-now));
        previous=verifySample(i,previous,&level);
        if(previous<0)return -previous;
        if(GetTickCount64()>target+500)return 15;
    }
    return 0x10000 | (revision<<8) | level;
}
#endif
static BOOL visible(void){return screen>0 && lid && !sleeping;}
static int cycle(enum Action action){
    DWORD lock=WaitForSingleObject(bus,500);
    if(lock==WAIT_ABANDONED){ReleaseMutex(bus);return -1;}
    if(lock!=WAIT_OBJECT_0)return 0;
    int result=-1;
    int b,t,rev;
    if(revision<0 || !sample(&t,&b,&rev))goto done;
    int set=plan(action,t,b);
    if(set==-2)goto done;
    result=1;
    if(set<0)goto done;
    // Recheck under the shared ISA mutex. Never write fan, PWM or brightness.
    if(readByte(BRIGHT)!=b || readByte(TIMER)!=t){result=0;goto done;}
    if(set && !visible()){result=0;goto done;}
    if(!selectByte(TIMER)||!outb(0x2f,set)){result=-1;goto done;}
    int after=readByte(TIMER);
    if(after!=set && !(set==30 && after==29) && !(set==0 && after==30))result=-1;
done:
    ReleaseMutex(bus);
    return result;
}
static DWORD WINAPI control(DWORD code,DWORD event,void *data,void *ctx){
    (void)ctx;
    if(code==SERVICE_CONTROL_STOP || code==SERVICE_CONTROL_SHUTDOWN){
        SetEvent(quit);return 0;
    }
    if(code==SERVICE_CONTROL_INTERROGATE)return 0;
    if(code!=SERVICE_CONTROL_POWEREVENT)return ERROR_CALL_NOT_IMPLEMENTED;
    if(event==PBT_POWERSETTINGCHANGE && data){
        POWERBROADCAST_SETTING *s=data;DWORD v;
        if(s->DataLength!=sizeof(v))return 0;
        memcpy(&v,s->Data,sizeof(v));
        if(IsEqualGUID(&s->PowerSetting,&displayId) && v<=2)InterlockedExchange(&screen,v);
        if(IsEqualGUID(&s->PowerSetting,&lidId) && v<=1)InterlockedExchange(&lid,v);
    }else if(event==PBT_APMSUSPEND)InterlockedExchange(&sleeping,1);
    else if(event==PBT_APMRESUMEAUTOMATIC || event==PBT_APMRESUMESUSPEND)InterlockedExchange(&sleeping,0);
    SetEvent(wake);return 0;
}
static void report(DWORD status,DWORD error){
    state.dwCurrentState=status;
    state.dwControlsAccepted=status==SERVICE_RUNNING?
        SERVICE_ACCEPT_STOP|SERVICE_ACCEPT_SHUTDOWN|SERVICE_ACCEPT_POWEREVENT:0;
    state.dwWin32ExitCode=error;
    state.dwWaitHint=status==SERVICE_START_PENDING?10000:0;
    SetServiceStatus(scm,&state);
}
// Sleep between hardware checks. Windows power changes wake us immediately.
static DWORD runLoop(void){
    HANDLE events[]={quit,wake};
    DWORD delay=0;
    BOOL wasVisible=FALSE;
    for(;;){
        DWORD event=WaitForMultipleObjects(2,events,FALSE,delay);
        if(event==WAIT_OBJECT_0)return 0;
        if(event==WAIT_FAILED)return ERROR_INVALID_HANDLE;
        if(screen<0 && lid && !sleeping){delay=INFINITE;continue;}
        BOOL now=visible();
        enum Action action=now?(wasVisible?MAINTAIN:RESTORE):DARK;
        int r=cycle(action);
        if(r<0)return ERROR_INVALID_DATA;
        if(!r){delay=500;continue;}
        wasVisible=now;
        // A physical key can restart the timer with a blank display.
        delay=sleeping?INFINITE:(now?7000:3000);
    }
}
static void WINAPI service(DWORD argc,LPSTR *argv){
    (void)argc;(void)argv;
    wake=CreateEventA(NULL,FALSE,FALSE,NULL);quit=CreateEventA(NULL,TRUE,FALSE,NULL);
    scm=RegisterServiceCtrlHandlerExA(NAME,control,NULL);
    if(!scm)return;
    report(SERVICE_START_PENDING,0);
    DWORD err=ERROR_DEVICE_NOT_CONNECTED;
    HPOWERNOTIFY d=NULL,l=NULL;
    HANDLE instance=CreateMutexA(NULL,FALSE,"Global\\MiniGlowG161702");
    if(!instance || WaitForSingleObject(instance,0)!=WAIT_OBJECT_0){err=ERROR_BUSY;goto finish;}
    if(!wake||!quit||!loadProfile()||!connectIO()||cycle(OBSERVE)!=1)goto finish;
    report(SERVICE_RUNNING,0);
    d=RegisterPowerSettingNotification(scm,&displayId,DEVICE_NOTIFY_SERVICE_HANDLE);
    l=RegisterPowerSettingNotification(scm,&lidId,DEVICE_NOTIFY_SERVICE_HANDLE);
    err=(d && l)?runLoop():ERROR_NOT_SUPPORTED;
finish:
    if(d)UnregisterPowerSettingNotification(d);
    if(l)UnregisterPowerSettingNotification(l);
    if(device && closeIO)closeIO(device);
    report(SERVICE_STOPPED,err);
}

#ifdef MINIGLOW_TEST
static int test(void){
    for(int t=0;t<256;t++)for(int b=0;b<256;b++){
        BOOL valid=t<=30 && (b==0||b==127||b==255);
        if(plan(OBSERVE,t,b)!=(valid?-1:-2))return 10;
        if(plan(MAINTAIN,t,b)!=(!valid?-2:(b&&t<=15?30:-1)))return 11;
        if(plan(DARK,t,b)!=(!valid?-2:(b&&t?0:-1)))return 12;
        if(plan(RESTORE,t,b)!=(!valid?-2:(b&&t<30?30:-1)))return 13;
    }
    for(screen=-1;screen<=2;screen++)for(lid=0;lid<=1;lid++)for(sleeping=0;sleeping<=1;sleeping++)
        if(visible()!=(screen>=1&&lid==1&&sleeping==0))return 16;
    return 0;
}
#else
int main(int argc,char **argv){
    if(argc==2 && (!strcmp(argv[1],"--probe") || !strcmp(argv[1],"--reset"))){
        int result=probe(!strcmp(argv[1],"--reset"));
        if(device && closeIO)closeIO(device);
        return result;
    }
    if(argc!=1)return 1;
    SERVICE_TABLE_ENTRYA table[]={{NAME,service},{NULL,NULL}};
    return StartServiceCtrlDispatcherA(table)?0:1;
}
#endif
