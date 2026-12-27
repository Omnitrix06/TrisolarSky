package app.trisolar.sky;

final class ClimateGrid {
    // Co-rotating equal-area cells. All temperatures internal to this layer are kelvins.
    public static final int W=32,H=16;
    public static final double R=6371/Flight.KM,Day=Flight.DAY,Obliquity=.38;
    public static final double[] Nx=new double[W*H],Ny=new double[W*H],Nz=new double[W*H];
    public final double[] Temp=new double[W*H],Light=new double[9];
    public double Min,Max,Spin,Habitable;
    double south,north;
    static {
        for(int i=0;i<W*H;i++){
            double z=2*((i/W)+.5)/H-1,a=2*Math.PI*((i%W)+.5)/W,l=Math.sqrt(1-z*z);
            Nx[i]=l*Math.cos(a);Ny[i]=l*Math.sin(a);Nz[i]=z;
        }
    }
    public ClimateGrid(double initial){
        for(int i=0;i<Temp.length;i++)Temp[i]=initial;
        Min=Max=south=north=initial;
    }
    public void Orient(double time,double ax,double ay,double az,double bx,double by,double bz,double cx,double cy,double cz){
        Spin=2*Math.PI*time/Day+.42;
        double c=Math.cos(Spin),s=Math.sin(Spin);
        Sun(0,ax,ay,az,c,s);Sun(3,bx,by,bz,c,s);Sun(6,cx,cy,cz,c,s);
    }
    static final double tiltCos=Math.cos(Obliquity),tiltSin=Math.sin(Obliquity);
    void Sun(int j,double x,double y,double z,double c,double s){
        double b=y*tiltCos+z*tiltSin;
        Light[j]=x*c+b*s;
        Light[j+1]=b*c-x*s;
        Light[j+2]=z*tiltCos-y*tiltSin;
    }
    public void Step(double dt,double bulk,double air){
        double exchange=6+8*air,emiss=5.670374419e-8*(1-.39*air);
        Min=1e6;Max=0;Habitable=0;
        double ax=Light[0],ay=Light[1],az=Light[2],bx=Light[3],by=Light[4],bz=Light[5],cx=Light[6],cy=Light[7],cz=Light[8];
        for(int i=0;i<Temp.length;i++){
            double x=Nx[i],y=Ny[i],z=Nz[i],flux=0;
            double a=x*ax+y*ay+z*az,b=x*bx+y*by+z*bz,c=x*cx+y*cy+z*cz;
            if(a>0)flux+=a;
            if(b>0)flux+=b;
            if(c>0)flux+=c;
            double t=Temp[i],cool=emiss*t*t*t;
            double albedo=.30+.17*Math.min(1.0,Math.max(0.0,(275-t)/50));
            double net=1361*(1-albedo)*flux-cool*t+(bulk-t)*exchange;
            // Linearized implicit cooling keeps close passes numerically stable.
            t+=dt*net/(3.1+dt*(exchange+4*cool));
            if(t>253&&t<333&&air>.15)Habitable+=1.0/Temp.length;Temp[i]=t;Min=Math.min(t,Min);Max=Math.max(t,Max);
        }
        south=north=0;
        for(int i=0;i<W;i++){south+=Temp[i]/W;north+=Temp[Temp.length-i-1]/W;}
    }
    public double At(double x,double y,double z){
        double u=Math.atan2(y,x)*W/(2*Math.PI)+W-.5;
        double v=Math.max(0.0,Math.min(H-1.0,(z+1)*H*.5-.5));
        int i=(int)u,j=(int)v,p=i%W,q=(p+1)%W,a=j*W,b=Math.min(H-1,j+1)*W;
        u-=i;v-=j;
        double value=((1-u)*Temp[a+p]+u*Temp[a+q])*(1-v)+((1-u)*Temp[b+p]+u*Temp[b+q])*v;
        double cap=H*(1-Math.abs(z));
        if(cap>=1)return value;
        double pole=z<0?south:north;
        return pole+(value-pole)*Math.sqrt(Math.max(0.0,cap));
    }
}
