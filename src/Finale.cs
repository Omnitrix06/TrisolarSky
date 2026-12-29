using System;
using System.Drawing;
using System.Threading;

namespace Trisolar
{
    sealed partial class Scene
    {
        float focus;
        readonly FinaleView finale=new FinaleView();
        uint globe;
        Layer map;
        float mapScale;
        bool mapEnglish;
        // Reserve the whole shot, including its first zero-zoom frame.
        internal bool CloseupActive {get{
            if(U.Shot!=null)return true;
            return O.Planet&&(O.EndFocus||PreviewFocus&&preparing==null)&&
                (Split!=null||U.F.Active||U.Dead&&U.EndSeconds<6);
        }}
        internal float EndFocus{
            get{
                if(U.Shot!=null)return U.Shot.Opacity();
                if(!CloseupActive)return 0;
                if(Split!=null)return (float)Math.Min(1,Split.Seconds/.65);
                if(!U.Dead)return 0;
                double t=Math.Max(0,Math.Min(1,Math.Min(U.EndSeconds/1.25,(6-U.EndSeconds)/1.45)));
                return (float)(t*t*(3-2*t));
            }
        }
        // One pending map, one completed front buffer. The worker never touches the
        // live integrator, OpenGL, or the pixels currently being displayed.
        sealed class Projection {
            internal FieldMap Back;
            readonly ClimateGrid climate;
            readonly Particles cloud;
            readonly WaitCallback project;
            internal volatile bool Done;
            bool fixedView;
            internal double Air,Low,High,Closest;
            internal Projection(int width,Particles source){
                Back=new FieldMap(width);
                if(source==null)climate=new ClimateGrid(0);else cloud=new Particles(source);
                project=Raster;
            }
            void Raster(object state){
                if(cloud==null)Back.Thermal(climate,Air);else Back.Density(cloud,fixedView);
                Done=true;
            }
            internal void Start(Universe u,V right,V down,V front,bool locked){
                Done=false;fixedView=locked;
                if(cloud==null){
                    climate.TakeSurface(u.Grid);
                    Low=climate.Min;High=climate.Max;Air=u.Air;
                }else{
                    cloud.Publish(u.F.Cloud);Closest=cloud.Closest;
                }
                Back.Camera(right.X,right.Y,right.Z,down.X,down.Y,down.Z,front.X,front.Y,front.Z);
                if(!ThreadPool.QueueUserWorkItem(project))Raster(null);
            }
        }
        Projection projection;
        bool pending,lockedField;
        double shownMin,shownMax,shownAir,shownClosest;
        FieldMap field;
        Universe rendered;
        Particles mappedCloud;
        double lastFrame;
        GL.StarVertex[] particles;
        void DrawMassPoints(float x,float y,float r){
            if(particles==null)particles=new GL.StarVertex[Particles.Count*4];
            float d=Math.Max(1.25f,2.15f*scale);
            uint tint=0xff000000u|(uint)(222*focus*fade)|((uint)(232*focus*fade)<<8)|((uint)(255*focus*fade)<<16);
            for(int n=0;n<Particles.Count;n++){
                float a=x+(float)field.Markers[n*2]*r,b=y+(float)field.Markers[n*2+1]*r;
                for(int j=0;j<4;j++){
                    short u=(short)(j==1||j==2?1:0),v=(short)(j>=2?1:0);
                    particles[4*n+j]=new GL.StarVertex{X=a+(2*u-1)*d,Y=b+(2*v-1)*d,U=u,V=v,Rgba=tint};
                }
            }
            GL.Bind(Sprite(2));GL.Stars(particles,Particles.Count,0,0);
        }
        V lastRight,lastDown;
        Layer key;
        string keyText;
        long keyTick;
        float keyScale;
        // Both renderers consume the same projected particles. DComp needs
        // premultiplied BGRA, while the GL fallback uses straight alpha.
        Bitmap density;
        int revision,glRevision,layerRevision;
        unsafe void DensityLayer(Composition path,float x,float y,float r,float alpha){
            int n=field.Size;
            if(density==null)density=new Bitmap(n,n,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            if(revision!=layerRevision){
                var bits=density.LockBits(new Rectangle(0,0,n,n),System.Drawing.Imaging.ImageLockMode.WriteOnly,density.PixelFormat);
                try{
                    for(int j=0;j<n;j++){
                        int* row=(int*)((byte*)bits.Scan0+j*bits.Stride);
                        for(int i=0;i<n;i++){
                            int p=field.Pixels[j*n+i],a=(int)((uint)p>>24);
                            row[i]=(a<<24)|((((p>>16&255)*a+127)/255)<<16)|
                                   ((((p>>8&255)*a+127)/255)<<8)|((p&255)*a+127)/255;
                        }
                    }
                }finally{density.UnlockBits(bits);}
                layerRevision=revision;
            }
            path.Image(density,revision,density,x-r,y-r,2*r/n,alpha,Rectangle.Empty);
        }
        void ReleaseField(){
            if(field==null)return;
            projection=null;pending=false;
            if(density!=null){density.Dispose();density=null;}
            revision=glRevision=layerRevision=0;
            field=null;particles=null;rendered=null;mappedCloud=null;GL.Free(ref globe);
            if(key!=null){key.Dispose();key=null;keyText=null;}
        }
        void DrawField(){
            bool broken=Split!=null,locked=CloseupActive;
            double frame=broken?Split.Seconds:U.Time;
            int width=broken?192:Math.Max(224,Math.Min(448,(int)(405*scale)));
            if(field==null||field.Size!=width||rendered!=U||mappedCloud!=U.F.Cloud||lockedField!=locked){
                lockedField=locked;
                ReleaseField();field=new FieldMap(width);mappedCloud=U.F.Cloud;
                if(Interactive)projection=new Projection(width,broken?Split.Model:null);
            }
            if(pending&&projection.Done){
                var old=field;field=projection.Back;projection.Back=old;
                shownMin=projection.Low;shownMax=projection.High;shownAir=projection.Air;shownClosest=projection.Closest;
                revision++;pending=false;
            }
            double interval=broken?1e-10:Universe.Rate*(Example==8?.78:O.Speed)*.033;
            if(!pending&&(rendered!=U||Math.Abs(frame-lastFrame)>=interval||!locked&&(right-lastRight).Sq+(down-lastDown).Sq>.00002)){
                if(Interactive){
                    pending=true;projection.Start(U,right,down,front,locked);
                }else{
                    field.Camera(right.X,right.Y,right.Z,down.X,down.Y,down.Z,front.X,front.Y,front.Z);
                    if(broken){field.Density(Split.Model,locked);shownClosest=Split.Model.Closest;}
                    else{field.Thermal(U.Grid,U.Air);shownMin=U.Grid.Min;shownMax=U.Grid.Max;shownAir=U.Air;}
                    revision++;
                }
                rendered=U;lastFrame=frame;lastRight=right;lastDown=down;
            }
            if(revision==0){if(broken)Sun(3);return;}
            float px=(float)star[3].X,py=(float)star[3].Y;
            float wide=scale*(float)Math.Min(70,Math.Max(6,field.Extent*4));
            if(Composition.Current!=null){
                DensityLayer(Composition.Current,px,py,wide,fade);return;
            }
            if(glRevision!=revision){globe=GL.UploadField(field,globe);glRevision=revision;}
            if(broken&&focus<1)GL.Field(globe,px,py,wide,(1-focus)*fade);
            if(focus<=0)return;
            // Fade the live detail in at a fixed screen position. It must not
            // inherit the automatic wide shot's pan, scale or mouse tracking.
            float x=w*.5f,y=h*.5f,r=scale*(broken?244:207);
            GL.Field(globe,x,y,r,focus*fade);
            if(broken&&focus>.05f)DrawMassPoints(x,y,r);
            if(!O.Clean&&O.SkyEvents&&focus>.2f){
                long tick=System.Diagnostics.Stopwatch.GetTimestamp()/(System.Diagnostics.Stopwatch.Frequency/8);
                if(key==null||keyTick!=tick||keyScale!=scale){FieldKey(broken);keyTick=tick;}
                key.At(x-Math.Min(w*.345f,531*scale),y-52*scale,focus*fade*O.InfoOpacity*.01f);
            }
        }
        void FieldKey(bool broken){
            if(key==null||keyScale!=scale){
                if(key!=null)key.Dispose();
                key=new Layer(318,134,scale);keyScale=scale;keyText=null;
            }
            string title=O.English?(broken?"Relative column density":"Surface temperature  /  °C"):broken?"投影面密度  /  初始均值":"表层温度    /    °C";
            string lo=broken?"0":(shownMin-273.15).ToString("F1");
            string hi=broken?field.Peak.ToString("F2")+" ×":(shownMax-273.15).ToString("F1");
            string note=broken?(O.English?"Closest  ":"最近星心距  ")+shownClosest.ToString("F2")+" R★":(O.English?"Atmosphere    ":"大气余量    ")+shownAir.ToString("P1");
            string tag=title+lo+hi+note;
            if(keyText!=tag){
                keyText=tag;
                key.Redraw(g=>{
                    using(var font=new Font("Microsoft YaHei UI",16,GraphicsUnit.Pixel))
                    using(var small=new Font("Microsoft YaHei UI",14,GraphicsUnit.Pixel))
                    using(var ink=new SolidBrush(Color.FromArgb(226,206,227,246)))
                    using(var bar=new Bitmap(256,1)){
                        g.DrawString(title,font,ink,27,9);
                        for(int i=0;i<256;i++)bar.SetPixel(i,0,Color.FromArgb(field.Ramp[i]));
                        g.DrawImage(bar,new Rectangle(29,46,256,8));
                        g.DrawString(lo,small,ink,27,63);
                        g.DrawString(hi,small,ink,286-g.MeasureString(hi,small).Width,63);
                        g.DrawString(note,small,ink,27,99);
                    }
                });
            }
        }
        void Overview(){
            if(map==null||mapScale!=scale||mapEnglish!=O.English){
                mapEnglish=O.English;
                if(map!=null)map.Dispose();
                mapScale=scale;
                map=new Layer(240,264,scale);
                map.Redraw(g=>{
                    using(var bg=new SolidBrush(Color.FromArgb(140,5,14,28)))
                    using(var pen=new Pen(Color.FromArgb(103,144,185,210),1))
                    using(var font=new Font("Microsoft YaHei UI",15,GraphicsUnit.Pixel))
                    using(var ink=new SolidBrush(Color.FromArgb(190,181,210,229))){
                        g.FillEllipse(bg,11,11,218,218);g.DrawEllipse(pen,11,11,218,218);
                        pen.Color=Color.FromArgb(48,137,182,215);
                        g.DrawEllipse(pen,63,63,114,114);
                        g.DrawLine(pen,13,120,227,120);g.DrawLine(pen,120,13,120,227);
                        string text=O.English?"System":"星系全景";
                        g.DrawString(text,font,ink,120-g.MeasureString(text,font).Width/2,235);
                    }
                });
            }
            float x=w*.5f+Math.Min(w*.345f,531*scale),y=h*.5f-64*scale;
            float alpha=(focus-.08f)/.92f*fade*O.InfoOpacity*.01f;
            map.At(x,y+12*scale,alpha);
            GL.Plus();
            for(int i=0;i<4;i++){
                float dx=(float)finale.X[i],dy=(float)finale.Y[i];
                float px=x+dx*102*scale,py=y+dy*102*scale;
                if((finale.Outside&(1<<i))!=0){
                    GL.Leader(px,py,dx*11*scale,dy*11*scale,1.4f*scale,alpha);
                    GL.Plus();
                }
                Flare(3,px,py,scale*24,color[i,0],color[i,1],color[i,2],alpha*.72f);
                Flare(2,px,py,scale*6,color[i,0],color[i,1],color[i,2],alpha);
            }
        }
    }
}
