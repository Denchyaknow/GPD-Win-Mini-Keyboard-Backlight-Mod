// Simulated controller. No real device, power event or installer access.
#define MINIGLOW_TEST
#include "MiniGlow.c"
#include <assert.h>
#include <stddef.h>

static BYTE ram[65536],indexReg;
static unsigned address,writes;
static HRESULT WINAPI mock(HANDLE h,const char *op,const UINT64 *in,SIZE_T n,
                           UINT64 *out,SIZE_T count,SIZE_T *got){
    (void)h;
    *got=count;
    if(!strcmp(op,"ioctl_superio_inb")){
        assert(n==1 && count==1 && in[0]==0x2f && indexReg==0x12);
        *out=ram[address];
    }else{
        assert(!strcmp(op,"ioctl_superio_outb") && n==2 && !count);
        if(in[0]==0x2e)indexReg=(BYTE)in[1];
        else{
            assert(in[0]==0x2f);
            if(indexReg==0x11)address=(unsigned)(in[1]<<8);
            else if(indexReg==0x10)address|=(unsigned)in[1];
            else{
                assert(indexReg==0x12 && address==TIMER && (in[1]==0||in[1]==30));
                ram[address]=(BYTE)in[1];writes++;
            }
        }
    }
    return S_OK;
}
static void power(GUID id,DWORD value){
    union {POWERBROADCAST_SETTING setting; BYTE data[64];} message={0};
    message.setting.PowerSetting=id;
    message.setting.DataLength=sizeof(value);
    memcpy(message.data+offsetof(POWERBROADCAST_SETTING,Data),&value,sizeof(value));
    control(SERVICE_CONTROL_POWEREVENT,PBT_POWERSETTINGCHANGE,&message,NULL);
}
int main(void){
    (void)service;
    assert(test()==0);
    screen=-1;lid=1;sleeping=0;
    bus=CreateMutexA(NULL,FALSE,NULL);
    wake=CreateEventA(NULL,FALSE,FALSE,NULL);
    execute=mock;
    ram[0x2000]=0x55;ram[0x2001]=0x70;ram[0x2002]=2;
    ram[BRIGHT]=127;ram[TIMER]=10;
    assert(cycle(OBSERVE)==1 && writes==0);
    power(displayId,1);
    assert(visible() && cycle(MAINTAIN)==1 && ram[TIMER]==30);
    assert(cycle(MAINTAIN)==1 && writes==1);
    power(lidId,0);
    assert(!visible() && cycle(DARK)==1 && ram[TIMER]==0);
    assert(cycle(RESTORE)==0 && writes==2);
    power(lidId,1);power(displayId,0);
    assert(!visible());
    power(displayId,2);
    assert(visible() && cycle(RESTORE)==1 && ram[TIMER]==30);
    control(SERVICE_CONTROL_POWEREVENT,PBT_APMSUSPEND,NULL,NULL);
    assert(!visible());
    control(SERVICE_CONTROL_POWEREVENT,PBT_APMRESUMEAUTOMATIC,NULL,NULL);
    assert(visible());
    ram[BRIGHT]=0;ram[TIMER]=5;
    assert(cycle(MAINTAIN)==1 && writes==3);
    ram[BRIGHT]=255;
    assert(cycle(MAINTAIN)==1 && writes==4);
    ram[0x2002]=4;ram[TIMER]=7;
    assert(cycle(MAINTAIN)==-1 && writes==4);
    puts("Mock IO, register guards, power, lid, pause and resume checks passed.");
    return 0;
}
