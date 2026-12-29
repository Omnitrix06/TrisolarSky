using System;
using System.Drawing;
using System.Linq;
using Trisolar;

class EvolutionCheck {
    static void Check(bool ok,string text){if(!ok){Console.WriteLine("FAIL "+text);throw new Exception(text);}}
    static Options Setup(int id,int policy=Evolution.Novel){
        var o=new Options{Seed=id,Mode=2,MassModel=1,EvolutionMode=policy,Minimal=false,StarNames=true};
        o.InitTails();o.SetAllLengths(0);return o;
    }
    static Universe Start(int id,int policy){
        return new Universe(2,id,0,1,Setup(id,policy));
    }
    static void RandomExchangeCheck(){
        var o=Setup(1);o.Mode=4;
        Check(o.RandomExchange&&o.RestartRunaway&&!o.RestartDrift,"new exchange defaults");
        using(var sc=new Scene(800,450,o)){
            for(int run=0;run<64;run++){
                var u=sc.U;
                Check(u.Seed>=Universe.FirstRandom&&u.Seed==o.Seed&&u.LaunchState.Length==24,"random system");
                Check(u.Years==0&&u.Transfers==0&&u.Counts.SystemNumber==1,"no pre-roll");
                var copy=new Universe(4,u.Seed,0,1,o);
                Check(copy.LaunchState.SequenceEqual(u.LaunchState),"repeatable random start");
                for(int i=0;i<4;i++)for(int j=i+1;j<4;j++)
                    Check((u.P[i]-u.P[j]).Length>u.F.Radius[i]+u.F.Radius[j],"overlap");
                sc.NewSystem();
                Check(sc.U.Seed!=u.Seed&&!sc.U.LaunchState.SequenceEqual(u.LaunchState),"fresh system");
            }
            var reference=new Universe(4,42204212,0,1,o);
            Check(Math.Abs(reference.F.P[0]+.49906590478667195)<1e-12&&Math.Abs(reference.F.V[9]+1.9939548847104043)<1e-12,"portable random seed");
            o.Custom=true;o.Elements=Elements.Format(reference.F);sc.NewSystem();
            Check(sc.U.Custom&&!sc.U.Exchange&&sc.U.LaunchState==null,"manual positions take priority");
            o.Custom=false;o.RandomExchange=false;o.Seed=1;sc.NewSystem();
            sc.U.Advance(35/Flight.YEAR);
            Check(!sc.U.Ended(o)&&sc.U.Host<0&&sc.U.Range.Min()*Flight.AU>45,"distant but bound");
            o.Seed=8;sc.NewSystem();o.RandomExchange=true;o.Manual=true;sc.ConfigureEvolution();
            var old=sc.U;old.Advance(20/Flight.YEAR);
            Check(old.Seed==8&&old.Years>17.20&&old.Years<17.24&&sc.Waiting&&old.EndReason(false)=="行星持续逃逸","escaping planet");
            long deaths=old.Counts.Current[EventCounts.DEATH];
            sc.RestartLive();
            Check(sc.U.Seed>=Universe.FirstRandom&&sc.U.Counts.SystemNumber==2&&sc.U.PreviousEnd.Contains("行星持续逃逸")&&sc.U.Counts.Total[EventCounts.DEATH]==deaths,"escape notification without extra deaths");
            o.RandomExchange=false;o.Seed=8;o.Manual=false;o.RestartRunaway=false;sc.NewSystem();
            sc.U.Advance(25/Flight.YEAR);Check(!sc.U.Ended(o),"escape option disabled");
            o.RestartRunaway=true;o.EvolutionMode=Evolution.Natural;sc.ConfigureEvolution();
            sc.U.Advance(10/Flight.YEAR);Check(!sc.U.Ended(o),"natural evolution");
            o.EvolutionMode=Evolution.Novel;sc.ConfigureEvolution();
            sc.U.Advance(2.7/Flight.YEAR);Check(!sc.U.Ended(o),"must wait three years");
            for(int i=0;i<3;i++)sc.U.F.V[9+i]*=-1;
            sc.U.Advance(1/Flight.YEAR);Check(!sc.U.Ended(o),"turnaround cancels escape");
        }
    }
    static void ExchangeCheck(){
        RandomExchangeCheck();
        var opt=Setup(1);opt.Mode=4;opt.MassModel=2;opt.RandomExchange=false;
        int[] oldStops={4201,18301,7901,14801,5001,10201,11301,9801};
        Check(!opt.RestartDrift&&!opt.RestartSameHost&&opt.RestartBreakup&&opt.RestartPlanet,"restart defaults");
        using(var sc=new Scene(800,450,opt)){
            for(int seed=1;seed<=Universe.ExchangeCount;seed++){
                opt.Seed=seed;sc.NewSystem();
                var u=sc.U;int mask=0,last=-1,n=0;
                double maxGap=0,maxStay=0,maxRange=0,gap=0,change=0;
                string route="";
                while(!u.Ended(opt)&&!u.F.Active&&n<oldStops[seed-1]){
                    u.Advance(Universe.Dt);n++;
                    double near=u.Range.Min()*Flight.AU;
                    Check(.5*u.Speed[3].Sq<u.Range.Sum(r=>1/r)&&u.P[3].Sq<9&&near<3.4,"outside exchange bounds");
                    maxRange=Math.Max(maxRange,near);
                    maxStay=Math.Max(maxStay,u.Years-change);
                    gap=u.Host<0?gap+Universe.Dt*Flight.YEAR:0;
                    maxGap=Math.Max(maxGap,gap);
                    if(u.Host>=0&&last!=u.Host){
                        last=u.Host;mask|=1<<last;route+=Universe.Stars[last]+u.Years.ToString("F2")+" ";
                        change=u.Years;
                    }
                }
                Console.WriteLine("PASS group {0} steps {1} years {2:F3} changes {3} gap {4:F4} stay {5:F4} nearest {6:F4} AU {7}",seed,n,u.Years,u.Transfers,maxGap,maxStay,maxRange,route);
                Check(!u.ExchangeDone&&u.Seed==seed&&n==oldStops[seed-1]&&!u.Escape&&!u.F.Active&&mask==7&&u.Transfers>=3&&maxStay<2.1&&maxGap<.6,"exchange "+seed);
                sc.Advance(.6,false);
                u.Advance(3/Flight.YEAR);
                Check(sc.U==u&&!u.Ended(opt)&&!u.F.Active&&u.Years>oldStops[seed-1]*Flight.YEAR*Universe.Dt+3,"premature rollover");
                Check(u.Counts.SystemNumber==1&&u.Counts.Current[EventCounts.DEATH]==(seed==5?1:0),"history past old cutoff");
                if(seed==1)Check(u.HostText=="自由漂移","drift label");
            }
            opt.Seed=1;opt.RestartDrift=true;opt.DriftYears=1;sc.NewSystem();
            var first=sc.U;first.Advance(6/Flight.YEAR);
            Check(first.ExchangeDone&&first.Host<0&&first.Years>3.21&&first.Years<3.24&&!first.Dead&&!first.Escape,"drift timer");
            opt.RestartDrift=false;sc.ConfigureEvolution();
            double t=first.Time;sc.Advance(.25,false);
            Check(!first.ExchangeDone&&first.Time>t,"disable pending drift");
            opt.Seed=2;opt.RestartSameHost=true;opt.SameHostYears=1;sc.NewSystem();
            var second=sc.U;second.Advance(6/Flight.YEAR);
            Check(second.ExchangeDone&&second.Host>=0&&second.Years>1&&second.Years<2.2,"host timer");
            sc.Advance(.6,false);
            Check(sc.U.Seed==3&&sc.U.Counts.SystemNumber==2&&sc.U.PreviousEnd.Contains("同一主星")
                &&sc.U.Counts.Total[EventCounts.DEATH]==0&&sc.U.Book.Used==0,"actual cause of restart");
            sc.Advance(3,false,visible:false);
            Check(sc.U.NoticeSeconds==2.6&&sc.U.Years>0,"unseen restart notice");
            sc.Advance(2.7,false);
            Check(sc.U.NoticeSeconds<=0,"notice expires when visible");
            opt.RestartSameHost=false;opt.Seed=7;opt.RestartBreakup=false;opt.RestartRunaway=false;sc.NewSystem();
            sc.U.Advance(27/Flight.YEAR);
            Check(sc.U.F.Path.Ejected>=0&&!sc.U.Ended(opt),"optional breakup");
            opt.RestartBreakup=true;sc.ConfigureEvolution();
            Check(sc.U.Ended(opt)&&sc.U.EndReason(false)=="三星瓦解","breakup restart");
            opt.Mode=2;opt.Seed=9002;opt.RestartPlanet=false;sc.NewSystem();
            sc.U.Advance(2);for(int n=0;sc.U.F.Active&&n<10000;n++)sc.U.Encounter(.1);
            Check(sc.Waiting&&sc.U.Shattered,"planet hold");
            var lost=sc.U;sc.Advance(1,false);Check(sc.U==lost,"must wait for click");
            sc.RestartLive();Check(sc.U!=lost&&sc.U.Counts.SystemNumber==2,"manual planet restart");
        }
    }
    [STAThread] static void Main(){
        ExchangeCheck();
        Surface.SetProcessDPIAware();
        var policy=Setup(627,Evolution.Natural);policy.MassModel=0;
        Check(policy.ContinueAfterDeath,"default continues");
        using(var sc=new Scene(800,450,policy)){
            var first=sc.U;
            first.Advance(8/Flight.YEAR,true);
            Check(first.Dead&&!first.Escape&&!first.Ended(policy)&&first.Book.Used==1,"death is not planet loss");
            double t=first.Time;
            policy.ContinueAfterDeath=false;policy.Manual=true;
            sc.Advance(2,false);
            Check(sc.Waiting&&sc.U==first&&sc.U.Time==t,"manual hold after death");
            policy.ContinueAfterDeath=true;sc.ConfigureEvolution();
            sc.Advance((8/Flight.YEAR-t)/Universe.Rate,false);
            Check(!sc.Waiting&&sc.U==first&&first.Civilization==1&&first.Counts.SystemNumber==1&&first.Dead&&first.Time>t,"continue without premature rebirth");
            policy.ContinueAfterDeath=false;policy.Manual=false;
            sc.NewSystem();var prior=sc.U;prior.Advance(8/Flight.YEAR,true);
            sc.Advance(.55,false);
            Check(sc.U!=prior&&sc.U.Seed==628&&sc.U.Counts.SystemNumber==2&&sc.U.Civilization==2&&sc.U.Time==0,"automatic next system after loss");
        }
        var old=Start(3,Evolution.Loop);
        var run=Start(3,Evolution.Novel);
        var natural=Start(3,Evolution.Natural);
        old.Advance(7/Flight.YEAR);
        run.Advance(old.Time);natural.Advance(old.Time);
        Check(old.Escape&&old.F.Escaped&&!run.Escape&&run.F.Path.Outside==4,"first crossing");
        Check(run.F.P.SequenceEqual(old.F.P)&&run.F.V.SequenceEqual(old.F.V),"changed integrator");
        double start=run.Years;
        while(run.Years<16&&run.F.Path.Returns==0&&!run.Escape)run.Advance(Universe.Dt);
        double back=run.Years-start;
        Console.WriteLine("Seed 3 return in {0:F3} yr",back);
        Check(back>8.24&&back<8.27&&run.F.Path.Ejected<0&&run.F.Path.Outside==0,"missed stellar return");
        natural.Advance(Math.Round((run.Time-natural.Time)/Universe.Dt)*Universe.Dt+1e-10);
        Check(run.F.P.SequenceEqual(natural.F.P)&&run.F.V.SequenceEqual(natural.F.V),"nonphysical impulse");
        run.Advance(6/Flight.YEAR);
        Check(run.Triples>=89,"missing triple sun");
        var planet=Start(2,Evolution.Novel);
        planet.Advance(26/Flight.YEAR);
        Check(!planet.Escape&&planet.F.Path.Returns>=2,"planet return");
        var broken=Start(1,Evolution.Novel);
        broken.Advance(22/Flight.YEAR);
        var same=Start(1,Evolution.Natural);
        same.Advance(22/Flight.YEAR);
        Check(broken.Escape&&broken.F.Path.Ejected==0&&!broken.F.Escaped&&broken.Years>16,"novel stop");
        Check(!same.Escape&&same.F.Path.Ejected==0&&same.Years>21.99,"natural continuation");
        Check(same.F.Path.Frame(same.F,1.75)<2.88,"view out of range");
        Console.WriteLine("Seed 1: breakup at {0:F2} yr, natural reached {1:F2}",broken.Years,same.Years);
        var home=Start(23,Evolution.Novel);
        home.Advance(6/Flight.YEAR);
        Check(!home.Dead&&!home.Escape&&!home.Shattered&&home.Water==0,"cold storage");
        home.Advance(2/Flight.YEAR);
        Check(home.Civilization==1&&!home.Dead&&home.Seed==23&&home.Rehydrations>0&&home.Book.Used==0,"same civilization after winter");
        using(var sc=new Scene(1280,720,Setup(1))){
            var first=sc.U;
            first.Advance(19/Flight.YEAR);sc.Advance(.6,false);
            Check(sc.U!=first&&sc.U.Seed==2,"novel rollover");
            sc.O.Manual=true;sc.O.EvolutionMode=Evolution.Loop;sc.ConfigureEvolution();
            sc.U.Advance(9/Flight.YEAR);sc.Advance(1,false);
            Check(sc.Waiting&&sc.U.Seed==2,"manual hold");
            sc.O.EvolutionMode=Evolution.Natural;sc.ConfigureEvolution();
            double t=sc.U.Time;sc.Advance(.2,false);
            Check(!sc.Waiting&&sc.U.Time>t&&sc.U.Seed==2,"resume without reset");
        }
        // Cross the old boundary while the camera has to keep an existing sample stationary.
        var fixedOptions=Setup(3);fixedOptions.SetAllLengths(3);
        using(var s=new Surface(new Rectangle(0,0,1280,720),fixedOptions,false)){
            var sc=s.World;var u=sc.U;
            var project=typeof(Scene).GetMethod("Project",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
            var t=new DateTime(2026,12,27,18,0,0);
            u.Advance(5.9/Flight.YEAR);sc.Advance(1,true);
            int slot=(u.Head+Universe.Capacity-1)%Universe.Capacity;
            V[] reference=new V[4],snapshot=new V[4];double drift=0;
            for(int k=0;k<=120;k++){
                if(k>0){u.Advance(.063);sc.Advance(.1,true);}
                s.Frame(t.AddMilliseconds(100*k));
                for(int j=0;j<4;j++){
                    var point=u.Track[j,slot];
                    var pos=(V)project.Invoke(sc,new object[]{point});
                    if(k==0){reference[j]=pos;snapshot[j]=point;}
                    Check((snapshot[j]-point).Sq==0,"rewritten history");
                    drift=Math.Max(drift,(pos-reference[j]).Length);
                }
            }
            Console.WriteLine("Fixed camera: max trail drift {0:F6} px in 120 frames",drift);
            Check(u.F.Path.Outside==4&&drift<1e-7,"moving fixed camera");
            int count=u.F.Path.Departures;
            fixedOptions.EvolutionMode=Evolution.Natural;sc.ConfigureEvolution();u.Advance(.01);
            Check(count==u.F.Path.Departures,"double-counted departure");
            fixedOptions.View=1;sc.Advance(1,false);s.Frame(t.AddSeconds(13));
            Check(((V)project.Invoke(sc,new object[]{snapshot[2]})-reference[2]).Length>1,"orbit view locked");
        }
        var o=Setup(1);
        using(var s=new Surface(new Rectangle(0,0,1280,720),o,false)){
            var sc=s.World;var live=sc.U;var original=(long[])live.Counts.Total.Clone();
            var now=new DateTime(2026,12,27,18,0,0);
            for(int n=0;n<3;n++){
                sc.StartSample(10+n,false);
                bool hit=false;
                for(int k=0;k<140;k++){
                    sc.Advance(.1,false);hit|=sc.Observed;
                    if(k==64||k==124){
                        s.AllowLayers=k==124;
                        using(var img=s.Capture(now.AddMilliseconds(100*k)))img.Save("work/evolution"+n+"-"+k+".png");
                    }
                }
                Check(hit,"missing preview "+n);
                sc.Advance(.11,false);
                Check(live==sc.U&&live.Time==0&&live.Counts.Total.SequenceEqual(original),"preview leaked");
            }
            sc.O.View=2;sc.O.EvolutionMode=Evolution.Natural;sc.ConfigureEvolution();
            sc.U.Advance(27/Flight.YEAR);sc.Advance(1,true);
            var info=typeof(Scene).GetField("hud",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
            var hud=(Hud)info.GetValue(sc);
            Check(o.FitBodies,"auto framing not enabled");
            var star=typeof(Scene).GetField("star",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
            var units=typeof(Scene).GetField("k",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
            using(var img=s.Capture(now))img.Save("work/all-four.png");
            double wideScale=(double)units.GetValue(sc);
            Check(hud.VisibleFlags==0,"not all bodies visible");
            o.FitBodies=false;sc.Refresh();
            using(var img=s.Capture(now))img.Save("work/edge.png");
            Check((double)units.GetValue(sc)>wideScale,"auto frame did not widen");
            Check(hud.VisibleFlags>=1,"missing off-screen tag");
            o.TrackDistant=false;sc.Refresh();s.Frame(now);
            Check(hud.VisibleFlags==0,"tag ignored option");
            o.FitBodies=true;o.TrackDistant=true;sc.Refresh();
            for(int j=0;j<240;j++){
                o.View=1;sc.Advance(.4,false);s.AllowLayers=j>=120;s.Frame(now.AddSeconds(j*.4));
                foreach(V p in (V[])star.GetValue(sc))
                    Check(p.X>=51&&p.X<=1229&&p.Y>=43&&p.Y<=677,"auto framing clipped a body");
            }
            Check(sc.U==live&&!live.Escape,"camera affected solver");
            o.SetPos(0,true,360);o.SetPos(0,false,620);
            o.FitBodies=false;sc.FreezeView();o.View=AutoFrame.CenteredZoom;
            var fields=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
            var x=typeof(Scene).GetField("cx",fields);var y=typeof(Scene).GetField("cy",fields);
            var rotation=typeof(Scene).GetField("angle",fields);
            double minScale=double.MaxValue,maxScale=0;
            for(int j=0;j<240;j++){
                sc.Advance(.25,false);s.AllowLayers=j>=120;s.Frame(now.AddSeconds(100+j*.25));
                Check((float)x.GetValue(sc)==640&&(float)y.GetValue(sc)==360,"reference rings moved");
                foreach(V p in (V[])star.GetValue(sc))
                    Check(p.X>=51&&p.X<=1229&&p.Y>=43&&p.Y<=677,"centered zoom clipped a body");
                double unit=(double)units.GetValue(sc);
                minScale=Math.Min(minScale,unit);maxScale=Math.Max(maxScale,unit);
            }
            Check(maxScale>1.05*minScale&&Math.Abs((double)rotation.GetValue(sc)-2.52)<1e-7,"lost zoom or rotation");
            Check(sc.U==live&&!live.Escape&&!o.FitBodies&&o.Pos(0,true)==360&&o.Pos(0,false)==620,"view changed settings or orbit");
            o.View=0;sc.Advance(.1,true);s.Frame(now.AddSeconds(162));
            Check(Math.Abs((float)x.GetValue(sc)-460.8)<.001&&Math.Abs((float)y.GetValue(sc)-446.4)<.001,"old placement not restored");
            Console.WriteLine("Centered zoom: 240 frames at (640,360), scale {0:F2} to {1:F2} px/AU",minScale/Flight.AU,maxScale/Flight.AU);
            Console.WriteLine("All four in frame over 240 views, scale {0:F2} px/AU",wideScale/Flight.AU);
            var collision=Start(9,Evolution.Novel);
            collision.Advance(9/Flight.YEAR);
            Check(collision.F.Collision&&collision.Counts.Total[EventCounts.CRASH]==1&&Math.Abs(collision.Years-8.194707)<1e-5,"stellar contact");
        }
        Console.WriteLine("PASS evolution policies, previews, markers, death and rebirth");
    }
}
