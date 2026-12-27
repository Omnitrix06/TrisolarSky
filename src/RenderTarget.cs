using System;
using System.Drawing;
using System.Runtime.InteropServices;

namespace Trisolar
{
    sealed partial class GL
    {
        [DllImport(Lib,CharSet=CharSet.Ansi,ExactSpelling=true)]
        static extern IntPtr wglGetProcAddress(string name);
        [DllImport(Lib)] static extern void glGetIntegerv(int name,out int value);

        // A single color attachment lets the simulation render above or below the
        // display size. It stays on the graphics card until the user saves a PNG.
        public sealed class Target:IDisposable
        {
            const int Fbo=0x8D40, Color0=0x8CE0, Complete=0x8CD5;
            delegate void CreateFrame(int count,out uint id);
            delegate void DeleteFrame(int count,ref uint id);
            delegate void BindFrame(int target,uint id);
            delegate void AttachFrame(int target,int attachment,int type,uint texture,int level);
            delegate int FrameStatus(int target);
            delegate void Blit(int x0,int y0,int x1,int y1,int a,int b,int c,int d,uint mask,int filter);
            Blit copy;
            readonly BindFrame bind;
            readonly DeleteFrame delete;
            uint handle,texture;

            internal static T Load<T>(string name) where T:class
            {
                foreach(string suffix in new[]{"","EXT"}){
                    IntPtr p=wglGetProcAddress(name+suffix);
                    if(p.ToInt64()>3)return (T)(object)Marshal.GetDelegateForFunctionPointer(p,typeof(T));
                }
                throw new NotSupportedException("当前显卡驱动不支持离屏渲染，请使用跟随屏幕。");
            }
            public Target(Size size)
            {
                var create=Load<CreateFrame>("glGenFramebuffers");
                bind=Load<BindFrame>("glBindFramebuffer");
                delete=Load<DeleteFrame>("glDeleteFramebuffers");
                var attach=Load<AttachFrame>("glFramebufferTexture2D");
                var check=Load<FrameStatus>("glCheckFramebufferStatus");
                int max;glGetIntegerv(0x0D33,out max);
                if(size.Width>max || size.Height>max)throw new NotSupportedException("所选分辨率超出显卡支持的范围。");
                try{
                    glGenTextures(1,out texture);Bind(texture);
                    glTexParameteri(Tex,10241,9729);glTexParameteri(Tex,10240,9729);
                    glTexParameteri(Tex,10242,0x812f);glTexParameteri(Tex,10243,0x812f);
                    glTexImage2D(Tex,0,0x8058,size.Width,size.Height,0,Bgra,U8,IntPtr.Zero);
                    create(1,out handle);
                    bind(Fbo,handle);
                    attach(Fbo,Color0,Tex,texture,0);
                    if(handle==0 || check(Fbo)!=Complete || glGetError()!=0)
                        throw new InvalidOperationException("无法创建渲染画面，请选择较低的分辨率。");
                    bind(Fbo,0);
                }catch{Dispose();throw;}
            }
            public void Activate(){bind(Fbo,handle);}
            public Bitmap Thumbnail(int w,int h,Size size)
            {
                if(copy==null)copy=Load<Blit>("glBlitFramebuffer");
                bind(0x8CA9,handle);
                try{
                    copy(0,0,w,h,0,0,size.Width,size.Height,0x4000,9729);
                    bind(Fbo,handle);
                    return GL.Grab(size.Width,size.Height);
                }finally{bind(Fbo,0);}
            }
            public void CopyToWindow(GL gl,int w,int h)
            {
                bind(Fbo,0);
                gl.Begin(w,h);Bind(texture);Tint(1,1,1);
                glBlendFunc(1,0);
                // The first texture row of a framebuffer is the bottom of the scene.
                Box(0,h,w,-h);
                Over();
            }
            public void Dispose()
            {
                if(handle!=0){bind(Fbo,0);delete(1,ref handle);handle=0;}
                Free(ref texture);
            }
        }
    }
}
