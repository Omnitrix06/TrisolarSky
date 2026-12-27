using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Diagnostics;
using System.IO;
using System.Globalization;
using Trisolar;

class Render
{
    [STAThread]static int Main(string[] a)
    {
        Surface.SetProcessDPIAware();
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        int w=int.Parse(a[0]),h=int.Parse(a[1]); string output=a[2];
        Options o=new Options();
        o.Mode=int.Parse(a[3]); o.Seed=int.Parse(a[4]);
        double off=double.Parse(a[5]);o.Clean=a[6]=="1";
        int frames=int.Parse(a[7]);bool desktop=a[8]=="desk";
        if(a.Length>9)o.Azimuth=double.Parse(a[9]);
        if(a.Length>10)o.Incline=double.Parse(a[10]);
        if(a.Length>11)o.Trails=int.Parse(a[11]);
        if(a.Length>12)o.Zoom=double.Parse(a[12]);
        Stopwatch sw=Stopwatch.StartNew();
        using(Surface s=new Surface(new Rectangle(0,0,w,h),o,desktop)){
            Console.WriteLine("GL="+s.Gl.Renderer+" init="+sw.ElapsedMilliseconds+" ms, host="+Surface.ClassName(s.Parent)+", shown="+Surface.IsWindowVisible(s.Handle)+", parent="+Surface.GetParent(s.Handle));
            Scene sc=s.World;
            sc.Advance(off,false);
            DateTime now=DateTime.Now;
            for(int i=0;i<frames;i++){
                s.Gl.Begin(w,h);sc.Draw(now.AddSeconds(i/30.0));
                if(output!="-"){
                    using(Bitmap img=GL.Grab(w,h))
                        img.Save(frames==1?output:output+i.ToString("D4")+".png",ImageFormat.Png);
                }
                s.Gl.Present();
                if(GL.glGetError()!=0)throw new Exception("GL error");
                sc.Advance(1/30.0,false);
                if(desktop){System.Windows.Forms.Application.DoEvents();System.Threading.Thread.Sleep(24);}
            }
            Console.WriteLine("Frames="+frames+" elapsed="+sw.ElapsedMilliseconds+" ms, Star positions: ");
            for(int i=0;i<4;i++)Console.WriteLine("{0:F2},{1:F2},{2:F2}",sc.U.P[i].X,sc.U.P[i].Y,sc.U.P[i].Z);
        }
        return 0;
    }
}
