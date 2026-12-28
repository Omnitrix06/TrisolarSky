using System;
using System.Drawing;
using Trisolar;

namespace Trisolar {
    sealed partial class Hud {
        internal long PanelReading {get{return reading;}}
    }
    sealed partial class Scene {
        internal long PairDistance {get{return hud.PanelReading;}}
        internal PairTracker Tracking {get{return hud.pair;}}
    }
}

class PairCheck {
    static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
    static void Selection(){
        var tracker=new PairTracker();
        var p=new[]{new V(200,200),new V(300,200),new V(400,200),new V(500,200)};
        for(int i=0;i<3;i++)for(int j=i+1;j<4;j++){
            var original=p[j];p[j]=p[i]+new V(0,55,100);
            Check(tracker.Find(p,4,640,360,1,0)&&tracker.A==i&&tracker.B==j,"pair selection");
            Check(tracker.Y>0&&tracker.X==0,"vertical");
            p[j]=original;
            Check(!tracker.Find(p,4,640,360,1,200),"release");
        }
        p[3]=new V(445,200);
        Check(!tracker.Find(p,3,640,360,1,250),"hidden planet");
        Check(tracker.Find(p,4,640,360,1,300),"acquire planet");
        p[3].X=468;
        Check(tracker.Find(p,4,640,360,1,500)&&tracker.Opacity>0,"hold");
        p[3].X=476;
        Check(!tracker.Find(p,4,640,360,1,550),"leave band");
        p[3].X=465;
        Check(!tracker.Find(p,4,640,360,1,600),"no chatter");
        p[3].X=440;
        tracker.Find(p,4,640,360,1,700);
        p[0].X=261;
        Check(tracker.Find(p,4,640,360,1,800)&&tracker.B==3,"hold when tied");
        p[0].X=270;
        Check(tracker.Find(p,4,640,360,1,850)&&tracker.B==1,"switch when closer");
        p[0].X=300;
        Check(tracker.Find(p,4,640,360,1,900)&&tracker.Overlap&&tracker.X>0,"overlap");
        p[0].X=-1;p[3].X=1000;
        Check(!tracker.Find(p,4,640,360,1,950),"outside viewport");
        Check(tracker.Find(p,4,640,360,2,1000),"high DPI");
    }
    [STAThread]static void Main(){
        Surface.SetProcessDPIAware();
        Selection();
        var o=new Options{Mode=2,MassModel=1,Minimal=false,View=AutoFrame.CenteredZoom,Halos=false,Seed=1};
        o.NormalizeDisplay(false);o.InitTails();o.SetAllLengths(0);
        var t=new DateTime(2026,12,27,21,36,0);
        using(var s=new Surface(new Rectangle(0,0,1920,1080),o,false)){
            var sc=s.World;var u=sc.U;var pair=sc.Tracking;
            u.Advance(16.75/Flight.YEAR);sc.Advance(.1,true);
            s.Frame(t);
            Check(pair.A==1&&pair.B==2&&pair.Opacity==1,"natural close encounter on first frame");
            using(var img=s.Capture(t.AddSeconds(1)))img.Save("work/pair.png");
            Check(sc.PairDistance==(long)Math.Round((u.P[1]-u.P[2]).Length*Flight.AU*1000),"physical distance");
            var initial=u.Time;var energy=u.Energy();
            o.PairInset=false;s.Frame(t);Check(pair.A<0,"inset disabled");
            o.PairInset=true;o.Minimal=true;s.Frame(t);Check(pair.A<0,"minimal");
            o.Minimal=false;o.SpeedBars=false;s.Frame(t);Check(pair.A<0,"bars hidden");
            o.SpeedBars=true;o.Suns=false;s.Frame(t);Check(pair.A<0,"suns hidden");
            o.Suns=true;o.Clean=true;s.Frame(t);Check(pair.A<0,"clean");
            o.Clean=false;sc.QuickPage=1;s.Frame(t);Check(pair.A<0,"quick menu");
            sc.QuickPage=0;s.AllowLayers=true;
            s.Frame(t);bool layers=s.Composed;
            for(int i=1;i<=45;i++){
                if(i==12){o.BodyColors[2]=0x62c8bf;o.English=true;}
                if(i==24){o.SetPos(5,true,980);o.SetPos(5,false,10);o.SetSize(5,140);}
                s.Frame(t.AddMilliseconds(17*i));
                Check(pair.B==2&&(!layers||s.Composed),"retained rendering");
            }
            Check(sc.U==u&&u.Time==initial&&u.Energy()==energy,"render must not advance simulation");
            Console.WriteLine("PASS all six pairs, visibility, overlap, scale, 3D distance and switching. Composition="+layers);
            o.Arrange(0);o.BodyColors[2]=-1;o.English=false;sc.NewSystem();
            sc.U.Advance(.8/Flight.YEAR);sc.Advance(.1,true);
            using(var img=s.Capture(t.AddSeconds(2)))img.Save("work/planet.png");
            Check(pair.A==1&&pair.B==3&&pair.Opacity==1,"planet on first frame after reset");
            Check(sc.PairDistance==(long)Math.Round((sc.U.P[1]-sc.U.P[3]).Length*Flight.AU*1000),"planet distance");
            o.Planet=false;s.Frame(t.AddSeconds(3));Check(pair.B!=3,"planet hidden");
        }
    }
}
