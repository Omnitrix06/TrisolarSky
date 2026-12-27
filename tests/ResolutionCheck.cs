using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.IO;
using System.Xml.Serialization;
using Trisolar;

class ResolutionCheck
{
    static void Check(bool ok,string what){if(!ok)throw new Exception(what);}
    [STAThread]static void Main()
    {
        Surface.SetProcessDPIAware();
        Options o=new Options();
        var area=new Rectangle(0,0,1920,1080);
        var now=new DateTime(2026,1,2,16,49,0);
        Check(Options.RenderSize(new Size(1080,1920),1280)==new Size(720,1280),"portrait");
        Check(Options.RenderSize(new Size(2560,1600),1600)==new Size(1600,1000),"16:10");
        using(var s=new Surface(area,o,false)){
            s.World.Advance(1.3,false);
            Universe sim=s.World.U;
            var t=sim.Time;
            foreach(int edge in new[]{0,960,1280,1600,1920,2560,3200,3840,2128,4096,800,0}){
                s.SetResolution(edge);
                using(var frame=s.Capture(now)){
                    Size expected=Options.RenderSize(area.Size,edge);
                    Check(frame.Size==expected && s.RenderSize==expected && o.RenderEdge==edge,"frame size");
                    Check(s.Width==1920 && s.Height==1080,"screen size");
                    Check(s.World.U==sim&&sim.Time==t,"simulation changed");
                    int bright=0;
                    for(int i=0;i<frame.Width;i+=3)for(int j=0;j<frame.Height/4;j+=3)
                        if(frame.GetPixel(i,j).R>120)bright++;
                    Check(bright>2,"clock not drawn");
                    Check(GL.glGetError()==0,"GL error in render");
                    if(edge==3840||edge==1280||edge==2128){
                        string file="work/capture"+edge+".png";
                        frame.Save(file,ImageFormat.Png);
                        using(var image=Image.FromFile(file)) Check(image.Size==expected,"PNG dimensions");
                    }
                    Console.WriteLine("OK  {0}x{1}  {2}",expected.Width,expected.Height,edge==0?"Auto":"");
                }
            }
            using(var target=new GL.Target(new Size(2560,1440))){
                s.World.Resize(2560,1440);s.Gl.Begin(2560,1440);target.Activate();s.World.Draw(now);
                target.CopyToWindow(s.Gl,1920,1080);
                using(var downsample=GL.Grab(1920,1080))using(var thumb=new Bitmap(downsample,960,540))
                    thumb.Save("work/scaled.png",ImageFormat.Png);
                Check(GL.glGetError()==0,"GL error in scale");
            }
            o.RenderEdge=2128;
            var xml=new XmlSerializer(typeof(Options));
            using(var memory=new MemoryStream()){
                xml.Serialize(memory,o);memory.Position=0;
                var loaded=(Options)xml.Deserialize(memory);
                using(var after=new Surface(area,loaded,false))using(var bm=after.Capture(now)){
                    Check(bm.Size==new Size(2128,1197),"relaunch");
                    Console.WriteLine("OK  custom size reloaded");
                }
            }
        }
    }
}
