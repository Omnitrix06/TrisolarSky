using System;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Text;
using System.Collections.Generic;
using System.Drawing;

namespace Trisolar
{
    sealed class Surface:NativeWindow,IDisposable
    {
        const string User="user32.dll";
        [DllImport(User,CharSet=CharSet.Unicode)]static extern IntPtr FindWindow(string cls,string title);
        [DllImport(User,CharSet=CharSet.Unicode)]static extern IntPtr FindWindowEx(IntPtr parent,IntPtr prev,string cls,string title);
        [DllImport(User)]static extern IntPtr SendMessageTimeout(IntPtr w,uint m,IntPtr a,IntPtr b,uint flags,uint ms,out IntPtr r);
        delegate bool EnumProc(IntPtr hwnd,IntPtr lp);
        [DllImport(User)]static extern bool EnumWindows(EnumProc cb,IntPtr lp);
        [DllImport(User)]static extern bool SetWindowPos(IntPtr w,IntPtr after,int x,int y,int width,int height,uint flags);
        [DllImport(User)]static extern bool ScreenToClient(IntPtr hwnd,ref Point pt);
        [DllImport(User)]public static extern bool IsWindow(IntPtr hwnd);
        [DllImport(User)]public static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport(User)]public static extern IntPtr GetParent(IntPtr hwnd);
        [DllImport(User)]public static extern bool SetProcessDPIAware();
        [DllImport(User)]static extern int GetWindowLong(IntPtr w,int idx);
        [DllImport(User)]static extern IntPtr GetForegroundWindow();
        [DllImport(User)]static extern IntPtr WindowFromPoint(Point pt);
        [DllImport(User)]static extern bool GetWindowRect(IntPtr w,out Rect r);
        [DllImport(User)]static extern bool IsIconic(IntPtr w);
        [DllImport(User)]static extern bool RedrawWindow(IntPtr w,IntPtr area,IntPtr rgn,uint flags);
        [DllImport(User)]static extern IntPtr GetDC(IntPtr w);
        [DllImport(User)]static extern int ReleaseDC(IntPtr w,IntPtr dc);
        [DllImport(User)]static extern bool PaintDesktop(IntPtr dc);
        [DllImport(User,CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr w,StringBuilder s,int len);
        [StructLayout(LayoutKind.Sequential)]struct Rect {public int Left,Top,Right,Bottom;}
        public static string ClassName(IntPtr handle){
            StringBuilder sb=new StringBuilder(128);GetClassName(handle,sb,sb.Capacity);return sb.ToString();
        }
        [DllImport("dwmapi.dll")]static extern int DwmGetWindowAttribute(IntPtr w,int key,out int value,int bytes);
        [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")]
        static extern int FrameBounds(IntPtr w,int key,out Rect value,int bytes);
        readonly List<Rectangle> visible=new List<Rectangle>(12);
        internal readonly List<IntPtr> Covers=new List<IntPtr>();
        // Subtract solid windows from the work area. Two snapped apps can hide it jointly.
        internal static bool Subtract(List<Rectangle> regions,Rectangle cover){
            for(int i=regions.Count-1;i>=0;i--){
                Rectangle r=regions[i],cut=Rectangle.Intersect(r,cover);
                if(cut.Width<=0||cut.Height<=0)continue;
                regions.RemoveAt(i);
                if(cut.Top>r.Top)regions.Add(Rectangle.FromLTRB(r.Left,r.Top,r.Right,cut.Top));
                if(cut.Bottom<r.Bottom)regions.Add(Rectangle.FromLTRB(r.Left,cut.Bottom,r.Right,r.Bottom));
                if(cut.Left>r.Left)regions.Add(Rectangle.FromLTRB(r.Left,cut.Top,cut.Left,cut.Bottom));
                if(cut.Right<r.Right)regions.Add(Rectangle.FromLTRB(cut.Right,cut.Top,r.Right,cut.Bottom));
            }
            return regions.Count==0;
        }
        // Only the foreground window may suppress updates in a partially
        // covered desktop. Moving, hiding or changing it restores them.
        IntPtr front;
        Rect outer;
        Rectangle inset;
        readonly Point origin;
        Rectangle ForegroundCover(){
            if(front==IntPtr.Zero)return Rectangle.Empty;
            Rect r;
            if(GetForegroundWindow()!=front||!IsWindowVisible(front)||IsIconic(front)||
               (GetWindowLong(front,-20)&0x80020)!=0||!GetWindowRect(front,out r)||
               r.Left!=outer.Left||r.Top!=outer.Top||r.Right!=outer.Right||r.Bottom!=outer.Bottom){
                front=IntPtr.Zero;return Rectangle.Empty;
            }
            return inset;
        }
        bool Obscures(IntPtr w,Rectangle area,bool foreground=false){
            Rect r;
            if(!IsWindowVisible(w)||IsIconic(w)||!GetWindowRect(w,out r)||
               r.Right<=area.Left||r.Bottom<=area.Top||r.Left>=area.Right||r.Top>=area.Bottom||
               (GetWindowLong(w,-20)&0x80020)!=0)return false;
            string c=ClassName(w);
            if(c=="WorkerW"||c=="Progman"||c=="Shell_TrayWnd"||c=="MultitaskingViewFrame")return false;
            int cloaked;
            if(DwmGetWindowAttribute(w,14,out cloaked,4)==0&&cloaked!=0)return false;
            Rect frame;
            if(FrameBounds(w,9,out frame,16)==0){
                if(foreground){
                    front=w;outer=r;
                    // Leave a guard for rounded corners and translucent borders.
                    inset=Rectangle.FromLTRB(frame.Left,frame.Top,frame.Right,frame.Bottom);
                    inset.Offset(-origin.X,-origin.Y);inset.Inflate(-16,-16);
                    if(inset.Width<=0||inset.Height<=0)front=IntPtr.Zero;
                }
                r=frame;
            }
            Rectangle box=Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom);
            if(!area.IntersectsWith(box))return false;
            Covers.Add(w);
            return Subtract(visible,box);
        }
        public bool Covered(Rectangle area)
        {
            Covers.Clear();
            front=IntPtr.Zero;
            IntPtr fg=GetForegroundWindow();
            if(fg==IntPtr.Zero)return false;
            string c=ClassName(fg);
            if(c=="WorkerW"||c=="Progman")return false;
            area.Inflate(-2,-2);
            visible.Clear();visible.Add(area);
            if(Obscures(fg,area,true))return true;
            EnumWindows(delegate(IntPtr w,IntPtr unused){
                if(w==Parent)return false;
                return w==fg||!Obscures(w,area);
            },IntPtr.Zero);
            return visible.Count==0;
        }
        public bool OnDesktop(Point p)
        {
            IntPtr w=WindowFromPoint(p);
            if(w==Handle||w==Parent)return true;
            string c=ClassName(w);
            if(c=="SysListView32")return ClassName(GetParent(w))=="SHELLDLL_DefView";
            return c=="WorkerW"||c=="Progman"||c=="SHELLDLL_DefView";
        }
        static IntPtr WallpaperHost()
        {
            IntPtr pm=FindWindow("Progman",null),result;
            if(pm==IntPtr.Zero)return IntPtr.Zero;
            SendMessageTimeout(pm,0x052c,new IntPtr(13),IntPtr.Zero,2,1000,out result);
            SendMessageTimeout(pm,0x052c,new IntPtr(13),new IntPtr(1),2,1000,out result);
            // On raised desktops DefView and background WorkerW are siblings under Progman.
            if((GetWindowLong(pm,-20)&0x200000)!=0 && FindWindowEx(pm,IntPtr.Zero,"SHELLDLL_DefView",null)!=IntPtr.Zero)
                return pm;
            IntPtr host=IntPtr.Zero;
            EnumWindows(delegate(IntPtr top,IntPtr lp){
                if(FindWindowEx(top,IntPtr.Zero,"SHELLDLL_DefView",null)!=IntPtr.Zero)
                    host=FindWindowEx(IntPtr.Zero,top,"WorkerW",null);
                return host==IntPtr.Zero;
            },IntPtr.Zero);
            if(host==IntPtr.Zero && FindWindowEx(pm,IntPtr.Zero,"SHELLDLL_DefView",null)!=IntPtr.Zero)return pm;
            return host;
        }
        public IntPtr Parent;
        GL gl;
        // Native composition does not need a WGL context. Create one only for
        // a GL frame, snapshot or a non-native render target.
        public GL Gl {get{return gl??(gl=new GL(Handle));}}
        internal bool HasGL {get{return gl!=null;}}
        public Scene World;
        public int Width,Height;
        public Size RenderSize {get;private set;}
        public string ResolutionWarning {get;private set;}
        GL.Target target,preview;
        Size mini;
        bool cpuPreview;
        internal Composition retained;
        internal bool AllowLayers;
        internal string LayerError;
        internal bool Composed;
        internal bool Sleeping {get;private set;}
        internal void Sleep(){
            if(Sleeping)return;
            if(retained!=null){retained.Dispose();retained=null;}
            if(gl!=null)gl.Begin(Width,Height);
            World.ReleaseGraphics();
            if(target!=null){target.Dispose();target=null;}
            if(preview!=null){preview.Dispose();preview=null;}
            if(gl!=null){gl.Dispose();gl=null;}
            Sleeping=true;Composed=false;lastFrame=0;
        }
        void Wake(){
            if(!Sleeping)return;
            if(RenderSize!=new Size(Width,Height)){
                Gl.Begin(Width,Height);
                target=new GL.Target(RenderSize);
            }
            Sleeping=false;
        }
        bool TryCompose(DateTime now,bool previewing=false){
            try{
                if(retained==null)retained=new Composition(Handle);
                retained.Start(previewing?Rectangle.Empty:ForegroundCover());
                World.Draw(now);
                retained.Finish();Composed=true;
                return true;
            }catch(Exception error){
                LayerError=error.ToString();AllowLayers=false;
                if(retained!=null)retained.Dispose();retained=null;
                return false;
            }finally{Composition.Current=null;}
        }
        public Surface(Rectangle area,Options o,bool desktop,Action<Scene> initialize=null,bool deferIfCovered=false)
        {
            Width=area.Width;Height=area.Height;
            origin=area.Location;
            Point loc=area.Location;
            if(desktop){
                Parent=WallpaperHost();
                if(Parent==IntPtr.Zero)throw new Exception("无法连接 Windows 桌面，请在资源管理器就绪后重试。");
                ScreenToClient(Parent,ref loc);
            }
            var cp=new CreateParams{
                Caption="三体 · 星轨",ClassStyle=0x20,
                Style=desktop?0x44000000:unchecked((int)0x80000000),
                ExStyle=0x08000080,
                Parent=Parent,X=loc.X,Y=loc.Y,Width=Width,Height=Height};
            CreateHandle(cp);
            try {
                RenderSize=area.Size;
                Size desired=Options.RenderSize(area.Size,o.RenderEdge);
                Sleeping=desktop&&deferIfCovered&&o.CoverMode==2&&Covered(Screen.PrimaryScreen.WorkingArea);
                if(Sleeping)RenderSize=desired;
                else if(!desktop||desired!=area.Size)Gl.Begin(Width,Height);
                if(!Sleeping&&desired!=area.Size){
                    try{target=new GL.Target(desired);RenderSize=desired;}
                    catch(Exception ex){o.RenderEdge=0;ResolutionWarning=ex.Message;}
                }
                World=new Scene(RenderSize.Width,RenderSize.Height,o){Interactive=desktop};
                AllowLayers=desktop;
                if(initialize!=null)initialize(World);
                if(desktop){
                    if(!Sleeping)Frame(DateTime.Now);
                    IntPtr icons=FindWindowEx(Parent,IntPtr.Zero,"SHELLDLL_DefView",null);
                    if(!SetWindowPos(Handle,icons,loc.X,loc.Y,Width,Height,0x50))throw new Exception("桌面窗口未能显示。");
                    if(!Sleeping)Frame(DateTime.Now);
                }
            }catch{Dispose();throw;}
        }
        public void SetResolution(int edge)
        {
            Wake();
            Size output=new Size(Width,Height),size=Options.RenderSize(output,edge);
            if(size!=RenderSize){
                Gl.Begin(Width,Height);
                GL.Target next=size==output ? null : new GL.Target(size);
                try{World.Resize(size.Width,size.Height);}
                catch{if(next!=null)next.Dispose();throw;}
                if(target!=null)target.Dispose();
                target=next;RenderSize=size;
            }
            if(target!=null&&retained!=null){retained.Dispose();retained=null;Composed=false;}
            World.O.RenderEdge=edge;
        }
        // Read-only counters for comparing commits with the compositor's display times.
        long frames,layerFrames,late,lastFrame;
        void CountFrame(){
            if(Composed&&!retained.Submitted)return;
            long stamp=System.Diagnostics.Stopwatch.GetTimestamp();
            if(lastFrame>0&&stamp-lastFrame>System.Diagnostics.Stopwatch.Frequency/40)late++;
            lastFrame=stamp;frames++;if(Composed)layerFrames++;
        }
        public void Frame(DateTime t){Render(t,false,false);CountFrame();}
        public Bitmap Capture(DateTime t){return Render(t,true,false);}
        public Bitmap PreviewFrame(DateTime t){var result=Render(t,false,true);CountFrame();return result;}
        Bitmap Render(DateTime t,bool capture,bool showPreview)
        {
            Wake();
            bool layers=AllowLayers&&target==null&&World.CanCompose;
            if(!capture&&layers&&TryCompose(t,showPreview)){
                if(!showPreview)return null;
                return retained.Thumbnail(World.O,Options.RenderSize(RenderSize,864));
            }
            Gl.Begin(RenderSize.Width,RenderSize.Height);
            if(target!=null)target.Activate();
            Bitmap image=null;
            try{
                World.Draw(t);
                if(capture)image=GL.Grab(RenderSize.Width,RenderSize.Height);
            }finally{
                if(target!=null)target.CopyToWindow(Gl,Width,Height);
            }
            if(showPreview){
                if(!cpuPreview)try{
                    if(preview==null){
                        mini=Options.RenderSize(new Size(Width,Height),864);
                        preview=new GL.Target(mini);
                    }
                    image=preview.Thumbnail(Width,Height,mini);
                }catch{cpuPreview=true;}
                if(cpuPreview)image=GL.Grab(Width,Height);
            }
            // For snapshots only read the GL back buffer. Keep the visible tree attached.
            if(capture&&layers&&AllowLayers&&TryCompose(t))return image;
            Gl.Present();
            if(retained!=null){
                retained.Hide();
                if(World.O.FullRedraw||World.O.Background>1||World.VisibleTrails){retained.Dispose();retained=null;}
            }
            Composed=false;
            return image;
        }
        protected override void WndProc(ref Message m)
        {
            if(m.Msg==0x80cd){
                switch((long)m.WParam){
                    case 0:m.Result=new IntPtr(frames);break;
                    case 1:m.Result=new IntPtr(layerFrames);break;
                    case 2:m.Result=new IntPtr(late);break;
                    case 3:m.Result=new IntPtr(lastFrame);break;
                    case 4:m.Result=new IntPtr(Composed?1:0);break;
                    case 5:m.Result=new IntPtr(LayerError==null?0:1);break;
                    case 6:m.Result=new IntPtr(Sleeping?1:0);break;
                    case 7:m.Result=new IntPtr(World==null?0:(long)(World.U.Time*1000000));break;
                    case 8:m.Result=new IntPtr(HasGL?1:0);break;
                    // Read-only live identifiers let the meter distinguish a rollover from a stalled clock.
                    case 9:m.Result=new IntPtr(World==null?0:World.Live.Counts.SystemNumber);break;
                    case 10:m.Result=new IntPtr(World==null?0:World.Live.Seed);break;
                }
                return;
            }
            if(m.Msg==0x14){m.Result=new IntPtr(1);return;}
            if(m.Msg==0x84){m.Result=new IntPtr(-1);return;}
            if(m.Msg==0x21){m.Result=new IntPtr(3);return;}
            base.WndProc(ref m);
        }
        // On classic desktops Explorer can leave our last frame on the empty
        // WorkerW even after WM_ERASEBKGND. Use the current Windows background.
        static void RestoreDesktop(IntPtr host)
        {
            if(host==IntPtr.Zero||!IsWindow(host))return;
            if(ClassName(host)=="WorkerW"&&FindWindowEx(host,IntPtr.Zero,null,null)==IntPtr.Zero){
                IntPtr dc=GetDC(host);
                if(dc!=IntPtr.Zero){
                    try{if(PaintDesktop(dc))return;}
                    finally{ReleaseDC(host,dc);}
                }
            }
            RedrawWindow(host,IntPtr.Zero,IntPtr.Zero,0x5);
        }
        public void Dispose()
        {
            if(retained!=null){retained.Dispose();retained=null;}
            if(gl!=null){
                if(World!=null && Handle!=IntPtr.Zero && IsWindow(Handle)){
                    try{Gl.Begin(Width,Height);World.Dispose();if(target!=null)target.Dispose();if(preview!=null)preview.Dispose();}catch{}
                }
                gl.Dispose();gl=null;
            }else if(World!=null)World.Dispose();
            if(Handle!=IntPtr.Zero){
                bool attached=Parent!=IntPtr.Zero&&GetParent(Handle)==Parent;
                DestroyHandle();
                if(attached)RestoreDesktop(Parent);
            }
        }
    }
}
