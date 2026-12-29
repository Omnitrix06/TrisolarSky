using System;
using System.Collections.Generic;

namespace Trisolar
{
    struct V
    {
        public double X,Y,Z;
        public V(double x,double y,double z=0){X=x;Y=y;Z=z;}
        public double Sq { get {return X*X+Y*Y+Z*Z;} }
        public double Length { get {return Math.Sqrt(Sq);} }
        public static V operator +(V a, V b){return new V(a.X+b.X,a.Y+b.Y,a.Z+b.Z);}
        public static V operator -(V a, V b){return new V(a.X-b.X,a.Y-b.Y,a.Z-b.Z);}
        public static V operator *(V a, double k){return new V(a.X*k,a.Y*k,a.Z*k);}
        public static double Dot(V a,V b){return a.X*b.X+a.Y*b.Y+a.Z*b.Z;}
        public static V Cross(V a,V b){return new V(a.Y*b.Z-a.Z*b.Y,a.Z*b.X-a.X*b.Z,a.X*b.Y-a.Y*b.X);}
        public V Unit {get{return this*(1/Math.Max(1e-15,Length));}}
        public V Rx(double t){double c=Math.Cos(t), s=Math.Sin(t);return new V(X,Y*c-Z*s,Y*s+Z*c);}
        public V Rz(double t){double c=Math.Cos(t), s=Math.Sin(t);return new V(X*c-Y*s,X*s+Y*c,Z);}
    }

    sealed partial class Universe
    {
        public const double Dt=Flight.DT, Rate=.213;
        const int Sample=8;
        public const int Capacity=2880;
        public const double HistorySeconds=Dt*Sample/Rate;
        public V[] P=new V[4], Speed=new V[4];
        public double[] Mass=new double[4];
        public readonly V[,] Track;
        internal readonly VelocityTrace Trace=new VelocityTrace();
        public int Head, Count, Seed, Mode, Civilization;
        public double Time, Temperature;
        public bool Dead, Escape;
        public int Age {get {return (int)(((Dead?died:Time)-born)*Flight.YEAR);}}
        public string Era {get {return Shattered?Status:Stable?"恒纪元":"乱纪元";}}
        public readonly Queue<string> Log = new Queue<string>();
        public readonly EventCounts Counts=new EventCounts();
        double left,born,died;
        int steps;
        void Record(string msg)
        {
            if(Log.Count>=96) Log.Dequeue();
            Log.Enqueue(Elapsed+"    "+msg);
            Book.Note(msg,Elapsed+"   ");LastRecord=msg; LastRecordTime=Time;
        }
        void SpawnPair(int a,int b,double radius,double phase,double tilt,double node,double ecc)
        {
            double ma=Mass[a], mb=Mass[b], m=ma+mb;
            V dr=new V(radius,0).Rz(phase).Rx(tilt).Rz(node);
            V dv=new V(0,Math.Sqrt(m*(1-ecc)/radius)).Rz(phase).Rx(tilt).Rz(node);
            P[b]=P[a]+dr*(ma/m); P[a]=P[a]-dr*(mb/m);
            Speed[b]=Speed[a]+dv*(ma/m); Speed[a]=Speed[a]-dv*(mb/m);
        }
        public Universe(int mode,int seed,double preroll=-1,int firstCivilization=1,Options settings=null,V[,] history=null)
        {
            // A replaced live system releases its trail ring. Only Count fresh samples are valid.
            Track=history??new V[4,Capacity];
            Mode=mode; Seed=seed;
            Random rand=new Random(seed);
            Func<double> rnd=()=>rand.NextDouble()*2-1;
            Mass[0]=1.12; Mass[1]=.84; Mass[2]=1.06; Mass[3]=Flight.EARTH;
            // Only ordinary live systems use the selected mass model. Demonstrations,
            // the equal-mass figure eight and the encounter series have fixed seeds.
            if(settings!=null&&settings.Mode!=3&&mode!=4&&mode!=1&&!(mode==2&&seed>=9001&&seed<=9005)){
                if(settings.MassModel==1)Mass[0]=Mass[1]=Mass[2]=1;
                if(settings.MassModel==2){
                    Mass[0]=1.0788;Mass[1]=.9092;Mass[2]=.1221;Mass[3]=1.07*Flight.EARTH;
                }
            }
            if(mode==0)
            {
                // Inclined binary and a second, independently inclined star-planet pair.
                double r=seed==1?0:rnd()*Math.PI;
                Mass[0]+=Mass[1]; Mass[2]+=Mass[3];
                SpawnPair(0,2,2.02, .1+r,.12,0,.055);
                Mass[0]-=Mass[1]; Mass[2]-=Mass[3];
                SpawnPair(0,1,.608,1.6+r*2,.44,1.15,.14);
                SpawnPair(2,3,.46,-.6-r*.7,Math.PI-.34,.8,.11);
            }
            else if(mode==4){if(seed<=ExchangeCount)StartExchange();}
            else if(mode==1)
            {
                // Equal-mass figure eight. The faint fourth body starts in a wider orbit.
                Mass[0]=Mass[1]=Mass[2]=1;
                P[0]=new V(.97000436,-.24308753); P[1]=P[0]*-1;
                Speed[0]=Speed[1]=new V(.466203685,.43236573);
                Speed[2]=Speed[0]*-2;
                double ph=seed==1?-.9:Math.PI*rnd();
                P[3]=new V(1.94,0).Rz(ph).Rx(.65);
                Speed[3]=new V(0,-Math.Sqrt(3/1.94)).Rz(ph).Rx(.65);
            }
            else
            {
                for(int i=0;i<3;i++)
                {
                    double a=i*2*Math.PI/3+.23;
                    P[i]=new V(1+rnd()*.23,0,rnd()*.27).Rz(a);
                    Speed[i]=new V(.32*rnd(), .69+.29*rnd(),rnd()*.23).Rz(a);
                }
                P[3]=new V(.15,-.39,.55);
                Speed[3]=new V(-.94,.17,rnd()*.4);
            }
            for(int j=0;j<4;j++){
                int k=j*3;F.M[j]=Mass[j];
                F.P[k]=P[j].X;F.P[k+1]=P[j].Y;F.P[k+2]=P[j].Z;
                F.V[k]=Speed[j].X;F.V[k+1]=Speed[j].Y;F.V[k+2]=Speed[j].Z;
            }
            if(mode==4&&seed>=FirstRandom)new PlanetEscape.Launch(seed).Fill(F);
            if(settings!=null){
                F.Lum[0]=settings.LightA;F.Lum[1]=settings.LightB;F.Lum[2]=settings.LightC;
                if(settings.Custom)Custom=Elements.Read(settings.Elements,F);
                ConfigureEvolution(settings);
            }
            if(!Custom&&mode==2&&seed>=9001&&seed<=9005)F.Preset(seed);else F.Init();
            if(Exchange&&seed>=FirstRandom){
                LaunchState=new double[24];
                Array.Copy(F.P,LaunchState,12);Array.Copy(F.V,0,LaunchState,12,12);
            }
            Sync();
            Civilization=firstCivilization;
            Observe(0);
            InitClimate();
            Record("第 "+Civilization+" 号文明诞生");
            SampleHistory();
            Advance(preroll>=0?preroll:mode==4?0:mode==2?1.8:mode==0?9.02:4.4);
        }
        public readonly Flight F=new Flight();
        bool restartBreakup=true;
        internal void ConfigureEvolution(Options o){
            restartBreakup=o.RestartBreakup;
            ConfigureExchange(o);
            F.Range=Clamp(o.EscapeAU,1,2000)/Flight.AU;
            F.Cage=Mode!=4&&o.Cage&&o.EvolutionMode==Evolution.Loop;
            F.Path.Configure(o.EvolutionMode);
            if(F.Escaped&&o.EvolutionMode!=Evolution.Loop)Escape=F.Escaped=false;
            if(F.Path.Ejected>=0&&!F.Collision&&!Shattered&&!F.Escaped)Escape=restartBreakup&&o.EvolutionMode==Evolution.Novel;
        }
        void Crossing(int mask,string message){
            for(int i=0;i<4;i++)if((mask&(1<<i))!=0)
                SkyEvent((i==3?"行星":Stars[i].ToString())+" · "+message);
        }
        public Chronicle Book=new Chronicle();
        public bool BioLost,Custom;
        public string Elapsed {get{return Years<1?(Time/Flight.DAY).ToString("F2")+" 日":YearText+" 年";}}
        internal string DisplayTime(bool en,bool grouped){
            return !en&&Years<1?Elapsed:YearFormat.Years(Years,en,grouped);
        }
        internal string DisplayAge(bool grouped){return Days<365?AgeText:YearFormat.Years(Days/365.25,false,grouped);}
        public double Years { get{return Time*Flight.YEAR;} }
        public string YearText {get{return Years.ToString("F2");}}
        public double Days { get{return ((Dead?died:Time)-born)/Flight.DAY;} }
        public string AgeText {get{return Days<365?Days.ToString("F1")+" 日":(Days/365.25).ToString("F2")+" 年";}}
        public string Status {get{return ExchangeDone?ExchangeReason(false):F.Consumed?"恒星吞噬":F.Dispersed?"完全解体":F.Active?"近距掠过":F.Collision?"恒星相撞":F.Escaped?"越过观测边界":F.Path.Ejected>=0?"三星瓦解 · "+Stars[F.Path.Ejected]+" 逃逸":F.Lost>.01*(F.M[3]+F.Lost)?"残余行星":"";}}
        void Sync(){
            Time=F.Clock;
            for(int i=0;i<4;i++){
                int k=i*3;
                P[i]=new V(F.P[k],F.P[k+1],F.P[k+2]);Speed[i]=new V(F.V[k],F.V[k+1],F.V[k+2]);Mass[i]=F.M[i];
            }
        }
        public double Energy(){return F.Energy();}
        void SampleHistory(){
            for(int i=0;i<4;i++)Track[i,Head]=P[i];
            if(steps%VelocityTrace.Stride==0)Trace.Record(Time,Speed);
            Head=(Head+1)%Capacity;Count=Math.Min(Capacity,Count+1);
        }
        internal bool Ended(Options o){return ExchangeDone||Escape||Dead&&!o.ContinueAfterDeath;}
        internal bool WaitingForUser(Options o){return Ended(o)&&(o.Manual||Shattered&&!o.RestartPlanet);}
        internal string EndReason(bool en){
            if(Shattered)return en?(F.Consumed?"Planet swallowed":"Planet disrupted"):Status;
            if(F.Collision)return en?"Stellar collision":"恒星相撞";
            if(F.Escaped)return en?"Observation boundary":"越过观测边界";
            if(Escape&&F.Path.Ejected>=0)return en?"Triple disrupted":"三星瓦解";
            if(ExchangeDone)return ExchangeReason(en);
            return en?"Civilization lost":"文明毁灭";
        }
        internal string PreviousEnd;
        internal double NoticeSeconds;
        internal SystemShot Shot;
        internal void StartReplay(int kind){
            if(kind==SystemShot.Contact){
                Shot=F.Approach.Finish(F);F.Approach=null;
                return;
            }
            var shot=new SystemShot(kind,kind==SystemShot.Planet?3:F.Path.Ejected,-1);
            var xyz=new double[12];
            // Downsample the existing trail, independent of the visible tail length.
            const int stride=48/Sample;
            int n=Math.Min((Count-1)/stride,SystemShot.Capacity-2);
            for(int j=n;j>=0;j--){
                int index=(Head-1-j*stride+Capacity)%Capacity;
                for(int k=0;k<4;k++){
                    V v=Track[k,index];
                    xyz[3*k]=v.X;xyz[3*k+1]=v.Y;xyz[3*k+2]=v.Z;
                }
                shot.Push(xyz);
            }
            Shot=shot.Finish(F);
        }
        internal void PreviewSystem(int kind){
            Shot=SystemShot.Demo(F,kind);Sync();
        }
        public void Advance(double dt,bool stopAtDeath=false,bool replay=false){
            if(ExchangeDone||Escape||F.Active||stopAtDeath&&Dead)return;
            F.RecordContact=replay;
            left+=dt;
            while(left+1e-14>=Dt&&!ExchangeDone&&!Escape&&!F.Active){
                left-=Dt;
                double h=F.Step();Sync();
                if(h>0){Observe(h);Climate(h);}
                if(++steps%Sample==0)SampleHistory();
                if(F.Active){
                    left=0;Counts.Hit(EventCounts.PASS);SkyEvent("近距掠过 · 开始跟踪行星形变");
                }else if(F.Collision||F.Escaped){
                    Escape=true;Counts.Hit(F.Collision?EventCounts.CRASH:EventCounts.EXIT);Record(Status);
                }else{
                    var track=F.Path;
                    if(track.Crossings!=0){Counts.Hit(EventCounts.EXIT);Crossing(track.Crossings,"飞出观测范围");}
                    if(track.Reentries!=0)Crossing(track.Reentries,"返回观测范围");
                    if(track.NewlyEjected){Escape=restartBreakup&&track.Policy==Evolution.Novel;SkyEvent(Status);}
                }
                if(Exchange&&!Escape&&!F.Active)CheckExchange();
                if(replay&&!F.Active){
                    if(F.Collision)StartReplay(SystemShot.Contact);
                    else if(ExchangeDone&&runaway.confirmed)StartReplay(SystemShot.Planet);
                    else if(F.Path.NewlyEjected)StartReplay(SystemShot.Breakup);
                }
                if(stopAtDeath&&Dead){left=0;break;}
            }
        }
        double passLeft;
        public void Encounter(double seconds){
            passLeft+=seconds;
            while(F.Active&&passLeft>=(F.Pipeline?.5:1.0)/60){
                double old=Time;
                if(!F.Pass(1.0/60))break;
                passLeft-=1.0/60;
                Sync();PassFrame(old);
            }
            if(!F.Active)passLeft=0;
        }
        void PassFrame(double old){
            if(Time>old){Observe(Time-old);Climate(Time-old);}
            if(F.Active)return;
            if(F.Consumed||F.Dispersed){
                Shattered=Escape=true;
                Counts.Hit(F.Consumed?EventCounts.EAT:EventCounts.BREAK);
                if(!Dead)Destroy(F.Consumed?EventCounts.BURN:EventCounts.TORN);
                if(!BioLost){BioLost=true;Counts.Hit(EventCounts.ECO);}
                SkyEvent(Status+" · 结束观测");return;
            }
            if(F.Recaptured){Counts.Hit(EventCounts.JOIN);Record("碎片重新聚合");}
            if(F.LastFraction<.99){
                Counts.Hit(EventCounts.PART);
                if(F.Core>.48){Counts.Hit(EventCounts.REMNANT);Record("残留富铁核心");}
                Air*=F.LastFraction*F.LastFraction;
                SkyEvent("部分剥离 · 主体保留 "+F.LastFraction.ToString("P1"));
            }else{Counts.Hit(EventCounts.SAFE);SkyEvent("掠过后主体完整");}
            SampleHistory();
        }
    }
}
