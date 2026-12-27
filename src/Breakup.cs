using System;

namespace Trisolar
{
    // This adapter keeps the observatory and desktop camera on the same state.
    sealed class Breakup
    {
        public const int N=Particles.N;
        public readonly Particles Model;
        public readonly V[] P=new V[N];
        public double Seconds{get{return Model.Seconds;}}
        public V Centre{get{return Point(Model.Centre,0);}}
        public V Location(int i){return i<3?P[i]:Centre;}
        static V Point(double[] a,int i){return new V(a[i],a[i+1],a[i+2]);}
        public Breakup(Universe u){Model=u.F.Cloud;Update();}
        public void Update(){
            for(int i=0;i<N;i++)P[i]=Point(Model.P,i*3);
        }
    }

    sealed partial class Scene
    {
        public Breakup Split;
        void Signals(){
            for(int i=0;i<3;i++){
                bool close=(U.StillMask&(1<<i))!=0;
                if(!U.Triple&&!U.Aligned&&!close)continue;
                V d=star[i]-star[3],n=new V(-d.Y,d.X).Unit;
                if(d.Length<8)continue;
                if(Composition.Current!=null){
                    Composition.Current.Next().Beam(Composition.Current,star[3],d,n,scale,close,fade*O.InfoOpacity*.01f);
                    continue;
                }
                for(int j=0;j<13;j++){
                    double t=j/12.0;
                    float q=(float)(fade*O.InfoOpacity*.01*Math.Sin(t*Math.PI)*(close?.59:.29));
                    Pair(j,star[3]+d*t,n,scale*(close?6:3.6),q,q*(close?.32f:.76f),q*.35f);
                }
                GL.Bind(Sprite(4));GL.Strip(mesh,26);
            }
        }
    }
}
