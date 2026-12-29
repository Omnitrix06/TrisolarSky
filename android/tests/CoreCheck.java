package app.trisolar.sky;
import java.io.*;
import java.util.Arrays;
class CoreCheck {
    static String file;
    static Orbit make(int mode,int seed,double time)throws Exception{return new Orbit(new FileInputStream(file),mode,seed,time);}
    static void verify(boolean b,String s){if(!b)throw new AssertionError(s);}
    static void pairs(){
        Geometry();RelativeView();
        PairTracker t=new PairTracker();double[] x=t.ScreenX,y=t.ScreenY;
        for(int i=0;i<4;i++){x[i]=200+i*100;y[i]=200;}
        for(int i=0;i<3;i++)for(int j=i+1;j<4;j++){
            double old=x[j];x[j]=x[i];y[j]+=55;
            verify(t.Find(4,640,360,56,76,0)&&t.First.A==i&&t.First.B==j,"pair selection");
            x[j]=old;y[j]-=55;verify(!t.Find(4,640,360,56,76,200),"release");
        }
        x[3]=445;
        verify(!t.Find(3,640,360,56,76,250),"hidden planet");
        verify(t.Find(4,640,360,56,76,300),"acquire planet");
        x[3]=468;verify(t.Find(4,640,360,56,76,500)&&t.First.Opacity>0,"hold");
        x[3]=476;verify(!t.Find(4,640,360,56,76,550),"leave band");
        x[3]=465;verify(!t.Find(4,640,360,56,76,600),"no chatter");
        x[3]=440;t.Find(4,640,360,56,76,700);x[0]=261;
        verify(t.Find(4,640,360,56,76,800)&&t.First.Mask==12&&t.Second.Mask==3,"two groups, stable order");
        x[0]=290;x[1]=312;x[2]=350;x[3]=500;
        verify(t.Find(4,640,360,56,76,850)&&t.First.Mask==7&&t.Second.Mask==0,"chain of three");
        x[3]=397;
        verify(t.Find(4,640,360,56,76,900)&&t.First.Mask==15&&t.Second.Mask==0,"chain of four");
        x[0]=-1;x[3]=1000;x[1]=150;
        verify(!t.Find(4,640,360,56,76,950),"outside viewport");
        x[1]=250;verify(t.Find(4,640,360,112,152,1000),"high DPI");
    }
    static void RelativeView(){
        PairTracker t=new PairTracker();Flight f=new Flight();
        f.Preset(9005);
        for(int a=0;a<3;a++)for(int b=a+1;b<4;b++)for(int weights=0;weights<2;weights++){
            t.Clear();
            PairTracker.Group g=t.First;
            g.Mask=(1<<a)|(1<<b);g.A=a;g.B=b;
            f.M[a]=1;f.M[b]=weights==0?1:2;
            int anchor=b==3||weights==0?a:b,other=a+b-anchor;
            int p=3*anchor,q=3*other;
            for(int j=0;j<3;j++)f.P[p+j]=f.P[q+j]=0;
            f.P[q]=.1;
            t.Project(g,f,1,0,0,0,1,0,0,0,1,1);
            double k=g.Scale,x=t.X[other];
            verify(g.Center==anchor&&g.Leading()==anchor&&g.Following()==other,"star priority and mass tie");
            f.P[p]=40;f.P[q]=40.1;f.P[p+1]=f.P[q+1]=-60;f.P[p+2]=f.P[q+2]=85;
            t.Project(g,f,1,0,0,0,1,0,0,0,1,1);
            verify(t.X[anchor]==116&&t.Y[anchor]==97&&Math.abs(t.X[other]-x)<1e-9,"common translation");
            f.P[q]=40.08;
            t.Project(g,f,1,0,0,0,1,0,0,0,1,1);
            verify(g.Scale==k&&Math.abs(t.X[other]-116-.08*k)<1e-9,"free radial motion");
            double prev=0;
            for(int n=1;n<=100;n++){
                f.P[q]=40+n*.005;
                t.Project(g,f,1,0,0,0,1,0,0,0,1,1);
                verify(t.X[other]>prev&&t.X[other]+t.R[other]<=210.00001,"radial movement at zoom limits");
                prev=t.X[other];
            }
            for(int n=0;n<360;n++){
                double c=Math.cos(n*Math.PI/180),s=Math.sin(n*Math.PI/180);
                t.Project(g,f,c,-s,0,s,c,0,0,0,1,1);
                verify(t.X[anchor]==116&&t.Y[anchor]==97,"moving origin");
                verify(Math.abs(t.X[other]-116-c*.5*g.Scale)<1e-8&&Math.abs(t.Y[other]-97-s*.5*g.Scale)<1e-8,"relative axis");
                verify(Math.abs(t.Y[other]-97)+t.R[other]<52.00001,"outside panel");
            }
        }
        System.out.println("PASS six pairs, 4320 camera angles, shared translation, radial motion and fixed star centers");
    }
    static void Geometry(){
        PairTracker t=new PairTracker();PairTracker.Group g=t.First;
        Flight f=new Flight();f.Preset(9005);g.Mask=9;g.A=0;g.B=3;
        f.P[9]=f.P[0]+.04;f.P[10]=f.P[1];f.P[11]=f.P[2];
        f.V[9]=f.V[0]-.23;
        t.Project(g,f,1,0,0,0,1,0,0,0,1,1);
        verify(g.Status==1&&g.Count==2&&t.X[3]>t.X[0],"approach");
        verify(Math.abs(t.R[0]/t.R[3]-695700.0/6371)<1e-8,"physical radius ratio");
        verify(Math.abs((t.X[3]-t.X[0])/t.R[3]-.04/f.Radius[3])<1e-7,"one physical scale");
        f.V[9]=f.V[0]+.1;f.Radius[3]*=.5;
        t.Project(g,f,1,0,0,0,1,0,0,0,1,1);
        verify(g.Status==2&&Math.abs(t.R[0]/t.R[3]-2*695700.0/6371)<1e-8,"recession and remnant");
        f.P[9]=f.P[0];f.P[11]=f.P[2]-.08;
        t.Project(g,f,1,0,0,0,1,0,0,0,1,1);
        verify(g.Status==3&&t.Order[0]==3&&t.X[3]==t.X[0]&&t.Label[0]!=t.Label[3],"real overlap and occlusion");
        verify(!t.Pin[3],"use external label during occultation");
        for(int angle=0;angle<360;angle++){
            double phase=angle*Math.PI/180;
            f.P[9]=f.P[0]+.12*Math.cos(phase);f.P[10]=f.P[1]+.12*Math.sin(phase);
            t.Project(g,f,1,0,0,0,1,0,0,0,1,1);
            for(int i=0;i<=3;i+=3){
                verify(t.Pin[i],"tiny body needs marker");
                int dir=t.Label[i];
                double endX=t.X[i]+((dir&1)==0?-1:1)*(PairTracker.Bend+PairTracker.Shelf(i));
                double textY=t.Y[i]+(dir<2?-1:1)*PairTracker.Bend-PairTracker.Rise(i);
                verify(endX>=4&&endX<=228&&textY>=42&&textY<=150,"marker outside panel");
            }
        }
        f.P[9]=f.P[0];f.P[10]=f.P[1];
        f.Consumed=true;t.Project(g,f,1,0,0,0,1,0,0,0,1,1);verify(g.Status==6,"swallowed");
        f.Consumed=false;f.Dispersed=true;t.Project(g,f,1,0,0,0,1,0,0,0,1,1);verify(g.Status==7,"dispersed");
        f.Dispersed=false;g.Mask=3;g.B=1;
        for(int j=0;j<3;j++)f.P[3+j]=f.P[j];
        t.Project(g,f,1,0,0,0,1,0,0,0,1,1);
        verify(g.Status==4,"stellar contact");
        int[] pixels=new int[PairTracker.Size*PairTracker.Size];t.Disc(pixels,0xffffff,PairTracker.Surface(f,0),false);
        verify(pixels[(PairTracker.Size+1)*PairTracker.Size/2]!=0 && pixels[0]==0,"disk alpha and limb");
        t.Clear();t.ScreenX[0]=100;t.ScreenX[1]=125;t.ScreenX[2]=250;t.ScreenX[3]=276;
        verify(t.Find(4,385,625,26,35,0)&&t.Second.Mask==12,"mobile double");
        t.ScreenX[3]=285;
        verify(t.Find(4,385,625,26,35,100)&&t.Second.Mask==0,"mobile release");
        System.out.println("PASS paired fields, connected groups, radii, occultation and encounter status");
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
        verify(Seeds.guide(0).contains("纪元变迁")&&Seeds.guide(1).contains("跟随触摸")&&Seeds.guide(2).contains("自然演化")&&Seeds.guide(5).contains("Natural"),"option guides");
        Chronicle ranking=new Chronicle();
        ranking.Finish(2,2,182.625,"heat",36.525);ranking.Finish(1,1,365.25,"cold",91.3125);
        verify("1.00 年 / 0.25 年".equals(ranking.durations(0,false,true))&&"0.50 yr / 0.10 yr".equals(ranking.durations(1,true,true)),"ranking years");
        file=args[0];
        int[] oldStops={4201,18301,7901,14801,5001,10201,11301,9801};
        for(int seed=1;seed<=Seeds.EXCHANGE_COUNT;seed++){
            Orbit u=make(4,seed,0);u.f.Path.Configure(Evolution.Novel);
            int hosts=0,previous=-1;double gap=0,longest=0,change=0;
            for(int i=0;i<oldStops[seed-1];i++){
                verify(!u.ended(true)&&!u.f.Active,"early exchange "+seed+" at "+i);
                u.advance(Orbit.DT);
                double speed=Orbit.norm(u.v,9);
                verify(.5*speed*speed<1/u.r[0]+1/u.r[1]+1/u.r[2]&&Orbit.norm(u.p,9)<3
                    &&Math.min(u.r[0],Math.min(u.r[1],u.r[2]))*Flight.AU<3.4,"unbound");
                gap=u.host<0?gap+Orbit.DT*Flight.YEAR:0;
                longest=Math.max(gap,longest);
                verify(gap<.6&&u.years()-change<2.1,"prolonged drift/hold");
                if(u.host>=0&&u.host!=previous){previous=u.host;hosts|=1<<previous;change=u.years();}
            }
            verify(!u.exchangeDone&&!u.gone&&hosts==7&&u.transfers>=3&&u.next()==seed%Seeds.EXCHANGE_COUNT+1,"host exchange "+seed);
            u.advance(3/Flight.YEAR);
            verify(!u.ended(true)&&u.years()>oldStops[seed-1]*Orbit.DT*Flight.YEAR+2.99&&u.counts.SystemNumber==1
                &&u.counts.Current[EventCounts.DEATH]==(seed==5?1:0),"continued beyond cutoff "+seed);
            if(seed==1)verify(u.host<0&&!u.handingOver(),"free drift");
            System.out.println("PASS exchange "+seed+" changes "+u.transfers+" gap "+longest);
        }
        int previousSeed=1;
        for(int run=0;run<64;run++){
            int seed=Orbit.freshExchange(previousSeed);
            Orbit generated=make(4,seed,0);
            verify(seed>=Orbit.FIRST_RANDOM&&seed!=previousSeed&&generated.years()==0&&generated.transfers==0,"random launch");
            for(int i=0;i<4;i++)for(int j=i+1;j<4;j++)
                verify(Math.sqrt(generated.f.Distance2(3*i,3*j))>generated.f.Radius[i]+generated.f.Radius[j],"launch overlap");
            verify(generated.elements().equals(make(4,seed,0).elements()),"reproducible");
            previousSeed=seed;
        }
        Orbit referenceSeed=make(4,42204212,0);
        verify(Math.abs(referenceSeed.p[0]+.49906590478667195)<1e-12&&Math.abs(referenceSeed.v[9]+1.9939548847104043)<1e-12,"portable random seed");
        Orbit distantBound=make(4,1,0);distantBound.f.Path.Configure(Evolution.Novel);
        distantBound.configureRules(true,0,0,true);distantBound.advance(35/Flight.YEAR);
        verify(!distantBound.ended(true)&&distantBound.host<0&&Math.min(distantBound.r[0],Math.min(distantBound.r[1],distantBound.r[2]))*Flight.AU>45,"remote planet still bound");
        Orbit escaped=make(4,8,0);escaped.f.Path.Configure(Evolution.Novel);
        escaped.configureRules(true,0,0,true);escaped.replay=true;escaped.advance(20/Flight.YEAR);
        verify(escaped.exchangeDone&&escaped.years()>17.20&&escaped.years()<17.24&&escaped.endReason(false).equals("行星持续逃逸"),"sustained escape");
        verify(escaped.shot.Kind==SystemShot.Planet&&escaped.shot.Distance>20&&escaped.shot.Speed>0,"runaway replay");
        escaped.configureRules(true,0,0,false);escaped.advance(5/Flight.YEAR);
        verify(!escaped.ended(true)&&escaped.years()>22,"escape disabled");
        escaped.f.Path.Configure(Evolution.Natural);escaped.configureRules(true,0,0,true);escaped.advance(5/Flight.YEAR);
        verify(!escaped.ended(true)&&escaped.years()>27,"unrestricted natural evolution");
        System.out.println("PASS random launches, escape, drift and natural evolution");
        Orbit driftCase=make(4,1,0);driftCase.f.Path.Configure(Evolution.Novel);
        driftCase.configureRules(true,1,0,true);driftCase.advance(6/Flight.YEAR);
        verify(driftCase.exchangeDone&&driftCase.host<0&&driftCase.years()>3.21&&driftCase.years()<3.24,"drift timer");
        driftCase.configureRules(true,0,0,true);driftCase.advance(1/Flight.YEAR);
        verify(!driftCase.ended(true)&&driftCase.years()>4,"disable pending drift");
        Orbit stay=make(4,2,0);stay.f.Path.Configure(Evolution.Novel);
        stay.configureRules(true,0,1,true);stay.advance(6/Flight.YEAR);
        verify(stay.exchangeDone&&stay.host>=0&&stay.years()>1&&stay.years()<2.2&&stay.endReason(false).contains("同一主星"),"host timer");
        Orbit breakup=make(4,7,0);breakup.f.Path.Configure(Evolution.Novel);
        breakup.configureRules(false,0,0,false);breakup.advance(27/Flight.YEAR);
        verify(breakup.f.Path.Ejected>=0&&!breakup.ended(true),"optional breakup");
        breakup.configureRules(true,0,0,true);
        verify(breakup.ended(true)&&breakup.endReason(false).equals("三星瓦解"),"breakup restart");
        for(int q=0;q<3;q++){
            SeedSpace space=SeedSpace.exchange(new FileInputStream(file));space.plane=q;
            double[] before=new double[2],after=new double[2];double depth=space.row[22+space.h()];
            space.project(space.row,22,before);space.move(.2,-.35);space.project(space.row,22,after);
            verify(Math.abs(after[0]-before[0]-.2)<1e-10&&Math.abs(after[1]-before[1]+.35)<1e-10&&space.row[22+space.h()]==depth,"3D drag");
        }
        SeedSpace draft=SeedSpace.exchange(new FileInputStream(file));
        Orbit sample=new Orbit(new FileInputStream(file),0,1,0,1,draft.text(),null,1);
        sample.f.Path.Configure(Evolution.Novel);
        SeedSpace.Trial trial=new SeedSpace.Trial(sample,draft,true);
        while(!trial.done())trial.step();
        System.out.println("Orbit trial: "+trial.transfer+" ("+trial.count+" points)");
        verify(trial.transfer.startsWith("γ → α")&&sample.time*Flight.YEAR>=12,"3D preview");
        System.arraycopy(draft.row,1,draft.row,22,3);verify(!Orbit.parse(draft.text(),new Flight()),"overlap in draft");
        Orbit winter=new Orbit(new FileInputStream(file),2,23,0,1,null,null,1);
        winter.f.Path.Configure(Evolution.Novel);
        winter.advance(6/Flight.YEAR);
        verify(winter.life==2&&winter.water==0&&winter.damage==0,"long winter");
        winter.advance(2/Flight.YEAR);
        verify(winter.serial==1&&winter.soaks>0&&winter.book.Used==0,"same civilization");
        Orbit store=make(2,1,0);store.stable=true;store.still=0;store.triple=false;
        store.grid.Habitable=.8;store.degree=store.grid.Min=293.15;
        for(int j=0;j<80;j++){store.time+=Orbit.DT;store.society(Orbit.DT);}
        double awake=store.activeTime;
        verify(awake>0&&Math.abs(awake-store.time)<1e-9&&store.progress==0,"awake during maintenance");
        store.grid.Habitable=0;store.degree=store.grid.Min=453.15;
        for(int j=0;j<40000;j++){store.time+=Orbit.DT;store.society(Orbit.DT);}
        verify(store.life==2&&store.damage==0&&store.activeTime==awake,"hot storage excludes sleep");
        store.degree=store.grid.Min=573.15;
        for(int j=0;j<100;j++){store.time+=Orbit.DT;store.society(Orbit.DT);}
        verify(store.life==5&&store.book.Used==1&&store.book.ActiveDays[0]==awake/Flight.DAY,"dry stores burned");
        store.degree=store.grid.Min=293.15;store.grid.Habitable=.8;
        for(int j=0;j<2999;j++){store.time+=Orbit.DT;store.society(Orbit.DT);}
        verify(store.life==5&&store.eco,"premature ecological recovery");
        for(int j=0;j<3;j++){store.time+=Orbit.DT;store.society(Orbit.DT);}
        verify(store.life==0&&!store.eco&&store.serial==2&&store.activeTime<3*Orbit.DT,"ecological recovery, fresh activity");
        Orbit intact=make(2,1,0);intact.stable=true;intact.still=0;intact.triple=false;
        intact.degree=intact.grid.Min=573.15;intact.grid.Habitable=0;
        for(int j=0;j<53;j++){intact.time+=Orbit.DT;intact.society(Orbit.DT);}
        verify(intact.life==5&&!intact.eco,"destructive heat");
        intact.degree=intact.grid.Min=293.15;intact.grid.Habitable=.8;
        for(int j=0;j<1151;j++){intact.time+=Orbit.DT;intact.society(Orbit.DT);}
        verify(intact.life==5,"too early");
        for(int j=0;j<3;j++){intact.time+=Orbit.DT;intact.society(Orbit.DT);}
        verify(intact.serial==2&&intact.life==0,"overlapping recovery timers");
        Orbit loss=make(2,627,0);
        loss.f.Path.Configure(Evolution.Natural);
        loss.advance(8/Flight.YEAR,false);
        verify(loss.ended(false)&&!loss.ended(true)&&loss.serial==1&&loss.book.Used==1,"optional end at death");
        double stopped=loss.time;loss.advance(.3,false);
        verify(loss.time==stopped,"hold after loss");
        loss.advance(8/Flight.YEAR-stopped,true);
        verify(!loss.ended(true)&&loss.life==5&&loss.serial==1&&loss.counts.SystemNumber==1,"rebuilding takes time");
        power();pairs();
        verify(Orbit.yearText(1250065,false,true).equals("1万2千500.65 年")&&Orbit.yearText(1250065,false,false).equals("12500.65 年"),"year grouping");
        verify(Orbit.durationText(Orbit.durationKey(365.25*123456789.04),false).equals("1亿2千345万6千789.04 年"),"long year key");
        verify(Orbit.yearText(1250065,true,true).equals("12,500.65 yr"),"english grouping");
        verify(Orbit.durationText(Orbit.durationKey(364.99),false).equals("364 日"),"days");
        verify(Orbit.durationText(Orbit.durationKey(365),false).equals("1.00 年"),"first year");
        verify(Orbit.durationText(Orbit.durationKey(365.25*1.23),false).equals("1.23 年"),"year precision");
        verify(Orbit.durationText(Orbit.durationKey(365.25*1.256),true).equals("1.26 yr"),"year rounding");
        verify(Orbit.durationText(Orbit.durationKey(365.25*1.2),false).equals("1.20 年"),"trailing zero");
        verify(Orbit.durationText(Orbit.durationKey(365.25*1.03),false).equals("1.03 年"),"leading zero");
        FinaleView overview=new FinaleView();Flight sky=make(0,1,0).f;
        overview.Frame(sky);double anchor=overview.X[1];sky.P[9]=1000;overview.Frame(sky);
        verify(overview.X[1]==anchor&&overview.Outside==8,"fixed overview");
        sky.P[3]+=.01;overview.Frame(sky);verify(overview.X[1]!=anchor,"moving stars");
        overview.Frame(null);overview.Frame(sky);verify(overview.Outside==0,"shot boundary");
        FieldMap planetMap=new FieldMap(80);ClimateGrid fixedGrid=new ClimateGrid(255);
        fixedGrid.Orient(0,1,0,0,0,0,0,0,0,0);fixedGrid.Step(.006,255,1);
        planetMap.Thermal(fixedGrid,1);int[] basePixels=planetMap.Pixels.clone();
        fixedGrid.Spin+=1.9;planetMap.Camera(0,0,1,1,0,0,0,1,0);planetMap.Thermal(fixedGrid,1);
        verify(java.util.Arrays.equals(basePixels,planetMap.Pixels),"fixed geographic view");
        System.out.println("PASS locked overview, edge marker, live bodies and fixed geographic view");
        for(int kind=1;kind<=3;kind++){
            Flight testFlight=new Flight();
            SystemShot q=SystemShot.Demo(testFlight,kind);
            verify(q.Kind==kind&&q.Count>10&&q.Count<=128&&q.Speed>0,"system preview");
            for(int j=0;j<4;j++)if((q.Mask&(1<<j))!=0)
                for(int n=0;n<q.Count;n++)for(int k=0;k<2;k++)verify(Math.abs(q.At(n,j,k))<1.00001,"bounded projection");
            q.Seconds=2;verify(q.Opacity()==1&&q.Cursor()>0,"replay time");
        }
        Orbit collision=new Orbit(new FileInputStream(file),2,9,0,1,null,null,1);
        collision.replay=true;collision.f.Path.Configure(Evolution.Novel);collision.advance(9/Flight.YEAR);
        verify(collision.f.Collision&&collision.shot.Kind==SystemShot.Contact&&collision.shot.Count>5,"contact replay");
        System.out.println("PASS collision, escape and breakup trajectory replays");
        Orbit shot=make(0,1,0);shot.life=4;shot.closeSeconds=0;
        verify(shot.inCloseup()&&shot.focus()==0,"reserve inset before zoom");
        shot.closeSeconds=5.99;verify(shot.inCloseup(),"reserve while returning");
        shot.closeSeconds=6;verify(!shot.inCloseup(),"restore after zoom");
        shot.f.Active=true;verify(shot.inCloseup(),"reserve at debris start");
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
            if(n==9)verify(o.serial==2&&o.book.Used==1&&o.time-o.died>=.96&&o.time*Flight.YEAR<3&&o.counts.SystemNumber==1,"same system after reconstruction");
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
                v.replay=true;v.advance(19/Flight.YEAR);
                verify(v.shot.Kind==SystemShot.Breakup&&v.shot.A==0&&v.shot.Speed>0,"breakup replay");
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
        Orbit last=null;int system=0;
        for(int seed:Seeds.SERIES){
            Orbit o=new Orbit(new FileInputStream(file),3,seed,0,last==null?1:last.serial+1);
            if(last!=null){
                o.inherit(last);
                verify(o.book==last.book,"keep ranking and log on rollover");
            }
            verify(o.counts.SystemNumber==++system&&o.serial==(last==null?1:last.serial+1),"rollover numbers");
            for(int i=0;i<3000&&!o.gone;i++){
                if(o.f.Active)o.encounter(.1);else o.advance(.04);
            }
            verify(o.gone,"rollover "+seed);
            System.out.println("seed "+seed+" "+Arrays.toString(o.counts.Current));
            last=o;
        }
        verify(last.counts.Total[EventCounts.REBIRTH]==0&&last.counts.Total[EventCounts.HOT]>0&&last.counts.Total[EventCounts.PART]>0&&last.counts.Total[EventCounts.EAT]>0,"carry");
        Orbit fresh=new Orbit(new FileInputStream(file),3,Seeds.SERIES[0],0,1);
        verify(fresh.counts.SystemNumber==1&&fresh.serial==1&&fresh.time==0,"manual reset");
        verify(last.book.Used>0&&fresh.book!=last.book&&fresh.book.Used==0,"manual reset discards prior ranking and log");
        verify(Arrays.equals(fresh.counts.Total,fresh.counts.Current)&&fresh.counts.Total[EventCounts.HOT]==0,"only opening events count after reset");
        EventCounts tally=last.counts;tally.Sky(2,1,1);tally.Clear();tally.Sky(2,1,1);
        verify(tally.SystemNumber==7&&tally.systemLabel(false).equals("第 07 号星系"),"system number after clear");
        for(long n:tally.Total)verify(n==0,"mid-event reset");
        reference.advance(600*Orbit.RATE);
        verify(reference.count==Orbit.CAP&&reference.stable&&reference.f.Error<1e-7,"long run");
        System.out.println("PASS 10 demos, 7 systems, 4 close encounters, 40 counters, fresh starts and 600 s");
    }
}
