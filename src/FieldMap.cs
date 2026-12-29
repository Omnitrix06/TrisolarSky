using System;

namespace Trisolar {
// A short orthographic shot about the barycentre. Keep its scale until
// the shot ends. An out-of-frame body gets a direction mark on the rim.
sealed class FinaleView {
    Flight target;
    double radius;
    public readonly double[] X=new double[4],Y=new double[4];
    public int Outside;
    public void Frame(Flight f){
        if(f==null){target=null;return;}
        if(target!=f){
            target=f;
            double far=0;
            for(int k=0;k<12;k+=3){
                double a=f.P[k],b=f.P[k+1],c=f.P[k+2];
                far=Math.Max(far,a*a+b*b+c*c);
            }
            radius=Math.Max(1.75,1.25*Math.Sqrt(far));
        }
        Outside=0;
        for(int i=0;i<4;i++){
            double x=f.P[3*i]/radius,y=-f.P[3*i+1]/radius;
            double q=x*x+y*y;
            if(q>1){
                double length=Math.Sqrt(q);
                x/=length;y/=length;Outside|=1<<i;
            }
            X[i]=x;Y[i]=y;
        }
    }
}
sealed class FieldMap {
    public readonly int Size;
    public readonly int[] Pixels;
    public readonly int[] Ramp=new int[256];
    readonly double[] axes=new double[9];
    float[] column;
    public double[] Markers;
    public double Peak,Extent;
    public FieldMap(int width){
        Size=width;Pixels=new int[width*width];
    }
    public void Camera(double ax,double ay,double az,double bx,double by,double bz,double cx,double cy,double cz){
        axes[0]=ax;axes[1]=ay;axes[2]=az;axes[3]=bx;axes[4]=by;axes[5]=bz;
        axes[6]=cx;axes[7]=cy;axes[8]=cz;
    }
    static int Color(double r,double g,double b,int alpha){
        return (alpha<<24)|(Math.Min(255,(int)r)<<16)|(Math.Min(255,(int)g)<<8)|Math.Min(255,(int)b);
    }
    static double Unit(double v){return Math.Max(0.0,Math.Min(1.0,v));}
    static double Mix(double a,double b,double t){return a+(b-a)*t;}
    static double Band(double t,double a,double b,double c,double d,double e){
        return t<1?Mix(a,b,t):t<2?Mix(b,c,t-1):t<3?Mix(c,d,t-2):Mix(d,e,t-3);
    }
    void Palette(double h){
        for(int i=0;i<256;i++){
            double t=4.0*i/255;
            Ramp[i]=Color(Band(t,12,30,Mix(25,185,h),Mix(116,252,h),255),
                Band(t,22,Mix(81,64,h),Mix(156,68,h),Mix(217,137,h),Mix(255,232,h)),
                Band(t,64,Mix(152,145,h),Mix(188,108,h),Mix(220,46,h),Mix(250,162,h)),255);
        }
    }
    public void Thermal(ClimateGrid grid,double air){
        // The climate cells already co-rotate with the planet. Always show
        // the same meridian with north up, leaving the solar forcing live.
        double span=Math.Max(.001,grid.Max-grid.Min);
        Palette(Unit((grid.Max-260)/110));
        for(int j=0;j<Size;j++)for(int i=0;i<Size;i++){
            int id=j*Size+i;
            double u=(2*i+1.0)/Size-1,v=(2*j+1.0)/Size-1,q=1-u*u-v*v;
            if(q<=0){Pixels[id]=0;continue;}
            double w=Math.Sqrt(q);
            double t=Unit((grid.At(w,u,-v)-grid.Min)/span);
            int rgb=Ramp[(int)(255*t)];
            double line=Math.Abs(t*8-Math.Floor(t*8+.5));
            double contour=t>.01&&t<.99?Unit(1-line*32)*.33:0;
            double rim=air*.42*Math.Max(0.0,1-5*w);
            double lit=.68+.32*w;
            Pixels[id]=Color((rgb>>16&255)*lit+125*contour+91*rim,(rgb>>8&255)*lit+171*contour+165*rim,
                              (rgb&255)*lit+218*contour+200*rim,(int)(255*Unit(q*Size*.32)));
        }
    }
    // Project each volume element with a normalized compact kernel. The field is
    // column mass in units of the original sphere's mean projected mass per area.
    public void Density(Particles p){Density(p,false);}
    public void Density(Particles p,bool fixedView){
        if(fixedView)Camera(1,0,0,0,-1,0,0,0,1);
        if(column==null){column=new float[Pixels.Length];Markers=new double[Particles.Count*2];}
        Array.Clear(column,0,column.Length);
        double r=p.R,half=Size*.5,max=1;
        for(int i=9;i<p.P.Length;i+=3){
            double x=p.P[i]-p.Centre[0],y=p.P[i+1]-p.Centre[1],z=p.P[i+2]-p.Centre[2];
            double a=x*axes[0]+y*axes[1]+z*axes[2],b=x*axes[3]+y*axes[4]+z*axes[5];
            int j0=2*(i/3-3);
            Markers[j0]=a;Markers[j0+1]=b;
            max=Math.Max(max,Math.Sqrt(a*a+b*b)/r);
        }
        double h=1.55*Math.Sqrt(2)/(Math.Sqrt(Particles.Lattice)+Math.Sqrt(.5));
        if(fixedView)max=Math.Max(max,p.Span);
        Extent=(max+h)*1.03;
        double k=half/Extent,radius=Math.Max(2.6,k*h),inv=1/(radius*radius);
        double norm=3*k*k*inv/Particles.Count;
        for(int i=9;i<p.P.Length;i+=3){
            int j0=2*(i/3-3);
            double a=half-.5+Markers[j0]*k/r,b=half-.5+Markers[j0+1]*k/r;
            Markers[j0]=(a+.5-half)/half;Markers[j0+1]=(b+.5-half)/half;
            double mass=norm*p.Mass[i/3]*Particles.Count/p.Original;
            int l=Math.Max(0,(int)(a-radius)),t=Math.Max(0,(int)(b-radius));
            int right=Math.Min(Size-1,(int)(a+radius)),bottom=Math.Min(Size-1,(int)(b+radius));
            for(int j=t;j<=bottom;j++){
                double dy=(j-b)*(j-b);
                int row=j*Size;
                for(int u=l;u<=right;u++){
                    double q=1-(dy+(u-a)*(u-a))*inv;
                    if(q>0)column[row+u]+=(float)(mass*q*q);
                }
            }
        }
        Peak=0;
        for(int i=0;i<column.Length;i++)Peak=Math.Max(Peak,column[i]);
        Palette(1);
        for(int i=0;i<column.Length;i++){
            if(column[i]<=0){Pixels[i]=0;continue;}
            double n=column[i]/Peak;
            double v=Math.Sqrt(n);
            int rgb=Ramp[(int)(255*v)];
            Pixels[i]=(rgb&0xffffff)|((int)(215*Unit(4*v))<<24);
        }
        for(int i=0;i<256;i++)Ramp[i]=Ramp[(int)Math.Sqrt(i*255.0)];
    }
}
}
