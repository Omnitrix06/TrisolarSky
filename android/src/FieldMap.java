package app.trisolar.sky;

final class FieldMap {
    public final int Size;
    public final int[] Pixels;
    public final int[] Ramp=new int[256];
    final double[] axes=new double[9];
    final double[] local=new double[9];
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
        return (alpha<<24)|(Math.min(255,(int)r)<<16)|(Math.min(255,(int)g)<<8)|Math.min(255,(int)b);
    }
    static double Unit(double v){return Math.max(0.0,Math.min(1.0,v));}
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
        double c=Math.cos(grid.Spin),s=Math.sin(grid.Spin);
        double co=Math.cos(ClimateGrid.Obliquity),si=Math.sin(ClimateGrid.Obliquity);
        for(int a=0;a<9;a+=3){
            double x=axes[a],y=axes[a+1]*co+axes[a+2]*si;
            local[a]=x*c+y*s;local[a+1]=y*c-x*s;local[a+2]=axes[a+2]*co-axes[a+1]*si;
        }
        double span=Math.max(.001,grid.Max-grid.Min);
        Palette(Unit((grid.Max-260)/110));
        for(int j=0;j<Size;j++)for(int i=0;i<Size;i++){
            int id=j*Size+i;
            double u=(2*i+1.0)/Size-1,v=(2*j+1.0)/Size-1,q=1-u*u-v*v;
            if(q<=0){Pixels[id]=0;continue;}
            double w=Math.sqrt(q);
            double x=u*local[0]+v*local[3]+w*local[6],y=u*local[1]+v*local[4]+w*local[7],z=u*local[2]+v*local[5]+w*local[8];
            double t=Unit((grid.At(x,y,z)-grid.Min)/span);
            int rgb=Ramp[(int)(255*t)];
            double line=Math.abs(t*8-Math.floor(t*8+.5));
            double contour=t>.01&&t<.99?Unit(1-line*32)*.33:0;
            double rim=air*.42*Math.max(0.0,1-5*w);
            double lit=.68+.32*w;
            Pixels[id]=Color((rgb>>16&255)*lit+125*contour+91*rim,(rgb>>8&255)*lit+171*contour+165*rim,
                              (rgb&255)*lit+218*contour+200*rim,(int)(255*Unit(q*Size*.32)));
        }
    }
    // Project each volume element with a normalized compact kernel. The field is
    // column mass in units of the original sphere's mean projected mass per area.
    public void Density(Particles p){
        if(column==null){column=new float[Pixels.length];Markers=new double[Particles.Count*2];}
        java.util.Arrays.fill(column,0);
        double r=p.R,half=Size*.5,max=1;
        for(int i=9;i<p.P.length;i+=3){
            double x=p.P[i]-p.Centre[0],y=p.P[i+1]-p.Centre[1],z=p.P[i+2]-p.Centre[2];
            double a=x*axes[0]+y*axes[1]+z*axes[2],b=x*axes[3]+y*axes[4]+z*axes[5];
            int j0=2*(i/3-3);
            Markers[j0]=a;Markers[j0+1]=b;
            max=Math.max(max,Math.sqrt(a*a+b*b)/r);
        }
        double h=1.55*Math.sqrt(2)/(Math.sqrt(Particles.Lattice)+Math.sqrt(.5));
        Extent=(max+h)*1.03;
        double k=half/Extent,radius=Math.max(2.6,k*h),inv=1/(radius*radius);
        double norm=3*k*k*inv/Particles.Count;
        for(int i=9;i<p.P.length;i+=3){
            int j0=2*(i/3-3);
            double a=half-.5+Markers[j0]*k/r,b=half-.5+Markers[j0+1]*k/r;
            Markers[j0]=(a+.5-half)/half;Markers[j0+1]=(b+.5-half)/half;
            double mass=norm*p.Mass[i/3]*Particles.Count/p.Original;
            int l=Math.max(0,(int)(a-radius)),t=Math.max(0,(int)(b-radius));
            int right=Math.min(Size-1,(int)(a+radius)),bottom=Math.min(Size-1,(int)(b+radius));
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
        for(int i=0;i<column.length;i++)Peak=Math.max(Peak,column[i]);
        Palette(1);
        for(int i=0;i<column.length;i++){
            if(column[i]<=0){Pixels[i]=0;continue;}
            double n=column[i]/Peak;
            double v=Math.sqrt(n);
            int rgb=Ramp[(int)(255*v)];
            Pixels[i]=(rgb&0xffffff)|((int)(215*Unit(4*v))<<24);
        }
        for(int i=0;i<256;i++)Ramp[i]=Ramp[(int)Math.sqrt(i*255.0)];
    }
}
