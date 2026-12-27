using System;
using System.Drawing;
namespace Trisolar {
    // Positions in thousandths of the viewport. Resolution changes leave them intact.
    public sealed class Placement {
        public int[] X={500,500,500,500,234,766,500};
        public int[] Y={500,130,238,779,767,767,905};
        public int[] Size={100,100,100,100,100,100,100};
        public bool Stacked;
        internal void Normalize(){
            var d=new Placement();
            if(X==null||X.Length!=7)X=d.X;
            if(Y==null||Y.Length!=7)Y=d.Y;
            if(Size==null||Size.Length!=7)Size=d.Size;
            for(int i=0;i<7;i++){
                X[i]=Clamp(X[i],0,1000);Y[i]=Clamp(Y[i],0,1000);Size[i]=Clamp(Size[i],50,160);
            }
        }
        internal static int Clamp(int value,int lo,int hi){return Math.Max(lo,Math.Min(hi,value));}
    }
    public sealed partial class Options {
        public Placement Place=new Placement();
        public int MassModel=1;
        internal int Pos(int i,bool horizontal){
            int dx=i==1?ClockX:i>=4?InfoX:0,dy=i==1?ClockY:i>=4?InfoY:0;
            return Placement.Clamp(horizontal?Place.X[i]+10*dx:Place.Y[i]+10*dy,0,1000);
        }
        internal int Magnify(int i){return i==1?ClockSize:Place.Size[i];}
        internal void SetPos(int i,bool horiz,int value){
            var a=horiz?Place.X:Place.Y;
            a[i]+=value-Pos(i,horiz);
        }
        internal void SetSize(int i,int value){
            if(i==1)ClockSize=value;
            else Place.Size[i]=value;
        }
        internal void Arrange(int preset){
            Place=new Placement();InfoX=InfoY=ClockX=ClockY=0;InfoSize=ClockSize=100;
            if(preset==1)Place.Y[0]=553;
            if(preset==2){Place.Stacked=true;Place.Y[1]=86;Place.Y[2]=243;}
        }
    }
}
