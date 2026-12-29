using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Diagnostics;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;
using System.IO;
using System.Threading;

namespace Trisolar
{
    sealed class NightColors:ProfessionalColorTable
    {
        static readonly Color night=Color.FromArgb(21,28,40),line=Color.FromArgb(46,57,74),active=Color.FromArgb(43,64,87);
        public override Color ToolStripDropDownBackground {get{return night;}}
        public override Color ImageMarginGradientBegin {get{return night;}}
        public override Color ImageMarginGradientMiddle {get{return night;}}
        public override Color ImageMarginGradientEnd {get{return night;}}
        public override Color MenuItemSelected {get{return active;}}
        public override Color MenuItemSelectedGradientBegin {get{return active;}}
        public override Color MenuItemSelectedGradientEnd {get{return active;}}
        public override Color MenuItemBorder {get{return active;}}
        public override Color MenuBorder {get{return line;}}
        public override Color SeparatorDark {get{return line;}}
        public override Color SeparatorLight {get{return night;}}
        public override Color CheckBackground {get{return night;}}
        public override Color CheckSelectedBackground {get{return active;}}
        public override Color CheckPressedBackground {get{return active;}}
    }

    sealed partial class Wallpaper:ApplicationContext
    {
        Options o=Options.Load();
        Surface surface;
        NotifyIcon tray;
        ContextMenuStrip menu;
        ToolStripMenuItem history;
        Font menuFont;
        readonly List<Action> updates=new List<Action>();
        readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
        readonly Stopwatch watch=Stopwatch.StartNew();
        readonly EventWaitHandle show,stop,showTrails,showSky,showTour,showDisruption,showRebirth;
        [DllImport("gdi32.dll")]static extern int D3DKMTSetProcessSchedulingPriorityClass(IntPtr process,int priority);
        static void YieldToForeground(){
            try{
                using(var current=Process.GetCurrentProcess()){
                    current.PriorityClass=ProcessPriorityClass.BelowNormal;
                    D3DKMTSetProcessSchedulingPriorityClass(current.Handle,1); // BELOW_NORMAL
                }
            }catch(System.ComponentModel.Win32Exception){}catch(EntryPointNotFoundException){}
        }
        TrailEditor editor;
        Observatory observatory;
        ControlDesk desk;
        CountWindow countWindow;
        readonly EventWaitHandle showDesk,showBackground,showCounts,showLab;
        bool leftPressed,firstFrame=true;
        Point pressed;
        double nextPreview;
        bool paused,manualDrag,down,hidden,covered,reset,exiting,sessionLocked,dirty=true;
        Point prev;
        Rectangle bounds;
        double due,last,check,refresh,save,pollCommands;
        int failures;
        const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run",Name="TrisolarSky";
        [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")]static extern bool ShowWindow(IntPtr hwnd,int mode);
        static void Reveal(IntPtr handle)
        {
            // A startup launcher may supply SW_HIDE for the first ShowWindow call.
            // WinForms then reports Visible even while the native window is hidden.
            if(!Surface.IsWindowVisible(handle))ShowWindow(handle,5);
        }
        static string Command {get {return "\""+Application.ExecutablePath+"\"";}}
        static bool IsStartup(string value){return value==Command||value==Command+" --live"||value==Command+" --tour";}
        bool AutoStart
        {
            get {try{using(var key=Registry.CurrentUser.OpenSubKey(RunKey))return key!=null && IsStartup(key.GetValue(Name) as string);}catch{return false;}}
            set {
                try {
                    using(var key=Registry.CurrentUser.CreateSubKey(RunKey)){
                        if(value)key.SetValue(Name,Command+" --live");
                        else if(IsStartup(key.GetValue(Name) as string))key.DeleteValue(Name,false);
                    }
                }catch(Exception ex){Warn("无法设置开机启动",ex.Message);}
            }
        }
        void Warn(string title,string msg)
        {
            tray.ShowBalloonTip(4000,title,msg,ToolTipIcon.Info);
        }
        Scene reconnect;
        void TogglePause(){paused=!paused;dirty=true;nextPreview=0;}
        void Restart()
        {
            if(surface!=null){
                reconnect=surface.World;
                if(reconnect.Example>=0){reconnect.EndSample();paused=pauseBefore;}
                surface.Dispose();surface=null;
            }
            bounds=Screen.PrimaryScreen.Bounds;
            surface=new Surface(bounds,o,true,scene=>{if(reconnect!=null)scene.ContinueFrom(reconnect);else RestoreLive(scene);},true);
            reconnect=null;
            YieldToForeground();
            if(surface.ResolutionWarning!=null){
                Warn("已切换为跟随屏幕",surface.ResolutionWarning);
                SaveSettings();
            }
            reset=false;last=watch.Elapsed.TotalSeconds;dirty=true;
        }
        public Wallpaper(EventWaitHandle menuRequest,EventWaitHandle closeRequest,EventWaitHandle trailsRequest=null,EventWaitHandle skyRequest=null,EventWaitHandle tourRequest=null,EventWaitHandle controls=null,EventWaitHandle background=null,bool persist=false,EventWaitHandle stats=null,EventWaitHandle labRequest=null,EventWaitHandle disruption=null,EventWaitHandle rebirth=null)
        {
            show=menuRequest;stop=closeRequest;showTrails=trailsRequest;
            showSky=skyRequest;showTour=tourRequest;showDisruption=disruption;showRebirth=rebirth;
            showDesk=controls;showBackground=background;showCounts=stats;showLab=labRequest;
            tray=new NotifyIcon{Text="三体星轨    右键打开控制中心，双击切换纯净模式",Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath)};
            BuildMenu();tray.Visible=true;
            if(persist){
                progressFolder=Options.Folder;
                SystemEvents.SessionEnding+=OnShutdown;
                try{o.ClearOldProgress();}
                catch(Exception ex){Warn("无法清理旧进度文件",ex.Message);}
                try{
                    using(var key=Registry.CurrentUser.OpenSubKey(RunKey)){
                        string value=key==null?null:key.GetValue(Name) as string;
                        if(IsStartup(value)&&value!=Command+" --live")AutoStart=true;
                    }
                }catch(Exception ex){Warn("无法检查开机启动",ex.Message);}
            }
            tray.DoubleClick+=delegate{Change(()=>o.Clean=!o.Clean);};
            SystemEvents.SessionSwitch+=SessionChanged;
            SystemEvents.PowerModeChanged+=PowerChanged;
            CreateClock();timer.Tick+=Tick;timer.Interval=16;timer.Start();
        }
        void SessionChanged(object sender,SessionSwitchEventArgs e)
        {
            if(e.Reason==SessionSwitchReason.SessionLock){EndDrag();FlushSettings();sessionLocked=true;LivePanels(false);Recheck();}
            if(e.Reason==SessionSwitchReason.SessionUnlock){sessionLocked=false;dirty=true;last=watch.Elapsed.TotalSeconds;LivePanels(!hidden);Recheck();}
        }
        void PowerChanged(object sender,PowerModeChangedEventArgs e){if(e.Mode==PowerModes.Resume){reset=true;Recheck();}}
        void Change(Action fn)
        {
            fn();dirty=true;check=nextPreview=0;
            if(desk!=null)desk.Sync();
            if(surface!=null)surface.World.Refresh();
            SaveSettings();
        }
        // Non-persistent previews and integration tests must never overwrite the live profile.
        void SaveSettings(){if(progressFolder==Options.Folder)o.Save();}
        void FlushSettings(){if(save>0){SaveSettings();save=0;}}
        void Present(Form form)
        {
            if(!form.Visible)form.Show();
            if(form.WindowState==FormWindowState.Minimized)form.WindowState=FormWindowState.Normal;
            Reveal(form.Handle);form.Activate();SetForegroundWindow(form.Handle);
            if(hidden||sessionLocked)LivePanels(false);
            check=nextPreview=0;dirty=true;
        }
        void ShowDesk(int page)
        {
            if(desk==null||desk.IsDisposed){
                desk=new ControlDesk(this);
                desk.FormClosed+=delegate{
                    desk=null;FlushSettings();
                    if(surface!=null&&surface.retained!=null)surface.retained.DropThumbnail();
                };
            }
            desk.Page(page);Present(desk);
        }
        void DeskChanged()
        {
            dirty=true;save=watch.Elapsed.TotalSeconds+.20;nextPreview=0;
            if(surface!=null)surface.World.Refresh();
        }
        void EditTrails()
        {
            if(editor==null || editor.IsDisposed){
                editor=new TrailEditor(o,delegate{
                    dirty=true;nextPreview=0;save=watch.Elapsed.TotalSeconds+.18;
                },()=>surface==null?0:(surface.World.U.Count-1)*Universe.HistorySeconds);
                editor.FormClosed+=delegate{editor=null;FlushSettings();};
            }
            Present(editor);
        }
        bool pauseBefore;
        void SetAutoFocus(bool value){
            o.EndFocus=value;
            if(surface!=null){
                var s=surface.World;s.PreviewFocus=false;
                if(value&&s.U.Dead&&s.U.EndSeconds>=6)s.U.EndSeconds=0;
            }
        }
        void SelectSample(int index,bool tour,int encounter=0,bool close=false)
        {
            if(surface==null)return;
            Scene scene=surface.World;
            if(index<0){
                if(scene.Example>=0){scene.EndSample();paused=pauseBefore;}
            }else{
                if(scene.Example<0)pauseBefore=paused;
                paused=false;scene.QuickPage=0;scene.StartSample(index,tour,encounter,close);
            }
            last=watch.Elapsed.TotalSeconds;dirty=true;check=nextPreview=0;
        }
        void ShowCounts()
        {
            if(countWindow==null||countWindow.IsDisposed){
                countWindow=new CountWindow(()=>surface==null?null:surface.World,()=>paused||hidden||sessionLocked);
                countWindow.FormClosed+=delegate{countWindow=null;};
            }
            Present(countWindow);
        }
        void ShowSky()
        {
            if(observatory==null||observatory.IsDisposed){
                observatory=new Observatory(()=>surface==null?null:surface.World,()=>paused,TogglePause,(i,t)=>SelectSample(i,t));
                observatory.FormClosed+=delegate{observatory=null;};
            }
            Present(observatory);
        }
        static readonly Color text=Color.FromArgb(224,233,246);
        ToolStripMenuItem Add(ToolStripItemCollection list,string label,Action fn=null,Func<bool> active=null)
        {
            ToolStripMenuItem it=new ToolStripMenuItem(label){ForeColor=text,Padding=new Padding(3,6,12,6)};
            list.Add(it);
            if(fn!=null)it.Click+=delegate{Change(fn);};
            if(active!=null)updates.Add(()=>it.Checked=active());
            return it;
        }
        void Choices(ToolStripItemCollection list,string label,string[] names,Func<int> index,Action<int> select)
        {
            var sub=Add(list,label).DropDownItems;
            for(int i=0;i<names.Length;i++){int n=i;Add(sub,names[i],()=>select(n),()=>index()==n);}
        }
        void NewUniverse(int mode,int seed)
        {
            SelectSample(-1,false);
            o.Mode=mode;o.Seed=seed;
            if(surface!=null)surface.World.NewSystem();
        }
        static readonly double[] Speeds={.002,.25,.5,1,2,4,8};
        static readonly int[] FrameRates={15,30,60};
        static readonly string[] CoverModes={"后台继续演算","暂停 · 快速恢复","暂停 · 省内存"};
        void SetCoverMode(int mode){
            if(o.CoverMode==mode)return;
            o.PauseCovered=mode!=0;
            o.ReleaseCovered=mode==2;
            releaseAt=watch.Elapsed.TotalSeconds+3;
            Recheck();
        }
        static readonly string[] EvolutionNames={"小说模式","自然演化","循环观赏"};
        void SetEvolution(int mode){
            if(o.EvolutionMode==mode)return;
            if(o.ResumeEvolution){ChangeSlot(o.Mode,mode);return;}
            o.EvolutionMode=mode;
            if(mode!=Evolution.Loop)o.Cage=false;
            if(surface!=null)surface.World.ConfigureEvolution();
            if(lab!=null&&!lab.IsDisposed)lab.SyncPolicy();
        }
        static readonly string[] Views={"固定视角","缓慢环绕","跟随鼠标","居中缩放"};
        void SetView(int index){if(surface!=null)surface.World.FreezeView();o.View=index;}
        void SetMode(int index){
            if(index!=o.Mode&&o.ResumeEvolution){ChangeSlot(index,o.EvolutionMode);return;}
            if(index!=o.Mode||o.Custom){o.Custom=false;o.Elements="";NewUniverse(index,index==3?Scene.NextEventSeed(0):1);}
        }
        void ToggleTour(){
            if(surface==null)return;
            if(surface.World.Example>=0)SelectSample(-1,false);
            else {SelectSample(0,true);ShowSky();}
        }
        void Snapshot()
        {
            if(surface==null)return;
            try{
                string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),"三体星轨");
                Directory.CreateDirectory(folder);
                string p=Path.Combine(folder,"星轨_"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff")+".png");
                using(Bitmap bmp=surface.Capture(DateTime.Now))bmp.Save(p,ImageFormat.Png);
                Warn("壁纸已保存",p);
            }catch(Exception ex){Warn("未能保存壁纸",ex.Message);}
        }
        void BuildMenu()
        {
            menuFont=new Font("Microsoft YaHei UI",9.5f);
            var renderer=new ToolStripProfessionalRenderer(new NightColors()){RoundedEdges=false};
            ToolStripManager.Renderer=renderer;
            menu=new ContextMenuStrip{Font=menuFont,ShowImageMargin=false,ShowCheckMargin=true,Renderer=renderer,ForeColor=text};
            var items=menu.Items;
            Add(items,"控制中心   ·   桌面元素…").Click+=delegate{ShowDesk(0);};
            Add(items,"宇宙背景…").Click+=delegate{ShowDesk(1);};
            Add(items,"天象观测台…").Click+=delegate{ShowSky();};
            Add(items,"演算实验室   /   Orbit Lab…").Click+=delegate{ShowLab();};
            Add(items,"现象统计…").Click+=delegate{ShowCounts();};
            var cycle=Add(items,"轮播全部天象");
            cycle.Click+=delegate{ToggleTour();};
            updates.Add(()=>cycle.Text=surface!=null&&surface.World.Example>=0?"结束演示，回到实况":"轮播全部天象");
            items.Add(new ToolStripSeparator());
            var pause=Add(items,"暂停演算",TogglePause);
            updates.Add(()=>pause.Text=paused?"继续演算":"暂停演算");
            Add(items,"纯净模式",()=>o.Clean=!o.Clean,()=>o.Clean);
            var generate=Add(items,"生成新星系",()=>{o.Custom=false;o.Elements="";NewUniverse(o.Mode,o.Mode==4?Universe.NextExchange(o.Seed):o.Mode==3?Scene.NextEventSeed(o.Seed):new Random().Next(2,9999999));});
            updates.Add(()=>generate.ToolTipText=o.English?"Restarts this run and clears its ranking, logs and counts.":"从第 0 年重开，清空当前组合的排行、日志和统计。");
            items.Add(new ToolStripSeparator());
            Choices(items,"轨道模式",new[]{"双星伴行","八字轨道","混沌三体","纪元变迁  ·  精选初值","主星更替"},()=>o.Mode,SetMode);
            Choices(items,"时间流速",Array.ConvertAll(Speeds,n=>n<.01?"慢放  ·  0.002 ×":n+" ×"),()=>Array.IndexOf(Speeds,o.Speed),n=>o.Speed=Speeds[n]);
            var edit=Add(items,"星球尾迹设置…");
            edit.Click+=delegate{EditTrails();};
            Choices(items,"全部尾迹长度",new[]{"关闭全部","短    6 秒","中    16 秒","长    31 秒","超长    90 秒"},()=>o.LengthPreset(),n=>{
                o.SetAllLengths(n);if(editor!=null)editor.Reload();
            });
            var view=Add(items,"观测视角").DropDownItems;
            for(int i=0;i<Views.Length;i++){
                int n=i; Add(view,Views[n],()=>SetView(n),()=>o.View==n);
            }
            view.Add(new ToolStripSeparator());
            Add(view,"自动终结特写",()=>SetAutoFocus(!o.EndFocus),()=>o.EndFocus);
            double[] zoom={.7,.85,1,1.18,1.38};
            Choices(view,"缩放",new[]{"70 %","85 %","100 %","118 %","138 %"},()=>Array.IndexOf(zoom,o.Zoom),n=>o.Zoom=zoom[n]);
            Add(view,"恢复初始视角",()=>{
                if(surface!=null)surface.World.FreezeView();Options init=new Options();
                o.Azimuth=init.Azimuth;o.Incline=init.Incline;o.Zoom=1;o.Roll=init.Roll;o.View=0;
            });
            var help=Add(view,"中键拖动旋转，保留当前视角模式");help.ForeColor=Color.LightSteelBlue;
            history=Add(items,"文明日志");
            Add(items,"保存当前画面",Snapshot);
            items.Add(new ToolStripSeparator());
            ResolutionMenu(items);
            Choices(items,"星系演化",EvolutionNames,()=>o.EvolutionMode,SetEvolution);
            var fit=Add(items,"四星自动入镜",()=>o.FitBodies=!o.FitBodies,()=>o.View==AutoFrame.CenteredZoom||o.FitBodies);
            updates.Add(()=>fit.Enabled=o.View!=AutoFrame.CenteredZoom);
            Add(items,"远距天体指示",()=>o.TrackDistant=!o.TrackDistant,()=>o.TrackDistant);
            Choices(items,"帧率上限",Array.ConvertAll(FrameRates,n=>n+" fps"),()=>Array.IndexOf(FrameRates,o.Fps),n=>o.Fps=FrameRates[n]);
            Add(items,"节能分层合成",()=>o.FullRedraw=!o.FullRedraw,()=>!o.FullRedraw);
            Choices(items,"桌面完全被遮挡时",CoverModes,()=>o.CoverMode,SetCoverMode);
            Add(items,"开机自启动（登录后）",()=>AutoStart=!AutoStart,()=>AutoStart);
            items.Add(new ToolStripSeparator());
            Add(items,"退出并恢复原壁纸").Click+=delegate{exiting=true;Recheck();};
            menu.Opening+=delegate{PrepareMenu();};
            menu.Opened+=delegate{Reveal(menu.Handle);};
            tray.ContextMenuStrip=menu;
        }
        void PrepareMenu()
        {
            foreach(var f in updates)f();
            var sub=history.DropDownItems;
            while(sub.Count>0){var old=sub[0];sub.RemoveAt(0);old.Dispose();}
            if(surface!=null){
                Universe u=surface.World.U;
                Add(sub,u.Counts.SystemLabel(false)+"   ·   种子  "+u.Seed+"      ·      "+u.DisplayTime(false,o.GroupYears)).ForeColor=Color.LightSkyBlue;
                sub.Add(new ToolStripSeparator());
                string[] records=u.Log.ToArray();
                for(int i=records.Length-1;i>=Math.Max(records.Length-9,0);i--) Add(sub,records[i]);
                if(surface.World.History.Count>0){
                    var old=Add(sub,"上轮记录").DropDownItems;
                    var saved=surface.World.History.ToArray();
                    for(int i=saved.Length-1;i>=Math.Max(saved.Length-14,0);i--)Add(old,saved[i]);
                }
            }else Add(sub,"星系正在初始化");
        }
        double quickUntil;
        void QuickPage(int page){
            surface.World.QuickPage=page;
            quickUntil=watch.Elapsed.TotalSeconds+12;
            dirty=true;
        }
        void ShowRecords(int page){
            if(surface==null)return;
            if(desk!=null)desk.WindowState=FormWindowState.Minimized;
            if(lab!=null)lab.WindowState=FormWindowState.Minimized;
            QuickPage(page);
        }
        void QuickAction(int key){
            var sc=surface.World;
            if(key==1){QuickPage(sc.QuickPage==0?1:0);return;}
            if(sc.QuickPage==0)return;
            QuickPage(0);
            switch(key){
                case 2:case 3:QuickPage(key);break;
                case 4:Change(()=>o.Minimal=!o.Minimal);break;
                case 5:TogglePause();break;
                case 6:ShowLab();break;
                case 7:ShowCounts();break;
                case 8:EditTrails();break;
                case 9:ShowSky();break;
                case 10:ShowDesk(0);break;
                case 11:Change(()=>o.Speed=Speeds[(Array.IndexOf(Speeds,o.Speed)+1)%Speeds.Length]);QuickPage(1);break;
            }
        }
        bool Mouse()
        {
            var buttons=Control.MouseButtons;
            bool left=(buttons&MouseButtons.Left)!=0, held=(buttons&MouseButtons.Middle)!=0;
            if(!left&&!held&&!leftPressed&&!down&&!manualDrag&&o.View!=2)return false;
            Point p=Cursor.Position;
            var sc=surface.World;
            if(left&&!leftPressed)pressed=p;
            if(!left&&leftPressed&&bounds.Contains(p)&&Math.Abs(pressed.X-p.X)<5&&Math.Abs(pressed.Y-p.Y)<5&&surface.OnDesktop(p)){
                double nx=(p.X-bounds.Left)/(double)bounds.Width,ny=(p.Y-bounds.Top)/(double)bounds.Height;
                int key=sc.QuickHit(nx,ny);
                if(key!=0||sc.QuickPage!=0)QuickAction(key);
                else if(sc.Waiting&&Math.Abs(nx-.5)<.13&&Math.Abs(ny-.5)<.065){
                    sc.RestartLive();dirty=true;
                }
            }
            leftPressed=left;
            return DragView(p,held,held&&!down&&bounds.Contains(p)&&surface.OnDesktop(p));
        }
        void EndDrag(){
            if(manualDrag)save=watch.Elapsed.TotalSeconds+.75;
            manualDrag=false;
        }
        bool DragView(Point p,bool held,bool startOnDesktop)
        {
            if(held&&!down&&startOnDesktop){manualDrag=true;prev=p;}
            down=held;
            if(!held)EndDrag();
            if(manualDrag||o.View==2){
                surface.World.Pointer(2.0*(p.X-bounds.Left)/bounds.Width-1,2.0*(p.Y-bounds.Top)/bounds.Height-1,
                                      manualDrag?p.X-prev.X:0,manualDrag?p.Y-prev.Y:0);
                prev=p;
            }
            return manualDrag;
        }
        void StepWorld(double dt){
            bool sampling=surface.World.Example>=0;
            if(!paused&&!hidden)surface.World.U.F.Pipeline=true;
            surface.World.Advance(dt,paused||hidden,manualDrag,!covered);
            if(sampling&&surface.World.Example<0)paused=pauseBefore;
        }
        void Tick(object sender,EventArgs args)
        {
            if(parked)Unpark();
            double now=watch.Elapsed.TotalSeconds;
            if(exiting||now>=pollCommands){
                pollCommands=now+.10;
                if(exiting||stop.WaitOne(0)){timer.Stop();ExitThread();return;}
                if(showTrails!=null&&showTrails.WaitOne(0))EditTrails();
                if(showDesk!=null&&showDesk.WaitOne(0))ShowDesk(0);
                if(showBackground!=null&&showBackground.WaitOne(0))ShowDesk(1);
                if(showCounts!=null&&showCounts.WaitOne(0))ShowCounts();
                if(show.WaitOne(0)){
                    menu.Show(Cursor.Position);SetForegroundWindow(menu.Handle);
                }
            }
            if(save>0&&now>save)FlushSettings();
            try{
                if(sessionLocked){Rest(now);return;}
                if(now>=check||surface==null||reset){
                    // Explorer can broadcast a display-change notification when the background
                    // WorkerW is requested. Compare actual bounds to avoid rebuilding on that event.
                    if(surface==null||reset||bounds!=Screen.PrimaryScreen.Bounds||!Surface.IsWindow(surface.Parent)||!Surface.IsWindow(surface.Handle)||Surface.GetParent(surface.Handle)!=surface.Parent){
                        Restart();now=last;
                    }
                    if(firstFrame){firstFrame=false;if(o.Quick)ShowDesk(0);if(!o.HideLoading)Warn("三体星轨","已载入星系 · 实况演算启动");}
                    if(showLab!=null&&showLab.WaitOne(0))ShowLab();
                    if(showRebirth!=null&&showRebirth.WaitOne(0))SelectSample(9,false);
                    if(showDisruption!=null&&showDisruption.WaitOne(0))SelectSample(7,false,9004);
                    if(showTour!=null&&showTour.WaitOne(0)){SelectSample(0,true);ShowSky();now=last;}
                    else if(showSky!=null&&showSky.WaitOne(0))ShowSky();
                    bool was=hidden,prior=covered;
                    covered=surface.Covered(Screen.PrimaryScreen.WorkingArea);
                    hidden=o.PauseCovered&&covered;
                    if(covered&&!hidden){
                        if(!ListenForExposure())Unpark();
                    }else if(hooks.Count>0)Unpark();
                    if(covered&&!prior){EndDrag();leftPressed=false;}
                    if(prior&&!covered){dirty=true;due=now;alignClock=0;}
                    if(was!=hidden)LivePanels(!hidden);
                    if(hidden&&!was){
                        FlushSettings();releaseAt=surface.Sleeping?now:now+3;
                    }
                    if(was&&!hidden){dirty=true;last=due=now;nextPreview=alignClock=0;}
                    check=now+(covered?.20:.4);
                }
                if(surface.World.QuickPage!=0&&(now>=quickUntil||covered||o.Clean&&surface.World.QuickPage==1))QuickPage(0);
                surface.World.Suspended=paused;
                if(hidden){Rest(now);return;}
                // Off-screen live mode keeps the integrator running, without submitting a
                // full-screen draw to the desktop. A visible controls preview still refreshes.
                bool thumbnail=desk!=null&&desk.Visible&&desk.WindowState!=FormWindowState.Minimized&&now>=nextPreview;
                bool idle=paused||surface.World.Waiting;
                if(covered&&!dirty&&!thumbnail){
                    timer.Interval=idle?180:surface.World.U.F.Active?16:52;
                    if(!idle)StepWorld(Math.Max(0,Math.Min(.12,now-last)));
                    last=now;return;
                }
                bool precise=beat!=IntPtr.Zero&&!idle&&!covered;
                timer.Interval=precise?32:o.Fps==15?25:o.Fps==30?14:7;
                if(!dirty&&now<due-(precise?0:.0012))return;
                double step=1.0/o.Fps;
                if(!dirty||now>=due)due=NextBeat(now,step,precise);
                double dt=Math.Max(0,Math.Min(.12,now-last));last=now;
                bool drag=!covered&&Mouse();
                if(dirty||drag||o.View==2)refresh=now+1.4;
                if(idle && now>refresh){
                    timer.Interval=o.Clean||!o.Clock?160:32;
                    if(!thumbnail&&now<refresh+1)return;
                    refresh=now;
                }
                StepWorld(dt);
                if(thumbnail){
                    desk.UpdatePicture(surface.PreviewFrame(DateTime.Now));
                    nextPreview=now+(covered?.8:.5);
                }else surface.Frame(DateTime.Now);
                // Exclude device creation from the next simulation step.
                if(dt==0)last=watch.Elapsed.TotalSeconds;
                dirty=false;failures=0;
            }catch(Exception ex){
                reset=true;timer.Interval=1500;
                // At sign-in Explorer can take some time to create its desktop window.
                int limit=surface==null && AutoStart ? 32 : 6;
                if(++failures>=limit){Warn("无法载入壁纸",ex.Message);exiting=true;timer.Interval=3000;}
            }
        }
        protected override void ExitThreadCore()
        {
            Unpark();CloseClock();timer.Stop();timer.Dispose();
            if(progressFolder!=null){
                SystemEvents.SessionEnding-=OnShutdown;
                SaveLive();
            }
            if(desk!=null)desk.Close();
            if(editor!=null)editor.Close();
            if(observatory!=null)observatory.Close();
            if(countWindow!=null)countWindow.Close();
            if(lab!=null)lab.Close();
            if(save>0)SaveSettings();
            SystemEvents.SessionSwitch-=SessionChanged;
            SystemEvents.PowerModeChanged-=PowerChanged;
            tray.Visible=false;tray.Dispose();menu.Dispose();menuFont.Dispose();
            if(surface!=null)surface.Dispose();
            base.ExitThreadCore();
        }
    }

    static class Program
    {
        static EventWaitHandle Signal(string name){
            return new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\TrisolarSky."+name);
        }
        [STAThread]static void Main(string[] args)
        {
            Surface.SetProcessDPIAware();
            bool first;
            using(var single=new Mutex(true,@"Local\TrisolarSky.Instance.102",out first))
            using(var menu=Signal("Show.102"))
            using(var stop=Signal("Exit.102"))
            using(var tails=Signal("Trails.102"))
            using(var sky=Signal("Sky.103"))
            using(var desk=Signal("Desk.104"))
            using(var background=Signal("Background.104"))
            using(var stats=Signal("Stats.110"))
            using(var lab=Signal("Lab.200"))
            using(var rebirth=Signal("Rebirth.240"))
            using(var disruption=Signal("Disruption.230"))
            using(var tour=Signal("Tour.103")){
                switch(args.Length>0?args[0]:""){
                    case "--exit": if(!first)stop.Set();return;
                    case "--trails": tails.Set();break;
                    case "--sky": sky.Set();break;
                    case "--lab": lab.Set();break;
                    case "--stats": stats.Set();break;
                    case "--tour": tour.Set();break;
                    case "--rebirth": rebirth.Set();break;
                    case "--disruption": disruption.Set();break;
                    case "--controls": desk.Set();break;
                    case "--background": background.Set();break;
                    case "--live": break;
                    default: if(!first)menu.Set();break;
                }
                if(!first)return;
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using(var app=new Wallpaper(menu,stop,tails,sky,tour,desk,background,true,stats,lab,disruption,rebirth))Application.Run(app);
                single.ReleaseMutex();
            }
        }
    }
}
