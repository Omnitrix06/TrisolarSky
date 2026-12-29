using System;
using System.Globalization;
using System.Text;
namespace Trisolar {
    // Edit in the user's AU / km/s frame. Flight.Init removes the bulk offset and drift on launch.
    sealed class SeedSpace {
        internal double[] Row;
        internal int Selected=3,Plane;
        internal double Span=4,Yaw=-.43,Pitch=.88;
        internal V Center;
        internal static readonly string[] Planes={"XY","XZ","YZ"};
        internal SeedSpace(string text){
            Row=Elements.Values(text);
            if(Row==null)throw new ArgumentException("Invalid seed");
            Fit();
        }
        internal V Vector(int id,int field=1){
            int k=id*7+field;
            return new V(Row[k],Row[k+1],Row[k+2]);
        }
        internal void Fit(){
            Center=new V();
            for(int i=0;i<4;i++)Center+=Vector(i)*.25;
            Span=.02;
            for(int i=0;i<4;i++)Span=Math.Max(Span,1.25*(Vector(i)-Center).Length);
        }
        internal void Rotate(double dx,double dy){
            Yaw+=dx;Pitch=Math.Max(.16,Math.Min(Math.PI*.5,Pitch+dy));
        }
        internal void Zoom(double factor){Span=Math.Max(.0001,Math.Min(2500,Span*factor));}
        internal V Axes(double a,double b,double h){
            return Plane==0?new V(a,b,h):Plane==1?new V(a,h,b):new V(h,a,b);
        }
        internal V Project(V p){
            V v=p-Center;
            double a=Plane==2?v.Y:v.X,b=Plane==0?v.Y:v.Z,h=Plane==0?v.Z:Plane==1?v.Y:v.X;
            double s=Math.Sin(Yaw),c=Math.Cos(Yaw),t=Math.Sin(Pitch),u=Math.Cos(Pitch),r=a*s-b*c;
            return new V(a*c+b*s,r*t-h*u,r*u+h*t);
        }
        internal void Move(double dx,double dy){
            double s=Math.Sin(Yaw),c=Math.Cos(Yaw),r=dy/Math.Sin(Pitch);
            V q=Vector(Selected)+Axes(dx*c+r*s,dx*s-r*c,0);
            int k=Selected*7+1;
            Row[k]=Bound(q.X);Row[k+1]=Bound(q.Y);Row[k+2]=Bound(q.Z);
        }
        static double Bound(double x){return Math.Max(-500,Math.Min(500,x));}
        internal string Text(){
            var b=new StringBuilder();
            for(int i=0;i<28;i++){
                if(i>0)b.Append(i%7==0?Environment.NewLine:"  ");
                b.Append(Row[i].ToString("R",CultureInfo.InvariantCulture));
            }
            return b.ToString();
        }
        internal double Nearest(out int id){
            double d=double.MaxValue;id=-1;
            for(int i=0;i<4;i++)if(i!=Selected){
                double r=(Vector(i)-Vector(Selected)).Length;
                if(r<d){id=i;d=r;}
            }
            return d;
        }
        internal static SeedSpace Exchange(){
            var draft=new SeedSpace(Elements.Format(new Universe(0,1,0,1,new Options{Mode=0,MassModel=1}).F));
            draft.Row[22]=1.3;draft.Row[23]=-.4;draft.Row[24]=0;draft.Fit();return draft;
        }
    }

    // One transient run, advanced in small batches only while the editor is open.
    sealed class OrbitTrial {
        const int Stride=20;
        internal readonly Universe Run;
        internal readonly V[,] Path=new V[4,1150];
        internal int Count;
        internal string Transfer="";
        readonly V offset;
        readonly bool stopAtDeath;
        internal OrbitTrial(SeedSpace draft,Options o){
            var text=draft.Text();
            if(!Elements.Read(text,new Flight()))throw new ArgumentException("Invalid seed");
            var copy=new Options{Mode=o.Mode,Custom=true,Elements=text,EvolutionMode=o.EvolutionMode,Cage=o.Cage,RestartBreakup=o.RestartBreakup,
                EscapeAU=o.EscapeAU,LightA=o.LightA,LightB=o.LightB,LightC=o.LightC};
            stopAtDeath=!o.ContinueAfterDeath;
            Run=new Universe(o.Mode==3?2:o.Mode,1,0,1,copy);
            offset=draft.Vector(0)-Run.P[0]*Flight.AU;Sample();
        }
        void Sample(){
            for(int i=0;i<4;i++)Path[i,Count]=Run.P[i]*Flight.AU+offset;
            Count++;
        }
        internal bool Done {get{return Run.Years>=12||Run.F.Active||Run.Escape||stopAtDeath&&Run.Dead||Count>=Path.GetLength(1);}}
        internal void Step(){
            if(Done)return;
            for(int i=0;i<Stride&&!Done;i++){
                int last=Run.LastHost,changes=Run.Transfers;
                Run.Advance(Flight.DT,stopAtDeath);
                if(Run.Transfers>changes&&Transfer=="")
                    Transfer=Universe.Stars[last]+" → "+Universe.Stars[Run.Host]+"  ·  "+Run.Years.ToString("F2");
            }
            Sample();
        }
    }
}
