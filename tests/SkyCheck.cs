using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using Trisolar;

class SkyCheck
{
    static void Check(bool condition,string msg){if(!condition)throw new Exception(msg);}
    static void MainChecks(){
        var u=new Universe(0,1);
        double before=u.Time;int changes=0;bool last=u.Stable;
        double min=1000,max=-1000;int coldLabels=0;
        for(int i=0;i<6000;i++){
            u.Advance(Universe.Rate*.1);
            if(u.Stable!=last)changes++;
            last=u.Stable;min=Math.Min(u.Temperature,min);max=Math.Max(u.Temperature,max);
            if(u.Stable&&(u.Temperature< -5 || u.Temperature>35))coldLabels++;
        }
        Console.WriteLine("Default 600s: stable changes={0} host={1}, temperature {2:F1} to {3:F1}, stable outside former thresholds: {4}",changes,u.Host,min,max,coldLabels);
        Check(u.Time-before>127.7 && u.Stable&&u.Host==2&&coldLabels>0 &&changes==0,"default orbit");
        var v=new Universe(2,4,6.22);
        Check(v.Transfers>=1&&v.StableCount>=1,"capture and exchange");
        var q=new Universe(2,158,9.05);
        Check(q.Alignments>0&&q.Tide<.1&&!q.Shattered,"alignment alone should not destroy the planet");
        var y=ExampleOrbit.Recovery(159.20);
        Check(y.Extinctions==1 && y.Civilization==2 && !y.Dead,"second civilization");
        var w=new Universe(2,740,5.425);
        Check(w.Dehydrations>0&&w.Rehydrations>0 && w.Civilization==1,"dehydration and soaking");
        Console.WriteLine("Host change, finite debris, atmosphere and lifecycle OK");
    }
    [STAThread] public static int Main(){
        try{
            MainChecks();
            Surface.SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Directory.CreateDirectory("work/sky13");
            var o=new Options();o.InitTails();o.SetAllLengths(0);
            using(var s=new Surface(new Rectangle(0,0,1600,900),o,false)){
                Scene scene=s.World;Universe live=scene.U;double t=live.Time;
                DateTime now=DateTime.Now;
                using(var panel=new Observatory(()=>scene,()=>false,delegate{},(i,tour)=>scene.StartSample(i,tour))){
                    panel.Opacity=0;panel.ShowInTaskbar=false;panel.Show();Application.DoEvents();
                    using(var img=s.Capture(now))img.Save("work/sky13/live.png",ImageFormat.Png);
                    for(int k=0;k<ExampleOrbit.All.Length;k++){
                        scene.StartSample(k,false);
                        int frames=0;while(!scene.Observed&&frames<380){scene.Advance(1.0/30,false);frames++;}
                        Universe u=scene.U;
                        Console.WriteLine("{0}: seed {1}, frame {2}, time {3:F5}, {4}, {5}, {6}, {7}, tide {8:F3}",k,u.Seed,frames,u.Time,u.HostText,u.SkyText,u.State,u.LastRecord,u.Tide);
                        Check(scene.Observed&&ExampleOrbit.All[k].At(u),"example missed "+k);
                        if(k==0)Check(u.Altitude[0]>0&&u.Altitude[1]>0&&u.Altitude[2]>0&&u.SunCount==3,"triple visibility");
                        if(k==1)Check(u.Spread<=6.001,"alignment");
                        if(k==2)for(int i=0;i<3;i++)if(u.Approach[i])Check(u.Radial[i]<0&&u.Angular[i]<.075,"flying star");
                        if(k==7)Check(scene.Split!=null&&scene.U.Shattered,"terminal debris");
                        panel.UpdatePanel();Application.DoEvents();
                        using(var ui=new Bitmap(panel.Width,panel.Height)){
                            panel.DrawToBitmap(ui,new Rectangle(Point.Empty,ui.Size));
                            ui.Save("work/sky13/panel"+k+".png",ImageFormat.Png);
                        }
                        using(var img=s.Capture(now))img.Save("work/sky13/shot"+k+".png",ImageFormat.Png);
                        Check(GL.glGetError()==0,"OpenGL");
                        for(;scene.Example>=0 && frames<500;frames++)scene.Advance(1.0/30,false);
                        Check(scene.Example==-1&&scene.U==live&&scene.U.Time==t&&o.Seed==1&&o.Mode==0&&!o.Tails[3].Visible,"return");
                        panel.UpdatePanel();Application.DoEvents();
                    }
                    scene.StartSample(0,true);
                    int hit=0;
                    for(int j=0;j<1420;j++){scene.Advance(.1,false);if(scene.Observed)hit|=1<<scene.Example;}
                    Check(hit==1023 &&scene.Example==0 &&scene.Tour,"tour");
                    scene.EndSample();Check(scene.U==live,"live session lost");
                    o.Mode=3;o.Seed=740;o.EvolutionMode=Evolution.Loop;
                    scene.NewSystem();
                    Universe first=scene.U;
                    for(int i=0;i<400 && scene.U==first;i++)scene.Advance(.1,false);
                    Check(first.F.Escaped&&!first.Shattered&&first.Triples>0&&first.Rehydrations>0,"curated timeline");
                    Check(scene.History.Count>0&&scene.U.Seed==627,"automatic rollover");
                    Console.WriteLine("Live timeline: first system escaped, archive retained, second system active");
                    panel.Close();
                }
            }
            Console.WriteLine("PASS");return 0;
        }catch(Exception ex){Console.WriteLine(ex);return 1;}
    }
}
