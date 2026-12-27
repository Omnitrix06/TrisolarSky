using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Diagnostics;
using System.IO;
using Trisolar;
class Movie {
    [STAThread]static unsafe void Main(string[] argv)
    {
        bool events=argv.Length>2&&argv[2]=="--events";
        Surface.SetProcessDPIAware();int w=1600,h=900,n=events?840:450;
        using(var s=new Surface(new Rectangle(0,0,w,h),new Options{Trails=events?0:2},false))
        using(var p=new Process()){
            p.StartInfo=new ProcessStartInfo(argv[0],"-loglevel error -y -f rawvideo -pixel_format bgra -video_size 1600x900 -framerate 30 -i pipe:0 -vf vflip -an -vcodec libx264 -threads 4 -crf 16 -pix_fmt yuv420p -movflags +faststart \""+argv[1]+"\""){UseShellExecute=false,RedirectStandardInput=true,CreateNoWindow=true};
            p.Start();
            var start=DateTime.Now;
            byte[] pixels=new byte[4*w*h];
            fixed(byte* ptr=pixels) {
                for(int i=0;i<n;++i){
                    if(events&&i%210==0)s.World.StartSample(7,false,new[]{9003,9001,9002,9004}[i/210]);
                    s.Gl.Begin(w,h);s.World.Draw(start.AddSeconds(i/30.0));GL.ReadData(w,h,(IntPtr)ptr);
                    p.StandardInput.BaseStream.Write(pixels,0,pixels.Length);
                    if(GL.glGetError()!=0)throw new Exception("GL read error");
                    s.World.Advance(1.0/30,false);
                }
            }
            p.StandardInput.Close();p.WaitForExit();Environment.ExitCode=p.ExitCode;Console.WriteLine("ffmpeg result="+p.ExitCode);
        }
    }
}
