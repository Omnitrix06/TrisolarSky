package app.trisolar.sky;

import static java.lang.Math.*;
import java.io.*;
import java.nio.ByteBuffer;
import java.nio.ByteOrder;

/** Fixed observation cadence, adaptive orbital substeps and a local encounter solver. */
final class Orbit {
    static final double DT=Flight.DT, RATE=.213;
    static final int CAP=482, SAMPLE=48;
    static int trailSamples(int seconds){return Math.min(CAP,1+(int)Math.round(seconds*RATE/(SAMPLE*DT)));}
    static final String[] HOST={"α","β","γ"};
    static final String[] LIFE={"生存繁衍","正在脱水","脱水休眠","浸泡复苏","极寒","干仓焚毁","缺氧","潮汐撕裂","恒星吞噬"};
    final Flight f=new Flight();
    final double[] p=f.P,v=f.V,m=f.M,dir=new double[9],
        grav=new double[9],g=new double[3],r=new double[3],alt=new double[3],
        omega=new double[3],bind=new double[3],slow=new double[3],span=new double[3];
    final float[] history=new float[CAP*12];
    static final int PLOT=102;
    final float[] speedPlot=new float[PLOT*3];
    final double[] speedTime=new double[PLOT];
    int plotHead,plotCount;
    final int mode,seed;
    int steps,head,count,host=-1,last=-1,pending=-1,fly,still,visible,serial=1,life,transfers,soaks;
    double left,time,flux,local,tide,spread,travel,dwell,sweep,bound,lost,degree,ground,
        air=1,water=1,stress,relief,damage,safe,born,died,progress,activeTime,ending,angle;
    boolean stable,aligned,triple,gone,broken,shelter;
    double closeSeconds=6;
    final double[] sunlight=new double[9];
    final ClimateGrid grid;
    final EventCounts counts=new EventCounts();
    double tripleTime=-1,alignTime=-1;
    boolean tidalWarning,thin;
    Particles debris;
    boolean inCloseup(){return debris!=null||f.Active||life>=4&&closeSeconds<6;}
    float focus(){
        if(debris!=null)return (float)min(1,debris.Seconds/.65);
        if(life<4)return 0;
        double t=clamp(min(closeSeconds/1.25,(6-closeSeconds)/1.45));
        return (float)(t*t*(3-2*t));
    }
    double temp(){return degree-273.15;}
    // The sign distinguishes whole days from hundredths of a year without allocating a label per frame.
    static long durationKey(double days){return days<365?(long)days:-round(days*100/365.25);}
    static String durationText(long key,boolean en){return durationText(key,en,true);}
    static String durationText(long key,boolean en,boolean grouped){
        return key>=0?key+(en?" d":" 日"):yearText(-key,en,grouped);
    }
    static String yearText(long ticks,boolean en,boolean grouped){
        long years=ticks/100;
        int fraction=(int)(ticks%100);
        String tail=(fraction<10?".0":".")+fraction+(en?" yr":" 年");
        if(!grouped||years<1000)return years+tail;
        if(en)return String.format(java.util.Locale.US,"%,d",years)+tail;
        StringBuilder text=new StringBuilder();
        String units=" 万亿兆京";
        long divisor=10000000000000000L;
        for(int i=units.length()-1;i>=0;i--,divisor/=10000){
            int group=(int)(years/divisor%10000);
            if(group==0&&i!=0)continue;
            if(group>=1000)text.append(group/1000).append('千');
            if(group%1000!=0||i==0)text.append(group%1000);
            if(i!=0)text.append(units.charAt(i));
        }
        return text.append(tail).toString();
    }
    long sampledAt=-1;
    int sampledSerial,sampledTemperature;
    boolean sampledDead;
    int displayTemperature(long ms,boolean paused){
        if(broken)return Integer.MIN_VALUE;
        if(paused||gone||sampledAt<0||ms<sampledAt||ms-sampledAt>=250||sampledSerial!=serial||sampledDead!=(life>=4)){
            sampledAt=ms;sampledSerial=serial;sampledDead=life>=4;
            sampledTemperature=(int)round(temp()*10);
        }
        return sampledTemperature;
    }
    double years(){return time*Flight.YEAR;}
    int age(){return (int)(((life>=4?died:time)-born)*Flight.YEAR);}
    String era(){return broken?state():stable?"恒纪元":"乱纪元";}
    String sky(){
        if(exchangeDone||gone||f.Active)return state();
        if(aligned)return "三日连珠";
        if(triple)return "三日凌空";
        if(still!=0)return "飞星不动";
        if(tide>.2)return "强潮汐";
        return fly==7?"三颗飞星":Integer.bitCount(fly)==2?"两颗飞星":visible==0?(local>0?"微光":"夜面"):visible==1?"单日当空":visible==2?"双日同天":"三日升落";
    }
    static int index(int[] a,int n){for(int i=0;i<a.length;i++)if(a[i]==n)return i;return -1;}
    boolean exchange(){return mode==4&&!custom;}
    boolean exchangeDone,restartBreakup=true,watchRunaway;
    final PlanetEscape runaway=new PlanetEscape();
    static final int FIRST_RANDOM=10000;
    private static final java.util.Random source=new java.util.Random();
    static int freshExchange(int previous){
        int seed;
        do{seed=FIRST_RANDOM+source.nextInt(Integer.MAX_VALUE-FIRST_RANDOM);}while(seed==previous);
        return seed;
    }
    int lastChange,freeSteps,driftLimit,hostLimit;
    boolean handingOver(){return exchange()&&freeSteps*DT*Flight.YEAR<.6;}
    void configureRules(boolean breakup,int driftYears,int hostYears,boolean restartRunaway){
        watchRunaway=restartRunaway&&f.Path.Policy==Evolution.Novel&&exchange();
        if(!watchRunaway)runaway.Reset();
        restartBreakup=breakup;
        if(f.Path.Ejected>=0&&!f.Collision&&!broken&&!f.Escaped)
            gone=breakup&&f.Path.Policy==Evolution.Novel;
        if(!exchange())return;
        driftLimit=(int)ceil(driftYears/(DT*Flight.YEAR));
        hostLimit=(int)ceil(hostYears/(DT*Flight.YEAR));
        exchangeDone=limitReached();
    }
    boolean limitReached(){
        if(runaway.confirmed)return true;
        return host<0?driftLimit>0&&freeSteps>=driftLimit:
            hostLimit>0&&Integer.compareUnsigned(steps-lastChange,hostLimit)>=0;
    }
    String endReason(boolean en){
        if(broken)return en?(f.Consumed?"Planet swallowed":"Planet disrupted"):state();
        if(f.Collision)return en?"Stellar collision":"恒星相撞";
        if(f.Escaped)return en?"Observation boundary":"越过观测边界";
        if(gone&&f.Path.Ejected>=0)return en?"Triple disrupted":"三星瓦解";
        if(exchangeDone&&runaway.confirmed)return en?"Planet escaped":"行星持续逃逸";
        if(exchangeDone)return host<0?(en?"Prolonged drift":"持续未被捕获"):(en?"Same host limit":"持续环绕同一主星");
        return en?"Civilization lost":"文明毁灭";
    }
    void checkExchange(){
        if(host<0){
            if(freeSteps<Integer.MAX_VALUE)freeSteps++;
        }else{
            if(freeSteps>0)lastChange=steps;
            freeSteps=0;
        }
        if(watchRunaway){
            if(host>=0){if(runaway.since>=0)runaway.Reset();}
            else if((steps&15)==0)runaway.Observe(f);
        }
        if(!limitReached())return;
        exchangeDone=true;
        note("主星更替 · "+endReason(false));
    }
    int next(){return mode==4?(seed>Seeds.EXCHANGE_COUNT?1:seed%Seeds.EXCHANGE_COUNT+1):mode==3?Seeds.SERIES[(index(Seeds.SERIES,seed)+1)%Seeds.SERIES.length]:seed%32+1;}
    Orbit(InputStream input,int mode,int seed,double start) throws IOException {
        this(input,mode,seed,start,1);
    }
    Orbit(InputStream input,int mode,int seed,double start,int first) throws IOException {
        this(input,mode,seed,start,first,null,null);
    }
    Orbit(InputStream input,int mode,int seed,double start,int first,String initial,double[] light) throws IOException {
        this(input,mode,seed,start,first,initial,light,0);
    }
    Orbit(InputStream input,int mode,int seed,double start,int first,String initial,double[] light,int model) throws IOException {
        serial=first;
        this.mode=mode;this.seed=seed;
        try(DataInputStream in=new DataInputStream(input)){
            if(mode==4&&seed>=FIRST_RANDOM&&seed<Integer.MAX_VALUE){
                new PlanetEscape.Launch(seed).Fill(f);
            }else{
                int i=index(Seeds.ALL,seed);
                if(i<0||mode<0||mode>4||mode==4&&(seed<1||seed>Seeds.EXCHANGE_COUNT))throw new IOException("seed");
                byte[] row=new byte[224];
                int bank=mode==4?7:model>0&&(mode==0||mode==2)?3+(model-1)*2+mode/2:min(2,mode);
                int offset=(bank*Seeds.ALL.length+i)*row.length;
                while(offset>0){int skipped=in.skipBytes(offset);if(skipped<=0){in.readByte();skipped=1;}offset-=skipped;}
                in.readFully(row);
                ByteBuffer b=ByteBuffer.wrap(row).order(ByteOrder.LITTLE_ENDIAN);
                for(double[] a:new double[][]{p,v,m})for(i=0;i<a.length;i++)a[i]=b.getDouble();
            }
        }
        if(light!=null)System.arraycopy(light,0,f.Lum,0,3);
        custom=parse(initial,f);
        if(!custom&&mode>=2&&seed>=9001&&seed<=9005)f.Preset(seed);else f.Init();
        if(seed==Seeds.RECOVERY)f.Path.Configure(Evolution.Natural);
        observe(0);
        degree=ground=min(580,max(100,pow(flux*1361*.7/4/(5.670374419e-8*.61),.25)));
        grid=new ClimateGrid(degree);
        sample();
        advance(start);
    }
    static double norm(double[] a,int k){return sqrt(a[k]*a[k]+a[k+1]*a[k+1]+a[k+2]*a[k+2]);}
    int speedLines(int star,float x,float y,float unit,double speed,float[] lines){
        float lastX=x,lastY=y-9*(float)tanh(speed-.8)*unit;
        int n=0;
        for(int k=0;k<plotCount;k++){
            int i=(plotHead+PLOT-1-k)%PLOT;
            double age=(time-speedTime[i])/(SAMPLE*DT);
            if(age<=0)continue;
            float u=x-(float)age*1.88f*unit,v=y-9*speedPlot[i*3+star]*unit;
            if(age>=99){
                float edge=x-99*1.88f*unit;
                if(lastX<=edge)break;
                v=lastY+(v-lastY)*(lastX-edge)/(lastX-u);
                u=edge;
            }
            lines[n++]=lastX;lines[n++]=lastY;lines[n++]=u;lines[n++]=v;
            if(age>=99)break;
            lastX=u;lastY=v;
        }
        return n;
    }
    void sample(){
        for(int i=0;i<12;i++)history[head*12+i]=(float)p[i];
        speedTime[plotHead]=time;
        for(int i=0;i<3;i++)speedPlot[plotHead*3+i]=(float)tanh(norm(v,i*3)-.8);
        plotHead=(plotHead+1)%PLOT;plotCount=min(PLOT,plotCount+1);
        head=(head+1)%CAP;count=min(CAP,count+1);
    }
    Chronicle book=new Chronicle();
    void inherit(Orbit old){
        counts.Inherit(old.counts);
        book=old.book;
    }
    boolean eco,custom;
    double sterile,passLeft;
    String state(){
        return exchangeDone?endReason(false):f.Consumed?"恒星吞噬":f.Dispersed?"完全解体":f.Active?"近距掠过":f.Collision?"恒星相撞":f.Escaped?"越过观测边界":f.Path.Ejected>=0?"三星瓦解 · "+HOST[f.Path.Ejected]+" 逃逸":f.Lost>.01*(f.M[3]+f.Lost)?"残余行星":"";
    }
    void crossing(int mask,String message){
        for(int i=0;i<4;i++)if((mask&(1<<i))!=0)note((i==3?"行星":HOST[i])+" · "+message);
    }
    void note(String s){book.Note(s,(int)(time/Flight.DAY)+" 日   ");}
    boolean waitForUser(boolean keep,boolean manual,boolean restartPlanet){return ended(keep)&&(manual||broken&&!restartPlanet);}
    boolean ended(boolean keep){return exchangeDone||gone||!keep&&life>=4;}
    SystemShot shot;
    boolean replay;
    void startReplay(int kind){
        if(kind==SystemShot.Contact){
            shot=f.Approach.Finish(f);f.Approach=null;
            return;
        }
        shot=new SystemShot(kind,kind==SystemShot.Planet?3:f.Path.Ejected,-1);
        double[] xyz=new double[12];
        for(int j=min(count,SystemShot.Capacity-1);j>0;j--){
            int k=(head-j+CAP)%CAP;
            for(int i=0;i<12;i++)xyz[i]=history[12*k+i];
            shot.Push(xyz);
        }
        shot.Finish(f);
    }
    void advance(double dt){advance(dt,true);}
    void advance(double dt,boolean keep){
        if(ended(keep)||f.Active)return;
        f.RecordContact=replay;
        left+=dt;
        while(left+1e-14>=DT&&!exchangeDone&&!gone&&!f.Active){
            left-=DT;
            double h=f.Step();time=f.Clock;
            if(h>0){observe(h);climate(h);}
            if(++steps%SAMPLE==0)sample();
            if(f.Active){debris=f.Cloud;left=0;counts.Hit(EventCounts.PASS);note(state());}
            else if(f.Collision||f.Escaped){gone=true;counts.Hit(f.Collision?EventCounts.CRASH:EventCounts.EXIT);note(state());}
            else{
                Evolution track=f.Path;
                if(track.Crossings!=0){counts.Hit(EventCounts.EXIT);crossing(track.Crossings,"飞出观测范围");}
                if(track.Reentries!=0)crossing(track.Reentries,"返回观测范围");
                if(track.NewlyEjected){gone=restartBreakup&&track.Policy==Evolution.Novel;note(state());}
            }
            if(exchange()&&!gone&&!f.Active)checkExchange();
            if(replay&&!f.Active){
                if(f.Collision)startReplay(SystemShot.Contact);
                else if(exchangeDone&&runaway.confirmed)startReplay(SystemShot.Planet);
                else if(f.Path.NewlyEjected)startReplay(SystemShot.Breakup);
            }
            if(!keep&&life>=4){left=0;break;}
        }
    }
    void encounter(double seconds){
        passLeft+=seconds;
        while(f.Active&&passLeft>=1./60){
            passLeft-=1./60;double old=time;
            f.Pass(1./60);time=f.Clock;debris=f.Cloud;
            if(time>old){observe(time-old);climate(time-old);}
        }
        if(f.Active)return;
        passLeft=0;
        if(f.Consumed||f.Dispersed){
            broken=gone=true;
            counts.Hit(f.Consumed?EventCounts.EAT:EventCounts.BREAK);
            if(life<4){life=f.Consumed?8:7;died=time;counts.Hit(EventCounts.DEATH);counts.Hit(f.Consumed?EventCounts.BURN:EventCounts.TORN);recordDeath();}
            if(!eco){eco=true;counts.Hit(EventCounts.ECO);}
            note(state());return;
        }
        if(f.Recaptured){counts.Hit(EventCounts.JOIN);note("碎片重聚");}
        if(f.LastFraction<.99){
            counts.Hit(EventCounts.PART);
            if(f.Core>.48)counts.Hit(EventCounts.REMNANT);
            air*=f.LastFraction*f.LastFraction;
            note("部分剥离 · 剩余 "+round(f.LastFraction*100)+"%");
        }else{counts.Hit(EventCounts.SAFE);note("完整幸存");}
        sample();
    }
    void recordDeath(){
        book.Finish(serial,seed,(died-born)/Flight.DAY,LIFE[life],activeTime/Flight.DAY);
        note("第 "+serial+" 号文明毁于"+LIFE[life]);
    }
    static boolean parse(String text,Flight f){
        if(text==null)return false;
        String[] values=text.trim().split("[,;\\s]+");if(values.length!=28)return false;
        Flight t=new Flight();
        try{
            for(int i=0;i<28;i++){
                int j=i/7,k=i%7;double v=Double.parseDouble(values[i]);
                if(!(abs(v)<=500))return false;
                if(k==0){
                    if(v<.08||v>10)return false;
                    t.M[j]=v*(j==3?Flight.EARTH:1);
                }else if(k<4)t.P[3*j+k-1]=v/Flight.AU;
                else t.V[3*j+k-4]=v*Flight.T/Flight.KM;
            }
        }catch(NumberFormatException e){return false;}
        t.Init();
        for(int i=0;i<3;i++)for(int j=i+1;j<4;j++)if(sqrt(t.Distance2(3*i,3*j))<=t.Radius[i]+t.Radius[j])return false;
        System.arraycopy(t.M,0,f.M,0,4);System.arraycopy(t.P,0,f.P,0,12);System.arraycopy(t.V,0,f.V,0,12);return true;
    }
    String elements(){
        StringBuilder s=new StringBuilder();
        for(int i=0;i<4;i++){
            if(i>0)s.append('\n');
            s.append(m[i]/(i==3?Flight.EARTH:1));
            for(int k=0;k<3;k++)s.append(" ").append(p[3*i+k]*Flight.AU);
            for(int k=0;k<3;k++)s.append(" ").append(v[3*i+k]*Flight.KM/Flight.T);
        }
        return s.toString();
    }
    void observe(double dt){
        double spin=2*PI*time/Flight.DAY+.42,ux=cos(.31)*cos(spin),uy=cos(.31)*sin(spin),uz=sin(.31);
        double yy=uy*cos(.38)-uz*sin(.38),zz=uz*cos(.38)+uy*sin(.38);
        double soft=0;
        double a=0,b=0,c=0,d=0,e=0,f=0;
        boolean wasTriple=triple,wasAligned=aligned;
        int before=still,visibleMask=0;
        flux=local=0;still=0;
        int best=0;
        for(int j=0;j<3;j++){
            int i=3*j;
            double x=p[i]-p[9],y=p[i+1]-p[10],z=p[i+2]-p[11];
            double len=r[j]=max(1e-9,sqrt(x*x+y*y+z*z)),q=len*len+soft,force=m[j]/(q*sqrt(q));
            grav[i]=force*x;grav[i+1]=force*y;grav[i+2]=force*z;
            g[j]=force*len;if(g[j]>g[best])best=j;
            double vx=v[i]-v[9],vy=v[i+1]-v[10],vz=v[i+2]-v[11];
            double radial=(x*vx+y*vy+z*vz)/len,sq=vx*vx+vy*vy+vz*vz;
            omega[j]=sqrt(max(0,sq-radial*radial))/len;
            bind[j]=1-.5*sq*sqrt(q)/(m[j]+m[3]);
            dir[i]=x/=len;dir[i+1]=y/=len;dir[i+2]=z/=len;
            double sine=max(-1,min(1,x*ux+y*yy+z*zz));
            alt[j]=asin(sine);span[j]=asin(min(1,this.f.Radius[j]/len));
            int mask=1<<j;
            boolean far=toDegrees(2*span[j])<((fly&mask)!=0?.155:.145);
            if(far)fly|=mask;else fly&=~mask;
            if(!far&&sine>0)visibleMask|=mask;
            slow[j]=far&&radial<-.12&&omega[j]<.075?slow[j]+dt:0;
            if(slow[j]>=.055)still|=mask;
            double light=this.f.Lum[j]*pow(m[j],3.5)/(Flight.AU*Flight.AU*max(this.f.Radius[j]*this.f.Radius[j],len*len));
            sunlight[i]=x*light;sunlight[i+1]=y*light;sunlight[i+2]=z*light;
            flux+=light;local+=light*max(0,sine);
            double t=m[j]/(len*len*len);
            a+=t*(3*x*x-1);b+=t*(3*y*y-1);c+=t*(3*z*z-1);
            d+=3*t*x*y;e+=3*t*x*z;f+=3*t*y*z;
        }
        double scale=sqrt((a*a+b*b+c*c+2*(d*d+e*e+f*f))/6);
        double det=a*b*c+2*d*e*f-a*f*f-b*e*e-c*d*d;
        tide=scale<1e-15?0:2*scale*cos(acos(max(-1,min(1,det/(2*scale*scale*scale))))/3)*pow(this.f.Radius[3],3)/m[3];
        spread=0;triple=visibleMask==7;
        for(int j=0;j<3;j++){
            if(alt[j]<=span[j])triple=false;
            for(int k=j+1;k<3;k++){
                double dot=0;for(int l=0;l<3;l++)dot+=dir[3*j+l]*dir[3*k+l];
                double sep=acos(max(-1,min(1,dot)));
                spread=max(spread,toDegrees(sep));
                if(sep<span[j]+span[k])triple=false;
                if(sep+min(span[j],span[k])<=max(span[j],span[k])){
                    int back=r[j]>r[k]?j:k;
                    if(span[back]<=span[back==j?k:j])visibleMask&=~(1<<back);
                }
            }
        }
        aligned=spread<=(aligned?7:6);
        visible=Integer.bitCount(visibleMask);
        counts.Sky(visible,local,Integer.bitCount(fly));
        if(triple&&!wasTriple&&time-tripleTime>Flight.DAY*.2){counts.Hit(EventCounts.TRIPLE);note("三日凌空");tripleTime=time;}
        if(aligned&&!wasAligned&&time-alignTime>.01){counts.Hit(EventCounts.ALIGN);note("三日连珠");alignTime=time;}
        if((still&~before)!=0)counts.Hit(EventCounts.STILL);
        if(!tidalWarning&&tide>=.25){counts.Hit(EventCounts.TIDE);note("强潮汐预警");tidalWarning=true;}
        if(tide<.15)tidalWarning=false;
        double other=0,px=0,py=0,pz=0;
        for(int j=0;j<3;j++)if(j!=best){
            other+=g[j];int i=j*3,k=best*3;
            double x=p[i]-p[k],y=p[i+1]-p[k+1],z=p[i+2]-p[k+2];
            double q=x*x+y*y+z*z+soft,h=m[j]/(q*sqrt(q));
            px+=grav[i]-x*h;py+=grav[i+1]-y*h;pz+=grav[i+2]-z*h;
        }
        double perturb=sqrt(px*px+py*py+pz*pz)/max(g[best],1e-12);
        boolean candidate=bind[best]>.06&&perturb<.48&&g[best]>1.35*other;
        if(host>=0){
            boolean held=host==best&&bind[host]>0&&perturb<.8&&g[host]>.9*other;
            lost=held?0:lost+dt;
            if(lost>=.065){
                counts.Hit(EventCounts.RELEASE);
                if(stable)counts.Hit(EventCounts.CHAOS);
                host=-1;stable=false;bound=travel=lost=0;
            }else if(held){
                bound+=dt;travel+=omega[host]*dt;
                if(!stable&&bound>=.35&&travel>=PI&&candidate){stable=true;counts.Hit(EventCounts.STABLE);}
            }
        }
        if(host>=0||!candidate){pending=-1;dwell=sweep=0;return;}
        if(pending!=best){pending=best;dwell=sweep=0;}
        dwell+=dt;sweep+=omega[best]*dt;
        if(dwell>=.16&&sweep>=.87){
            host=best;bound=dwell;travel=sweep;
            counts.Hit(EventCounts.CAPTURE);
            if(last>=0&&last!=host){transfers++;counts.Hit(EventCounts.TRANSFER);note("主星更替");}
            last=host;pending=-1;dwell=sweep=0;
        }
    }
    static double clamp(double v){return max(0,min(1,v));}
    void climate(double dt){
        double albedo=.30+.17*clamp((275-degree)/50),emiss=1-.39*air,heat=1361*(1-albedo);
        double flow=(ground-degree)*(6+8*air),factor=5.670374419e-8*emiss;
        degree=max(36,min(3500,degree+dt*(heat*flux*.25-factor*pow(degree,4))/1.85));
        ground=max(36,min(3500,ground+dt*(heat*local-factor*pow(ground,4)-flow)/3.1));
        double temp=temp(),surface=ground-273.15;
        double[] s=sunlight;
        grid.Orient(time,s[0],s[1],s[2],s[3],s[4],s[5],s[6],s[7],s[8]);
        if(steps%4==0||f.Cloud!=null)grid.Step(f.Cloud!=null?dt:4*dt,degree,air);
        double strip=max(0,tide-.14)*13+max(0,temp-215)*.003;
        air=clamp(air*exp(-strip*dt)+(strip==0&&temp<85?.022*dt:0));
        if(air<.32&&!thin){thin=true;counts.Hit(EventCounts.THIN);}
        if(air>.55&&thin){thin=false;counts.Hit(EventCounts.AIR);}
        society(dt);
    }
    void society(double dt){
        final double day=Flight.DAY,temp=temp();
        boolean warning=still!=0||(triple&&flux>1.48);
        boolean danger=warning||temp< -12||temp>48||air<=.38||tide>=.12||grid.Habitable<.20;
        boolean warm=stable&&!danger&&temp>=0&&temp<=40&&air>.50&&grid.Habitable>=.35;
        safe=warm?safe+dt:0;
        boolean barren=grid.Habitable<.001&&(temp>110||air<.10);
        sterile=barren?sterile+dt:max(0,sterile-dt*.35);
        if(!eco&&sterile*Flight.YEAR>=1){eco=true;counts.Hit(EventCounts.ECO);note("生态崩溃");}
        if(eco&&safe>=(life>=4?2.5:180*day)&&grid.Habitable>.40){
            eco=false;sterile=0;counts.Hit(EventCounts.GREEN);note("生态恢复");
        }
        if(life>=4){
            if(!eco&&time-died>=.96&&safe>=.82){
                serial++;note("文明重生");counts.Hit(EventCounts.REBIRTH);
                life=0;born=time;activeTime=0;water=1;damage=progress=stress=0;relief=30*day;shelter=false;
            }
            return;
        }
        stress=(!stable||danger||eco)?stress+dt:0;
        boolean urgent=warning||tide>=.20||air<.26||temp< -40||temp>70;
        if(!shelter&&(urgent||stress>=(danger?1:7)*day||water<1&&!warm)){
            shelter=true;counts.Hit(EventCounts.DRY);
        }
        if(shelter&&!eco&&safe>=30*day){shelter=false;counts.Hit(EventCounts.SOAK);}
        double old=water;
        water=clamp(water+dt/day*(shelter?(urgent?-2:-.5):.5));
        if(old>0&&water==0)counts.Hit(EventCounts.SLEEP);
        if(old<1&&water==1){soaks++;counts.Hit(EventCounts.AWAKE);}
        double coolest=grid.Min-273.15;
        damage=clamp(damage+dt/day*(max(0,coolest-200)/1000-(coolest<100?.05:0)));
        if(damage>=1){
            life=5;died=time;water=safe=0;closeSeconds=0;
            note("干仓焚毁");counts.Hit(EventCounts.DEATH);recordDeath();counts.Hit(EventCounts.HOT);return;
        }
        life=shelter?(water>0?1:2):(water<1?3:0);
        // Include maintenance and growth, excluding any part of the step spent soaking.
        if(life==0)activeTime+=max(0,dt-(1-old)*2*day);
        relief=life==0&&!eco&&warm?relief+dt:0;
        if(relief>=30*day&&safe>=60*day)progress+=dt*Flight.YEAR*grid.Habitable/125;
    }
    String lifeText(){return life==0&&(relief<30*Flight.DAY||safe<60*Flight.DAY)?"维持生存":LIFE[life];}
    boolean hit(int n){
        switch(n){
            case 0:return triple;case 1:return aligned;case 2:return still!=0;
            case 3:return transfers>0;case 4:return !stable&&counts.Current[EventCounts.STABLE]>0;
            case 5:return soaks>0;case 6:return air<.32;case 7:return broken;
            case 8:return life>=4;default:return serial>1;
        }
    }
}
