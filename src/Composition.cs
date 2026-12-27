using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Trisolar {
    // Retained desktop layers. The device is private to the wallpaper window.
    // Windows SDK: dcomp.h, d3d11.h, dxgi.h. No runtime DLL beyond Windows itself.
    sealed partial class Composition:IDisposable {
        [DllImport("d3d11.dll")]static extern int D3D11CreateDevice(IntPtr adapter,int driver,IntPtr sw,int flags,IntPtr levels,int n,int sdk,out IntPtr device,IntPtr level,out IntPtr context);
        [DllImport("dcomp.dll")]static extern int DCompositionCreateDevice(IntPtr rendering,ref Guid id,out IntPtr device);
        [StructLayout(LayoutKind.Sequential)]struct Box {public int X,Y,Z,Right,Bottom,Back;}
        [StructLayout(LayoutKind.Sequential)]internal struct Matrix {public float A,B,C,D,X,Y;}
        delegate int CreateTarget(IntPtr comp,IntPtr window,int top,out IntPtr target);
        delegate int Create(IntPtr comp,out IntPtr result);
        delegate int CreateSurface(IntPtr comp,int w,int h,int format,int alpha,out IntPtr result);
        delegate int Set(IntPtr self,IntPtr other);
        delegate int Simple(IntPtr self);
        delegate int Transform(IntPtr visual,ref Matrix m);
        delegate int Add(IntPtr parent,IntPtr child,int above,IntPtr reference);
        delegate int Opacity(IntPtr effect,float value);
        delegate int BeginDraw(IntPtr surface,IntPtr area,ref Guid id,out IntPtr result,out Point origin);
        delegate void Update(IntPtr context,IntPtr tex,int level,ref Box box,IntPtr pixels,int pitch,int slice);
        static T Slot<T>(IntPtr obj,int index) where T:class{
            IntPtr p=Marshal.ReadIntPtr(Marshal.ReadIntPtr(obj),index*IntPtr.Size);
            return (T)(object)Marshal.GetDelegateForFunctionPointer(p,typeof(T));
        }
        static void Check(int hr){if(hr<0)Marshal.ThrowExceptionForHR(hr);}
        static void Drop(ref IntPtr p){if(p!=IntPtr.Zero){Marshal.Release(p);p=IntPtr.Zero;}}
        static Guid SurfaceId=new Guid("cafcb56c-6ac3-4889-bf47-9e23bbd260ec");
        static Guid TexId=new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
        IntPtr device,context,comp,target,root;
        readonly Create createVisual,createEffect;
        readonly CreateSurface createSurface;
        readonly Update update;
        readonly Simple commit;
        readonly Set setRoot,content,effect;
        readonly Add add;
        readonly Transform transform;
        Opacity opacity;
        BeginDraw begin;
        Simple end;
        internal Composition(IntPtr window){
            IntPtr dxgi=IntPtr.Zero;
            try{
                // The producer only uploads CPU bitmaps. A WARP upload device
                // avoids a second hardware worker pool for these sparse copies.
                // DirectComposition still animates and blends the desktop layers.
                const int warp=5,bgra=32,noExtraThreads=8;
                Check(D3D11CreateDevice(IntPtr.Zero,warp,IntPtr.Zero,bgra|noExtraThreads,IntPtr.Zero,0,7,out device,IntPtr.Zero,out context));
                var id=new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c");
                Check(Marshal.QueryInterface(device,ref id,out dxgi));
                id=new Guid("c37ea93a-e7aa-450d-b16f-9746cb0407f3");
                Check(DCompositionCreateDevice(dxgi,ref id,out comp));
                Check(Slot<CreateTarget>(comp,6)(comp,window,1,out target));
                setRoot=Slot<Set>(target,3);
                commit=Slot<Simple>(comp,3);
                createVisual=Slot<Create>(comp,7);createSurface=Slot<CreateSurface>(comp,8);
                createEffect=Slot<Create>(comp,23);
                update=Slot<Update>(context,48);
                Check(createVisual(comp,out root));
                add=Slot<Add>(root,16);transform=Slot<Transform>(root,8);
                effect=Slot<Set>(root,10);content=Slot<Set>(root,15);
            }catch{Dispose();throw;}
            finally{Drop(ref dxgi);}
        }
        internal sealed class Tile:IDisposable {
            internal IntPtr visual,alpha,surface;
            internal int width,height,version;
            internal object source;
            internal Matrix matrix;
            internal float strength=1;
            readonly bool topLevel;
            internal Tile(Composition owner,IntPtr parent){
                try{
                    topLevel=parent==owner.root;
                    Check(owner.createVisual(owner.comp,out visual));
                    // With a null sibling, FALSE inserts above every existing child.
                    Check(owner.add(parent,visual,0,IntPtr.Zero));
                }catch{Dispose();throw;}
            }
            internal void SetAlpha(Composition owner,float a){
                if(a==strength)return;
                if(alpha==IntPtr.Zero){
                    Check(owner.createEffect(owner.comp,out alpha));
                    Check(owner.effect(visual,alpha));
                    if(owner.opacity==null)owner.opacity=Slot<Opacity>(alpha,4);
                }
                Check(owner.opacity(alpha,Math.Max(0,Math.Min(1,a))));
                strength=a;owner.changed=true;
            }
            internal void Place(Composition owner,float x,float y,float sx,float sy,float opacity){
                if(x!=matrix.X||y!=matrix.Y||sx!=matrix.A||sy!=matrix.D||matrix.B!=0||matrix.C!=0){
                    // Never hide a transition across the window edge. Both
                    // boxes must be inside the current opaque foreground.
                    if(owner.cover.Width>0&&topLevel&&width>0&&matrix.B==0&&matrix.C==0&&
                        matrix.A>0&&matrix.D>0&&sx>0&&sy>0&&
                        owner.Inside(matrix.X,matrix.Y,width*matrix.A,height*matrix.D)&&
                        owner.Inside(x,y,width*sx,height*sy))return;
                    owner.changed=true;
                    matrix=new Matrix{A=sx,D=sy,X=x,Y=y};
                    Check(owner.transform(visual,ref matrix));
                }
                SetAlpha(owner,opacity);
            }
            internal void Beam(Composition owner,V start,V d,V n,float scale,bool close,float opacity){
                int key=close?-2:-3;
                if(source!=owner||version!=key){
                    using(var b=Sky.Sprite(64,7,close?0xff5259:0xffc259))Load(owner,b);
                    source=owner;version=key;
                }
                owner.changed=true;
                V side=n*(scale*(close?6:3.6));
                matrix=new Matrix{A=(float)(2*side.X/width),B=(float)(2*side.Y/width),
                    C=(float)(d.X/height),D=(float)(d.Y/height),X=(float)(start.X-side.X),Y=(float)(start.Y-side.Y)};
                Check(owner.transform(visual,ref matrix));
                SetAlpha(owner,opacity*(close?.59f:.29f));
            }
            internal void Load(Composition owner,Bitmap bitmap,bool opaque=false,Rectangle damage=default(Rectangle)){
                if(width!=bitmap.Width||height!=bitmap.Height||surface==IntPtr.Zero){
                    width=bitmap.Width;height=bitmap.Height;damage=Rectangle.Empty;
                    Drop(ref surface);
                    Check(owner.createSurface(owner.comp,width,height,87,opaque?3:1,out surface));
                    Check(owner.content(visual,surface));
                }
                owner.Upload(surface,bitmap,damage);owner.changed=true;
            }
            public void Dispose(){Drop(ref alpha);Drop(ref visual);Drop(ref surface);source=null;}
        }
        internal long UploadedPixels {get;private set;}
        internal int PartialUploads {get;private set;}
        unsafe void Upload(IntPtr surface,Bitmap image,Rectangle area){
            if(begin==null){begin=Slot<BeginDraw>(surface,3);end=Slot<Simple>(surface,4);}
            IntPtr view,texture=IntPtr.Zero;Point origin;
            bool partial=!area.IsEmpty;
            if(!partial)area=new Rectangle(Point.Empty,image.Size);
            // Win32 RECT stores the exclusive right/bottom coordinates, unlike
            // System.Drawing.Rectangle. The atlas offset is returned by BeginDraw.
            int* rect=stackalloc int[4];
            rect[0]=area.Left;rect[1]=area.Top;rect[2]=area.Right;rect[3]=area.Bottom;
            Check(begin(surface,partial?(IntPtr)rect:IntPtr.Zero,ref SurfaceId,out view,out origin));
            try{
                Check(Marshal.QueryInterface(view,ref TexId,out texture));
                Box b=new Box{X=origin.X,Y=origin.Y,Right=origin.X+area.Width,Bottom=origin.Y+area.Height,Back=1};
                var bits=image.LockBits(new Rectangle(Point.Empty,image.Size),ImageLockMode.ReadOnly,image.PixelFormat);
                try{update(context,texture,0,ref b,IntPtr.Add(bits.Scan0,area.Y*bits.Stride+area.X*4),bits.Stride,0);}
                finally{image.UnlockBits(bits);}
                UploadedPixels+=(long)area.Width*area.Height;
                if(partial)PartialUploads++;
            }finally{Drop(ref texture);Drop(ref view);Check(end(surface));}
        }
        readonly List<Tile> stack=new List<Tile>();
        int count;
        bool visible;
        [ThreadStatic]internal static Composition Current;
        Rectangle cover;
        bool changed;
        internal bool Submitted{get;private set;}
        bool Inside(float x,float y,float w,float h){
            return x>=cover.Left&&y>=cover.Top&&x+w<=cover.Right&&y+h<=cover.Bottom;
        }
        internal void Start(Rectangle occluded=default(Rectangle)){
            count=0;Current=this;cover=occluded;changed=Submitted=false;
        }
        internal Tile Next(){
            if(count==stack.Count)stack.Add(new Tile(this,root));
            return stack[count++];
        }
        internal void Image(object key,int version,Bitmap image,float x,float y,float zoom,float alpha,Rectangle damage){
            var t=Next();
            if(t.source!=key||t.version!=version){
                // Keep the previous revision while covered. The first visible frame
                // will upload all missed changes, even if the simulation is paused.
                if(t.source==key&&cover.Width>0&&Inside(x,y,image.Width*zoom,image.Height*zoom)){
                    t.Place(this,x,y,zoom,zoom,alpha);
                    return;
                }
                // A different slot or missed revision must also upload unchanged pixels.
                t.Load(this,image,false,t.source==key&&t.version+1==version?damage:Rectangle.Empty);
                t.source=key;t.version=version;
            }
            t.Place(this,x,y,zoom,zoom,alpha);
        }
        // Reuse a solid swatch for a moving bar or the newest segment of a speed trace.
        internal void Stroke(Bitmap ink,float x,float y,float dx,float dy,float thickness,float alpha){
            var t=Next();
            if(t.source!=ink){t.Load(this,ink);t.source=ink;}
            float length=(float)Math.Sqrt(dx*dx+dy*dy);
            if(length<.001f){t.SetAlpha(this,0);return;}
            if(dy==0){
                t.Place(this,x,y-thickness*.5f,dx/t.width,thickness/t.height,alpha);
                return;
            }
            float nx=-dy*thickness/length,ny=dx*thickness/length;
            var m=new Matrix{A=dx/t.width,B=dy/t.width,C=nx/t.height,D=ny/t.height,X=x-.5f*nx,Y=y-.5f*ny};
            if(t.matrix.X!=m.X||t.matrix.Y!=m.Y||t.matrix.A!=m.A||t.matrix.B!=m.B||t.matrix.C!=m.C||t.matrix.D!=m.D){
                t.matrix=m;Check(transform(t.visual,ref m));changed=true;
            }
            t.SetAlpha(this,alpha);
        }
        // Premultiplied source-over with zero alpha adds emitted light without dimming the sky.
        internal void Light(Tile tile,int id,float x,float y,float radius,float r,float g,float b,float strength){
            int key=id<<24|Math.Min(255,(int)(255*r+.5f))<<16|Math.Min(255,(int)(255*g+.5f))<<8|Math.Min(255,(int)(255*b+.5f));
            if(tile.source!=this||tile.version!=key){
                int n=id==6?32:id==0?256:id==3?96:72;
                using(var sprite=Sky.Sprite(n,id,key&0xffffff))tile.Load(this,sprite);
                tile.source=this;tile.version=key;
            }
            float s=2*radius/tile.width;
            tile.Place(this,x-radius,y-radius,s,s,strength);
        }
        internal readonly List<Tile> Stars=new List<Tile>();
        internal Tile starParent;
        internal Tile StarGroup(){
            if(starParent==null)starParent=new Tile(this,root);
            return starParent;
        }
        internal void Finish(){
            Current=null;
            for(int i=count;i<stack.Count;i++)stack[i].SetAlpha(this,0);
            if(!visible){Check(setRoot(target,root));visible=true;changed=true;}
            if(changed){Check(commit(comp));Submitted=true;}
        }
        internal void Hide(){
            Current=null;
            if(visible){Check(setRoot(target,IntPtr.Zero));visible=false;Check(commit(comp));}
        }
        public void Dispose(){
            Current=null;
            DropThumbnail();
            foreach(var mask in masks)if(mask!=null)mask.Dispose();
            if(visible&&target!=IntPtr.Zero){setRoot(target,IntPtr.Zero);commit(comp);}
            foreach(Tile t in Stars)t.Dispose();
            if(starParent!=null)starParent.Dispose();
            foreach(Tile tile in stack)tile.Dispose();
            stack.Clear();
            Drop(ref root);Drop(ref target);Drop(ref comp);Drop(ref context);Drop(ref device);
        }
    }
}
