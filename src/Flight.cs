using System;
using System.Threading;
namespace Trisolar {
sealed partial class Flight {
    // G=1, 2.5 AU, solar masses, 19.85 million seconds per time unit.
    public const double AU=2.5,KM=149597870.7*AU,EARTH=3.00349e-6,SUN=695700/KM,
        T=19853739.2643, YEAR=T/31557600,DAY=86400/T,DT=1.0/1200, W=1.3512071919596578,B=1-2*W;
    public readonly double[] P=new double[12],V=new double[12],M=new double[4],Lum={1,1,1},Radius=new double[4];
    public double Range=4.30,Initial,Error,Clock,Core=.32,Lost,Crust=.02,Spin=1,LastFraction=1;
    public int Star=-1,Substeps;
    public readonly Evolution Path=new Evolution();
    public bool Cage,Collision,Escaped,Consumed,Dispersed,Recaptured,Inside,Active;
    public Particles Cloud;
    public SystemShot Approach;
    public bool RecordContact;
    internal bool Pipeline;
    Particles next;
    volatile bool ready;
    WaitCallback compute;
    void QueuePass(){
        ready=false;
        if(compute==null)compute=delegate{
            next.Advance(1.0/60);
            ready=true;
        };
        if(!ThreadPool.QueueUserWorkItem(compute))compute(null);
    }
    public static double Stellar(double m){return SUN*Math.Pow(m,.8);}
    public static double Rocky(double m){return (6371/KM)*Math.Pow(m/EARTH,.27);}
    public double Roche(int i){return 2.44*Radius[3]*Math.Pow(M[i]/M[3],1.0/3);}
    public double Distance2(int i,int j){
        double x=P[i]-P[j],y=P[i+1]-P[j+1],z=P[i+2]-P[j+2];
        return x*x+y*y+z*z;
    }
    public void Flyby(double mass,double peri){
        M[0]=mass;M[1]=.7;M[2]=.85;M[3]=EARTH;
        for(int k=0;k<12;k++)P[k]=V[k]=0;
        P[3]=1.3;P[7]=1.45;V[4]=.5;V[6]=-.55;
        double r=.009,q=peri*Rocky(M[3])*Math.Pow(mass/M[3],1.0/3),mu=mass+M[3];
        P[9]=r;V[10]=Math.Sqrt(2*mu*q)/r;V[9]=-Math.Sqrt(2*mu/r-V[10]*V[10]);
    }
    public void Preset(int id){
        if(id==9001)Flyby(.1,1);
        if(id==9002)Flyby(1,1.2);
        if(id==9003)Flyby(.2,1.8);
        if(id==9004)Flyby(.6,.18);
        if(id==9005){Flyby(1,.8);P[9]=.035;V[9]=0;V[10]=Math.Sqrt((1+EARTH)/P[9]);}
        Init();
        if(id==9004){Radius[0]=.012*SUN;Lum[0]=.002/Math.Pow(.6,3.5);}
    }
    public void Init(){
        double total=M[0]+M[1]+M[2]+M[3];
        for(int k=0;k<3;k++){
            double x=0,v=0;
            for(int j=0;j<4;j++){x+=M[j]*P[j*3+k];v+=M[j]*V[j*3+k];}
            for(int i=k;i<12;i+=3){P[i]-=x/total;V[i]-=v/total;}
            Radius[k]=Stellar(M[k]);
        }
        Radius[3]=Rocky(M[3]);Initial=Energy();
    }
    public double Energy(){
        double sum=0;
        for(int i=0;i<12;i+=3){
            for(int k=i;k<i+3;k++)sum+=.5*M[i/3]*V[k]*V[k];
            for(int j=i+3;j<12;j+=3)sum-=M[i/3]*M[j/3]/Math.Sqrt(Math.Max(1e-30,Distance2(i,j)));
        }
        return sum;
    }
    // Newtonian force outside a finite star, linear inside. A collision stops
    // point integration before a body can pass through the stellar surface.
    void Kick(double h){
        for(int i=0;i<9;i+=3)for(int j=i+3;j<12;j+=3){
            double a=Radius[i/3]+Radius[j/3],q=Math.Max(Distance2(i,j),a*a);
            double f=h/(q*Math.Sqrt(q));
            for(int k=0;k<3;k++){
                double dv=(P[j+k]-P[i+k])*f;
                V[i+k]+=dv*M[j/3];V[j+k]-=dv*M[i/3];
            }
        }
    }
    void Drift(double h){for(int i=0;i<12;i++)P[i]+=V[i]*h;}
    public double Step(){
        double elapsed=0;
        while(elapsed<DT){
            double h=DT-elapsed;
            for(int i=0;i<9;i+=3)for(int j=i+3;j<12;j+=3){
                double d2=Distance2(i,j),r=Math.Sqrt(d2);
                if(j!=9){
                    double contact=Radius[i/3]+Radius[j/3];
                    if(RecordContact&&r<=3.5*contact){
                        // Resolve the last approach at the actual adaptive steps. A third
                        // close star cannot replace this pair unless it hits first.
                        if(Approach==null||r<=contact&&(Approach.A!=i/3||Approach.B!=j/3))
                            Approach=new SystemShot(SystemShot.Contact,i/3,j/3);
                        if(Approach.A==i/3&&Approach.B==j/3)Approach.Push(P);
                    }else if(Approach!=null&&Approach.A==i/3&&Approach.B==j/3)Approach=null;
                    if(r<=contact){Collision=true;return elapsed;}
                }
                if(r>.18)continue;
                double v2=0,rv=0;
                for(int k=0;k<3;k++){
                    double dv=V[j+k]-V[i+k];v2+=dv*dv;rv+=dv*(P[j+k]-P[i+k]);
                }
                if(j==9&&r<=Math.Max(Roche(i/3)*1.85,Radius[i/3]*1.6)&&(!Inside||rv<0)){
                    Star=i/3;Active=Inside=true;
                    Cloud=new Particles(this);
                    if(Pipeline){
                        next=Cloud;
                        Cloud=new Particles(next);
                        QueuePass();
                    }
                    return elapsed;
                }
                h=Math.Min(h,.035*r/Math.Sqrt(v2+(M[i/3]+M[j/3])/r));
            }
            Kick(.5*W*h);Drift(W*h);Kick(.5*(W+B)*h);Drift(B*h);
            Kick(.5*(B+W)*h);Drift(W*h);Kick(.5*W*h);
            elapsed+=h;Clock+=h;Substeps++;
        }
        if(Inside&&Star>=0&&Distance2(3*Star,9)>4*Roche(Star)*Roche(Star))Inside=false;
        Path.Observe(this);
        if(Path.Policy==Evolution.Loop)for(int i=0;i<12;i+=3){
            double r2=P[i]*P[i]+P[i+1]*P[i+1]+P[i+2]*P[i+2];
            if(r2<=Range*Range)continue;
            if(!Cage){Escaped=true;break;}
            double rv=0;for(int k=i;k<i+3;k++)rv+=P[k]*V[k];
            if(rv>0)for(int k=i;k<i+3;k++)V[k]-=2*P[k]*rv/r2;
        }
        if(Substeps%32==0)Error=Math.Abs(Energy()-Initial)/Math.Max(1e-12,Math.Abs(Initial));
        return elapsed;
    }
    public bool Pass(double seconds){
        if(!Active)return false;
        Particles c=Cloud;double prior=c.Time;
        if(next==null)c.Advance(seconds);
        else {
            if(!ready)return false;
            c.Publish(next);
            if(c.Done)next=null;else QueuePass();
        }
        Clock+=c.Time-prior;
        for(int i=0;i<9;i++){P[i]=c.P[i];V[i]=c.V[i];}
        for(int k=0;k<3;k++){P[9+k]=c.Centre[k];V[9+k]=c.Velocity[k];}
        if(!c.Done)return true;
        Active=false;Recaptured=c.Rejoined;
        LastFraction=c.Bound;
        Consumed=c.Swallowed;
        Dispersed=!Consumed&&c.Bound<.05;
        if(Consumed||Dispersed)return true;
        for(int k=0;k<3;k++){P[9+k]=c.Body[k];V[9+k]=c.Motion[k];}
        Lost+=M[3]*(1-c.Bound);M[3]*=c.Bound;
        Core=c.Core;Crust=c.Crust;
        Radius[3]=c.R*Math.Pow(c.Volume,1.0/3);
        Cloud=null;Initial=Energy();Error=0;return true;
    }
}
}
