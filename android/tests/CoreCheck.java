package app.trisolar.sky;
import java.io.*;
import java.util.Arrays;
class CoreCheck {
    static String file;
    static Orbit make(int mode,int seed,double time)throws Exception{return new Orbit(new FileInputStream(file),mode,seed,time);}
    static void verify(boolean b,String s){if(!b)throw new AssertionError(s);}
    static void pairs(){
        PairTracker t=new PairTracker();
        float[] x={50,100,150,200},y={300,300,300,300};
        for(int i=0;i<3;i++)for(int j=i+1;j<4;j++){
            float old=x[j];x[j]=x[i]+24;
            verify(t.find(x,y,4,360,640,1,0)&&t.a==i&&t.b==j,"select pair");
            x[j]=old;verify(!t.find(x,y,4,360,640,1,500),"release pair");
        }
        x[3]=170;
        verify(!t.find(x,y,3,360,640,1,0),"hidden planet");
        verify(t.find(x,y,4,360,640,1,50),"show planet");
        x[3]=181;
        verify(t.find(x,y,4,360,640,1,200)&&t.opacity>0,"release band");
        x[3]=185;verify(!t.find(x,y,4,360,640,1,300),"leave band");
        x[3]=182;verify(!t.find(x,y,4,360,640,1,400),"no chatter");
        x[3]=170;t.find(x,y,4,360,640,1,450);
        x[0]=81;verify(t.find(x,y,4,360,640,1,500)&&t.a==2,"stable pair");
        x[0]=85;verify(t.find(x,y,4,360,640,1,550)&&t.a==0,"switch");
        x[0]=100;verify(t.find(x,y,4,360,640,1,600)&&t.overlap&&t.dx>0,"overlap");
        x[0]=-1;x[3]=400;verify(!t.find(x,y,4,360,640,1,700),"off screen");
    }
    static void power()throws Exception{
        for(int mode=0;mode<3;mode++){
            verify(RunPolicy.state(true,true,true,false,true,mode,false)==RunPolicy.DRAW,"visible");
            verify(RunPolicy.state(true,false,true,true,true,mode,false)==RunPolicy.OFF,"hidden preview");
            for(int flags=0;flags<4;flags++)
                verify(RunPolicy.state((flags&1)!=0,(flags&2)!=0,false,false,true,mode,false)==RunPolicy.OFF,"screen off");
        }
        verify(RunPolicy.state(true,false,true,false,true,0,false)==RunPolicy.COMPUTE,"background orbit");
        verify(RunPolicy.state(true,false,true,false,true,0,true)==RunPolicy.OFF,"manual pause");
        verify(RunPolicy.state(true,false,true,false,true,1,false)==RunPolicy.HOLD,"warm pause");
        verify(RunPolicy.state(true,false,true,false,true,2,false)==RunPolicy.COOL,"release");
        verify(RunPolicy.state(false,false,true,false,true,1,false)==RunPolicy.OFF,"lost surface");
        verify(RunPolicy.fps(60,true,false)==15&&RunPolicy.fps(10,true,false)==10&&RunPolicy.fps(60,false,true)==24,"saver");
        for(int fps:new int[]{10,15,24,30,60}){
            RunPolicy cadence=new RunPolicy();long now=1000;
            for(int i=0;i<fps*10;i++)now=cadence.schedule(now,now+3,fps);
            verify(Math.abs(now-11000)<=1,"cadence "+fps);
        }
        for(int n:new int[]{1,6,16,31,90}){
            int samples=Orbit.trailSamples(n);
            verify(samples<=Orbit.CAP&&Math.abs((samples-1)*Orbit.SAMPLE*Orbit.DT/Orbit.RATE-n)<.095,"trail duration");
        }
        Orbit a=make(0,1,0),b=make(0,1,0);
        for(int i=0;i<600;i++)a.advance(Orbit.RATE/60);
        for(int i=0;i<80;i++)b.advance(Orbit.RATE/8);
        verify(a.time==b.time&&Arrays.equals(a.p,b.p)&&Arrays.equals(a.grid.Temp,b.grid.Temp)&&
            Arrays.equals(a.counts.Total,b.counts.Total),"hidden batch changed trajectory");
        System.out.println("PASS visibility, sleep, battery saver, frame cadence, trail duration and batched physics");
    }
    public static void main(String[] args)throws Exception{
        file=args[0];
        power();pairs();
        verify(Orbit.durationText(Orbit.durationKey(364.99),false).equals("364 日"),"days");
        verify(Orbit.durationText(Orbit.durationKey(365),false).equals("1.00 年"),"first year");
        verify(Orbit.durationText(Orbit.durationKey(365.25*1.23),false).equals("1.23 年"),"year precision");
        verify(Orbit.durationText(Orbit.durationKey(365.25*1.256),true).equals("1.26 yr"),"year rounding");
        verify(Orbit.durationText(Orbit.durationKey(365.25*1.2),false).equals("1.20 年"),"trailing zero");
        verify(Orbit.durationText(Orbit.durationKey(365.25*1.03),false).equals("1.03 年"),"leading zero");
        Orbit reading=make(0,1,0);
        reading.degree=273.15+18.5;
        verify(reading.displayTemperature(0,false)==185,"initial");
        reading.degree=273.15-3.4;
        verify(reading.displayTemperature(249,false)==185&&reading.displayTemperature(250,false)==-34,"cadence");
        reading.degree=273.15+31;
        verify(reading.displayTemperature(251,true)==310,"pause");
        reading.serial++;reading.degree=273.15+29;
        verify(reading.displayTemperature(252,false)==290,"new civilization");
        reading.broken=true;
        verify(reading.displayTemperature(253,false)==Integer.MIN_VALUE,"broken planet");
        System.out.println("PASS display years and temperature sampling");
        Orbit plot=make(0,1,0);
        float[] lines=new float[Orbit.PLOT*4];
        for(int step=0;step<5500;step++){
            plot.advance(Orbit.DT);
            for(int j=0;j<3;j++){
                int n=plot.speedLines(j,100,20,1,Orbit.norm(plot.v,j*3),lines);
                double x=100-1.88*Math.min(99,plot.time/(Orbit.DT*Orbit.SAMPLE));
                verify(n>=4&&lines[0]==100&&Math.abs(lines[n-2]-x)<.001,"speed history jumped");
                verify(Float.isFinite(lines[n-1]),"speed history invalid");
            }
        }
        System.out.println("PASS smooth speed graph across samples and ring wrap");
        for(int n=0;n<10;n++){
            Orbit o=make(2,Seeds.ID[n],Seeds.START[n]);
            for(int step=0;step<18000&&!o.hit(n)&&!o.gone;step++){
                if(o.f.Active)o.encounter(1./15);
                else o.advance(Orbit.DT);
            }
            System.out.printf("Demo %d hit %s time %.6f%n",n,o.hit(n),o.time);
            verify(o.hit(n),"event "+n);
        }
        Orbit novel=new Orbit(new FileInputStream(file),2,1,0,1,null,null,1);
        verify(novel.m[0]==1&&novel.m[1]==1&&novel.m[2]==1&&novel.m[3]==Flight.EARTH,"novel");
        for(int id=1;id<=4;id++){
            Orbit v=new Orbit(new FileInputStream(file),2,id,0,1,null,null,1);
            v.f.Path.Configure(Evolution.Novel);
            if(id==3){
                v.advance(10/Flight.YEAR);
                verify(!v.gone&&v.f.Path.Outside==4,"bound star was lost");
                v.advance(6/Flight.YEAR);
                verify(!v.gone&&v.f.Path.Returns>0&&v.f.Path.Outside==0,"star did not return");
            }
            if(id==2){
                v.advance(26/Flight.YEAR);
                verify(!v.gone&&v.f.Path.Returns>=2,"planet return");
            }
            if(id==1){
                v.advance(19/Flight.YEAR);
                verify(v.gone&&v.f.Path.Ejected==0&&!v.f.Escaped,"novel escape");
                novel.f.Path.Configure(Evolution.Natural);
                novel.advance(22/Flight.YEAR);
                verify(!novel.gone&&novel.f.Path.Ejected==0&&novel.years()>21.99,"natural continued");
                verify(novel.f.Path.Frame(novel.f,1.75)<2.88,"unbounded camera");
            }
            if(id==4){
                v.advance(30/Flight.YEAR);
                verify(v.transfers>=2&&!v.gone,"transfer replay");
            }
        }
        AutoFrame fit=new AutoFrame();
        fit.Begin();fit.Add(-.52,0);fit.Add(.10,.20);fit.Fit(1,.5,.5);
        verify(fit.X>0&&fit.Scale==1,"pan before zoom");
        fit.Begin();fit.Add(-6,-1);fit.Add(1,3);fit.Fit(1.016,.5,.5);
        verify(.5+fit.X-6*fit.Scale>=.039&&.5+fit.X+fit.Scale<=.961&&.5+fit.Y+3*fit.Scale<=.941,"four in frame");
        double wide=fit.Scale;
        fit.Begin();fit.Add(-.2,-.2);fit.Add(.2,.2);fit.Fit(1.032,.5,.5);
        verify(fit.Scale>wide&&fit.Scale<.5,"smooth return");
        for(int j=0;j<900;j++)fit.Fit(1.05+j*.02,.5,.5);
        verify(fit.Scale==1&&fit.X==0&&fit.Y==0,"recover composition");
        fit.Begin();fit.Add(-.53,0);fit.Add(.1,.02);fit.Fit(20,.5,.5);
        verify(fit.X>0,"pan before switching view");
        fit.Begin();fit.Add(-.89,-.06);fit.Add(.18,1.2);fit.Fit(20.016,.5,.5,true);
        verify(fit.X==0&&fit.Y==0&&fit.Scale*1.2<=.4400001&&fit.Scale*.89<=.4600001,"center pinned");
        double distant=fit.Scale;
        fit.Begin();fit.Add(-.18,-.2);fit.Add(.1,.3);fit.Fit(20.032,.5,.5,true);
        verify(fit.X==0&&fit.Y==0&&fit.Scale>distant&&fit.Scale<.5,"centered return");
        System.out.println("PASS returning star, planet return, policy, host change, automatic framing and centered zoom");
        Orbit cen=new Orbit(new FileInputStream(file),2,1,0,1,null,null,2);
        verify(cen.m[2]==.1221&&cen.m[3]==1.07*Flight.EARTH,"alpha cen");
        Orbit reference=make(0,1,0);
        verify(Orbit.parse(reference.elements(),new Flight())&&!Orbit.parse("NaN",new Flight()),"custom inputs");
        for(int m=0;m<4;m++){
            Orbit start=make(m,m==3?740:1,0);
            verify(start.time==0&&start.serial==1&&start.count==1,"fresh start");
        }
        for(int seed:new int[]{9003,9001,9002,9004}){
            Orbit o=make(2,seed,.05);
            verify(o.f.Active&&!o.gone,"pass "+seed);
            Particles p=o.f.Cloud;
            double mass=0;
            for(int i=3;i<p.Mass.length;i++)mass+=p.Mass[i];
            verify(Math.abs(mass/Flight.EARTH-1)<1e-10,"mass");
            o.encounter(14);
            System.out.printf("Encounter %d largest %.5f closest %.4f end %s%n",seed,p.Bound,p.Closest,o.gone);
            if(seed==9003)verify(p.Bound>.99&&!o.gone,"intact");
            if(seed==9001)verify(p.Bound<.99&&p.Bound>=.05&&!o.gone,"stripping");
            if(seed==9002)verify(o.gone&&o.f.Consumed,"engulf");
            if(seed==9004)verify(o.gone&&o.f.Dispersed,"dispersal");
            FieldMap map=new FieldMap(104);map.Camera(1,0,0,0,1,0,0,0,1);map.Density(p);
            verify(map.Peak>0,"density");
        }
        Orbit last=null;
        for(int seed:Seeds.SERIES){
            Orbit o=new Orbit(new FileInputStream(file),3,seed,0,last==null?1:last.serial+1);
            if(last!=null)o.counts.Inherit(last.counts);
            for(int i=0;i<3000&&!o.gone;i++){
                if(o.f.Active)o.encounter(.1);else o.advance(.04);
            }
            verify(o.gone,"rollover "+seed);
            System.out.println("seed "+seed+" "+Arrays.toString(o.counts.Current));
            last=o;
        }
        verify(last.counts.Total[EventCounts.REBIRTH]>0&&last.counts.Total[EventCounts.PART]>0&&last.counts.Total[EventCounts.EAT]>0,"carry");
        EventCounts tally=last.counts;tally.Sky(2,1,1);tally.Clear();tally.Sky(2,1,1);
        for(long n:tally.Total)verify(n==0,"mid-event reset");
        reference.advance(600*Orbit.RATE);
        verify(reference.count==Orbit.CAP&&reference.stable&&reference.f.Error<1e-7,"long run");
        System.out.println("PASS 10 demos, 7 systems, 4 close encounters, 40 counters, fresh starts and 600 s");
    }
}
