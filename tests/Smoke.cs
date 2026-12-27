using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Threading;
using System.Windows.Forms;
using System.IO;

namespace Trisolar
{
    sealed partial class Wallpaper
    {
        [STAThread] public static int Main()
        {
            Surface.SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using(var a=new EventWaitHandle(false,EventResetMode.AutoReset))
            using(var b=new EventWaitHandle(false,EventResetMode.AutoReset))
            using(var test=new Wallpaper(a,b)){
                test.o=new Options{PauseCovered=false};
                var clock=Stopwatch.StartNew();
                var initial=TimeSpan.Zero;
                double epoch=0;
                IntPtr window=IntPtr.Zero;
                int count=0;
                test.timer.Tick+=delegate{
                    if(test.surface==null){
                        if(clock.Elapsed.TotalSeconds>8)throw new Exception("Desktop timeout");
                        return;
                    }
                    if(window==IntPtr.Zero){
                        window=test.surface.Handle;epoch=test.surface.World.U.Time;
                        if(!Surface.IsWindowVisible(window)||Surface.GetParent(window)!=test.surface.Parent)throw new Exception("host");
                        for(int i=0;i<4;i++)test.PrepareMenu();
                        test.EditTrails();
                        if(!Surface.IsWindowVisible(test.editor.Handle))throw new Exception("Hidden editor");
                        test.editor.Close();
                        Console.WriteLine("Trail editor visibility OK");
                        test.ShowSky();
                        if(!Surface.IsWindowVisible(test.observatory.Handle))throw new Exception("Hidden observatory");
                        Universe original=test.surface.World.U;
                        test.SelectSample(1,true);test.observatory.UpdatePanel();
                        test.SelectSample(-1,false);
                        if(test.surface.World.U!=original)throw new Exception("Failed to return to live simulation");
                        test.observatory.Close();
                        Console.WriteLine("Observatory visibility and tour resume OK");
                        Console.WriteLine("Menu items {0}, log menu entries {1}, desktop {2}, renderer {3}",test.menu.Items.Count,test.history.DropDownItems.Count,Surface.ClassName(test.surface.Parent),test.surface.Gl.Renderer);
                        clock.Restart();initial=Process.GetCurrentProcess().TotalProcessorTime;
                    }
                    if(window!=test.surface.Handle)throw new Exception("Unexpected restart");
                    double sec=clock.Elapsed.TotalSeconds;
                    if(sec<4.0)return;
                    if(count==0) {
                        var delta=test.surface.World.U.Time-epoch;
                        Console.WriteLine("Wall seconds {0:F2} elapsed simulation {1:F3}, process CPU sec {2:F3}",sec,delta,(Process.GetCurrentProcess().TotalProcessorTime-initial).TotalSeconds);
                        if(delta<.65||delta>1.1)throw new Exception("Failed to advance");
                        test.paused=true;epoch=test.surface.World.U.Time;count++;
                    }
                    if(sec<4.7)return;
                    if(test.surface.World.U.Time!=epoch)throw new Exception("Failed to pause");
                    var sim=test.surface.World.U;
                    foreach(int edge in new[]{1280,3840,2016,0}){
                        test.ApplyResolution(edge);test.PrepareMenu();
                        if(test.surface.World.U!=sim || sim.Time!=epoch)throw new Exception("Resolution reset simulation");
                        using(var frame=test.surface.Capture(DateTime.Now)){
                            Size expected=Options.RenderSize(Screen.PrimaryScreen.Bounds.Size,edge);
                            if(frame.Size!=expected)throw new Exception("Desktop capture resolution");
                            Console.WriteLine("Desktop render {0} x {1}",frame.Width,frame.Height);
                        }
                    }
                    foreach(var mode in new int[]{0,1,2,3}){
                        test.NewUniverse(mode,mode==3?740:1);
                        test.PrepareMenu();
                        test.surface.Frame(DateTime.Now);
                        if(GL.glGetError()!=0)throw new Exception("OpenGL fault");
                    }
                    Console.WriteLine("Desktop, pause and mode switching OK");
                    b.Set();
                };
                Application.Run(test);
                if(Surface.IsWindow(window))throw new Exception("Wallpaper window still active");
                Console.WriteLine("Wallpaper window removed");
            }
            return 0;
        }
    }
}
