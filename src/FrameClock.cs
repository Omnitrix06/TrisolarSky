using System;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Diagnostics;
namespace Trisolar {
sealed partial class Wallpaper {
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern IntPtr CreateWaitableTimerEx(IntPtr security,string name,uint flags,uint access);
    [DllImport("kernel32.dll")]static extern bool SetWaitableTimer(IntPtr timer,ref long ticks,int interval,IntPtr callback,IntPtr arg,bool resume);
    [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr h);
    [DllImport("user32.dll")]static extern uint MsgWaitForMultipleObjectsEx(uint count,ref IntPtr timer,uint timeout,uint mask,uint flags);
    // DWM_TIMING_INFO is packed on Windows. Only these three fields are needed.
    [StructLayout(LayoutKind.Explicit,Size=292)]struct TimingInfo {
        [FieldOffset(0)]public int Size;
        [FieldOffset(12)]public long Period;
        [FieldOffset(28)]public long VBlank;
    }
    [DllImport("dwmapi.dll")]static extern int DwmGetCompositionTimingInfo(IntPtr window,ref TimingInfo t);
    [StructLayout(LayoutKind.Sequential,Size=48)]struct PendingMessage {}
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool PeekMessage(out PendingMessage m,IntPtr w,uint lo,uint hi,uint flags);
    IntPtr beat;
    double alignClock;
    double NextBeat(double now,double step,bool precise){
        double next=now-due>step*.8?now+step:due+step;
        if(!precise||now<alignClock)return next;
        alignClock=now+1;
        var timing=new TimingInfo{Size=292};
        if(DwmGetCompositionTimingInfo(IntPtr.Zero,ref timing)!=0||timing.Period<=0)return next;
        double period=timing.Period/(double)Stopwatch.Frequency;
        int multiple=(int)Math.Round(step/period);
        if(multiple<1||Math.Abs(step-multiple*period)>.00015)return next;
        double phase=watch.Elapsed.TotalSeconds+(timing.VBlank-Stopwatch.GetTimestamp())/(double)Stopwatch.Frequency+period*.12;
        double aligned=phase+Math.Round((next-phase)/period)*period;
        return aligned>=now+step*.4?aligned:aligned+period;
    }
    void CreateClock(){
        try{beat=CreateWaitableTimerEx(IntPtr.Zero,null,2,0x100002);}catch(EntryPointNotFoundException){}
        if(beat!=IntPtr.Zero)Application.Idle+=OnIdle;
    }
    void CloseClock(){
        if(beat==IntPtr.Zero)return;
        Application.Idle-=OnIdle;
        CloseHandle(beat);beat=IntPtr.Zero;
    }
    // Wait for the next frame OR input. No polling thread, spin loop or global timer change.
    void OnIdle(object sender,EventArgs args){
        while(beat!=IntPtr.Zero&&timer.Enabled&&surface!=null&&!covered&&!sessionLocked&&!paused&&!exiting){
            double wait=due-watch.Elapsed.TotalSeconds;
            if(wait>0&&!dirty){
                long delay=-Math.Max(1,(long)(wait*10000000));
                if(!SetWaitableTimer(beat,ref delay,0,IntPtr.Zero,IntPtr.Zero,false)){CloseClock();return;}
                uint reason=MsgWaitForMultipleObjectsEx(1,ref beat,110,0x04ff,4);
                if(reason==0xffffffff){CloseClock();return;}
                if(reason!=0){
                    PendingMessage msg;
                    if(PeekMessage(out msg,IntPtr.Zero,0,0,0))return;
                    continue;
                }
            }else if(MsgWaitForMultipleObjectsEx(1,ref beat,0,0x04ff,4)==1)return;
            Tick(null,EventArgs.Empty);
            if(reset)return;
        }
        // Fast pause can stop the timer inside this very Idle callback. Start
        // waiting for commands now instead of waiting for another UI message.
        if(parked)SleepIdle(sender,args);
    }
}
}
