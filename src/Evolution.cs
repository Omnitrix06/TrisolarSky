using System;

namespace Trisolar {
sealed partial class Evolution {
    // Range is an observing sphere. A breakup requires a bound inner pair
    // and a distant, persistently outgoing star with excess orbital energy.
    public const int Novel=0,Natural=1,Loop=2;
    public int Policy=Loop,Outside,Departures,Returns,Ejected=-1;
    public bool NewlyEjected;
    int candidate=-1;
    double since,startDistance;
    public void Configure(int mode){
        if(Policy!=mode&&(mode==Loop||Policy==Loop)){candidate=-1;Outside=0;}
        Policy=mode;
    }
    public int Crossings,Reentries;
    public void Observe(Flight f){
        Crossings=Reentries=0;NewlyEjected=false;
        if(Policy==Loop){Ejected=-1;return;}
        int mask=0;
        for(int i=0;i<4;i++){
            int k=3*i;
            if(f.P[k]*f.P[k]+f.P[k+1]*f.P[k+1]+f.P[k+2]*f.P[k+2]>f.Range*f.Range)mask|=1<<i;
        }
        Crossings=mask&~Outside;Reentries=Outside&~mask;Outside=mask;
        if(Crossings!=0)Departures++;
        if(Reentries!=0)Returns++;
        if(Ejected>=0||f.Substeps%32!=0)return;
        for(int i=0;i<3;i++){
            int a=(i+1)%3,b=(i+2)%3;
            double m=f.M[a]+f.M[b],w=f.M[a]/m;
            double pair=Math.Sqrt(f.Distance2(3*a,3*b)),vv=0,rr=0,rv=0,speed=0;
            for(int axis=0;axis<3;axis++){
                int j=3*a+axis,k=3*b+axis,n=3*i+axis;
                double dv=f.V[j]-f.V[k],r=f.P[n]-f.P[k]-w*(f.P[j]-f.P[k]),v=f.V[n]-f.V[k]-w*dv;
                vv+=dv*dv;rr+=r*r;rv+=r*v;speed+=v*v;
            }
            double inverseAxis=2/pair-vv/m;
            if(inverseAxis<=0||rv<=0)continue;
            double d=Math.Sqrt(rr);
            if(d<8||d<6*pair||d*inverseAxis<8||speed*d<=2.1*(m+f.M[i]))continue;
            if(candidate!=i){candidate=i;since=f.Clock;startDistance=d;}
            // Two simulated years and 20% more separation, not just one positive sample.
            if((f.Clock-since)*Flight.YEAR>=2&&d>=1.2*startDistance){Ejected=i;NewlyEjected=true;}
            return;
        }
        candidate=-1;
    }

    // A smooth centre biased toward the inner stars, used only for projection.
    public readonly double[] Centre=new double[3];
    public double Frame(Flight f,double minimum){
        double a=f.Distance2(3,6)+.01,b=f.Distance2(0,6)+.01,c=f.Distance2(0,3)+.01;
        double span=Math.Sqrt(Math.Max(a,Math.Max(b,c)));
        double blend=Math.Max(0,Math.Min(1,(span-3)/3));
        blend*=blend*(3-2*blend);
        a=1/(a*a);b=1/(b*b);c=1/(c*c);
        double unit=.5*blend/(a+b+c);
        for(int k=0;k<3;k++)Centre[k]=unit*((b+c)*f.P[k]+(a+c)*f.P[k+3]+(a+b)*f.P[k+6]);
        double r=minimum;
        for(int i=0;i<12;i+=3){
            double x=f.P[i]-Centre[0],y=f.P[i+1]-Centre[1],z=f.P[i+2]-Centre[2];
            r=Math.Max(r,Math.Sqrt(x*x+y*y+z*z));
        }
        // Keep the image scale bounded even on a long escape.
        double extra=Math.Max(0,r-minimum);
        return minimum+extra/(1+extra/1.12);
    }
}

// Screen-space bounds in viewport fractions. Keep a soft margin while moving,
// and enforce the smaller hard margin even after a dropped frame or fast flyby.
sealed class AutoFrame {
    public const int CenteredZoom=3;
    double left,right,top,bottom,stamp;
    public double X,Y,Scale=1;
    public void Begin(){
        left=top=double.MaxValue;right=bottom=-double.MaxValue;
    }
    public void Add(double x,double y){
        left=Math.Min(left,x);right=Math.Max(right,x);
        top=Math.Min(top,y);bottom=Math.Max(bottom,y);
    }
    static double Clamp(double x,double lo,double hi){return Math.Max(lo,Math.Min(x,hi));}
    public void Reset(){stamp=0;X=Y=0;Scale=1;}
    public void Fit(double time,double cx,double cy,bool centered=false){
        if(right<left){Reset();return;}
        double dt=stamp==0?10:Clamp(time-stamp,0,.25);stamp=time;
        // With a pinned origin each edge must accommodate its farthest projected body.
        double w=Math.Max(1e-9,centered?2*Math.Max(right,-left):right-left);
        double h=Math.Max(1e-9,centered?2*Math.Max(bottom,-top):bottom-top);
        if(centered)X=Y=0;
        double target=Math.Min(1,Math.Min(.82/w,.76/h));
        if(target==1&&Scale==1&&X==0&&Y==0&&left+cx>=.09&&right+cx<=.91&&top+cy>=.12&&bottom+cy<=.88)return;
        Scale+=(target-Scale)*(1-Math.Exp(-dt*(target<Scale?8:1.35)));
        Scale=Math.Min(Scale,Math.Min(.92/w,.88/h));
        if(1-Scale<1e-7)Scale=1;
        if(centered)return;
        X=Pan(X,dt,cx,left,right,.09,.04);
        Y=Pan(Y,dt,cy,top,bottom,.12,.06);
    }
    double Pan(double shift,double dt,double anchor,double lo,double hi,double pad,double edge){
        double a=pad-anchor-lo*Scale,b=1-pad-anchor-hi*Scale;
        double goal=a>b?(a+b)*.5:Clamp(0,a,b);
        shift+=(goal-shift)*(1-Math.Exp(-dt*(Math.Abs(goal)>Math.Abs(shift)?8:1.8)));
        return Clamp(Math.Abs(shift)<1e-7?0:shift,a+edge-pad,b+pad-edge);
    }
}
}
