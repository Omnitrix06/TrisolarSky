package app.trisolar.sky;
import java.io.*;
import static java.lang.Math.*;

// Coordinates stay in the edited frame until Orbit recentres the system.
final class SeedSpace {
    static final String[] PLANES={"XY","XZ","YZ"};
    final double[] row=new double[28],center=new double[3];
    int selected=3,plane;
    double yaw=-.43,pitch=.88,span;
    SeedSpace(String rows){
        String[] values=rows.trim().split("[,;\\s]+");
        if(values.length!=28)throw new IllegalArgumentException("seed");
        for(int i=0;i<28;i++)row[i]=Double.parseDouble(values[i]);
        fit(null);
    }
    static SeedSpace exchange(InputStream file)throws IOException{
        SeedSpace d=new SeedSpace(new Orbit(file,0,1,0,1,null,null,1).elements());
        d.row[22]=1.3;d.row[23]=-.4;d.row[24]=0;d.fit(null);
        return d;
    }
    String text(){
        StringBuilder s=new StringBuilder();
        for(int k=0;k<28;k++){
            if(k>0)s.append(k%7==0?'\n':' ');
            s.append(row[k]);
        }
        return s.toString();
    }
    static double distance(double[] a,int i,double[] b,int j){
        double x=a[i]-b[j],y=a[i+1]-b[j+1],z=a[i+2]-b[j+2];
        return sqrt(x*x+y*y+z*z);
    }
    void fit(Trial trial){
        for(int j=0;j<3;j++)center[j]=(row[1+j]+row[8+j]+row[15+j]+row[22+j])*.25;
        span=.02;
        for(int i=0;i<4;i++)span=max(span,1.25*distance(row,7*i+1,center,0));
        if(trial!=null)for(int i=0;i<12*trial.count;i+=3)span=max(span,1.12*distance(trial.points,i,center,0));
    }
    int a(){return plane==2?1:0;}
    int b(){return plane==0?1:2;}
    int h(){return plane==0?2:plane==1?1:0;}
    void move(double dx,double dy){
        double s=sin(yaw),c=cos(yaw),r=dy/sin(pitch);
        int x=selected*7+1+a(),y=selected*7+1+b();
        row[x]=max(-500,min(500,row[x]+dx*c+r*s));
        row[y]=max(-500,min(500,row[y]+dx*s-r*c));
    }
    void project(double[] data,int start,double[] out){
        double x=data[start+a()]-center[a()],y=data[start+b()]-center[b()],z=data[start+h()]-center[h()];
        out[0]=x*cos(yaw)+y*sin(yaw);
        out[1]=(x*sin(yaw)-y*cos(yaw))*sin(pitch)-z*cos(pitch);
    }
    static final class Trial {
        final double[] points=new double[1150*12],offset=new double[3];
        final Orbit orbit;
        final boolean keep;
        int count;
        String transfer="";
        Trial(Orbit u,SeedSpace draft,boolean keep){
            if(!u.custom)throw new IllegalArgumentException("seed");
            orbit=u;this.keep=keep;
            for(int k=0;k<3;k++)offset[k]=draft.row[1+k]-u.p[k]*Flight.AU;
            sample();
        }
        void sample(){
            for(int i=0;i<12;i++)points[count*12+i]=orbit.p[i]*Flight.AU+offset[i%3];
            count++;
        }
        boolean done(){return orbit.time*Flight.YEAR>=12||orbit.f.Active||orbit.ended(keep)||count>=points.length/12;}
        void step(){
            if(done())return;
            for(int k=0;k<20&&!done();k++){
                int host=orbit.last,n=orbit.transfers;
                orbit.advance(Flight.DT,keep);
                if(orbit.transfers>n&&transfer.isEmpty())
                    transfer=Orbit.HOST[host]+" → "+Orbit.HOST[orbit.host]+"  ·  "+String.format(java.util.Locale.ROOT,"%.2f",orbit.time*Flight.YEAR);
            }
            sample();
        }
    }
}
