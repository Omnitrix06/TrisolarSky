using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Windows.Forms;
using Trisolar;

class FinaleCheck {
    static void Check(bool ok,string label){if(!ok)throw new Exception(label);}
    static void Until(Scene s,Func<bool> done,int limit=3000){
        for(int i=0;i<limit&&!done();i++)s.Advance(.1,false);
        Check(done(),"timed out at "+s.U.Seed+" / "+s.U.Years);
    }
    static void VerifyFixedView(Surface f,DateTime time){
        var s=f.World;var o=s.O;
        int view=o.View;
        double orbit=o.Azimuth,zoom=o.Zoom,tilt=o.Incline;
        using(var expected=f.Capture(time)){
            for(int i=0;i<4;i++){
                o.View=i;o.Azimuth=orbit+.72*i;o.Incline=tilt-.25*i;o.Zoom=.5+.5*i;
                s.Advance(.8,true);
                using(var actual=f.Capture(time)){
                    for(int x=582;x<1350;x+=6)for(int y=240;y<662;y+=7){
                        if(x>1016&&x<1140)continue;
                        Check(actual.GetPixel(x,y)==expected.GetPixel(x,y),"camera moved during fixed shot");
                    }
                }
            }
        }
        o.View=view;o.Azimuth=orbit;o.Zoom=zoom;o.Incline=tilt;s.Advance(1,true);
    }
    static void VerifyProjection(Surface f,DateTime time){
        var scene=f.World;
        using(var expected=f.Capture(time)){
            bool enabled=scene.O.EndFocus;
            scene.O.EndFocus=false;
            scene.O.Planet=false;
            f.Frame(time);
            scene.O.EndFocus=enabled;scene.O.Planet=true;
            scene.Interactive=true;
            f.Frame(time);
            var watch=System.Diagnostics.Stopwatch.StartNew();
            bool equal=false;
            while(!equal&&watch.ElapsedMilliseconds<3500){
                System.Threading.Thread.Sleep(5);
                using(var actual=f.Capture(time)){
                    equal=true;
                    for(int x=585;x<1015&&equal;x+=11)for(int y=240;y<660;y+=13){
                        if(expected.GetPixel(x,y)!=actual.GetPixel(x,y)){equal=false;break;}
                    }
                }
            }
            Check(equal,"worker changed projection");
            scene.Interactive=false;
        }
    }
    static void ReplayChecks(Surface f,DateTime now){
        var s=f.World;var o=s.O;
        o.EndFocus=true;o.EvolutionMode=Evolution.Novel;o.RandomExchange=false;o.Speed=1;
        o.Suns=o.Planet=true;
        for(int kind=1;kind<=3;kind++){
            o.Manual=kind==2;o.Mode=kind==1?4:2;o.Seed=kind==1?8:kind==2?9:1;o.MassModel=1;
            s.NewSystem();var live=s.U;
            var control=new Universe(o.Mode,o.Seed,0,1,o);
            control.Advance(20/Flight.YEAR);
            Until(s,()=>live.Shot!=null);
            var q=live.Shot;
            Check(q.Kind==kind&&q.Count>5&&q.Count<=128&&q.Speed>0,"replay samples");
            Check(live.Time==control.Time&&live.F.P.SequenceEqual(control.F.P)&&live.F.V.SequenceEqual(control.F.V),"changed orbit");
            Check(!s.Waiting&&s.CloseupActive,"pre-roll");
            s.Advance(3.6,false);
            Check(live.Time==control.Time&&s.EndFocus==1&&q.Cursor()>0,"terminal hold");
            using(var img=f.Capture(now))img.Save("work/system-replay-"+kind+".png",ImageFormat.Png);
            VerifyFixedView(f,now);
            Check(q.Seconds==3.6,"paused playback");
            for(int j=0;j<4;j++)if((q.Mask&(1<<j))!=0)
                for(int n=0;n<q.Count;n++)for(int k=0;k<2;k++)Check(Math.Abs(q.At(n,j,k))<=1.000001,"cropped replay");
            if(kind==2){
                Check(q.Distance<=Flight.AU*(live.F.Radius[q.A]+live.F.Radius[q.B]),"contact distance");
                Check(live.Counts.Total[EventCounts.CRASH]==1,"one collision");
            }
            s.Advance(2.36,false);Check(s.U==live&&s.CloseupActive,"early restart");
            s.Advance(.06,false);Check(live.Shot==null,"replay never ended");
            if(o.Manual){Check(s.Waiting,"manual restart");s.RestartLive();}else s.Advance(.6,false);
            Check(s.U!=live&&s.U.Counts.SystemNumber==2,"single successor");
        }
        o.Manual=false;o.EvolutionMode=Evolution.Natural;o.Mode=2;o.Seed=1;s.NewSystem();
        Until(s,()=>s.U.Shot!=null);
        var old=s.U;double t=old.Time;
        for(int i=0;i<75;i++)s.Advance(.1,false);
        Check(old==s.U&&old.Time>t+1&&old.Shot==null&&!s.Waiting,"natural evolution ceased");
        o.EndFocus=false;t=old.Time;
        for(int i=13;i<=15;i++){
            s.StartSample(i,false);
            Check(s.U.Shot.Kind==i-12&&s.Live==old&&s.PreviewFocus,"preview");
            s.Advance(4,false);
            using(var img=f.Capture(now))Check(img.Width==1600,"preview draw");
            s.Advance(2.1,false);
            Check(old==s.U&&old.Time==t&&!s.CloseupActive,"preview changed live system");
        }
        Console.WriteLine("PASS three replay triggers, orbit parity, fixed camera, pause, manual/automatic restart, natural evolution and previews");
    }
    [STAThread] static int Main(){
        try{
            Surface.SetProcessDPIAware();Application.EnableVisualStyles();
            var o=new Options{EvolutionMode=Evolution.Loop,Mode=3,Seed=740};o.InitTails();o.SetAllLengths(0);
            using(var f=new Surface(new Rectangle(0,0,1600,900),o,false)){
                var s=f.World;
                Check(!o.EndFocus,"default auto close-up");
                s.StartSample(8,false);Until(s,()=>s.U.Dead);
                s.Advance(.35,false);Check(s.EndFocus==0,"disabled in tour and samples");
                s.EndSample();s.StartSample(9,false);
                Until(s,()=>s.U.Civilization==2);
                var born=s.U.Time;s.Advance(.12,false);
                Check(s.U.Time>born,"birth must keep moving");
                s.EndSample();o.EndFocus=true;
                Until(s,()=>s.U.Rehydrations>0);
                Check(s.U.Civilization==1&&s.EndFocus==0,"soaking");
                var now=new DateTime(2026,12,26,21,30,0);
                Until(s,()=>s.U.Seed==627);
                Check(s.U.Civilization==2,"serial");
                Until(s,()=>s.U.Dead&&s.EndFocus==1);
                using(var img=f.Capture(now))img.Save("work/fire.png",ImageFormat.Png);
                VerifyProjection(f,now);
                VerifyFixedView(f,now);
                s.Advance(1,false);
                Check(s.U.Dead&&s.U.Civilization==2&&s.U.Book.Used==1,"premature rebirth");
                Until(s,()=>s.U.Seed==158);
                Check(s.U.Civilization==3,"second rollover");
                var position=s.U.P.ToArray();
                var model=s.U;double before=model.Time;position=model.P.ToArray();
                s.StartSample(8,false);Until(s,()=>s.EndFocus==1);
                s.EndSample();Check(s.U==model&&s.U.Time==before&&position.SequenceEqual(s.U.P),"example modified live");
                o.Speed=8;Until(s,()=>s.U.Seed==9001&&s.Split!=null&&s.EndFocus==1);
                Check(!s.U.Shattered,"pre-trigger");
                double t=s.U.Time;
                s.Advance(.5,true);Check(t==s.U.Time,"pause");
                o.EndFocus=false;Check(s.EndFocus==0,"view optional");
                f.AllowLayers=true;
                f.Frame(now);
                Check(f.Composed||f.LayerError!=null,"debris was not submitted");
                if(f.Composed){
                    long pixels=f.retained.UploadedPixels;
                    s.Advance(1.0/60,false);f.Frame(now.AddMilliseconds(1000.0/60));
                    Check(f.Composed&&f.retained.UploadedPixels>=pixels+192*192,"stale projected density");
                    using(var image=f.Capture(now))Check(image.Width==1600&&f.Composed,"debris preview");
                    Console.WriteLine("PASS normal-view density reuses the particle projection");
                }
                f.AllowLayers=false;o.EndFocus=true;
                Until(s,()=>s.Split.Seconds>=3.5);
                using(var img=f.Capture(now))img.Save("work/strip21.png",ImageFormat.Png);
                Until(s,()=>s.Split==null);
                Check(!s.U.Shattered&&s.U.F.Lost>0,"remnant");
                Until(s,()=>s.U.Seed==4);
                s.QuickPage=2; s.Advance(.95,false);
                using(var img=f.Capture(now))img.Save("work/board21.png",ImageFormat.Png);
                s.QuickPage=0;
                Until(s,()=>s.U.Seed==9002&&s.U.F.Consumed);
                Until(s,()=>s.U.Seed==9004&&s.EndFocus==1);
                Until(s,()=>s.Split.Seconds>=1.48);
                using(var img=f.Capture(now))img.Save("work/rupture21.png",ImageFormat.Png);
                VerifyProjection(f,now);
                VerifyFixedView(f,now);
                Until(s,()=>s.Split.Seconds>=3.45);
                using(var img=f.Capture(now))img.Save("work/debris21.png",ImageFormat.Png);
                o.Manual=true;Until(s,()=>s.Waiting);
                Check(s.U.F.Dispersed&&s.U.Shattered,"terminal");
                s.Advance(30,false);Check(s.Waiting&&s.U.Seed==9004,"manual latch");
                int system=s.U.Counts.SystemNumber,civ=s.U.Civilization;
                s.RestartLive();Check(s.U.Seed==740&&!s.Waiting,"manual restart");
                Check(s.U.Counts.SystemNumber==system+1&&s.U.Civilization==civ+1,"continue terminal system once");
                s.RestartLive();Check(s.U.Counts.SystemNumber==system+1&&s.U.Civilization==civ+1,"ignore duplicate continue");
                Check(GL.glGetError()==0,"render");
                s.NewSystem();Check(s.U.Counts.SystemNumber==1&&s.U.Civilization==1&&s.U.Time==0,"manual reset");
                o.Mode=4;o.Seed=8;o.RandomExchange=false;o.EvolutionMode=Evolution.Novel;o.Manual=false;
                o.EndFocus=false;o.Speed=1;o.View=3;o.Chronicle=true;
                s.NewSystem();s.U.Advance(20/Flight.YEAR);
                Check(s.U.ExchangeDone&&s.U.EndReason(false)=="行星持续逃逸","expected escape");
                s.Advance(.6,false);s.Advance(.9,false);
                Check(s.U.NoticeSeconds>0&&s.U.Counts.SystemNumber==2,"notice starts");
                using(var img=f.Capture(now))img.Save("work/escape318.png",ImageFormat.Png);
                ReplayChecks(f,now);
                Console.WriteLine("PASS natural rollover over 7 seeds, rebirth, pause, focus, example, manual reset");
            }
            return 0;
        }catch(Exception e){Console.WriteLine(e);return 1;}
    }
}
