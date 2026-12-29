using System;
namespace Trisolar {
sealed class PlanetEscape {
    // Seeds 1..8 are the original examples. New systems sample the full
    // distribution once, without running or selecting a future trajectory.
    internal sealed class Launch {
        long state;
        public Launch(int seed){state=seed;}
        double Draw(){
            state=state*48271L%2147483647L;
            return state/2147483647.0;
        }
        public void Fill(Flight f){
            double phase=2*Math.PI*Draw();
            for(int i=0;i<9;i+=3){
                int j=i/3;
                f.M[j]=1;
                double a=phase+2*Math.PI*j/3+(Draw()-.5)*.4;
                double r=.55+.75*Draw(),c=Math.Cos(a),s=Math.Sin(a);
                f.P[i]=r*c;f.P[i+1]=r*s;f.P[i+2]=(Draw()-.5)*.48;
                double u=(Draw()-.5)*.76,v=.36+.69*Draw();
                f.V[i]=u*c-v*s;f.V[i+1]=u*s+v*c;f.V[i+2]=(Draw()-.5)*.45;
            }
            int home=3*(int)(3*Draw());
            double d=.24+.32*Draw(),speed=Math.Sqrt(1/d)*(.89+Draw()*.42);
            double angle=2*Math.PI*Draw(),tilt=(Draw()-.5)*1.7;
            double x=Math.Cos(angle),y=Math.Sin(angle),radial=(Draw()-.5)*.6;
            f.M[3]=Flight.EARTH;
            f.P[9]=f.P[home]+d*x;f.P[10]=f.P[home+1]+d*y;f.P[11]=f.P[home+2];
            double tangential=speed*Math.Cos(tilt);
            f.V[9]=f.V[home]+radial*x-tangential*y;
            f.V[10]=f.V[home+1]+radial*y+tangential*x;
            f.V[11]=f.V[home+2]+speed*Math.Sin(tilt);
        }
    }

    // Sample in the moving stellar barycentric frame. Multi-body energy is
    // time-dependent. Require sustained outward motion well beyond all stars.
    public double since=-1,start;
    public bool confirmed;
    public void Reset(){since=-1;start=0;confirmed=false;}
    public void Observe(Flight f){
        double distance=Outbound(f);
        if(distance<=0){Reset();return;}
        if(since<0){since=f.Clock;start=distance;return;}
        confirmed=(f.Clock-since)*Flight.YEAR>=3&&distance-start>=Math.Min(start*.10,5/Flight.AU);
    }
    static double Outbound(Flight f){
        double m=f.M[0]+f.M[1]+f.M[2],rr=0,rv=0,vv=0,potential=0;
        double min=20/Flight.AU;
        for(int i=0;i<9;i+=3){
            double d2=f.Distance2(9,i);
            if(d2<=min*min)return 0;
            potential+=f.M[i/3]/Math.Sqrt(d2);
        }
        double a=0,b=0,c=0;
        for(int k=0;k<3;k++){
            double p=(f.M[0]*f.P[k]+f.M[1]*f.P[k+3]+f.M[2]*f.P[k+6])/m;
            double v=(f.M[0]*f.V[k]+f.M[1]*f.V[k+3]+f.M[2]*f.V[k+6])/m;
            double dx=f.P[k+9]-p,dv=f.V[k+9]-v;
            rr+=dx*dx;rv+=dx*dv;vv+=dv*dv;
            double x=f.P[k]-p,y=f.P[k+3]-p,z=f.P[k+6]-p;
            a+=x*x;b+=y*y;c+=z*z;
        }
        if(rr<=9*Math.Max(a,Math.Max(b,c))||rv<=0||4*rv*rv<=rr*vv)return 0;
        if(vv<=2.2*potential*(1+f.M[3]/m))return 0;
        return Math.Sqrt(rr);
    }
}
}
