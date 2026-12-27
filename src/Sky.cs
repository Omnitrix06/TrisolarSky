using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Threading.Tasks;

namespace Trisolar
{
    static class Sky
    {
        static readonly float[] field=new float[512*512];
        static Sky(){
            Random r=new Random(3105);
            for(int i=0;i<field.Length;i++)field[i]=(float)(2*r.NextDouble()-1);
        }
        static double Noise(double x,double y)
        {
            int i=(int)(x+4096), j=(int)(y+4096);
            x=x+4096-i;y=y+4096-j;
            x=x*x*(3-2*x);y=y*y*(3-2*y);
            int a=i&511,b=(i+1)&511,c=(j&511)<<9,d=((j+1)&511)<<9;
            return (field[c+a]*(1-x)+field[c+b]*x)*(1-y)+(field[d+a]*(1-x)+field[d+b]*x)*y;
        }
        static double Clouds(double x,double y,int n)
        {
            double val=0,amp=.55;
            for(int i=0;i<n;i++){
                val+=amp*Noise(x,y);amp*=.61;
                double p=1.65*x+1.24*y+27.53;
                y=1.65*y-1.24*x+13.75; x=p;
            }
            return val;
        }
        static int C(double x){return (int)Math.Min(255,Math.Max(0,x));}
        static int Rgb(double r,double g,double b){return unchecked((int)0xff000000)|(C(r)<<16)|(C(g)<<8)|C(b);}
        static double Bell(double x){return Math.Exp(-x*x);}
        public static unsafe Bitmap Galaxy(int w,int h,int bg)
        {
            Bitmap bm=new Bitmap(w,h,PixelFormat.Format32bppArgb);
            var data=bm.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,bm.PixelFormat);
            int pitch=data.Stride/4;
            Parallel.For(0,h,new ParallelOptions{MaxDegreeOfParallelism=Math.Max(1,Math.Min(4,Environment.ProcessorCount/2))},y=>{
                int* dst=(int*)data.Scan0+pitch*y;
                uint sr=(uint)(193721*y+2379);
                double v=(y-h*.5)/h;
                for(int x=0;x<w;x++)
                {
                    double u=(x-w*.5)/h;
                    double vign=Math.Max(.42,1-.33*(u*u+v*v));
                    double t=v-.056+.248*u+.048*Math.Sin(u*3.55+.38);
                    double q=Clouds(u*3.7+43.82,v*3.7+5.72,5);
                    double p=t+q*.076;
                    double gas=Clouds(u*8.2+q*.85+18.42,p*12.5+7.54,8);
                    double detail=Clouds(u*34.9-gas*.8+6.4,v*35.4+q*1.5,6);
                    double dust=Bell((p+.014+gas*.032+detail*.009)/(.012+.038*Math.Abs(q)));
                    double gain=Math.Max(.04,1.0+.86*gas+.54*detail);
                    double band=(Bell(p/.21)*5.6+Bell(p/.077)*8.3+Bell(p/.034)*3.7);
                    double glow=(.44+.68*Bell((u+.53)/.4)+.5*Bell((u-.57)/.24));
                    double ridge=band*gain*gain*(1-.72*dust)*glow*1.12;
                    double warm=.50+.44*Math.Sin(6.6*u+3.5*q+1.4*gas+4.8);
                    double veil=(1+q*.6+gas*.4+detail*.15)*(6+6*Bell((p+.09)/.21));
                    sr=sr*1664525+1013904223;
                    double grain=((sr>>8)/16777216.0-.5)*(1.62+ridge*.25);
                    double bkg=bg==1?.18:1;
                    dst[x]=Rgb((2.3+(.55*veil+ridge*(.55+.65*warm))*bkg)*vign+grain,
                        (4.2+(.79*veil+ridge*(.8+.09*warm))*bkg)*vign+grain,
                        (9+ (1.41*veil+ridge*(1.24-.53*warm))*bkg)*vign+grain);
                }
            });
            bm.UnlockBits(data);return bm;
        }

        // Additive, spectrally tinted corona. The broad halo and the photosphere
        // have separate scales so the edge of each star remains crisp.
        public static unsafe Bitmap Sprite(int size,int kind,int rgb=-1)
        {
            Bitmap bm=new Bitmap(size,size,PixelFormat.Format32bppArgb);
            var data=bm.LockBits(new Rectangle(0,0,size,size),ImageLockMode.WriteOnly,bm.PixelFormat);
            for(int y=0;y<size;y++){
                int* row=(int*)data.Scan0+y*data.Stride/4;
                for(int x=0;x<size;x++)
                {
                    double u=(2*x+1.0)/size-1,v=(2*y+1.0)/size-1,r=Math.Sqrt(u*u+v*v);
                    double g;
                    if(kind==0)
                    {
                        double phase=Math.Atan2(v,u);
                        double flare=(Bell(v/.005)*Bell(u/.57)*.17+Bell(u/.004)*Bell(v/.34)*.095);
                        double corona=1+(.06*Math.Sin(17*phase)+.044*Math.Sin(29*phase+2)+.02*Math.Sin(61*phase)) * Bell(r/.36);
                        g=(.170*Bell(r/.52)+.26*Bell(r/.235)+.48*Bell(r/.107)+.69*Bell(r/.059)+flare)*corona*Math.Max(0,1-r*r);
                    }
                    else if(kind==1)g=1.14*Bell(r/.47)+.14*Bell(r/.73);
                    else if(kind==2)g=1.12-.29*Math.Pow(Math.Min(1,r*1.55),4);
                    else if(kind==3)g=.86*Bell(r/.13)+.43*Bell(r/.39)+.12*Bell(r/.66);
                    else if(kind==5)g=Bell(r/.341);
                    else if(kind==6)g=1.07*Bell(r/.114)+.14*Bell(r/.245)+.033*Bell(r/.52);
                    else g=.90*Bell(u/.193)+.095*Bell(u/.42)+.035*Bell(u/.78);
                    if(kind==7)g*=Math.Sin((v+1)*Math.PI*.5);
                    if(kind==2)g*=Math.Min(1,Math.Max(0,(.68-r)*32));
                    int val=C(255*g+.5);row[x]=rgb==-2?(val<<24)|0xffffff:rgb<0?Rgb(val,val,val):
                        ((val*(rgb>>16)+127)/255<<16)|((val*(rgb>>8&255)+127)/255<<8)|((val*(rgb&255)+127)/255);
                }
            }
            bm.UnlockBits(data);return bm;
        }
    }
}
