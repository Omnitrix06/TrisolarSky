using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace Trisolar {
    sealed partial class Wallpaper {
        [DllImport("user32.dll")] static extern bool PaintDesktop(IntPtr dc);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr window);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr window,IntPtr dc);
        [DllImport("gdi32.dll")] static extern uint GetPixel(IntPtr dc,int x,int y);

        // Compare the exposed Explorer surface with Windows' own rendering,
        // without saving screenshots or reading the user's picture files.
        static void VerifyBackground(IntPtr parent,Size size){
            if(Surface.ClassName(parent)!="WorkerW"||Screen.AllScreens.Length!=1){
                Console.WriteLine("SKIP pixel comparison outside single-monitor WorkerW");
                return;
            }
            int total=0,matched=0;
            using(var image=new Bitmap(size.Width,size.Height))
            using(var g=Graphics.FromImage(image)){
                IntPtr reference=g.GetHdc(),actual=GetDC(parent);
                try{
                    if(actual==IntPtr.Zero||!PaintDesktop(reference))throw new Exception("Desktop DC unavailable");
                    for(int y=1;y<12;y++)for(int x=1;x<20;x++){
                        int px=size.Width*x/20,py=size.Height*y/12;
                        uint a=GetPixel(actual,px,py),b=GetPixel(reference,px,py);
                        if(a==uint.MaxValue||b==uint.MaxValue)continue;
                        int diff=0;
                        for(int s=0;s<24;s+=8)diff+=Math.Abs((int)(a>>s&255)-(int)(b>>s&255));
                        if(diff<=30)matched++;
                        total++;
                    }
                }finally{
                    if(actual!=IntPtr.Zero)ReleaseDC(parent,actual);
                    g.ReleaseHdc(reference);
                }
            }
            Console.WriteLine("Windows background matches {0}/{1} samples",matched,total);
            if(total<180||matched<total*.98)throw new Exception("Stale desktop after exit");
        }

        [STAThread] public static void Main(){
            Surface.SetProcessDPIAware();
            Application.EnableVisualStyles();
            bool first;
            using(var gate=new Mutex(true,@"Local\TrisolarSky.Instance.102",out first)){
                if(!first){Console.WriteLine("SKIP running wallpaper session");return;}
                foreach(bool full in new[]{false,true})
                using(var a=new EventWaitHandle(false,EventResetMode.AutoReset))
                using(var b=new EventWaitHandle(false,EventResetMode.AutoReset))
                using(var app=new Wallpaper(a,b)){
                    app.timer.Stop();
                    app.o=new Options{Trails=0,FullRedraw=full};
                    var area=Screen.PrimaryScreen.Bounds;
                    var s=app.surface=new Surface(area,app.o,true);
                    IntPtr child=s.Handle,parent=s.Parent;
                    Console.WriteLine(s.Composed?"DirectComposition":"OpenGL");
                    try{
                        foreach(ToolStripItem item in app.menu.Items)
                            if(item.Text=="退出并恢复原壁纸"){item.PerformClick();break;}
                        if(!app.exiting)throw new Exception("Tray exit did not trigger");
                    }finally{
                        app.exiting=true;
                        app.Tick(null,EventArgs.Empty);
                    }
                    if(Surface.IsWindow(child))throw new Exception("Desktop overlay still attached");
                    VerifyBackground(parent,area.Size);
                }
            }
        }
    }
}
