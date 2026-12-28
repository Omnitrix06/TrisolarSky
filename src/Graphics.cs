using System;
using System.Text;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Trisolar
{
    // The native-size path uses the OpenGL 1.1 functions exported by Windows.
    sealed partial class GL : IDisposable
    {
        const string Lib="opengl32.dll";
        [StructLayout(LayoutKind.Sequential)]struct Pfd
        {
            public ushort size,ver;
            public uint flags;
            public byte type,color,r,rs,g,gs,b,bs,a,ash,acc,ar,ag,ab,aa,d,s,aux,layer,res;
            public uint mask,visible,damage;
        }
        [DllImport("user32.dll")]static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")]static extern int ReleaseDC(IntPtr h,IntPtr d);
        [DllImport("gdi32.dll")]static extern int ChoosePixelFormat(IntPtr h,ref Pfd p);
        [DllImport("gdi32.dll")]static extern int GetPixelFormat(IntPtr h);
        [DllImport("gdi32.dll")]static extern bool SetPixelFormat(IntPtr h,int f,ref Pfd p);
        [DllImport("gdi32.dll")]static extern bool SwapBuffers(IntPtr h);
        [DllImport(Lib)]static extern IntPtr wglCreateContext(IntPtr dc);
        [DllImport(Lib)]static extern bool wglMakeCurrent(IntPtr dc,IntPtr c);
        [DllImport(Lib)]static extern bool wglDeleteContext(IntPtr c);
        [DllImport(Lib)]static extern void glViewport(int x,int y,int w,int h);
        [DllImport(Lib)]static extern void glOrtho(double l,double r,double b,double t,double n,double f);
        [DllImport(Lib)]static extern void glMatrixMode(int m);
        [DllImport(Lib)]static extern void glLoadIdentity();
        [DllImport(Lib)]static extern void glEnable(int what);
        [DllImport(Lib)]static extern void glDisable(int what);
        [DllImport(Lib)]static extern void glBlendFunc(int s,int d);
        [DllImport(Lib)]static extern void glGenTextures(int n,out uint tex);
        [DllImport(Lib)]static extern void glDeleteTextures(int n,ref uint tex);
        [DllImport(Lib)]static extern void glBindTexture(int t,uint id);
        [DllImport(Lib)]static extern void glTexParameteri(int t,int p,int v);
        [DllImport(Lib)]static extern void glTexImage2D(int t,int l,int f,int w,int h,int b,int format,int type,IntPtr data);
        [DllImport(Lib)]static extern void glTexSubImage2D(int t,int l,int x,int y,int w,int h,int format,int type,IntPtr data);
        [DllImport(Lib)]static extern void glReadPixels(int x,int y,int w,int h,int format,int type,IntPtr data);
        [DllImport(Lib)]static extern void glBegin(int mode);
        [DllImport(Lib)]static extern void glEnd();
        [DllImport(Lib)]static extern void glVertex2f(float x,float y);
        [DllImport(Lib)]static extern void glColor4f(float r,float g,float b,float a);
        [DllImport(Lib)]static extern void glTexCoord2f(float u,float v);
        [DllImport(Lib)]static extern void glEnableClientState(int mode);
        [DllImport(Lib)]static extern void glVertexPointer(int n,int type,int stride,IntPtr addr);
        [DllImport(Lib)]static extern void glColorPointer(int n,int type,int stride,IntPtr addr);
        [DllImport(Lib)]static extern void glTexCoordPointer(int n,int type,int stride,IntPtr addr);
        [DllImport(Lib)]static extern void glDisableClientState(int mode);
        [DllImport(Lib)]static extern void glDrawArrays(int mode,int first,int count);
        [DllImport(Lib)]static extern IntPtr glGetString(int n);
        [DllImport(Lib)]public static extern int glGetError();
        const int Tex=3553, Bgra=0x80E1, U8=5121;
        IntPtr dc,rc,hwnd;
        public string Renderer;
        public GL(IntPtr w)
        {
            hwnd=w;dc=GetDC(w);
            Pfd p=new Pfd{size=(ushort)Marshal.SizeOf(typeof(Pfd)),ver=1,flags=4|32|1,color=32,a=8};
            // A window keeps its pixel format after a sleeping context is released.
            int format=GetPixelFormat(dc);
            if((format==0 && !SetPixelFormat(dc,ChoosePixelFormat(dc,ref p),ref p)) ||
               (rc=wglCreateContext(dc))==IntPtr.Zero || !wglMakeCurrent(dc,rc)){
                Dispose(); throw new Exception("无法创建 OpenGL 绘图环境，请检查显示驱动。");
            }
            Renderer=Marshal.PtrToStringAnsi(glGetString(0x1F01));
            // The desktop compositor presents the window. The frame clock limits submission.
            try{Target.Load<SetSwapInterval>("wglSwapIntervalEXT")(0);}catch(NotSupportedException){}
            glEnable(3042);
        }
        public void Begin(int w,int h)
        {
            if(!wglMakeCurrent(dc,rc))throw new Exception("无法连接显示设备。");
            glViewport(0,0,w,h);glMatrixMode(5889);glLoadIdentity();
            glOrtho(0,w,h,0,-1,1);glMatrixMode(5888);glLoadIdentity();
        }
        public static void Opaque(){glBlendFunc(1,0);}
        public static void Over(){glBlendFunc(1,771);}
        public static void Plus(){glBlendFunc(1,1);}
        public static void Bind(uint t)
        {
            glEnable(Tex); glBindTexture(Tex,t);
        }
        public static void Tint(float r,float g,float b,float a=1){glColor4f(r,g,b,a);}
        [DllImport(Lib)]static extern void glScalef(float x,float y,float z);
        public static unsafe void Tiles(float x,float y,float zoom,float[] vertices,int count)
        {
            glTranslatef(x,y,0);glScalef(zoom,zoom,1);
            glEnableClientState(0x8074);glEnableClientState(0x8078);
            fixed(float* p=vertices){
                glVertexPointer(2,5126,16,(IntPtr)p);
                glTexCoordPointer(2,5126,16,(IntPtr)(p+2));
                glDrawArrays(7,0,count);
            }
            glDisableClientState(0x8074);glDisableClientState(0x8078);glLoadIdentity();
        }
        public static void Box(float x,float y,float w,float h)
        {
            glBegin(7);
            glTexCoord2f(0,0);glVertex2f(x,y);
            glTexCoord2f(1,0);glVertex2f(x+w,y);
            glTexCoord2f(1,1);glVertex2f(x+w,y+h);
            glTexCoord2f(0,1);glVertex2f(x,y+h);
            glEnd();
        }
        public static unsafe uint UploadField(FieldMap field,uint tex)
        {
            fixed(int* p=field.Pixels)return UploadPixels((IntPtr)p,field.Size,field.Size,tex);
        }
        public static void Field(uint tex,float x,float y,float r,float alpha){
            glBlendFunc(770,771);Bind(tex);Tint(1,1,1,alpha);
            Box(x-r,y-r,r*2,r*2);Plus();
        }
        public static void Leader(float x,float y,float dx,float dy,float width,float alpha){
            float n=width*.5f/(float)Math.Max(.001,Math.Sqrt(dx*dx+dy*dy)),a=-dy*n,b=dx*n;
            Over();glDisable(Tex);Tint(.75f*alpha,.86f*alpha,alpha,alpha);
            glBegin(7);
            glVertex2f(x-a,y-b);glVertex2f(x+a,y+b);
            glVertex2f(x+dx+a,y+dy+b);glVertex2f(x+dx-a,y+dy-b);glEnd();
        }
        public static void Fill(float w,float h,float opacity,int rgb=0)
        {
            glDisable(Tex);Tint((rgb>>16&255)/255f,(rgb>>8&255)/255f,(rgb&255)/255f,opacity);Box(0,0,w,h);
        }
        static unsafe void Batch(void* address,int count,bool stars)
        {
            byte* p=(byte*)address;
            int stride=stars?16:28;
            glEnableClientState(0x8074);glEnableClientState(0x8076);glEnableClientState(0x8078);
            glColorPointer(4,stars?U8:5126,stride,(IntPtr)p);
            glVertexPointer(2,5126,stride,(IntPtr)(p+(stars?4:16)));
            glTexCoordPointer(stars?2:1,stars?5122:5126,stride,(IntPtr)(p+stride-4));
            glDrawArrays(stars?7:5,0,count);
            glDisableClientState(0x8074);glDisableClientState(0x8076);glDisableClientState(0x8078);
        }
        public static unsafe void Strip(float[] verts,int count){
            fixed(float* p=verts)Batch(p,count,false);
        }
        public static uint Upload(Bitmap bm,uint id=0)
        {
            var data=bm.LockBits(new Rectangle(Point.Empty,bm.Size),ImageLockMode.ReadOnly,bm.PixelFormat);
            try{return UploadPixels(data.Scan0,bm.Width,bm.Height,id);}
            finally{bm.UnlockBits(data);}
        }
        static uint UploadPixels(IntPtr pixels,int width,int height,uint id)
        {
            bool create=id==0;
            if(create)glGenTextures(1,out id);
            Bind(id);
            if(create){
                glTexParameteri(Tex,10241,9729);glTexParameteri(Tex,10240,9729);
                glTexParameteri(Tex,10242,0x812f);glTexParameteri(Tex,10243,0x812f);
            }
            if(create)glTexImage2D(Tex,0,6408,width,height,0,Bgra,U8,pixels);
            else glTexSubImage2D(Tex,0,0,0,width,height,Bgra,U8,pixels);
            return id;
        }
        public static void Free(ref uint id){if(id!=0)glDeleteTextures(1,ref id);id=0;}
        public static void ReadData(int w,int h,IntPtr addr){glReadPixels(0,0,w,h,Bgra,U8,addr);}
        public static Bitmap Grab(int w,int h)
        {
            Bitmap bm=new Bitmap(w,h,PixelFormat.Format32bppRgb);
            var data=bm.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,bm.PixelFormat);
            glReadPixels(0,0,w,h,Bgra,U8,data.Scan0);bm.UnlockBits(data);
            bm.RotateFlip(RotateFlipType.RotateNoneFlipY);
            return bm;
        }
        delegate int SetSwapInterval(int frames);
        public void Present(){SwapBuffers(dc);}
        public void Dispose()
        {
            if(rc!=IntPtr.Zero){wglMakeCurrent(IntPtr.Zero,IntPtr.Zero);wglDeleteContext(rc);rc=IntPtr.Zero;}
            if(dc!=IntPtr.Zero){ReleaseDC(hwnd,dc);dc=IntPtr.Zero;}
        }
    }
}
