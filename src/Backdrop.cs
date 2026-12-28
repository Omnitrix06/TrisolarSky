using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace Trisolar
{
    sealed partial class GL
    {
        [DllImport(Lib)]static extern void glTranslatef(float x,float y,float z);
        // Only the distant stars are static. Keep these vertices on the GPU when
        // buffer objects are available. Older drivers use the array path below.
        public sealed class StarBuffer:IDisposable {
            const int ArrayBuffer=0x8892,StaticDraw=0x88e4;
            delegate void Generate(int count,out uint id);
            delegate void BindBuffer(int type,uint id);
            delegate void UploadBuffer(int type,IntPtr size,IntPtr data,int usage);
            delegate void Delete(int count,ref uint id);
            readonly BindBuffer bind;
            readonly Delete delete;
            readonly UploadBuffer upload;
            uint id;
            public StarBuffer(){
                try {
                    bind=Target.Load<BindBuffer>("glBindBuffer");
                    delete=Target.Load<Delete>("glDeleteBuffers");
                    upload=Target.Load<UploadBuffer>("glBufferData");
                    Target.Load<Generate>("glGenBuffers")(1,out id);
                }catch(NotSupportedException){}
            }
            public unsafe bool Draw(StarVertex[] data,int count,float x,float y,bool changed){
                if(id==0)return false;
                bind(ArrayBuffer,id);
                if(changed){
                    fixed(StarVertex* ptr=data)upload(ArrayBuffer,(IntPtr)(sizeof(StarVertex)*data.Length),(IntPtr)ptr,StaticDraw);
                    if(glGetError()!=0){bind(ArrayBuffer,0);Dispose();return false;}
                }
                glTranslatef(x,y,0);
                Batch(null,count*4,true);
                glLoadIdentity();bind(ArrayBuffer,0);
                return true;
            }
            public void Dispose(){if(id!=0){delete(1,ref id);id=0;}}
        }
        public struct StarVertex { public uint Rgba; public float X,Y; public short U,V; }
        public static unsafe void Stars(StarVertex[] quads,int count,float x,float y)
        {
            if(count<=0)return;
            glTranslatef(x,y,0);
            fixed(StarVertex* p=quads)Batch(p,count*4,true);
            glLoadIdentity();
        }
    }

    // Two stable, nested sets of background stars. Varying the density adjusts
    // the draw count. Only the nearer set needs per-star colour updates.
    sealed class StarSheet:IDisposable
    {
        struct PointLight { public float R,G,B,Phase,Rate; }
        readonly PointLight[] colors;
        readonly GL.StarVertex[] quads;
        readonly bool near;
        readonly float extent;
        internal float Extent{get{return extent;}}
        int previous=-1,prepared;
        GL.StarBuffer buffer;
        bool pulsating;
        double lastBlink=-1;
        public StarSheet(int w,int h,bool close)
        {
            near=close;
            double scale=Math.Pow(Math.Min(h,w*.82)/1080.0,.68);
            extent=(float)((near?55:15)*scale);
            double area=(w+2*extent)*(h+2*extent)/Math.Max(.5,scale);
            int n=(int)Math.Min(near?2500:72000,area*(near?.00033:.012));
            colors=new PointLight[n];quads=new GL.StarVertex[n*4];
            var rnd=new Random(near?7386:53869);
            for(int i=0;i<n;i++){
                float x=(float)(rnd.NextDouble()*(w+2*extent)-extent);
                float y=(float)(rnd.NextDouble()*(h+2*extent)-extent);
                double mag=Math.Pow(rnd.NextDouble(),6);
                float size=(float)Math.Max(1.55,(near?7+6*mag:1.85+2.7*mag)*scale);
                float brightness=(float)(near?.31+.51*mag+.24*rnd.NextDouble():.052+.24*mag+.10*rnd.NextDouble());
                float hue=(float)rnd.NextDouble()-.39f;
                colors[i]=new PointLight{R=brightness*(1-.40f*hue),G=brightness,B=brightness*(1+.49f*hue),
                    Phase=(float)(rnd.NextDouble()*6.28),Rate=(float)(.43+rnd.NextDouble()*1.34)};
                for(int j=0;j<4;j++){
                    int u=(j==1||j==2)?1:0,v=j>1?1:0;
                    quads[i*4+j]=new GL.StarVertex{X=x+size*(2*u-1),Y=y+size*(2*v-1),U=(short)u,V=(short)v};
                }
            }
        }
        static uint Channel(float x){return (uint)Math.Min(255,x*255+.5f);}
        public void Draw(Options o,double shift,double t)
        {
            bool animate=near&&o.Twinkle;
            int count=colors.Length*o.StarCount/200;
            bool changed=prepared<count||previous!=o.StarLight||animate!=pulsating||(animate&&t-lastBlink>=.05);
            if(changed){
                lastBlink=t;
                float power=o.StarLight*.01f;
                prepared=near?count:colors.Length;
                for(int i=0;i<prepared;i++){
                    PointLight c=colors[i];
                    float a=animate?power*(float)(.83+.25*Math.Sin(t*c.Rate+c.Phase)):power;
                    uint color=0xff000000u|Channel(a*c.R)|(Channel(a*c.G)<<8)|(Channel(a*c.B)<<16);
                    for(int k=i*4;k<i*4+4;k++)quads[k].Rgba=color;
                }
                previous=o.StarLight;pulsating=animate;
            }
            float x=extent*(float)Math.Sin(shift),y=.66f*extent*(float)Math.Sin(.76*shift);
            if(!near&&buffer==null)buffer=new GL.StarBuffer();
            if(buffer==null||!buffer.Draw(quads,count,x,y,changed))GL.Stars(quads,count,x,y);
        }
        // Distant stars are static relative to the galaxy. Stamp them once
        // at pixel centres, using the same sprite and bilinear sampling as GL.
        internal unsafe void Bake(Bitmap plate,Options o){
            int w=plate.Width,h=plate.Height;
            using(var point=Sky.Sprite(64,5)){
                var map=point.LockBits(new Rectangle(0,0,64,64),ImageLockMode.ReadOnly,point.PixelFormat);
                try{
                    var dst=plate.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadWrite,plate.PixelFormat);
                    try{
                        int count=colors.Length*o.StarCount/200;
                        float p=o.StarLight*.01f;
                        for(int i=0;i<count;i++){
                            var a=quads[4*i];var z=quads[4*i+2];var c=colors[i];
                            int r=(int)Channel(p*c.R),g=(int)Channel(p*c.G),b=(int)Channel(p*c.B);
                            float scale=64/(z.X-a.X);
                            int left=Math.Max(0,(int)Math.Ceiling(a.X-.5)),right=Math.Min(w,(int)Math.Ceiling(z.X-.5));
                            int top=Math.Max(0,(int)Math.Ceiling(a.Y-.5)),bottom=Math.Min(h,(int)Math.Ceiling(z.Y-.5));
                            for(int y=top;y<bottom;y++){
                                int* row=(int*)((byte*)dst.Scan0+y*dst.Stride);
                                float v=Math.Min(63,Math.Max(0,(y+.5f-a.Y)*scale-.5f));
                                int j=(int)v;float fy=v-j;
                                byte* line=(byte*)map.Scan0+j*map.Stride;
                                byte* next=j<63?line+map.Stride:line;
                                for(int x=left;x<right;x++){
                                    float u=Math.Min(63,Math.Max(0,(x+.5f-a.X)*scale-.5f));
                                    int l=(int)u*4,t=Math.Min(252,l+4);float fx=u-(int)u;
                                    float v0=line[l]+fx*(line[t]-line[l]);
                                    float v1=next[l]+fx*(next[t]-next[l]);
                                    int k=(int)(v0+fy*(v1-v0)+.5f);if(k==0)continue;
                                    int px=row[x];
                                    row[x]=unchecked((int)0xff000000)|
                                        (Math.Min(255,(px>>16&255)+(r*k+127)/255)<<16)|
                                        (Math.Min(255,(px>>8&255)+(g*k+127)/255)<<8)|
                                        Math.Min(255,(px&255)+(b*k+127)/255);
                                }
                            }
                        }
                    }finally{plate.UnlockBits(dst);}
                }finally{point.UnlockBits(map);}
            }
        }
        int lastKey=-1;
        Composition lastOwner;
        public void Compose(Composition path,Options o,double shift,double time){
            var group=path.StarGroup();
            float x=extent*(float)Math.Sin(shift),y=.66f*extent*(float)Math.Sin(.76*shift);
            group.Place(path,x,y,1,1,1);
            int key=(o.StarCount*181+o.StarLight)*2+(o.Twinkle?1:0);
            bool reload=lastOwner!=path||lastKey!=key;
            if(!reload&&!o.Twinkle)return;
            int count=colors.Length*o.StarCount/200;
            for(int i=0;i<count;i++){
                if(i==path.Stars.Count)path.Stars.Add(new Composition.Tile(path,group.visual));
                PointLight c=colors[i];
                // Match the 8-bit output. Skip opacity commits that would round to the same value.
                float strength=o.Twinkle?(int)((.83+.25*Math.Sin(time*c.Rate+c.Phase))*(255/1.08)+.5)/255f:1;
                var t=path.Stars[i];
                if(reload){
                    float p=o.StarLight*(o.Twinkle?.0108f:.01f);
                    var q=quads[4*i];float r=(quads[4*i+1].X-q.X)*.5f;
                    path.Light(t,6,q.X+r,q.Y+r,r,p*c.R,p*c.G,p*c.B,strength);
                }else t.SetAlpha(path,strength);
            }
            if(reload)for(int i=count;i<path.Stars.Count;i++)path.Stars[i].SetAlpha(path,0);
            lastKey=key;lastOwner=path;
        }
        public void Dispose(){if(buffer!=null)buffer.Dispose();}
    }

    sealed class Backdrop:IDisposable
    {
        public static readonly string[] Names={"经典银河","微光银河","冷暖星云","旋涡星系","纯黑底色","本地图片"};
        uint texture,point,glint;
        Bitmap galaxy;
        internal Bitmap GalaxyPlate {get{return galaxy;}}
        int galaxyMode=-1,textureKey=-1;
        static bool Stars(Options o){return o.StarField&&o.StarCount>0&&o.StarLight>0;}
        static int Key(Options o){
            bool stars=Stars(o);
            return ((o.Background*101+o.SkyLight)*201+(stars?o.StarCount:0))*181+(stars?o.StarLight:0);
        }
        // Retain the unmodified galaxy for slider edits and the first GL
        // close-up. The mixed bitmap is transient, never a per-frame copy.
        internal Bitmap Prepare(Options o){
            if(galaxy==null||galaxyMode!=o.Background){
                var next=Sky.Galaxy(w,h,o.Background);
                if(galaxy!=null)galaxy.Dispose();
                galaxy=next;galaxyMode=o.Background;
            }
            Bitmap image=(Bitmap)galaxy.Clone();
            try{
                if(o.SkyLight!=100)Dim(image,o.SkyLight);
                if(Stars(o))using(var sheet=new StarSheet(w,h,false))sheet.Bake(image,o);
                return image;
            }catch{image.Dispose();throw;}
        }
        static unsafe void Dim(Bitmap image,int light){
            var data=image.LockBits(new Rectangle(Point.Empty,image.Size),ImageLockMode.ReadWrite,image.PixelFormat);
            try{
                for(int y=0;y<data.Height;y++){
                    byte* p=(byte*)data.Scan0+y*data.Stride;
                    for(int x=0;x<data.Width;x++,p+=4)
                        for(int i=0;i<3;i++)p[i]=(byte)((p[i]*light+50)/100);
                }
            }finally{image.UnlockBits(data);}
        }
        // Only the decoration uses the slow clock. A fractional translation
        // of the galaxy invalidates the entire desktop.
        long lastSkyTick=-1;
        bool lastTwinkle;
        double shownPhase;
        int lastDrift=-1;
        internal int BackgroundUpdates{get;private set;}
        internal void Compose(Options o,Composition path,long ticks){
            var sky=path.Next();
            bool stars=Stars(o);
            int key=Key(o);
            bool rebuild=sky.source!=this||sky.version!=key;
            if(rebuild){
                // Read the original plate only when its appearance changes.
                Warning=null;
                using(var image=Prepare(o))sky.Load(path,image,true);
                sky.version=key;sky.source=this;
            }
            if(stars){
                if(near==null)near=new StarSheet(w,h,true);
                // Bound decorative drift per axis, with a tighter threshold
                // for faster movement. Physical objects update independently.
                double limit=o.Drift*.00083*near.Extent>1.04?.25:.42;
                long tick=Hud.DecorationTick(ticks);
                if(!rebuild&&lastTwinkle==o.Twinkle&&lastDrift==o.Drift&&
                    (lastSkyTick==tick||!o.Twinkle)&&
                    Math.Abs(phase-shownPhase)*near.Extent<limit)return;
                lastSkyTick=tick;shownPhase=phase;lastTwinkle=o.Twinkle;lastDrift=o.Drift;
                BackgroundUpdates++;
                Plate(path,sky);
                near.Compose(path,o,phase,seconds);
            }else{
                sky.Place(path,0,0,1,1,1);
                path.StarGroup().SetAlpha(path,0);
            }
        }
        void Plate(Composition path=null,Composition.Tile tile=null){
            float pad=(float)(15*Math.Pow(Math.Min(h,w*.82)/1080.0,.68));
            float x=pad*(float)Math.Sin(phase),y=.66f*pad*(float)Math.Sin(.76*phase);
            if(path!=null){tile.Place(path,x-pad,y-pad,(w+2*pad)/w,(h+2*pad)/h,1);return;}
            GL.Opaque();GL.Bind(texture);GL.Tint(1,1,1);
            GL.Box(x-pad,y-pad,w+2*pad,h+2*pad);
        }
        StarSheet near,far;
        int current=-1;
        readonly int w,h;
        string path;
        internal double seconds,phase;
        float aspect;
        public string Warning;
        public Backdrop(int width,int height)
        {
            w=width;h=height;
        }
        internal static Bitmap Artwork(int mode,string file)
        {
            string name=mode==2?"nebula.png":"spiral.png";
            using(Stream stream=mode==5?File.OpenRead(file):typeof(Backdrop).Assembly.GetManifestResourceStream(name)){
                if(stream==null)throw new IOException("编译时未包含星空资源");
                using(Image src=Image.FromStream(stream,false,false)){
                    if((long)src.Width*src.Height>68000000)throw new IOException("图片过大，请选择 6800 万像素以内的图片");
                    if(mode==5 && Array.IndexOf(src.PropertyIdList,0x112)>=0){
                        int angle=src.GetPropertyItem(0x112).Value[0];
                        if(angle==6)src.RotateFlip(RotateFlipType.Rotate90FlipNone);
                        if(angle==8)src.RotateFlip(RotateFlipType.Rotate270FlipNone);
                        if(angle==3)src.RotateFlip(RotateFlipType.Rotate180FlipNone);
                    }
                    double f=Math.Min(1,4096.0/Math.Max(src.Width,src.Height));
                    Bitmap result=new Bitmap(Math.Max(1,(int)Math.Round(src.Width*f)),Math.Max(1,(int)Math.Round(src.Height*f)),PixelFormat.Format32bppArgb);
                    try{
                        using(Graphics g=Graphics.FromImage(result)){
                            g.Clear(Color.Black);
                            if(f<1)g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                            g.DrawImage(src,new Rectangle(0,0,result.Width,result.Height),0,0,src.Width,src.Height,GraphicsUnit.Pixel);
                        }
                        return result;
                    }catch{result.Dispose();throw;}
                }
            }
        }
        void Load(Options o)
        {
            Warning=null;textureKey=-1;
            if(galaxy!=null){galaxy.Dispose();galaxy=null;}
            Bitmap photo=null;
            if(o.Background!=4)try{
                photo=Artwork(o.Background,o.LocalSky);
            }catch(Exception){
                Warning="背景无法读取，已临时显示微光银河。请重新选择图片。";
                photo=Sky.Galaxy(w,h,1);
            }
            GL.Free(ref texture);
            if(photo!=null)using(photo){
                aspect=(float)photo.Width/photo.Height;
                texture=GL.Upload(photo);
            }
            current=o.Background;path=o.LocalSky;
        }
        public void Reload(){current=-1;}
        public void Advance(double dt,Options o)
        {
            seconds+=dt;phase+=dt*o.Drift*.00083;
        }
        public void Draw(Options o)
        {
            if(o.Background<2){
                int key=Key(o);
                if(textureKey!=key){
                    using(var plate=Prepare(o)){
                        GL.Free(ref texture);texture=GL.Upload(plate);
                    }
                    textureKey=key;current=o.Background;Warning=null;
                }
                if(Stars(o))Plate();
                else{GL.Opaque();GL.Bind(texture);GL.Tint(1,1,1);GL.Box(0,0,w,h);}
            }else{
                if(current!=o.Background||(current==5&&path!=o.LocalSky))Load(o);
                GL.Over();
                bool fit=o.FitPhoto && (current==2||current==3||current==5);
                if(texture==0||o.SkyLight==0||fit)GL.Fill(w,h,1,o.Background==4?o.Solid:0);
                if(texture!=0&&o.SkyLight>0){
                    float light=o.SkyLight*.01f;
                    float hh=fit?Math.Min(h,w/aspect):Math.Max(h,w/aspect);
                    float ww=hh*aspect;
                    GL.Opaque();GL.Bind(texture);GL.Tint(light,light,light);GL.Box((w-ww)*.5f,(h-hh)*.5f,ww,hh);
                }
                if(Stars(o)){
                    if(far==null)far=new StarSheet(w,h,false);
                    if(point==0)using(var b=Sky.Sprite(64,5))point=GL.Upload(b);
                    GL.Plus();GL.Bind(point);far.Draw(o,phase,seconds);
                }
            }
            if(Stars(o)){
                if(near==null)near=new StarSheet(w,h,true);
                if(glint==0){
                    using(var b=Sky.Sprite(128,6))glint=GL.Upload(b);
                }
                GL.Plus();GL.Bind(glint);near.Draw(o,phase,seconds);
            }
            GL.Over();
        }
        internal void ReleaseGraphics(){
            if(far!=null){far.Dispose();far=null;}
            if(near!=null){near.Dispose();near=null;}
            current=textureKey=-1;
            GL.Free(ref texture);GL.Free(ref point);GL.Free(ref glint);
        }
        public void Dispose(){
            ReleaseGraphics();
            if(galaxy!=null){galaxy.Dispose();galaxy=null;}
        }
    }
}
