using System;
using System.Drawing;

namespace Trisolar
{
    // A fixed time axis, independent of the number of tail samples available.
    // Store measured speeds, including their timestamps, not position differences.
    sealed partial class VelocityTrace
    {
        internal const int Stride=40, Capacity=200;
        internal const double Window=990*Universe.HistorySeconds*Universe.Rate;
        readonly double[] time=new double[Capacity];
        readonly float[] height=new float[3*Capacity];
        int head,count;
        internal static float Y(double speed){return (float)(35-26*Math.Tanh((speed-.84)*1.38));}
        int Latest {get{return (head+Capacity-1)%Capacity;}}
        internal double Stamp {get{return time[Latest];}}
        internal float Tip(int star){return height[Latest*3+star];}
        internal static float Distance(double elapsed){return (float)(372*elapsed/Window);}
        internal void Record(double stamp,V[] speeds){
            time[head]=stamp;
            for(int j=0;j<3;j++)height[3*head+j]=Y(speeds[j].Length);
            head=(head+1)%Capacity;
            if(count<Capacity)count++;
        }
        internal int Path(int star,double now,float tip,PointF[] path){
            path[0]=new PointF(380,tip);
            int used=1;
            for(int k=0;k<count;k++){
                int i=(head+Capacity-1-k)%Capacity;
                double age=now-time[i];
                if(age<=0)continue;
                float x=380-Distance(age),y=height[i*3+star];
                if(x<=8){
                    PointF newer=path[used-1];
                    path[used++]=new PointF(8,newer.Y+(y-newer.Y)*(newer.X-8)/(newer.X-x));
                    break;
                }
                path[used++]=new PointF(x,y);
            }
            // GDI+ DrawLines has no count overload. Never extend a young trace into unobserved time.
            for(int i=used;i<path.Length;i++)path[i]=path[used-1];
            return used;
        }
    }
}
