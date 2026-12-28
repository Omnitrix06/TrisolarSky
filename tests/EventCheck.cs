using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Trisolar;

class EventCheck {
    static void Check(bool ok,string name){if(!ok)throw new Exception(name);}
    static void CheckModel(Universe u){
        long[] n=u.Counts.Current;
        Check(n[EventCounts.TRIPLE]==u.Triples&&n[EventCounts.ALIGN]==u.Alignments&&n[EventCounts.STILL]==u.Warnings,"sky");
        Check(n[EventCounts.CAPTURE]==u.Captures&&n[EventCounts.TRANSFER]==u.Transfers&&n[EventCounts.STABLE]==u.StableCount,"orbit");
        Check(n[EventCounts.CHAOS]==u.StableCount-(u.Stable?1:0),"era edges");
        Check(n[EventCounts.RELEASE]==u.Captures-(u.Host>=0?1:0),"release");
        Check(n[EventCounts.DEATH]==u.Extinctions&&n[EventCounts.DEATH]==n.Skip(EventCounts.COLD).Take(4).Sum()+n[EventCounts.BURN],"death causes");
        Check(n[EventCounts.DRY]==u.Dehydrations&&n[EventCounts.AWAKE]==u.Rehydrations,"water");
        Check(n[EventCounts.BREAK]==(u.F.Dispersed?1:0)&&n[EventCounts.EXIT]==(u.F.Escaped?1:u.F.Path.Departures),"terminal");
    }
    [STAThread] public static int Main(){
        try{
            var c=new EventCounts();
            for(int i=0;i<2000;i++)c.Sky(2,1,1);
            Check(c.Current[EventCounts.DOUBLE]==1&&c.Current[EventCounts.FLY1]==1,"duration");
            c.Clear();c.Sky(2,1,1);Check(c.Total.Sum()==0,"mid-event reset");
            c.Sky(0,0,3);c.Sky(2,1,1);Check(c.Total.Sum()==4,"re-entry");
            Surface.SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            var o=new Options{EvolutionMode=Evolution.Loop,Mode=3,Seed=740,Speed=8};
            using(var frame=new Surface(new Rectangle(0,0,800,450),o,false)){
                Scene scene=frame.World;
                var live=scene.Live;
                live.Advance(5.425);
                var start=live.Counts.Total.ToArray();
                Check(start[EventCounts.TRIPLE]>0&&start[EventCounts.AWAKE]>0,"sky and soak");
                scene.Advance(.5,true);
                for(int n=0;n<10;n++){
                    scene.StartSample(n,false);
                    for(int j=0;j<140&&!scene.Observed;j++)scene.Advance(.1,false);
                    Check(scene.Live==live&&scene.U!=live&&scene.Live.Counts.Total.SequenceEqual(start),"preview leaks");
                    CheckModel(scene.U);
                }
                scene.EndSample();
                var sum=new long[EventCounts.Names.Length];
                for(int j=0;j<7;j++){
                    live=scene.Live;
                    Check(live.Counts.SystemNumber==j+1,"one system number per orbit, not per preview or civilization");
                    if(j==6){
                        live.Advance(.01);live.Encounter(7);
                        using(var win=new CountWindow(()=>scene,()=>false){ShowInTaskbar=false,Opacity=0}){
                            win.Show();Application.DoEvents();
                            using(var bm=new Bitmap(win.Width,win.Height)){
                                win.DrawToBitmap(bm,new Rectangle(Point.Empty,win.Size));
                                bm.Save("work/counts.png",System.Drawing.Imaging.ImageFormat.Png);
                            }
                        }
                    }
                    for(int k=0;k<3000&&!live.Escape;k++)scene.Advance(.04,false);
                    Check(live.Escape,"timeout");
                    CheckModel(live);
                    var wholeRun=new Universe(2,live.Seed,0);
                    for(int z=0;z<1000&&!wholeRun.Escape;z++){if(wholeRun.F.Active)wholeRun.Encounter(1.0/10);else wholeRun.Advance(.31);}
                    Check(wholeRun.Counts.Current.SequenceEqual(live.Counts.Current),"speed-dependent "+live.Seed);
                    Console.WriteLine("seed "+live.Seed+" "+string.Join(",",live.Counts.Current));
                    for(int i=0;i<sum.Length;i++){
                        sum[i]+=live.Counts.Current[i];
                        Check(live.Counts.Total[i]==sum[i],"total "+i);
                    }
                    for(int k=0;k<110&&scene.Live==live;k++)scene.Advance(.1,false);
                    Check(scene.Live!=live&&scene.Live.Counts.Current[EventCounts.DEATH]==0,"rollover");
                }
                Check(sum[EventCounts.REBIRTH]==0&&sum[EventCounts.BREAK]>0&&sum[EventCounts.HOT]>0&&sum[EventCounts.DEATH]>0,"series");
                scene.StartSample(1,false);
                scene.Live.Counts.Clear();scene.EndSample();
                Check(scene.Live.Counts.SystemNumber==8,"preview and clear must preserve system number");
                Check(scene.Live.Counts.Total.Sum()==0&&scene.Live.Counts.Current.Sum()==0,"clear from preview");
                scene.Live.Advance(.0001);Check(scene.Live.Counts.Total.Sum()==0,"continuation after reset");
                scene.Live.Advance(5.1);
                var previous=scene.Live;
                Check(previous.Counts.Total[EventCounts.TRIPLE]>0&&previous.Book.Used>0&&scene.History.Count>0,"prior run retained after rollover");
                scene.NewSystem();
                var fresh=scene.Live;
                Check(fresh.Counts.SystemNumber==1&&fresh.Civilization==1&&fresh.Time==0,"manual reset of both numbers");
                Check(fresh.Book.Used==0&&fresh.Book!=previous.Book&&scene.History.Count==0,"manual reset of ranking and past log");
                Check(fresh.Counts.Total.SequenceEqual(fresh.Counts.Current)&&fresh.Counts.Total[EventCounts.TRIPLE]==0,"manual reset of totals");
            }
            Console.WriteLine("PASS 40 counters, 7 systems, physical events, speed, previews, rollover, reset");return 0;
        }catch(Exception ex){Console.WriteLine(ex);return 1;}
    }
}
