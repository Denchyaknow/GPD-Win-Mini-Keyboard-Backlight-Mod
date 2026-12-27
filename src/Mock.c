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
    assert(cycle(MAINTAIN)==-1 && writes==0); // no profile
    int t,b,r;
    for(int rev=0;rev<255;rev++){
        ram[0x2002]=(BYTE)rev;
        assert(sample(&t,&b,&r) && r==rev && t==10 && b==127 && writes==0);
    }
    ram[0x2002]=255;
    assert(!sample(&t,&b,&r));
    ram[0x2002]=2;ram[0x2001]=0x71;
    assert(!sample(&t,&b,&r) && writes==0);
    ram[0x2001]=0x70;
    for(int i=0;i<=32;i++){
        int val=i<30?30-i:0;
        assert(followsTimer(i,val,val+1));
        assert(followsTimer(i,i==0?30:val+(i<=30),val+2));
    }
    assert(!followsTimer(0,0,30));
    assert(!followsTimer(4,30,30));
    assert(!followsTimer(8,23,22));
    assert(!followsTimer(31,1,1));
    // Replay two firmware revisions and both brightness settings, without
    // granting the probe permission to write the data register.
    for(int chip=1;chip<=2;chip++){
        int prev=30,level=-1;
        revision=-1;ram[0x2002]=(BYTE)chip;
        ram[BRIGHT]=chip==1?255:127;
        for(int i=0;i<=32;i++){
            ram[TIMER]=(BYTE)(i>=30?0:30-i);
            prev=verifySample(i,prev,&level);
            assert(prev==ram[TIMER] && level==ram[BRIGHT] && revision==chip);
        }
        ram[TIMER]=30;
        assert(verifySample(0,30,&level)==30);
        assert(verifySample(8,24,&level)==-15); // reset midway
        ram[BRIGHT]=0;
        assert(verifySample(0,30,&level)==-14);
        ram[BRIGHT]=90;
        assert(verifySample(0,30,&level)==-13);
        assert(writes==0);
    }
    ram[BRIGHT]=127;ram[TIMER]=10;
    revision=2;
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
    puts("Countdown probes, mock IO, register guards, power, lid, pause and resume checks passed.");
    return 0;
}
