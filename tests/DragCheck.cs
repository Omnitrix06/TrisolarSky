using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace Trisolar
{
    sealed partial class Scene
    {
        internal double Phase {get{return angle;}}
        internal double UnitScale {get{return k;}}
        internal bool Framed(){
            if(CenteredZoom&&(cx!=w*.5||cy!=h*.5))return false;
            foreach(V p in star)
                if(!(p.X>=w*.04-.01&&p.X<=w*.96+.01&&p.Y>=h*.06-.01&&p.Y<=h*.94+.01))return false;
            return true;
        }
    }
    sealed partial class Wallpaper
    {
        static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
        void TestDrag(int view,bool fit)
        {
            timer.Stop();
            bounds=new Rectangle(0,0,1280,720);
            o=new Options{View=view,FitBodies=fit,Seed=1,Mode=2,MassModel=1,EvolutionMode=Evolution.Natural};
            o.InitTails();o.SetAllLengths(0);
            using(surface=new Surface(bounds,o,false)){
                var sc=surface.World;var u=sc.U;
                u.Advance(27/Flight.YEAR);
                var now=new DateTime(2026,12,26,12,30,0);
                var p=new Point(640,360);
                StepWorld(.25);surface.Frame(now);
                double phase=sc.Phase,start=o.Azimuth,scale=sc.UnitScale,t=u.Time;
                bool auto=view==3||view!=0&&fit;
                Check(!DragView(p,true,false)&&!DragView(p,true,true),"pressed outside desktop");
                DragView(p,false,false);
                Check(DragView(p,true,true),"middle press");
                for(int j=0;j<120;j++){
                    p.Offset(4,j<60?1:-1);
                    Check(DragView(p,true,false),"middle drag");
                    StepWorld(1.0/60);surface.AllowLayers=j>=60;
                    surface.Frame(now.AddSeconds((j+1)/60.0));
                    Check(o.View==view&&o.FitBodies==fit&&sc.Phase==phase,"changed mode or phase");
                    if(auto)Check(sc.Framed(),"clipped during drag, view "+view+" frame "+j);
                    if(view==0)Check(sc.UnitScale==scale,"fixed scale changed");
                }
                double expected=2.4-(view==2?.45:0);
                Check(Math.Abs(o.Azimuth-start-expected)<1e-8,"double-counted mouse movement");
                Check(!DragView(p,false,false)&&save>0,"release");
                for(int j=0;j<30;j++){
                    StepWorld(1.0/60);surface.Frame(now.AddSeconds(2+(j+1)/60.0));
                    if(auto)Check(sc.Framed(),"clipped after drag");
                }
                Check(Math.Abs(sc.Phase-phase-(view==1||view==3?.021:0))<1e-8,"orbit did not resume");
                Check(o.View==view&&o.FitBodies==fit&&sc.U==u&&u.Time>t,"lost settings or simulation");
                Check(DragView(p,true,true),"second press");EndDrag();
                Check(!DragView(p,true,true),"resumed interrupted drag");DragView(p,false,false);
                Console.WriteLine("view {0}, fit {1}, 120 drag + 30 release frames OK",view,fit);
            }
            save=0;surface=null;
        }
        [STAThread] public static void Main(){
            Surface.SetProcessDPIAware();Application.EnableVisualStyles();
            using(var a=new EventWaitHandle(false,EventResetMode.AutoReset))
            using(var b=new EventWaitHandle(false,EventResetMode.AutoReset))
            using(var test=new Wallpaper(a,b)){
                try{
                    for(int i=0;i<4;i++)test.TestDrag(i,true);
                    for(int i=1;i<4;i++)test.TestDrag(i,false);
                }catch(Exception e){Console.WriteLine(e);Environment.ExitCode=1;}
                finally{test.tray.Visible=false;}
            }
        }
    }
}
