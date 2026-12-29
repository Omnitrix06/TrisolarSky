using System;
namespace Trisolar {
// A link is a close pair on the desktop. Connected links share one field of view.
// All geometry inside a field uses a single orthographic scale in simulation units.
sealed class PairTracker {
    public sealed class Group {
        public int Mask,Count,A=-1,B=-1,Status,Center=-1;
        public int Leading(){return Center==B?B:A;}
        public int Following(){return Center==B?A:B;}
        public float Opacity;
        public double Distance,Scale;
        internal double EntryScale;
        internal long Onset;
        public void Clear(){Mask=0;A=B=Center=-1;Opacity=0;}
    }
    public readonly Group First=new Group(),Second=new Group();
    public readonly double[] X=new double[4],Y=new double[4],Z=new double[4],R=new double[4];
    public readonly double[] ScreenX=new double[4],ScreenY=new double[4];
    public readonly int[] Order=new int[4],Label=new int[]{1,1,1,1};
    readonly double[] gaps=new double[16];
    readonly int[] component=new int[4];
    int links;
    long previous=-1;
    public void Clear(){First.Clear();Second.Clear();links=0;previous=-1;}
    public bool Find(int count,double w,double h,double enter,double leave,long ms){
        int active=0,visible=0;
        for(int i=0;i<count;i++){
            component[i]=1<<i;
            if(ScreenX[i]>=0&&ScreenX[i]<w&&ScreenY[i]>=0&&ScreenY[i]<h)visible|=1<<i;
        }
        for(int i=0;i<count;i++)if((visible&(1<<i))!=0)
            for(int j=i+1;j<count;j++)if((visible&(1<<j))!=0){
                int id=4*i+j,bit=1<<id;
                double dx=ScreenX[i]-ScreenX[j],dy=ScreenY[i]-ScreenY[j];
                double q=gaps[id]=dx*dx+dy*dy;
                if((links&bit)!=0?q>=leave*leave:q>enter*enter)continue;
                active|=bit;
                int merged=component[i]|component[j];
                for(int n=0;n<count;n++)if((merged&(1<<n))!=0)component[n]=merged;
            }
        int first=0,second=0;
        links=active;
        for(int i=0;i<count;i++)if(component[i]!=(1<<i)){
            if(first==0)first=component[i];
            else if(component[i]!=first)second=component[i];
        }
        if(second!=0&&second==First.Mask){int tmp=first;first=second;second=tmp;}
        Select(First,first,enter,leave,ms);
        Select(Second,second,enter,leave,ms);
        previous=ms;
        return first!=0;
    }
    void Select(Group g,int mask,double enter,double leave,long ms){
        if(mask==0){g.Clear();return;}
        double best=Double.MaxValue,held=best;
        int a=-1,b=-1;
        for(int i=0;i<3;i++)if((mask&(1<<i))!=0)for(int j=i+1;j<4;j++){
            int id=i*4+j;
            if((links&(1<<id))==0)continue;
            if(i==g.A&&j==g.B)held=gaps[id];
            if(gaps[id]<best){best=gaps[id];a=i;b=j;}
        }
        if(previous<0||ms-previous>180||ms<previous)g.Onset=ms-120;
        else if(g.Mask==0)g.Onset=ms;
        if(held*.64>best){g.A=a;g.B=b;}
        if(g.Mask!=mask)g.Center=-1;
        g.Mask=mask;
        g.Opacity=(float)Math.Min(Math.Min(1,(ms-g.Onset)/120.0),(leave-Math.Sqrt(best))/(leave-enter));
    }
    public static float AnchorX(int corner){return (corner&1)==0?22:210;}
    public static float AnchorY(int corner){return corner<2?48:141;}
    // The reference ring and its leader are annotations only, in panel units.
    public const int Ring=10,Bend=19;
    public static int Rise(int i){return i==3?10:12;}
    public static int Shelf(int i){return i==3?44:22;}
    public readonly bool[] Pin=new bool[4];
    readonly double[] labelX=new double[16],labelY=new double[16],penalty=new double[16];
    void Layout(int count,Flight f){
        for(int n=0;n<count;n++){
            int i=Order[n];
            Pin[i]=R[i]<=(Pin[i]?8:7)&&(i!=3||(!f.Dispersed&&!f.Consumed));
            // A callout inside a resolved disk would be covered by its surface.
            for(int m=0;m<count&&Pin[i];m++){
                int j=Order[m];
                double dx=X[j]-X[i],dy=Y[j]-Y[i];
                if(R[j]>8&&dx*dx+dy*dy<=R[j]*R[j])Pin[i]=false;
            }
        }
        // Prefer the planet marker's upper-right elbow. Flip it at a panel edge
        // or when its label would cover another body or another name.
        for(int n=0;n<count;n++){
            int i=Order[n];
            for(int dir=0;dir<4;dir++){
                int id=4*i+dir;
                double sx=(dir&1)==0?-1:1,sy=dir<2?-1:1;
                double x=labelX[id]=Pin[i]?X[i]+sx*(Bend+Shelf(i)*.5):AnchorX(dir);
                double y=labelY[id]=Pin[i]?Y[i]+sy*Bend-Rise(i):AnchorY(dir);
                double dx=X[i]-x,dy=Y[i]-y;
                double cost=Pin[i]?(sx<0?12:0)+(sy>0?36:0):dx*dx+dy*dy;
                if(Label[i]!=dir)cost+=Pin[i]?24:240;
                if(Pin[i]&&(x-Shelf(i)*.5<4||x+Shelf(i)*.5>228||y<42||y>150))cost+=1e9;
                for(int m=0;m<count;m++)if(m!=n){
                    int j=Order[m];
                    double pad=Pin[j]?Ring+2:R[j]+2;
                    if(Math.Abs(X[j]-x)<pad+Shelf(i)*.5&&Math.Abs(Y[j]-y)<pad+10)cost+=1e5;
                    if(Pin[i]){
                        double u=(X[j]-X[i])*sx,v=(Y[j]-Y[i])*sy;
                        if(u>0&&v>0&&u+v<=2*Bend+pad&&Math.Abs(u-v)<pad*1.42)cost+=5000;
                    }
                }
                penalty[id]=cost;
            }
        }
        double best=Double.MaxValue;
        int choice=0;
        for(int code=0;code<(1<<(2*count));code++){
            double sum=0;
            for(int j=0;j<count&&sum<best;j++){
                int i=Order[j],id=i*4+((code>>(2*j))&3);
                sum+=penalty[id];
                for(int m=0;m<j;m++){
                    int other=Order[m],alt=other*4+((code>>(2*m))&3);
                    if(Math.Abs(labelX[id]-labelX[alt])<(Shelf(i)+Shelf(other))*.5+3&&
                       Math.Abs(labelY[id]-labelY[alt])<22)sum+=1e6;
                }
            }
            if(sum<best){best=sum;choice=code;}
        }
        for(int j=0;j<count;j++)Label[Order[j]]=(choice>>(2*j))&3;
    }
    public void Project(Group g,Flight f,double ax,double ay,double az,double bx,double by,double bz,
                        double cx,double cy,double cz,double cloud){
        // Keep A/B in detector order for status, visibility and link hysteresis.
        // In a two-body field subtract the primary before rotating into view.
        int center=-1;
        if(g.Mask==((1<<g.A)|(1<<g.B)))
            center=g.B!=3&&f.M[g.B]>f.M[g.A]?g.B:g.A;
        double left=Double.MaxValue,right=-left,top=left,bottom=-left;
        int count=0;
        for(int i=0;i<4;i++)if((g.Mask&(1<<i))!=0){
            double u=f.P[i*3],v=f.P[i*3+1],w=f.P[i*3+2];
            if(center>=0){u-=f.P[3*center];v-=f.P[3*center+1];w-=f.P[3*center+2];}
            X[i]=ax*u+ay*v+az*w;Y[i]=bx*u+by*v+bz*w;Z[i]=cx*u+cy*v+cz*w;
            double r=f.Radius[i]*(i==3?cloud:1);
            left=Math.Min(left,X[i]-r);right=Math.Max(right,X[i]+r);
            top=Math.Min(top,Y[i]-r);bottom=Math.Max(bottom,Y[i]+r);
            int j=count++;
            while(j>0&&Z[Order[j-1]]>Z[i]){Order[j]=Order[j-1];j--;}
            Order[j]=i;
        }
        g.Count=count;
        double x=(left+right)*.5,y=(top+bottom)*.5,k;
        if(center>=0){
            x=y=0;
            // Leave room for labels and the header. Holding the scale inside this
            // band lets a radial approach move the companion across the window.
            double limit=Math.Min(94/Math.Max(1e-20,Math.Max(-left,right)),
                                  52/Math.Max(1e-20,Math.Max(-top,bottom)));
            if(g.Center!=center)g.EntryScale=.84*limit;
            k=g.EntryScale;
            // Ease into either limit so even a radial flyby keeps moving. Scaling
            // directly by 1/distance would pin the companion to the same pixel.
            double fill=k/limit;
            if(fill>.86)k=limit*(1-.14*.14/(fill-.72));
            else if(fill<.55)k=limit*(.35+.20*.20/(.75-fill));
        }else k=Math.Min(144/Math.Max(1e-20,right-left),94/Math.Max(1e-20,bottom-top));
        g.Center=center;g.Scale=k;
        for(int j=0;j<count;j++){
            int i=Order[j];
            X[i]=116+(X[i]-x)*k;Y[i]=(center>=0?97:94)+(Y[i]-y)*k;
            R[i]=f.Radius[i]*k;
        }
        if((g.Mask&8)!=0&&R[3]>1&&f.Cloud==null)for(int j=0;j<3;j++){
            double p=f.P[3*j]-f.P[9],q=f.P[3*j+1]-f.P[10],r=f.P[3*j+2]-f.P[11];
            double d2=Math.Max(f.Radius[j]*f.Radius[j],p*p+q*q+r*r),norm=Math.Sqrt(d2);
            ux[j]=(ax*p+ay*q+az*r)/norm;uy[j]=(bx*p+by*q+bz*r)/norm;uz[j]=(cx*p+cy*q+cz*r)/norm;
            light[j]=f.Lum[j]*Math.Pow(f.M[j],3.5)/(Flight.AU*Flight.AU*d2);
        }
        Layout(count,f);
        // Give the actual interacting bodies priority over a coincidental alignment.
        if((g.Mask&8)!=0&&f.Cloud!=null&&f.Star>=0&&(g.Mask&(1<<f.Star))!=0){
            g.A=f.Star;g.B=3;
        }
        if(f.Collision)for(int i=0;i<2;i++)for(int j=i+1;j<3;j++){
            double radii=f.Radius[i]+f.Radius[j];
            if((g.Mask&(1<<i))!=0&&(g.Mask&(1<<j))!=0&&f.Distance2(3*i,3*j)<=radii*radii){
                g.A=i;g.B=j;
            }
        }
        int a=g.A,b=g.B;
        double d=g.Distance=Math.Sqrt(f.Distance2(a*3,b*3));
        double radial=0;
        for(int j=0;j<3;j++)radial+=(f.P[3*a+j]-f.P[3*b+j])*(f.V[3*a+j]-f.V[3*b+j]);
        double dx0=X[a]-X[b],dy0=Y[a]-Y[b],sumR=R[a]+R[b];
        g.Status=b==3&&f.Consumed?6:b==3&&f.Dispersed?7:
            b==3&&f.Active&&a==f.Star?5:b<3&&d<=f.Radius[a]+f.Radius[b]?4:
            dx0*dx0+dy0*dy0<=sumR*sumR?3:b==3&&f.Lost>.01*(f.Lost+f.M[3])?8:
            radial<0?1:radial>0?2:0;
    }
    readonly double[] ux=new double[3],uy=new double[3],uz=new double[3],light=new double[3];
    public double Reflected(double x,double y,double z){
        double flux=0;
        for(int j=0;j<3;j++)flux+=light[j]*Math.Max(0,x*ux[j]+y*uy[j]+z*uz[j]);
        return Math.Sqrt(flux/(flux+.24));
    }
    // The same small disk texture is used on both platforms. The display colors
    // are user-selected. The illuminated face follows all three incident beams.
    public const int Size=128;
    public void Disc(int[] pixels,int rgb,double surface,bool planet){
        for(int y=0;y<Size;y++)for(int x=0;x<Size;x++){
            double u=(2*x+1.0)/Size-1,v=(2*y+1.0)/Size-1,q=1-u*u-v*v;
            int p=y*Size+x;
            double coverage=Math.Min(1,.5+q*Size*.25);
            if(coverage<=0){pixels[p]=0;continue;}
            double mu=Math.Sqrt(Math.Max(0,q));
            double s=planet?Reflected(u,v,mu):surface*(.51+.49*mu);
            s*=coverage; // Premultiplied BGRA on desktop.
            double white=planet?0:.69*mu*mu;
            int r=(int)(s*((rgb>>16&255)*(1-white)+255*white));
            int g=(int)(s*((rgb>>8&255)*(1-white)+255*white));
            int b=(int)(s*((rgb&255)*(1-white)+255*white));
            pixels[p]=((int)(255*coverage)<<24)|(r<<16)|(g<<8)|b;
        }
    }
    // Cached photographic appearance only. Model radii and the contact
    // test never include the surrounding light. Texture is not a gas solver.
    public static double StarExtent(bool small){return small?3:1.32;}
    static double Grain(int x,int y,int seed){
        int n=(x*73856093)^(y*19349663)^(seed*83492791);
        n=(n^(n>>16))*73244475;
        return ((n^(n>>15))&65535)/32767.5-1;
    }
    static double Noise(double x,double y,int seed){
        int i=(int)x,j=(int)y;
        double u=x-i,v=y-j;
        return (1-v)*((1-u)*Grain(i,j,seed)+u*Grain(i+1,j,seed))+
                    v*((1-u)*Grain(i,j+1,seed)+u*Grain(i+1,j+1,seed));
    }
    public void Star(int[] pixels,int rgb,double surface,int index,bool small,bool halos){
        double extent=StarExtent(small),radius=Size*.5/extent;
        double cr=rgb>>16&255,cg=rgb>>8&255,cb=rgb&255;
        for(int y=0;y<Size;y++)for(int x=0;x<Size;x++){
            double u=(x+.5-Size*.5)/radius,v=(y+.5-Size*.5)/radius;
            double r=Math.Sqrt(u*u+v*v),d=r-1;
            int id=y*Size+x;
            if(r>=extent){pixels[id]=0;continue;}
            double a,red,green,blue;
            if(d<=0){
                double mu=Math.Sqrt(Math.Max(0,1-r*r));
                double grain=small?0:Noise(x*.55,y*.55,index)*.23+Grain(x,y,index+4)*.11+
                    Noise(x*.13,y*.13,index+7)*.12;
                double energy=surface*(.85+.41*mu+grain);
                double hot=Math.Min(1,Math.Max(0,(small?.95:.54)*mu+.17+grain*.78));
                red=energy*(cr+(255-cr)*hot);
                green=energy*(cg+(255-cg)*hot);
                blue=energy*(cb+(255-cb)*hot);
                a=1;
            }else{
                double scatter=1;
                if(!small){
                    double angle=Math.Atan2(v,u);
                    scatter+=.26*Math.Sin(31*angle+index)+.18*Math.Sin(67*angle+r*11)+.1*Grain(x,y,index);
                }
                double halo=small?.84*Math.Exp(-2.1*d):.69*Math.Exp(-12*d)*scatter;
                if(halos)halo+=small?.26*Math.Exp(-d):.22*Math.Exp(-5*d);
                a=Math.Min(1,halo*surface*Math.Min(1,(extent-r)/(extent-1)*3));
                double rim=small?.20*Math.Exp(-4*d):.46*Math.Exp(-23*d);
                red=cr+(255-cr)*rim;green=cg+(255-cg)*rim;blue=cb+(255-cb)*rim;
            }
            double mul=a; // Native desktop pixels use premultiplied alpha.
            pixels[id]=((int)(a*255+.5)<<24)|((int)(Math.Min(255,red)*mul)<<16)|
                ((int)(Math.Min(255,green)*mul)<<8)|(int)(Math.Min(255,blue)*mul);
        }
    }
    // Relative surface flux, compressed for the display. The disk radius is unaffected.
    public static double Surface(Flight f,int i){
        double radius=f.Radius[i]/Flight.SUN;
        double flux=f.Lum[i]*Math.Pow(f.M[i],3.5)/(radius*radius);
        return Math.Sqrt(flux/(flux+.14));
    }
}
}
