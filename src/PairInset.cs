using System;
using System.Drawing;
using System.Globalization;

namespace Trisolar {
    sealed partial class Scene {
        internal double CloudExtent {get{return Split!=null&&revision>0?Math.Max(1,field.Extent):1;}}
        internal void FrameGroup(PairTracker pair,PairTracker.Group g){
            pair.Project(g,U.F,right.X,right.Y,right.Z,down.X,down.Y,down.Z,front.X,front.Y,front.Z,CloudExtent);
        }
        // Reuse the density map already projected for the main view.
        internal void InsetCloud(float x,float y,float r,float alpha){
            if(revision==0)return;
            if(Composition.Current!=null)DensityLayer(Composition.Current,x,y,r,alpha);
            else GL.Field(globe,x,y,r,alpha);
        }
    }

    sealed partial class Hud {
        internal readonly PairTracker pair=new PairTracker();
        static readonly string[] CNPair={"静止","靠近","远离","投影遮掩","相撞","近掠","吞噬","解体","残余行星"};
        static readonly string[] ENPair={"Still","Closing","Receding","Overlap","Contact","Flyby","Consumed","Disrupted","Remnant"};
        static string Body(int i,bool en){return i==3?(en?"Planet":"行星"):i==0?"α":i==1?"β":"γ";}
        sealed class Window:IDisposable {
            internal Layer Sky,Caption;
            internal int Key=-1;
            internal long ReadAt,Reading;
            internal bool Km;
            public void Dispose(){if(Sky!=null)Sky.Dispose();if(Caption!=null)Caption.Dispose();}
        }
        readonly Window[] windows={new Window(),new Window()};
        readonly Layer[] dots=new Layer[4],tags=new Layer[4];
        readonly double[] levels=new double[3];
        readonly int[] starStyles=new int[3];
        readonly int[] tagKind=new int[4];
        Bitmap leadInk;
        int[] diskPixels;
        long planetStamp;
        bool pairEnglish,markerDot,fragments;
        void ClearDot(int i){
            if(dots[i]!=null){dots[i].Dispose();dots[i]=null;}
            if(tags[i]!=null){tags[i].Dispose();tags[i]=null;}
        }
        void Back(Window panel,Bitmap sky,bool second){
            panel.Sky=new Layer(232,164,scale);
            panel.Sky.Redraw(g=>{
                if(second){g.TranslateTransform(232,0);g.ScaleTransform(-1,1);}
                if(sky==null){using(var fallback=Sky.Galaxy(116,82,0))g.DrawImage(fallback,1,1,230,162);}
                else g.DrawImage(sky,1,1,230,162);
                if(second){g.ScaleTransform(-1,1);g.TranslateTransform(-232,0);}
                var random=new Random(second?317:821);
                using(var ink=new SolidBrush(Ice))for(int j=0;j<163;j++){
                    float r=j%19==0?1.7f:j%4==0?1.2f:.85f;
                    ink.Color=Color.FromArgb(43+random.Next(112),Ice);
                    g.FillEllipse(ink,random.Next(3,228),random.Next(3,160),r,r);
                }
                using(var shade=new SolidBrush(Color.FromArgb(100,3,8,16)))g.FillRectangle(shade,1,1,230,29);
                using(var p=new Pen(Color.FromArgb(77,Muted)))g.DrawRectangle(p,1,1,230,162);
            });
        }
        void Caption(Window panel,PairTracker.Group g,long ms){
            bool km=g.Distance*Flight.AU<.01;
            long value=(long)Math.Round(g.Distance*(km?Flight.KM:Flight.AU*1000));
            int key=(pairEnglish?256:0)+g.Status*16+4*g.Leading()+g.Following();
            if(panel.Key==key&&km==panel.Km&&(value==panel.Reading||(ms>=panel.ReadAt&&ms-panel.ReadAt<100)))return;
            panel.Key=key;panel.Reading=value;panel.ReadAt=ms;panel.Km=km;
            if(panel.Caption==null)panel.Caption=new Layer(224,28,scale);
            PaintCaption(panel,g);
        }
        void PaintCaption(Window panel,PairTracker.Group g){
            panel.Caption.Redraw(canvas=>{
                string who=Body(g.Leading(),pairEnglish)+" · "+Body(g.Following(),pairEnglish);
                string hint=(pairEnglish?ENPair:CNPair)[g.Status];
                string number=panel.Km?panel.Reading.ToString("N0",CultureInfo.InvariantCulture)+" km":
                    (panel.Reading*.001).ToString("0.000",CultureInfo.InvariantCulture)+" AU";
                Label(canvas,who+"  "+hint,7,14,pairEnglish?12:14,"Microsoft YaHei UI",Ice,238,StringAlignment.Near);
                Label(canvas,number,217,14,panel.Km?13:15,"Segoe UI",White,244,StringAlignment.Far);
            });
        }
        internal void Disc(Scene scene,int i,float x,float y,float k,float alpha,long ms){
            var f=scene.U.F;
            float r=(float)pair.R[i];
            if(i==3&&f.Consumed)return;
            if(i==3&&f.Cloud!=null){
                scene.InsetCloud(x,y,(float)(r*k*scene.CloudExtent),alpha);
                if(f.Dispersed||r>=1)return;
            }
            bool mark=i==3&&r<=1;
            double level=i==3?0:PairTracker.Surface(f,i);
            bool small=r<=8;
            int style=(small?1:0)+(scene.O.Halos?2:0);
            if(dots[i]==null||(i==3?mark!=markerDot||!mark&&(ms<planetStamp||ms-planetStamp>=66):levels[i]!=level||starStyles[i]!=style)){
                if(dots[i]==null)dots[i]=new Layer(PairTracker.Size,PairTracker.Size,1);
                if(diskPixels==null)diskPixels=new int[PairTracker.Size*PairTracker.Size];
                int rgb=scene.O.BodyColor(i).ToArgb();
                if(i==3){
                    markerDot=mark;planetStamp=ms;
                    pair.Disc(diskPixels,rgb,mark?1:level,!mark);
                }else{
                    levels[i]=level;starStyles[i]=style;
                    pair.Star(diskPixels,rgb,level,i,small,scene.O.Halos);
                }
                dots[i].SetPixels(diskPixels);
            }
            float pixels=mark?Math.Max(1.55f*k,1.35f):i==3?r*k:Math.Max(r*k,Math.Max(1.55f,1.92f*k));
            if(i!=3)pixels*=(float)PairTracker.StarExtent(small);
            dots[i].Place(x-pixels,y-pixels,alpha,2*pixels/PairTracker.Size);
        }
        void Tag(int i,float left,float top,float k,float z,float alpha){
            int kind=pair.Pin[i]?pair.Label[i]:-1;
            if(tags[i]==null||tagKind[i]!=kind)MakeTag(i,kind);
            if(kind>=0){
                float x=(kind&1)==0?70:14,y=kind<2?42:16;
                tags[i].Place(left+((float)pair.X[i]-x)*k,top+((float)pair.Y[i]-y)*k,alpha,z*.5f);
                return;
            }
            float tx=PairTracker.AnchorX(pair.Label[i]),ty=PairTracker.AnchorY(pair.Label[i]);
            float dx=tx-(float)pair.X[i],dy=ty-(float)pair.Y[i];
            float len=(float)Math.Sqrt(dx*dx+dy*dy);
            float end=i==3?19:10,start=(float)pair.R[i]+4;
            if(len>start+end){
                float x=left+(tx-dx*end/len)*k,y=top+(ty-dy*end/len)*k;
                float u=-(len-start-end)*k/len,thick=Math.Max(.8f,.9f*k);
                if(Composition.Current!=null){
                    if(leadInk==null){
                        leadInk=new Bitmap(4,4);
                        using(var ink=Graphics.FromImage(leadInk))ink.Clear(Ice);
                    }
                    Composition.Current.Stroke(leadInk,x,y,dx*u,dy*u,thick,alpha*.54f);
                }else GL.Leader(x,y,dx*u,dy*u,thick,alpha*.6f);
            }
            tags[i].At(left+tx*k,top+ty*k,alpha,z*.5f);
        }
        void MakeTag(int i,int kind){
            tagKind[i]=kind;
            if(tags[i]==null)tags[i]=new Layer(84,58,scale*2);
            tags[i].Redraw(g=>{
                Color ink=i==3?planetInk:Hues[i];
                float x=42,y=29;
                if(kind>=0){
                    int sx=(kind&1)==0?-1:1,sy=kind<2?-1:1;
                    x=42-28*sx;y=29-13*sy;
                    float arm=PairTracker.Shelf(i)*sx;
                    Locator(g,x,y,PairTracker.Ring,sx*PairTracker.Bend,sy*PairTracker.Bend,arm,Color.FromArgb(165,ink));
                    x+=sx*PairTracker.Bend+arm*.5f;y+=sy*PairTracker.Bend-PairTracker.Rise(i);
                    ink=Ice;
                }
                string name=i==3&&fragments?(pairEnglish?"Debris":"碎片"):Body(i,pairEnglish);
                Label(g,name,x,y,i==3?(pairEnglish?13:14):18,i==3?"Microsoft YaHei UI":"Segoe UI",ink,231);
            });
        }
        internal void ClosePair(Scene scene,V[] pos,long ticks,float fade,bool live){
            Options o=scene.O;
            if(!live||!o.PairInset||!o.SpeedBars||o.Clean||o.Minimal||!o.Suns){pair.Clear();return;}
            long ms=ticks/TimeSpan.TicksPerMillisecond;
            for(int i=0;i<4;i++){pair.ScreenX[i]=pos[i].X;pair.ScreenY[i]=pos[i].Y;}
            int count=o.Planet&&(!scene.U.Shattered||scene.U.F.Cloud!=null)?4:3;
            if(!pair.Find(count,w,h,56*scale,76*scale,ms)||fade<=0)return;
            if(pairEnglish!=o.English||fragments!=scene.U.F.Dispersed){
                pairEnglish=o.English;fragments=scene.U.F.Dispersed;ClearDot(3);
            }
            float gap=72*scale*o.InfoSize*.01f*o.Magnify(5)*.01f;
            int n=pair.Second.Mask==0?1:2;
            float y=Py(o,5),room=Math.Max(y,h-y)-gap;
            float z=Math.Min(Math.Min(1.6f,Math.Max(.8f,gap/(72*scale))),room/(174*n*scale));
            float k=scale*z,left=(float)Math.Round(Math.Max(6*k,Math.Min(w-238*k,Px(o,5)-116*k)));
            bool up=y>=gap+174*k*n;
            for(int m=0;m<n;m++){
                PairTracker.Group g=m==0?pair.First:pair.Second;
                float alpha=fade*o.InfoOpacity*.01f*g.Opacity;
                if(alpha<=0)continue;
                scene.FrameGroup(pair,g);
                Window panel=windows[m];
                if(panel.Sky==null)Back(panel,scene.SkyLayer.GalaxyPlate,m!=0);
                Caption(panel,g,ms);
                float top=(float)Math.Round(up?y-gap-(164+174*m)*k:y+gap+174*m*k);
                panel.Sky.Place(left,top,alpha,z);
                panel.Caption.Place(left+4*k,top+2*k,alpha,z);
                for(int j=0;j<g.Count;j++)if(pair.Order[j]!=3||!scene.U.F.Consumed)Tag(pair.Order[j],left,top,k,z,alpha);
                for(int j=0;j<g.Count;j++){
                    int i=pair.Order[j];
                    Disc(scene,i,left+(float)pair.X[i]*k,top+(float)pair.Y[i]*k,k,alpha,ms);
                }
            }
        }
    }
}
