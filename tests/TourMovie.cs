using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Trisolar;
class TourMovie {
    [STAThread]static void Main(string[] args){
        Surface.SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        Options opt=new Options{Trails=1};
        using(var surf=new Surface(new Rectangle(0,0,1410,840),opt,false))
        using(var panel=new Observatory(()=>surf.World,()=>false,delegate{},(i,t)=>surf.World.StartSample(i,t)))
        using(var image=new Bitmap(1920,840,PixelFormat.Format32bppArgb))
        using(var process=new Process()){
            panel.Opacity=0;panel.ShowInTaskbar=false;panel.Show();Application.DoEvents();
            process.StartInfo=new ProcessStartInfo(args[0],"-y -loglevel error -f rawvideo -pixel_format bgra -video_size 1920x840 -framerate 24 -i pipe:0 -an -c:v libx264 -threads 6 -preset veryfast -crf 15 -pix_fmt yuv420p -movflags +faststart \""+args[1]+"\""){UseShellExecute=false,RedirectStandardInput=true,CreateNoWindow=true};
            process.Start();
            byte[] pixels=new byte[1920*840*4];
            DateTime start=DateTime.Now;
            for(int k=0;k<ExampleOrbit.All.Length;k++){
                surf.World.StartSample(k,false);
                for(int j=0;j<96;j++){
                    surf.World.Advance(3.25/24,false);
                    using(var frame=surf.Capture(start.AddSeconds(4*k+j/24.0)))
                    using(var ui=new Bitmap(panel.Width,panel.Height))
                    using(var g=Graphics.FromImage(image)){
                        panel.UpdatePanel();panel.DrawToBitmap(ui,new Rectangle(Point.Empty,ui.Size));
                        g.Clear(Color.FromArgb(14,21,33));
                        g.DrawImageUnscaled(frame,0,0);
                        var origin=panel.PointToScreen(Point.Empty);
                        g.DrawImage(ui,new Rectangle(1410,45,510,750),new Rectangle(origin.X-panel.Left,origin.Y-panel.Top,panel.ClientSize.Width,panel.ClientSize.Height),GraphicsUnit.Pixel);
                    }
                    if(k==0&&j==25)image.Save("work/sky13/movie.png",ImageFormat.Png);
                    var data=image.LockBits(new Rectangle(Point.Empty,image.Size),ImageLockMode.ReadOnly,image.PixelFormat);
                    Marshal.Copy(data.Scan0,pixels,0,pixels.Length);image.UnlockBits(data);
                    process.StandardInput.BaseStream.Write(pixels,0,pixels.Length);
                }
                Console.WriteLine("Captured "+ExampleOrbit.All[k].Title);
            }
            process.StandardInput.Close();process.WaitForExit();
            if(process.ExitCode!=0)throw new Exception("Encode failed");
        }
    }
}
