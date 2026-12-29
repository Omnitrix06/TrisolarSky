using System;
using System.Drawing;
using Trisolar;

namespace Trisolar {
    sealed partial class Hud {
        internal long PanelReading {get{return windows[0].Reading;}}
    }
    sealed partial class Scene {
        internal long PairDistance {get{return hud.PanelReading;}}
        internal PairTracker Tracking {get{return hud.pair;}}
    }
}

class PairCheck {
    static void Check(bool ok,string why){if(!ok){Console.WriteLine("FAIL "+why);throw new Exception(why);}}
    static void Selection(){
        var t=new PairTracker();var x=t.ScreenX;var y=t.ScreenY;
        for(int i=0;i<4;i++){x[i]=200+i*100;y[i]=200;}
        for(int i=0;i<3;i++)for(int j=i+1;j<4;j++){
            double old=x[j];x[j]=x[i];y[j]+=55;
            Check(t.Find(4,640,360,56,76,0)&&t.First.A==i&&t.First.B==j,"pair selection");
            x[j]=old;y[j]-=55;Check(!t.Find(4,640,360,56,76,200),"release");
        }
        x[3]=445;
        Check(!t.Find(3,640,360,56,76,250),"hidden planet");
        Check(t.Find(4,640,360,56,76,300),"acquire planet");
        x[3]=468;Check(t.Find(4,640,360,56,76,500)&&t.First.Opacity>0,"hold");
        x[3]=476;Check(!t.Find(4,640,360,56,76,550),"leave band");
        x[3]=465;Check(!t.Find(4,640,360,56,76,600),"no chatter");
        x[3]=440;t.Find(4,640,360,56,76,700);x[0]=261;
        Check(t.Find(4,640,360,56,76,800)&&t.First.Mask==12&&t.Second.Mask==3,"two groups, stable order");
        x[0]=290;x[1]=312;x[2]=350;x[3]=500;
        Check(t.Find(4,640,360,56,76,850)&&t.First.Mask==7&&t.Second.Mask==0,"chain of three");
        x[3]=397;
        Check(t.Find(4,640,360,56,76,900)&&t.First.Mask==15&&t.Second.Mask==0,"chain of four");
        x[0]=-1;x[3]=1000;x[1]=150;
        Check(!t.Find(4,640,360,56,76,950),"outside viewport");
        x[1]=250;Check(t.Find(4,640,360,112,152,1000),"high DPI");
    }
    static void RelativeView(){
        var t=new PairTracker();var f=new Flight();
        f.Preset(9005);
        for(int a=0;a<3;a++)for(int b=a+1;b<4;b++)for(int weights=0;weights<2;weights++){
            t.Clear();
            var g=t.First;
            g.Mask=(1<<a)|(1<<b);g.A=a;g.B=b;
            f.M[a]=1;f.M[b]=weights==0?1:2;
            int anchor=b==3||weights==0?a:b,other=a+b-anchor;
            int p=3*anchor,q=3*other;
            for(int j=0;j<3;j++)f.P[p+j]=f.P[q+j]=0;
            f.P[q]=.1;
            t.Project(g,f,1,0,0,0,1,0,0,0,1,1);
            double k=g.Scale,x=t.X[other];
            Check(g.Center==anchor&&g.Leading()==anchor&&g.Following()==other,"star priority and mass tie");
            f.P[p]=40;f.P[q]=40.1;f.P[p+1]=f.P[q+1]=-60;f.P[p+2]=f.P[q+2]=85;
            t.Project(g,f,1,0,0,0,1,0,0,0,1,1);
            Check(t.X[anchor]==116&&t.Y[anchor]==97&&Math.Abs(t.X[other]-x)<1e-9,"common translation");
            f.P[q]=40.08;
            t.Project(g,f,1,0,0,0,1,0,0,0,1,1);
            Check(g.Scale==k&&Math.Abs(t.X[other]-116-.08*k)<1e-9,"free radial motion");
            double prev=0;
            for(int n=1;n<=100;n++){
                f.P[q]=40+n*.005;
                t.Project(g,f,1,0,0,0,1,0,0,0,1,1);
                Check(t.X[other]>prev&&t.X[other]+t.R[other]<=210.00001,"radial movement at zoom limits");
                prev=t.X[other];
            }
            for(int n=0;n<360;n++){
                double c=Math.Cos(n*Math.PI/180),s=Math.Sin(n*Math.PI/180);
                t.Project(g,f,c,-s,0,s,c,0,0,0,1,1);
                Check(t.X[anchor]==116&&t.Y[anchor]==97,"moving origin");
                Check(Math.Abs(t.X[other]-116-c*.5*g.Scale)<1e-8&&Math.Abs(t.Y[other]-97-s*.5*g.Scale)<1e-8,"relative axis");
                Check(Math.Abs(t.Y[other]-97)+t.R[other]<52.00001,"outside panel");
            }
        }
        Console.WriteLine("PASS six pairs, 4320 camera angles, shared translation, radial motion and fixed star centers");
    }
    static void Geometry(){
        var t=new PairTracker();var g=t.First;
        var f=new Flight();f.Preset(9005);g.Mask=9;g.A=0;g.B=3;
        f.P[9]=f.P[0]+.04;f.P[10]=f.P[1];f.P[11]=f.P[2];
        f.V[9]=f.V[0]-.23;
        t.Project(g,f,1,0,0,0,1,0,0,0,1,1);
        Check(g.Status==1&&g.Count==2&&t.X[3]>t.X[0],"approach");
        Check(Math.Abs(t.R[0]/t.R[3]-695700.0/6371)<1e-8,"physical radius ratio");
        Check(Math.Abs((t.X[3]-t.X[0])/t.R[3]-.04/f.Radius[3])<1e-7,"one physical scale");
        f.V[9]=f.V[0]+.1;f.Radius[3]*=.5;
        t.Project(g,f,1,0,0,0,1,0,0,0,1,1);
        Check(g.Status==2&&Math.Abs(t.R[0]/t.R[3]-2*695700.0/6371)<1e-8,"recession and remnant");
        f.P[9]=f.P[0];f.P[11]=f.P[2]-.08;
        t.Project(g,f,1,0,0,0,1,0,0,0,1,1);
        Check(g.Status==3&&t.Order[0]==3&&t.X[3]==t.X[0]&&t.Label[0]!=t.Label[3],"real overlap and occlusion");
        Check(!t.Pin[3],"use external label during occultation");
        for(int angle=0;angle<360;angle++){
            double phase=angle*Math.PI/180;
            f.P[9]=f.P[0]+.12*Math.Cos(phase);f.P[10]=f.P[1]+.12*Math.Sin(phase);
            t.Project(g,f,1,0,0,0,1,0,0,0,1,1);
            for(int i=0;i<=3;i+=3){
                Check(t.Pin[i],"tiny body needs marker");
                int dir=t.Label[i];
                double endX=t.X[i]+((dir&1)==0?-1:1)*(PairTracker.Bend+PairTracker.Shelf(i));
                double textY=t.Y[i]+(dir<2?-1:1)*PairTracker.Bend-PairTracker.Rise(i);
                Check(endX>=4&&endX<=228&&textY>=42&&textY<=150,"marker outside panel");
            }
        }
        f.P[9]=f.P[0];f.P[10]=f.P[1];
        f.Consumed=true;t.Project(g,f,1,0,0,0,1,0,0,0,1,1);Check(g.Status==6,"swallowed");
        f.Consumed=false;f.Dispersed=true;t.Project(g,f,1,0,0,0,1,0,0,0,1,1);Check(g.Status==7,"dispersed");
        f.Dispersed=false;g.Mask=3;g.B=1;
        for(int j=0;j<3;j++)f.P[3+j]=f.P[j];
        t.Project(g,f,1,0,0,0,1,0,0,0,1,1);
        Check(g.Status==4,"stellar contact");
    }
    [STAThread]static void Main(){try{Execute();}catch(Exception e){Console.WriteLine(e.Message+" "+e.StackTrace);Environment.ExitCode=1;}}
    static void Execute(){
        Surface.SetProcessDPIAware();
        Selection();Geometry();RelativeView();
        var o=new Options{Mode=2,MassModel=1,Minimal=false,View=AutoFrame.CenteredZoom,Halos=false,Seed=1};
        o.NormalizeDisplay(false);o.InitTails();o.SetAllLengths(0);
        var t=new DateTime(2026,12,27,21,36,0);
        using(var s=new Surface(new Rectangle(0,0,1920,1080),o,false)){
            var sc=s.World;var u=sc.U;var pair=sc.Tracking.First;
            u.Advance(16.75/Flight.YEAR);sc.Advance(.1,true);
            s.Frame(t);
            Check(pair.Mask==9&&sc.Tracking.Second.Mask==6,"two simultaneous real encounters");
            var close=sc.Tracking.Second;
            Check(pair.Center==0&&close.Center==1&&sc.Tracking.X[0]==116&&sc.Tracking.Y[0]==97&&
                sc.Tracking.X[1]==116&&sc.Tracking.Y[1]==97,"two independent origins");
            Check(sc.Tracking.Pin[1]&&sc.Tracking.Pin[2],"star callouts");
            Console.WriteLine("Seed 1, year {0:F4}, distance {1:F6} AU = {2:F3} stellar diameters, disk width {3:F3}px, projected separation {4:F3}px",
                u.Years,close.Distance*Flight.AU,close.Distance/(2*u.F.Radius[1]),sc.Tracking.R[1]*2,
                Math.Sqrt(Math.Pow(sc.Tracking.X[1]-sc.Tracking.X[2],2)+Math.Pow(sc.Tracking.Y[1]-sc.Tracking.Y[2],2)));
            Check(pair.Status==2&&sc.Tracking.Second.Status==1,"3D velocity signs");
            Check(pair.A>=0&&pair.Opacity==1,"natural close encounter on first frame");
            using(var img=s.Capture(t.AddSeconds(1)))img.Save("work/pair.png");
            Check(sc.PairDistance==(long)Math.Round((u.P[pair.A]-u.P[pair.B]).Length*Flight.AU*1000),"physical distance");
            bool dead=u.Dead;double end=u.EndSeconds;
            o.EndFocus=true;u.Dead=true;
            foreach(double seconds in new[]{0,.1,2,5.99}){
                u.EndSeconds=seconds;s.Frame(t.AddSeconds(2+seconds));
                Check(sc.CloseupActive&&pair.Mask==0&&sc.Tracking.Second.Mask==0,"closeup must own both slots");
            }
            u.EndSeconds=6;s.Frame(t.AddSeconds(8));
            Check(!sc.CloseupActive&&pair.Mask==9&&sc.Tracking.Second.Mask==6,"restore both groups after closeup");
            o.EndFocus=false;u.Dead=dead;u.EndSeconds=end;
            var initial=u.Time;var energy=u.Energy();
            o.PairInset=false;using(var img=s.Capture(t.AddSeconds(1)))img.Save("work/off.png");s.Frame(t);Check(pair.A<0,"inset disabled");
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
                Check(pair.A>=0&&(!layers||s.Composed),"retained rendering");
            }
            Check(sc.U==u&&u.Time==initial&&u.Energy()==energy,"render must not advance simulation");
            Console.WriteLine("PASS all six pairs, visibility, overlap, scale, 3D distance and switching. Composition="+layers);
            o.Arrange(0);o.BodyColors[2]=-1;o.English=false;sc.NewSystem();
            sc.U.Advance(.8/Flight.YEAR);sc.Advance(.1,true);
            using(var img=s.Capture(t.AddSeconds(2)))img.Save("work/planet.png");
            Check(pair.A==1&&pair.B==3&&pair.Opacity==1,"planet on first frame after reset");
            Check(sc.PairDistance==(long)Math.Round((sc.U.P[1]-sc.U.P[3]).Length*Flight.AU*1000),"planet distance");
            o.Planet=false;s.Frame(t.AddSeconds(3));Check(pair.B!=3,"planet hidden");
            o.Planet=true;o.Seed=3;sc.NewSystem();sc.U.Advance(2.64/Flight.YEAR);
            using(var img=s.Capture(t.AddSeconds(4)))img.Save("work/triple.png");
            Check(pair.Mask==11&&pair.Count==3&&pair.Center==-1&&sc.Tracking.Second.Mask==0,"three in one field");
            o.Seed=9;sc.NewSystem();sc.U.Advance(9/Flight.YEAR);
            using(var img=s.Capture(t.AddSeconds(5)))img.Save("work/contact.png");
            Check(sc.U.F.Collision&&pair.Status==4&&!sc.Tracking.Pin[pair.A]&&!sc.Tracking.Pin[pair.B],"actual stellar collision");
            Console.WriteLine("Seed 9, contact distance {0:F6} AU, disk width {1:F3}px",pair.Distance*Flight.AU,2*sc.Tracking.R[pair.A]);
            o.Seed=9004;sc.NewSystem();sc.Advance(.1,false);sc.Advance(1.1,false);
            o.EndFocus=true;s.Frame(t.AddSeconds(5.9));
            Check(sc.CloseupActive&&pair.Mask==0,"no inset in break-up focus");
            o.EndFocus=false;s.Frame(t.AddSeconds(6));
            Check(sc.U.F.Active&&pair.Status==5,"encounter");
            sc.Advance(16,false);
            using(var img=s.Capture(t.AddSeconds(7)))img.Save("work/end.png");
            Check(sc.U.F.Dispersed&&pair.Status==7&&sc.CloudExtent>1,"actual particle field");
            Console.WriteLine("PASS dual, triple, physical contact and live particle projection");
        }
    }
}
