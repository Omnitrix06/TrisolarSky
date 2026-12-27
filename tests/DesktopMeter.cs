using System;
using System.Text;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Threading;
using System.Linq;

using System.Collections.Generic;
[assembly:DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
class DesktopMeter {
    // Optional, read-only NVIDIA counters. A driver without power/energy
    // telemetry must not prevent the CPU, WDDM and frame tests from running.
    sealed class Board:IDisposable {
        const string Lib="nvml.dll";
        [DllImport(Lib)]static extern int nvmlInit_v2();
        [DllImport(Lib)]static extern int nvmlShutdown();
        [DllImport(Lib)]static extern int nvmlDeviceGetHandleByIndex_v2(uint index,out IntPtr device);
        [DllImport(Lib)]static extern int nvmlDeviceGetPowerUsage(IntPtr card,out uint milliwatts);
        [DllImport(Lib)]static extern int nvmlDeviceGetClockInfo(IntPtr card,int clock,out uint mhz);
        [DllImport(Lib)]static extern int nvmlDeviceGetTotalEnergyConsumption(IntPtr card,out ulong millijoules);
        bool active;
        IntPtr device;
        ulong initial;
        uint min=uint.MaxValue,max;
        int readings;
        double sum;
        public Board(){
            try{
                active=nvmlInit_v2()==0;
                if(active&&nvmlDeviceGetHandleByIndex_v2(0,out device)!=0)device=IntPtr.Zero;
            }catch(DllNotFoundException){}catch(EntryPointNotFoundException){}catch(BadImageFormatException){}
        }
        ulong Energy(){
            if(device==IntPtr.Zero)return 0;
            ulong value;
            try{return nvmlDeviceGetTotalEnergyConsumption(device,out value)==0?value:0;}
            catch(EntryPointNotFoundException){return 0;}
        }
        public void Begin(){initial=Energy();}
        public void Sample(){
            if(device==IntPtr.Zero)return;
            uint value;
            try{
                if(nvmlDeviceGetClockInfo(device,0,out value)==0){
                    min=Math.Min(min,value);max=Math.Max(max,value);
                }
                if(nvmlDeviceGetPowerUsage(device,out value)==0&&value>0){sum+=value;readings++;}
            }catch(EntryPointNotFoundException){device=IntPtr.Zero;}
        }
        public string Result(double seconds){
            ulong last=Energy();
            if(device==IntPtr.Zero)return "未读到 NVIDIA 传感器，仍可查看 Windows GPU 引擎数据。";
            string watts=initial>0&&last>initial?
                String.Format("{0:F2} W（能耗差折算）",(last-initial)*.001/seconds):
                readings>0?String.Format("{0:F2} W（功率采样）",sum*.001/readings):"驱动未提供功率";
            string freq=max>0?String.Format("  核心 {0}～{1} MHz",min,max):"";
            return "NVIDIA 第 1 张卡  "+watts+freq+"  仅显卡";
        }
        public void Dispose(){if(active)try{nvmlShutdown();}catch(EntryPointNotFoundException){}}
    }

    delegate bool Visit(IntPtr w,IntPtr d);
    [DllImport("user32.dll")]static extern bool EnumWindows(Visit cb,IntPtr lp);
    [DllImport("user32.dll")]static extern bool EnumChildWindows(IntPtr p,Visit cb,IntPtr lp);
    [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out uint id);
    [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr h,StringBuilder s,int len);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr h,StringBuilder s,int len);
    public static IntPtr Wall;
    [DllImport("user32.dll")]static extern IntPtr SendMessageTimeout(IntPtr w,uint m,IntPtr a,IntPtr b,uint flags,uint ms,out IntPtr r);
    public static long Read(int field){IntPtr result;return SendMessageTimeout(Wall,0x80cd,new IntPtr(field),IntPtr.Zero,2,300,out result)==IntPtr.Zero?-1:result.ToInt64();}
    public static string Lookup(uint id) {
        string output="";
        var cls=new StringBuilder(100);
        var title=new StringBuilder(100);
        EnumWindows(delegate(IntPtr p,IntPtr a){
            GetClassName(p,cls,cls.Capacity);
            if(cls.ToString()=="WorkerW"||cls.ToString()=="Progman"){
                EnumChildWindows(p,delegate(IntPtr h,IntPtr b){
                    uint owner;
                    GetWindowThreadProcessId(h,out owner);
                    if(owner==id && IsWindowVisible(h)){
                       GetWindowText(h,title,title.Capacity);
                       Wall=h;output=cls.ToString()+" > "+title.ToString();
                       return false;
                    }
                    return true;
                },IntPtr.Zero);
            }
            return output=="";
        },IntPtr.Zero);
        return output;
    }
    static PerformanceCounterCategory category;
    static string DwmKey,AppKey;
    sealed class Snapshot {
        internal Dictionary<string,long> engines=new Dictionary<string,long>();
        internal long stamp;
        internal double dwm,app;
        public Snapshot(){
            var values=category.ReadCategory()["Running Time"];
            stamp=Stopwatch.GetTimestamp();
            foreach(InstanceData item in values.Values){
                var name=item.InstanceName;
                int off=name.IndexOf("_luid_"); if(off<0)continue;
                engines[name]=item.RawValue;
            }
        }
        public double Change(Snapshot prev){
            var totals=new Dictionary<string,double>();
            foreach(var pair in engines){
                long old;prev.engines.TryGetValue(pair.Key,out old);
                double busy=(pair.Value-old)*Stopwatch.Frequency/(100000.0*(stamp-prev.stamp));
                if(busy<=0)continue;
                string node=pair.Key.Substring(pair.Key.IndexOf("_luid_"));double val;
                totals.TryGetValue(node,out val);totals[node]=val+busy;
                if(!pair.Key.EndsWith("_3D"))continue;
                if(pair.Key.StartsWith(DwmKey))dwm+=busy;
                if(pair.Key.StartsWith(AppKey))app+=busy;
            }
            return totals.Count>0?totals.Values.Max():0;
        }
    }
    [DllImport("kernel32.dll")]static extern uint GetActiveProcessorCount(ushort group);
    static void Measure(int seconds,Board board){
        var p=Process.GetProcessesByName("三体星轨").SingleOrDefault();
        if(p!=null&&(Lookup((uint)p.Id)==""||new Version(p.MainModule.FileVersionInfo.FileVersion)<new Version(2,5)))
            throw new Exception("请等待壁纸连接桌面，版本需为 2.5 或更高。");
        var wm=Process.GetProcessesByName("dwm").First(w=>w.SessionId==Process.GetCurrentProcess().SessionId);
        AppKey=p==null?"none":"pid_"+p.Id+"_";DwmKey="pid_"+wm.Id+"_";
        category=new PerformanceCounterCategory("GPU Engine");
        var cpu=new PerformanceCounter("Processor Information","% Processor Time","_Total");
        cpu.NextValue();new Snapshot();
        Console.WriteLine(p==null?"壁纸已关闭，测量整机基线。":"壁纸已开启，请保持桌面可见。");
        Console.WriteLine("5 秒后开始测量 {0} 秒。可最小化本窗口。",seconds);
        Thread.Sleep(5000);
        var before=new Snapshot();
        long first=p==null?0:Read(0),layers=p==null?0:Read(1),slow=p==null?0:Read(2);
        double wTime=wm.TotalProcessorTime.TotalSeconds,pTime=p==null?0:p.TotalProcessorTime.TotalSeconds;
        cpu.NextValue();
        board.Begin();
        var watch=Stopwatch.StartNew();
        for(int i=1;i<=seconds*4;i++){
            int wait=i*250-(int)watch.ElapsedMilliseconds;
            if(wait>0)Thread.Sleep(wait);
            board.Sample();
        }
        double dt=watch.Elapsed.TotalSeconds,total=cpu.NextValue();
        var power=board.Result(dt);
        long last=p==null?0:Read(0),count=last-first,layerCount=p==null?0:Read(1)-layers,late=p==null?0:Read(2)-slow;
        wm.Refresh();if(p!=null)p.Refresh();
        double wall=p==null?0:(p.TotalProcessorTime.TotalSeconds-pTime)*100/dt;
        double desktop=(wm.TotalProcessorTime.TotalSeconds-wTime)*100/dt;
        var after=new Snapshot();
        double peak=after.Change(before);
        if(first<0||last<0||(p!=null?p.HasExited:Process.GetProcessesByName("三体星轨").Length>0))
            throw new Exception("测量期间壁纸状态发生变化，请重新测量。");
        uint cpus=GetActiveProcessorCount(0xffff);
        Console.WriteLine("\n  整机 CPU   {0,6:F3}%    共 {1} 个逻辑处理器",total,cpus);
        Console.WriteLine("  整机 GPU   {0,6:F2}%     全部进程中平均占用最高的 GPU 引擎",peak);
        Console.WriteLine("  "+power);
        Console.WriteLine("\n  进程               CPU（整机）      GPU 3D");
        Console.WriteLine("  壁纸               {0,8:F3}%      {1,6:F2}%",wall/cpus,after.app);
        Console.WriteLine("  桌面合成           {0,8:F3}%      {1,6:F2}%",desktop/cpus,after.dwm);
        Console.WriteLine("  整机已包含以上进程，无需相加。桌面合成也包括其他窗口。");
        if(p!=null){
            Console.WriteLine("\n  壁纸 CPU 单核等效  {0:F2}%    工作集  {1:F1} MiB",wall,p.WorkingSet64/1048576.0);
            if(count>0){
                Console.WriteLine("  平均提交    {0:F2} 帧/秒    共 {1} 帧，分层 {2} 帧",count/dt,count,layerCount);
                Console.WriteLine("  提交间隔超过 25 毫秒    {0} 次",late);
                Console.WriteLine("  提交频率与实际显示帧率可能不同。遮挡或暂停会影响结果。");
            }else Console.WriteLine("  没有新画面提交。请确认桌面可见且未暂停。");
            if(Read(5)==1)Console.WriteLine("  此计算机未能启用分层合成，已使用完整绘制。");
        }
        cpu.Dispose();
    }
    static int Main(string[] args){
        bool quick=args.Contains("--check");
        int result=0;
        try{using(var board=new Board())Measure(quick?6:20,board);}
        catch(Exception e){Console.WriteLine(e.Message);result=1;}
        if(!quick){Console.WriteLine("\n按回车退出。本次测量不写日志。");Console.ReadLine();}
        return result;
    }
}
