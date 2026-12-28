using System;

namespace Trisolar
{
    sealed partial class Universe
    {
        public const double PlanetRadius=ClimateGrid.R, Day=ClimateGrid.Day, Deg=180/Math.PI;
        public const string Stars="αβγ";
        public string LastRecord="",LastSky="";
        public double LastRecordTime,LastSkyTime=-10;
        public readonly double[] Range=new double[3],Altitude=new double[3],Azimuth=new double[3],Solar=new double[3],Apparent=new double[3],Angular=new double[3],Radial=new double[3],Binding=new double[3],Perturb=new double[3];
        public readonly bool[] Distant=new bool[3],Visible=new bool[3],Approach=new bool[3];
        readonly V[] direction=new V[3],gravity=new V[3];
        readonly double[] rad=new double[3],slow=new double[3];
        public int Host=-1,LastHost=-1,Captures,Transfers,StableCount,SunCount,FlyCount,FlyMask,StillMask,Warnings,Alignments,Triples;
        public bool Stable,Triple,Aligned,Shattered;
        public double Tide,Spread,SolarFlux,LocalFlux,Travel,BoundTime;
        public V Stretch;
        int pending=-1,prevFly=-1;
        double lost,dwell,sweep,skyTime=-1,alignmentTime=-1,flyTime=-1;
        bool tidalWarning;
        public string HostText {get{return Host<0?(Exchange?"主星交接中":"自由漂移"):Stars[Host]+(Stable?" 稳定环绕":" 暂时捕获");}}
        public string SkyText {get{
            if(Shattered||F.Active||Escape)return Status;
            if(Aligned)return "三日连珠";
            if(StillMask!=0)return "飞星不动 · "+Symbols(StillMask)+" 逼近";
            if(Triple)return "三日凌空";
            if(Tide>.2)return "强潮汐";
            string daytime=SunCount==0?(LocalFlux>0?"微光":"夜面"):SunCount==1?"单日当空":SunCount==2?"双日同天":"三日升落";
            return daytime+(FlyCount>0?"  ·  "+FlyCount+" 颗飞星":"");
        }}
        static string Symbols(int bits){
            string s="";for(int i=0;i<3;i++)if((bits&(1<<i))!=0)s+=Stars[i];return s;
        }
        void SkyEvent(string name){
            LastSky=name;LastSkyTime=Time;Record(name);
        }
        static double Clamp(double v,double a,double b){return Math.Max(a,Math.Min(b,v));}
        V Attract(V r,double m){
            double q=r.Sq;
            return r*(m/(q*Math.Sqrt(q)));
        }
        void Orbit(double dt)
        {
            int best=0;
            for(int j=1;j<3;j++)if(gravity[j].Sq>gravity[best].Sq)best=j;
            double other=0;
            for(int i=0;i<3;i++){
                V perturb=new V();
                for(int j=0;j<3;j++)if(i!=j)
                    perturb+=gravity[j]-Attract(P[j]-P[i],Mass[j]);
                Perturb[i]=perturb.Length/Math.Max(1e-12,gravity[i].Length);
                if(i!=best)other+=gravity[i].Length;
                V velocity=Speed[3]-Speed[i];
                // Minus specific two-body energy, normalized by the potential magnitude.
                Binding[i]=1-.5*velocity.Sq*Math.Sqrt(Range[i]*Range[i])/(Mass[i]+Mass[3]);
            }
            bool candidate=Binding[best]>.06 && Perturb[best]<.48 && gravity[best].Length>1.35*other;
            if(Host>=0){
                bool held=Host==best && Binding[Host]>0 && Perturb[Host]<.8 && gravity[Host].Length>other*.9;
                lost=held?0:lost+dt;
                if(lost>=.065){
                    Counts.Hit(EventCounts.RELEASE);
                    if(Stable)Counts.Hit(EventCounts.CHAOS);
                    Record("脱离 "+Stars[Host]+" 的束缚"+(Stable?"，进入乱纪元":""));
                    Host=-1;Stable=false;BoundTime=Travel=lost=0;
                }else if(held){
                    BoundTime+=dt;Travel+=Angular[Host]*dt;
                    if(!Stable && BoundTime>=.35 && Travel>=Math.PI && candidate){
                        Stable=true;StableCount++;Counts.Hit(EventCounts.STABLE);Record("持续环绕 "+Stars[Host]+"，进入恒纪元");
                    }
                }
            }
            if(Host>=0 || !candidate){pending=-1;dwell=sweep=0;return;}
            if(pending!=best){pending=best;dwell=sweep=0;}
            dwell+=dt;sweep+=Angular[best]*dt;
            if(dwell>=.16 && sweep>=.87){
                Host=best;BoundTime=dwell;Travel=sweep;Captures++;Counts.Hit(EventCounts.CAPTURE);
                if(LastHost>=0 && LastHost!=Host){Transfers++;Counts.Hit(EventCounts.TRANSFER);Record("主星更替  "+Stars[LastHost]+" → "+Stars[Host]+"，重新捕获");}
                else Record(Stars[Host]+" 暂时捕获行星");
                if(Exchange&&LastHost!=Host)lastChange=steps+1;
                LastHost=Host;pending=-1;dwell=sweep=0;
            }
        }

        // Largest principal stretching rate of the summed external tidal field.
        // Symmetric 3x3, trace zero. The radii used here are independent of sprite sizes.
        void TidalField()
        {
            double a=0,b=0,c=0,d=0,e=0,f=0;
            for(int i=0;i<3;i++){
                V n=direction[i];double q=Mass[i]/(Range[i]*Range[i]*Range[i]);
                a+=q*(3*n.X*n.X-1);b+=q*(3*n.Y*n.Y-1);c+=q*(3*n.Z*n.Z-1);
                d+=3*q*n.X*n.Y;e+=3*q*n.X*n.Z;f+=3*q*n.Y*n.Z;
            }
            double p=Math.Sqrt((a*a+b*b+c*c+2*(d*d+e*e+f*f))/6);
            if(p<1e-15){Tide=0;Stretch=new V(1,0);return;}
            double det=a*b*c+2*d*e*f-a*f*f-b*e*e-c*d*d;
            double top=2*p*Math.Cos(Math.Acos(Clamp(det/(2*p*p*p),-1,1))/3);
            Tide=top*F.Radius[3]*F.Radius[3]*F.Radius[3]/Mass[3];
            V x=new V(a-top,d,e),y=new V(d,b-top,f),z=new V(e,f,c-top);
            V r=V.Cross(x,y),s=V.Cross(x,z),t=V.Cross(y,z);
            if(s.Sq>r.Sq)r=s;if(t.Sq>r.Sq)r=t;
            Stretch=(r.Sq<1e-24?direction[0]:r.Unit);
            if(!tidalWarning && Tide>=.25){tidalWarning=true;Counts.Hit(EventCounts.TIDE);SkyEvent("强潮汐预警");}
            if(Tide<.15)tidalWarning=false;
        }
        void Observe(double dt)
        {
            double spin=2*Math.PI*Time/Day+.42;
            V up=new V(Math.Cos(.31),0,Math.Sin(.31)).Rz(spin).Rx(.38);
            V east=new V(0,1).Rz(spin).Rx(.38),north=V.Cross(up,east);
            int before=StillMask;
            FlyMask=StillMask=FlyCount=SunCount=0;SolarFlux=LocalFlux=0;
            for(int j=0;j<3;j++){
                V delta=P[j]-P[3],v=Speed[j]-Speed[3];double r=Range[j]=Math.Max(1e-9,delta.Length);
                V n=direction[j]=delta*(1/r);
                gravity[j]=Attract(delta,Mass[j]);
                Radial[j]=V.Dot(n,v);Angular[j]=V.Cross(n,v).Length/r;
                rad[j]=Math.Asin(Math.Min(1,F.Radius[j]/r));
                Apparent[j]=rad[j]*2*Deg;
                double sine=Clamp(V.Dot(n,up),-1,1);
                Altitude[j]=Math.Asin(sine)*Deg;Azimuth[j]=Math.Atan2(V.Dot(n,east),V.Dot(n,north));
                Distant[j]=Apparent[j]<(Distant[j]?.155:.145);
                if(Distant[j]){FlyCount++;FlyMask|=1<<j;}
                bool still=Distant[j]&&Radial[j]<-.12&&Angular[j]<.075;
                slow[j]=still?slow[j]+dt:0;Approach[j]=slow[j]>=.055;
                if(Approach[j])StillMask|=1<<j;
                Solar[j]=F.Lum[j]*Math.Pow(Mass[j],3.5)/(Flight.AU*Flight.AU*Math.Max(F.Radius[j]*F.Radius[j],r*r));
                SolarFlux+=Solar[j];LocalFlux+=Solar[j]*Math.Max(0,sine);
                Visible[j]=sine>0 && !Distant[j];
            }
            bool separate=true;Spread=0;
            for(int i=0;i<2;i++)for(int j=i+1;j<3;j++){
                double sep=Math.Acos(Clamp(V.Dot(direction[i],direction[j]),-1,1));
                Spread=Math.Max(Spread,sep*Deg);
                if(sep<rad[i]+rad[j])separate=false;
                if(sep+Math.Min(rad[i],rad[j])<=Math.Max(rad[i],rad[j])){
                    int back=Range[i]>Range[j]?i:j,near=back==i?j:i;
                    if(rad[back]<=rad[near])Visible[back]=false;
                }
            }
            for(int i=0;i<3;i++)if(Visible[i])SunCount++;
            Counts.Sky(SunCount,LocalFlux,FlyCount);
            bool aligned=Spread<=(Aligned?7:6);
            bool triple=SunCount==3 && separate;
            for(int j=0;j<3;j++)if(Altitude[j]<=Apparent[j]*.5)triple=false;
            if(triple&&!Triple&&Time-skyTime>Day*.2){Triples++;Counts.Hit(EventCounts.TRIPLE);skyTime=Time;SkyEvent("三日凌空 · 观测站同时见三日");}
            if(aligned&&!Aligned&&Time-alignmentTime>.01){Alignments++;Counts.Hit(EventCounts.ALIGN);alignmentTime=Time;SkyEvent("三日连珠 · 最大夹角 "+Spread.ToString("0.0")+"°");}
            Triple=triple; Aligned=aligned;
            if(FlyMask!=prevFly && FlyCount>=2 && Time-flyTime>.35){
                Record(FlyCount==3?"三颗飞星 · 警惕长寒":"两颗飞星 · "+Symbols(FlyMask)+(Stable?" 呈点状":" 或将进入恒纪元"));
                flyTime=Time;
            }
            prevFly=FlyMask;
            if((StillMask&~before)!=0){Warnings++;Counts.Hit(EventCounts.STILL);SkyEvent("飞星不动 · "+Symbols(StillMask)+" 近径向逼近");}
            Orbit(dt);TidalField();
        }
    }
}
