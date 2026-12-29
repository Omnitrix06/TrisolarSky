using System;
namespace Trisolar {
// A bounded replay of integrator samples. Positions are transformed once into a
// fixed orthographic plane. The projection never feeds back into the orbit.
sealed class SystemShot {
    public const int Planet=1,Contact=2,Breakup=3,Capacity=128;
    public readonly int Kind,A,B,Mask;
    public double Seconds,Span,Distance,Speed;
    public int Count;
    int head;
    readonly double[] data=new double[Capacity*12];
    public SystemShot(int kind,int a,int b){
        Kind=kind;A=a;B=b;
        Mask=kind==Contact?(1<<a)|(1<<b):kind==Planet?15:7;
    }
    public void Push(double[] xyz){
        int k=12*head;
        for(int i=0;i<12;i++)data[k+i]=xyz[i];
        head=(head+1)%Capacity;Count=Math.Min(Count+1,Capacity);
    }
    // The reference is the other star, the bound pair or the three stars.
    double Centre(Flight f,double[] p,int k){
        if(Kind==Contact)return p[k+3*B];
        double v=0,m=0;
        for(int i=0;i<3;i++)if(i!=A){v+=p[k+3*i]*f.M[i];m+=f.M[i];}
        return v/m;
    }
    int Offset(int frame){return ((head-Count+frame+Capacity)%Capacity)*12;}
    public SystemShot Finish(Flight f){
        if(Kind!=Contact||Count==0)Push(f.P);
        double[] axis=new double[3],up=new double[3];
        double rr=0,vv=0,rv=0;
        for(int j=0;j<3;j++){
            double x=f.P[3*A+j]-Centre(f,f.P,j),v=f.V[3*A+j]-Centre(f,f.V,j);
            axis[j]=x;up[j]=v;rr+=x*x;vv+=v*v;rv+=x*v;
        }
        Distance=Math.Sqrt(rr)*Flight.AU;
        Speed=(Kind==Contact?Math.Sqrt(vv):rv/Math.Sqrt(Math.Max(rr,1e-30)))*Flight.KM/Flight.T;
        if(rr<1e-24){axis[0]=1;axis[1]=axis[2]=0;rr=1;rv=up[0];}
        double h=0;
        for(int j=0;j<3;j++){
            axis[j]/=Math.Sqrt(rr);up[j]-=axis[j]*rv/Math.Sqrt(rr);h+=up[j]*up[j];
        }
        if(h<1e-18){
            int k=Math.Abs(axis[0])<.85?0:1;
            h=1-axis[k]*axis[k];
            for(int j=0;j<3;j++)up[j]=(k==j?1:0)-axis[k]*axis[j];
        }
        for(int j=0;j<3;j++)up[j]/=Math.Sqrt(h);
        double lo=1e30,hi=-lo,top=lo,bottom=hi;
        double[] origin=new double[3];
        for(int n=0;n<Count;n++){
            int k=Offset(n);
            for(int j=0;j<3;j++){
                double c=Centre(f,data,k+j);
                origin[j]=Kind==Contact?c+(data[k+3*A+j]-c)*f.M[A]/(f.M[A]+f.M[B]):c;
            }
            for(int i=0;i<4;i++)if((Mask&(1<<i))!=0){
                int p=k+3*i;
                double x=0,y=0;
                for(int j=0;j<3;j++){
                    double d=data[p+j]-origin[j];x+=axis[j]*d;y+=up[j]*d;
                }
                // Same small inclination for the entire clip.
                double u=.96*x+.28*y,v=-.28*x+.96*y;
                data[p]=u;data[p+1]=v;
                double r=Kind==Contact?f.Radius[i]:0;
                lo=Math.Min(lo,u-r);hi=Math.Max(hi,u+r);
                top=Math.Min(top,v-r);bottom=Math.Max(bottom,v+r);
            }
        }
        Span=Math.Max(1e-12,Math.Max((hi-lo)*.5,(bottom-top)*.66));
        for(int n=0;n<Count;n++)for(int i=0;i<4;i++){
            int p=Offset(n)+3*i;
            data[p]=(data[p]-(hi+lo)*.5)/Span;
            data[p+1]=(data[p+1]-(top+bottom)*.5)/Span;
        }
        return this;
    }
    public double Cursor(){return Math.Max(0,Math.Min(1,(Seconds-.35)/4.65))*(Count-1);}
    public double At(double frame,int i,int axis){
        int n=(int)frame,j=3*i+axis;
        double v=data[Offset(n)+j];
        return n+1>=Count?v:v+(frame-n)*(data[Offset(n+1)+j]-v);
    }
    public float Opacity(){return (float)Math.Max(0,Math.Min(1,Math.Min(Seconds/.45,(6-Seconds)/.55)));}
    // Independent initial conditions for the preview buttons. The live detectors
    // decide when to stop. No impact or departure is synthesized by the renderer.
    public static SystemShot Demo(Flight f,int kind){
        for(int i=0;i<12;i++)f.P[i]=f.V[i]=0;
        f.M[0]=f.M[1]=f.M[2]=1;f.M[3]=Flight.EARTH;
        f.P[0]=-.34;f.P[3]=.34;f.V[1]=-.86;f.V[4]=.86;
        f.P[6]=kind==Breakup?9:1.7;f.V[6]=kind==Breakup?1.35:0;f.V[7]=.98;
        f.P[9]=kind==Planet?9:-2;f.V[9]=kind==Planet?1.55:0;f.V[10]=-.85;
        if(kind==Contact){
            f.M[1]=.78;f.P[0]=-.012;f.P[3]=.012;
            f.V[0]=4;f.V[3]=-4;f.V[1]=-1.75;f.V[4]=1.75;
        }
        f.RecordContact=true;f.Init();f.Path.Configure(Evolution.Novel);
        PlanetEscape test=new PlanetEscape();
        SystemShot shot=new SystemShot(kind,kind==Planet?3:2,-1);
        for(int n=0;n<9000;n++){
            if(n%48==0)shot.Push(f.P);
            f.Step();
            if(f.Collision)return f.Approach.Finish(f);
            if(kind==Planet&&(n&15)==15)test.Observe(f);
            if(test.confirmed||f.Path.NewlyEjected)return shot.Finish(f);
            if(f.Active)break;
        }
        return null;
    }
}
}
