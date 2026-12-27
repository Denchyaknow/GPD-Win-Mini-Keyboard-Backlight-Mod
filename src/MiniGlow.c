// MiniGlow for GPD G1617-02. See README for hardware assumptions.
#define _WIN32_WINNT 0x0a00
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <sddl.h>
#include <stdio.h>
#include <stdint.h>
#include <string.h>

#define NAME "MiniGlow2025"
#define PREF "SOFTWARE\\MiniGlow2025"
#define BIOS "HARDWARE\\DESCRIPTION\\System\\BIOS"
#define TOGGLE "Global\\MiniGlow2025.Toggle"
#define TIMER 0x03e1
#define BRIGHT 0x03e2
static const GUID displayId={0x6fe69556,0x704a,0x47a0,{0x8f,0x24,0xc2,0x8d,0x93,0x6f,0xda,0x47}};
static const GUID lidId={0xba3e0f4d,0xb817,0x4094,{0xa2,0xd1,0xd5,0x63,0x79,0xe6,0xa0,0xf3}};
static HANDLE bus,device,wake,quit,toggle;
static volatile LONG screen=-1,lid=1,sleeping;
static SERVICE_STATUS_HANDLE scm;
static SERVICE_STATUS state={.dwServiceType=SERVICE_WIN32_OWN_PROCESS};
static BOOL enabled=TRUE;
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
static BOOL matches(const char *key,const char *field,const char *expected){
    char v[256]={0}; DWORD size=sizeof(v);
    if(RegGetValueA(HKEY_LOCAL_MACHINE,key,field,RRF_RT_REG_SZ,NULL,v,&size))return FALSE;
    size_t n=strlen(v);
    while(n && v[n-1]==' ')v[--n]=0;
    return !strcmp(v,expected);
}
static BOOL model(void){
    return matches(BIOS,"SystemManufacturer","GPD") && matches(BIOS,"SystemProductName","G1617-02")
        && matches(BIOS,"BIOSVersion","2.08") &&
        matches("HARDWARE\\DESCRIPTION\\System\\CentralProcessor\\0","ProcessorNameString",
                "AMD Ryzen AI 9 HX 370 w/ Radeon 890M");
}
static BOOL connectIO(void){
    if(!model())return FALSE;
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
static BOOL visible(void){return screen>0 && lid && !sleeping;}
static int cycle(enum Action action){
    DWORD lock=WaitForSingleObject(bus,500);
    if(lock==WAIT_ABANDONED){ReleaseMutex(bus);return -1;}
    if(lock!=WAIT_OBJECT_0)return 0;
    int result=-1;
    if(readByte(0x2000)!=0x55 || readByte(0x2001)!=0x70 || readByte(0x2002)!=2)goto done;
    int b=readByte(BRIGHT), t=readByte(TIMER);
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
static BOOL signalSetup(void){
    PSECURITY_DESCRIPTOR sd=NULL;
    if(!ConvertStringSecurityDescriptorToSecurityDescriptorA(
       "D:P(A;;GA;;;SY)(A;;GA;;;BA)(A;;0x2;;;IU)",SDDL_REVISION_1,&sd,NULL))return FALSE;
    SECURITY_ATTRIBUTES sa={sizeof(sa),sd,FALSE};
    toggle=CreateEventA(&sa,FALSE,FALSE,TOGGLE);
    DWORD err=GetLastError();LocalFree(sd);
    return toggle && err!=ERROR_ALREADY_EXISTS;
}
// Only the BAT menu sends a mode change. No keyboard hooks or session helper.
static DWORD runLoop(void){
    HANDLE events[]={quit,wake,toggle};
    DWORD delay=INFINITE;
    BOOL wasVisible=FALSE;
    for(;;){
        DWORD event=WaitForMultipleObjects(3,events,FALSE,delay);
        if(event==WAIT_OBJECT_0)return 0;
        if(event==WAIT_FAILED)return ERROR_INVALID_HANDLE;
        if(event==WAIT_OBJECT_0+2){
            enabled=!enabled;
            if(RegSetKeyValueA(HKEY_LOCAL_MACHINE,PREF,"AlwaysOn",REG_DWORD,&enabled,sizeof(enabled)))
                return ERROR_WRITE_FAULT;
            wasVisible=FALSE;
        }
        if(screen<0 && lid && !sleeping){delay=INFINITE;continue;}
        BOOL now=visible();
        if(now && !enabled){
            // Let the EC count down normally, with no polling in stock mode.
            delay=INFINITE;
            wasVisible=TRUE;
            continue;
        }
        enum Action action=now?(wasVisible?MAINTAIN:RESTORE):DARK;
        int r=cycle(action);
        if(r<0)return ERROR_INVALID_DATA;
        if(!r){delay=500;continue;}
        wasVisible=now;
        // Screen-off keypresses can re-light the keyboard while Windows is awake.
        delay=sleeping?INFINITE:(now?7000:3000);
    }
}
static void WINAPI service(DWORD argc,LPSTR *argv){
    (void)argc;(void)argv;
    wake=CreateEventA(NULL,FALSE,FALSE,NULL);quit=CreateEventA(NULL,TRUE,FALSE,NULL);
    scm=RegisterServiceCtrlHandlerExA(NAME,control,NULL);
    if(!scm)return;
    report(SERVICE_START_PENDING,0);
    DWORD n=sizeof(enabled),err=ERROR_DEVICE_NOT_CONNECTED;
    RegGetValueA(HKEY_LOCAL_MACHINE,PREF,"AlwaysOn",RRF_RT_REG_DWORD,NULL,&enabled,&n);
    HPOWERNOTIFY d=NULL,l=NULL;
    HANDLE instance=CreateMutexA(NULL,FALSE,"Global\\MiniGlowG161702");
    if(!instance || WaitForSingleObject(instance,0)!=WAIT_OBJECT_0){err=ERROR_BUSY;goto finish;}
    if(!wake||!quit||!signalSetup()||!connectIO()||cycle(OBSERVE)!=1)goto finish;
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
int main(int argc, char **argv){
    const char *args=argc==2?argv[1]:"";
    if(!strcmp(args,"--test"))return test();
    if(!strcmp(args,"--model"))return model()?0:1;
    if(!strcmp(args,"--toggle")){
        HANDLE event=OpenEventA(EVENT_MODIFY_STATE,FALSE,TOGGLE);
        return (event&&SetEvent(event))?0:1;
    }
    if(argc!=1)return 1;
    SERVICE_TABLE_ENTRYA table[]={{NAME,service},{NULL,NULL}};
    return StartServiceCtrlDispatcherA(table)?0:1;
}
