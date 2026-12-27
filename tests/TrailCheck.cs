using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Xml.Serialization;
using Trisolar;
class TrailCheck
{
    static readonly DateTime now=new DateTime(2026,12,26,18,50,0);
    static void Check(bool pass,string msg){if(!pass)throw new Exception(msg);}
    static int Diff(Bitmap a,Bitmap b){
        int n=0;
        for(int x=0;x<a.Width;x+=2)for(int y=0;y<a.Height;y+=2)if(a.GetPixel(x,y)!=b.GetPixel(x,y))n++;
        return n;
    }
    [STAThread]public static void Main(){
        Surface.SetProcessDPIAware();Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
        var opt=new Options();
        using(var s=new Surface(new Rectangle(0,0,1280,720),opt,false)){
            var sim=s.World.U;
            s.World.Advance(55,false);
            double time=sim.Time;
            int edits=0;
            using(var ed=new TrailEditor(opt,()=>edits++,()=>sim.Count*Universe.HistorySeconds)){
                ed.Opacity=0;ed.ShowInTaskbar=false;ed.Show();Application.DoEvents();ed.PerformLayout();
                using(var ui=new Bitmap(ed.Width,ed.Height)){
                    ed.DrawToBitmap(ui,new Rectangle(Point.Empty,ed.Size));
                    ui.Save("work/editor.png",ImageFormat.Png);
                }
                ed.tabs[0].PerformClick();Check(ed.Index==0,"white tab");
                ed.tabs[3].PerformClick();Check(ed.Index==3,"planet tab");
                using(var first=s.Capture(now)){
                    ed.sliders[0].Edit(72);ed.sliders[1].Edit(245);ed.sliders[2].Edit(150);ed.sliders[3].Edit(40);
                    Check(edits==4,"edit notification");
                    for(int i=0;i<3;i++)Check(opt.Tails[i].Width==100 && opt.Tails[i].Seconds==16 && opt.Tails[i].Brightness==100 && opt.Tails[i].Fade==100,"star changed");
                    using(var second=s.Capture(now)){
                        int n=Diff(first,second);Console.WriteLine("Blue planet adjustment changed {0} sampled pixels",n);Check(n>150,"planet editor");
                        second.Save("work/longer.png",ImageFormat.Png);
                    }
                    opt.Tails[3].Rgb=0x8cffbb;ed.SyncAll();
                    Check(opt.Tails[0].Rgb==-1 && opt.Tails[3].Rgb==0x8cffbb && opt.Tails[0].Width==245 && opt.Tails[2].Fade==40,"sync all");
                    var xml=new XmlSerializer(typeof(Options));
                    using(var ms=new MemoryStream()){
                        xml.Serialize(ms,opt);ms.Position=0;
                        var reloaded=(Options)xml.Deserialize(ms);reloaded.InitTails();
                        Check(reloaded.Tails[3].Seconds==72 && reloaded.Tails[3].Rgb==0x8cffbb && reloaded.Tails[2].Width==245,"XML reload");
                    }
                    opt.SetAllLengths(0);
                    using(var disabled=s.Capture(now)){
                        for(int i=0;i<4;i++){
                            opt.Tails[i].Visible=true;
                            using(var single=s.Capture(now)){
                                int n=Diff(disabled,single);Console.WriteLine("Only tail {0} changed {1} samples",i,n);Check(n>70,"visibility");
                            }
                            opt.Tails[i].Visible=false;
                        }
                    }
                    for(int preset=0;preset<=4;preset++){opt.SetAllLengths(preset);Check(opt.LengthPreset()==preset,"presets");}
                    opt.Tails=null;opt.Trails=2;opt.InitTails();
                    using(var same=s.Capture(now))Check(Diff(first,same)==0,"defaults changed");
                    Check(sim.Time==time && sim==s.World.U,"simulation was reset");
                    Check(GL.glGetError()==0,"GL problem");
                }
            }
        }
        for(int mode=0;mode<3;mode++){
            Universe u=new Universe(mode,1);
            int switches=0;bool was=u.Stable;double start=u.Time;
            int closest=-1,transfers=0;
            for(int j=0;j<6000&&!u.Escape;j++){
                double d=1e30;int id=0;
                for(int i=0;i<3;i++){
                    double q=(u.P[i]-u.P[3]).Sq;
                    if(q<d){id=i;d=q;}
                }
                if(id!=closest&&closest!=-1)transfers++;closest=id;
                u.Advance(.1*Universe.Rate);
                if(u.Stable!=was)switches++;was=u.Stable;
            }
            Console.WriteLine("Mode {0}, duration {1:F1}s, changes of nearest star {2}, era label changes {3}, civilizations {4}, range cutoff {5}",mode,(u.Time-start)/Universe.Rate,transfers,switches,u.Civilization,u.Escape);
        }
    }
}
