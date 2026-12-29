using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Threading;
using System.Xml.Serialization;
namespace Trisolar
{
    sealed partial class Wallpaper
    {
        static readonly DateTime testTime=new DateTime(2026,12,26,20,16,20);
        static void Verify(bool ok,string msg){if(!ok)throw new Exception(msg);}
        static T Find<T>(Control box,string name) where T:Control
        {
            foreach(Control c in box.Controls){
                if(c is T && (c.Text==name||c.AccessibleName==name))return (T)c;
                var result=Find<T>(c,name);
                if(result!=null)return result;
            }
            return null;
        }
        static int Difference(Bitmap a,Bitmap b)
        {
            int count=0;
            for(int x=0;x<a.Width;x+=2)for(int y=0;y<a.Height;y+=2)if(a.GetPixel(x,y)!=b.GetPixel(x,y))count++;
            return count;
        }
        void TestDesk()
        {
            timer.Stop();
            var regions=new System.Collections.Generic.List<Rectangle>{new Rectangle(0,0,1920,1040)};
            Verify(!Surface.Subtract(regions,new Rectangle(0,0,960,1040)),"half visible");
            Verify(!Surface.Subtract(regions,new Rectangle(961,0,959,1040)),"one-pixel gap");
            Verify(Surface.Subtract(regions,new Rectangle(960,0,1,1040)),"split-screen covered");
            var old=new Options{Clock=false,Stats=false,SkyEvents=false};
            old.NormalizeDisplay(true);
            Verify(!old.Date&&!old.Weather&&!old.People&&!old.SpeedGraph&&!old.SpeedBars&&!old.EventLines,"migration");
            o=new Options{Minimal=false};o.NormalizeDisplay(false);o.InitTails();o.SetAllLengths(0);
            Verify(o.Background==0,"classic default");
            surface=new Surface(new Rectangle(0,0,1920,1080),o,false);
            var scene=surface.World;var sim=scene.U;var t=sim.Time;
            desk=new ControlDesk(this);desk.Opacity=0;desk.ShowInTaskbar=false;desk.Show();Application.DoEvents();
            for(int i=0;i<6;i++){
                desk.Page(i);desk.UpdatePicture(surface.PreviewFrame(testTime));Application.DoEvents();
                using(var ui=new Bitmap(desk.Width,desk.Height)){
                    desk.DrawToBitmap(ui,new Rectangle(Point.Empty,desk.Size));
                    ui.Save("work/control"+i+".png",ImageFormat.Png);
                }
            }
            for(int page=0;page<3;page++)using(var help=desk.Guide(page)){
                help.Opacity=0;help.Show();Application.DoEvents();
                using(var ui=new Bitmap(help.Width,help.Height)){
                    help.DrawToBitmap(ui,new Rectangle(Point.Empty,help.Size));
                    ui.Save("work/guide"+page+".png",ImageFormat.Png);
                }
                help.Close();Verify(scene.U==sim&&sim.Time==t,"guide changed the live system");
            }
            using(var rules=desk.RestartRules()){
                rules.Opacity=0;rules.Show();Application.DoEvents();
                using(var ui=new Bitmap(rules.Width,rules.Height)){
                    rules.DrawToBitmap(ui,new Rectangle(Point.Empty,rules.Size));
                    ui.Save("work/restart-rules.png",ImageFormat.Png);
                }
                var random=Find<CheckBox>(rules,"新星系随机初值");
                var runaway=Find<CheckBox>(rules,"行星持续逃逸 · 小说模式");
                Verify(random.Checked&&runaway.Checked,"random and escape defaults");
                random.Checked=runaway.Checked=false;
                var drift=Find<CheckBox>(rules,"连续未被主星捕获");
                var limit=Find<NumericUpDown>(rules,"连续未被主星捕获年限");
                Verify(!drift.Checked&&!limit.Enabled&&limit.Value==5,"default rule");
                drift.Checked=true;limit.Value=7;
                Verify(limit.Enabled&&!o.RestartDrift,"draft isolation");
                Find<Button>(rules,"应用设置").PerformClick();
                Verify(o.RestartDrift&&o.DriftYears==7&&sim==scene.U&&sim.Time==t,"rule apply without reset");
                Verify(!o.RandomExchange&&!o.RestartRunaway,"switches saved");
                o.RandomExchange=o.RestartRunaway=true;
                o.RestartDrift=false;o.DriftYears=5;scene.ConfigureEvolution();
            }
            var resume=Find<CheckBox>(desk,"下次启动续演");
            Verify(!resume.Checked&&!o.ResumeEvolution,"resume default");
            o.ResumeEvolution=true;desk.Sync();
            Verify(resume.Checked&&Find<Button>(desk,"模式存档   ›").Visible,"mode saves visible");
            using(var ui=new Bitmap(desk.Width,desk.Height)){
                desk.DrawToBitmap(ui,new Rectangle(Point.Empty,desk.Size));
                ui.Save("work/resume-settings.png",ImageFormat.Png);
            }
            o.ResumeEvolution=false;desk.Sync();
            var grouped=Find<CheckBox>(desk,"年份分段显示");
            Verify(grouped.Checked&&o.GroupYears,"grouped years enabled by default");
            grouped.Checked=false;
            Verify(!o.GroupYears&&scene.U==sim&&sim.Time==t,"format change must not reset the simulation");
            grouped.Checked=true;
            var inset=Find<CheckBox>(desk,"近星观测窗");
            Verify(inset.Checked&&o.PairInset,"close pair default");
            inset.Checked=false;Verify(!o.PairInset&&o.SpeedBars,"independent inset toggle");
            inset.Checked=true;Verify(o.PairInset&&scene.U==sim&&sim.Time==t,"inset preserves live run");
            var fitBox=Find<CheckBox>(desk,"四星自动入镜");
            Verify(fitBox.Checked&&o.FitBodies,"four-body framing default");
            fitBox.Checked=false;Verify(!o.FitBodies&&scene.U==sim,"disable automatic framing");
            desk.Page(2);
            Find<Button>(desk,"居中缩放").PerformClick();
            Verify(o.View==AutoFrame.CenteredZoom&&scene.U==sim&&sim.Time==t,"switch to centered zoom");
            desk.UpdatePicture(surface.PreviewFrame(testTime));Application.DoEvents();
            using(var ui=new Bitmap(desk.Width,desk.Height)){
                desk.DrawToBitmap(ui,new Rectangle(Point.Empty,desk.Size));ui.Save("work/center-settings.png",ImageFormat.Png);
            }
            desk.Page(3);Verify(!Find<RangeControl>(desk,"水平位置").Enabled,"system position locked");
            desk.Page(5);Verify(fitBox.Checked&&!fitBox.Enabled&&!o.FitBodies,"fit temporarily locked");
            desk.Page(2);Find<Button>(desk,"固定视角").PerformClick();
            desk.Page(5);Verify(fitBox.Enabled&&!fitBox.Checked&&o.View==0,"restore fit setting");
            fitBox.Checked=true;Verify(o.FitBodies&&scene.U==sim,"enable automatic framing");
            Find<Button>(desk,"自然演化").PerformClick();
            Verify(o.EvolutionMode==Evolution.Natural&&sim.F.Path.Policy==Evolution.Natural&&scene.U==sim,"natural");
            Find<Button>(desk,"循环观赏").PerformClick();
            Verify(o.EvolutionMode==Evolution.Loop&&sim.F.Path.Policy==Evolution.Loop,"loop");
            Find<Button>(desk,"小说模式").PerformClick();
            Verify(o.EvolutionMode==Evolution.Novel&&sim.F.Path.Policy==Evolution.Novel,"novel");
            desk.Page(4);
            o.Clean=true;o.Halos=false;
            string[] bodies={"恒星  α","恒星  β","恒星  γ","行星"};
            for(int i=0;i<4;i++){
                Find<Button>(desk,bodies[i]).PerformClick();
                using(var before=surface.Capture(testTime)){
                    Find<Button>(desk,"#7AF2AF").PerformClick();
                    using(var after=surface.Capture(testTime))
                        Verify(o.BodyColors[i]==0x7af2af&&Difference(before,after)>3,"tint body "+i);
                }
                Find<RangeControl>(desk,"红   R").Edit(11+i);
                Verify(o.BodyColors[i]==((11+i)<<16|0xf2af),"RGB edit");
            }
            var serializer=new XmlSerializer(typeof(Options));
            using(var buf=new MemoryStream()){
                o.PairInset=false;serializer.Serialize(buf,o);buf.Position=0;o.PairInset=true;
                var copy=(Options)serializer.Deserialize(buf);
                Verify(!copy.PairInset,"inset persistence");
                for(int i=0;i<4;i++)Verify(copy.BodyColors[i]==((11+i)<<16|0xf2af)&&copy.Tails[i].Rgb<0,"color persistence");
            }
            Find<Button>(desk,"本星原色").PerformClick();
            Verify(o.BodyColors[3]<0&&o.BodyColors[0]>=0,"independent reset");
            Find<Button>(desk,"恢复全部原色").PerformClick();
            Verify(Array.TrueForAll(o.BodyColors,c=>c<0)&&sim.Time==t&&scene.U==sim,"reset colors");
            o.Clean=false;o.Halos=true;desk.Page(3);
            Verify(o.Pos(0,true)==500&&o.Pos(0,false)==500,"system centered");
            Find<Button>(desk,"初版布局").PerformClick();Verify(o.Pos(0,false)==553,"classic proportions");
            Find<RangeControl>(desk,"水平位置").Edit(65);
            Verify(o.Pos(0,true)==650&&o.Pos(0,false)==553&&sim.Time==t,"layout does not touch simulation");
            Find<Button>(desk,"星系回到正中").PerformClick();
            Verify(o.Pos(0,true)==500&&o.Pos(0,false)==500,"reset origin");
            Find<Button>(desk,"经典居中").PerformClick();
            using(var labTest=new Lab(this){Opacity=0,ShowInTaskbar=false}){
                labTest.Show();Application.DoEvents();
                using(var laboratory=new Bitmap(labTest.Width,labTest.Height)){
                    labTest.DrawToBitmap(laboratory,new Rectangle(Point.Empty,labTest.Size));laboratory.Save("work/lab.png",ImageFormat.Png);
                }
            }
            Verify(GL.glGetError()==0,"OpenGL preview error");
            Verify(Find<Button>(desk,"现象统计")!=null,"statistics shortcut");
            desk.Page(0);
            using(var baseline=surface.Capture(testTime)){
                baseline.Save("work/classic15.png",ImageFormat.Png);
                Verify(scene.QuickHit(.5,.13)==1&&scene.QuickHit(.954,.171)==0,"only clock opens menu");
                QuickAction(1);Verify(scene.QuickPage==1,"open quick settings");
                int[] actions={4,5,11,8,10,2,3,6,7,9};
                for(int j=0;j<actions.Length;j++){
                    double x=.5+(j%5-2)*124.0/1920;
                    Verify(scene.QuickHit(x,j<5?.257:.298)==actions[j],"menu action "+j);
                }
                QuickAction(1);Verify(scene.QuickPage==0,"close quick settings");
                int num=0;
                foreach(string name in new[]{"时钟","日期与星期","文明纪年","文明状态","纪元与主星","全球均温","恒星速度条","速度曲线","天象提示","轨道参考线","行星标记","恒星标记  α β γ","天体光晕","三颗恒星","蓝色行星"}){
                    var sw=Find<CheckBox>(desk,name);Verify(sw!=null,name);
                    sw.Checked=!sw.Checked;
                    using(var shot=surface.Capture(testTime)){
                        int n=Difference(baseline,shot);
                        Console.WriteLine(name+" "+n);Verify(n>0,"Toggle "+name);
                    }
                    sw.Checked=!sw.Checked;num++;
                }
                Find<Button>(desk,"隐藏信息").PerformClick();Verify(o.Clean,"clean");
                Find<Button>(desk,"恢复信息").PerformClick();Verify(!o.Clean,"restore");
                using(var shot=surface.Capture(testTime))Verify(Difference(baseline,shot)==0,"clean restore");
                Find<Button>(desk,"仅时钟日期").PerformClick();Verify(o.Clock&&o.Date&&!o.Bottom&&!o.Chronicle,"clock");
                Verify(scene.QuickPage==0,"no permanent menu");
                Find<Button>(desk,"简约").PerformClick();Verify(o.Minimal&&!o.Clean,"quiet view");
                Find<Button>(desk,"观测").PerformClick();Verify(!o.Minimal&&!o.Clean,"observation view");
                Find<Button>(desk,"完整信息").PerformClick();
                var opacity=Find<RangeControl>(desk,"信息不透明度");opacity.Edit(35);
                using(var shot=surface.Capture(testTime))Verify(Difference(baseline,shot)>1500,"opacity");
                opacity.Edit(100);
            }
            scene.StartSample(0,false);
            while(!scene.Observed)scene.Advance(.05,false);
            var lines=Find<CheckBox>(desk,"天象连线");
            using(var baseline=surface.Capture(testTime)){
                lines.Checked=false;
                using(var shot=surface.Capture(testTime))Verify(Difference(baseline,shot)>5,"event lines");
                lines.Checked=true;
            }
            scene.EndSample();
            desk.Page(1);
            foreach(int i in new int[]{0,1,2,3,4}){
                Find<Button>(desk,Backdrop.Names[i]).PerformClick();
                using(var shot=surface.Capture(testTime)){
                    Verify(o.Background==i&&scene.SkyLayer.Warning==null,"background "+i);
                    if(i==3)shot.Save("work/spiral14.png",ImageFormat.Png);
                }
            }
            Find<CheckBox>(desk,"叠加星点").Checked=false;
            o.Clean=true;o.Planet=o.Suns=false;
            using(var shot=surface.Capture(testTime))
                for(int i=0;i<1920;i+=5)for(int j=0;j<1080;j+=5)Verify(shot.GetPixel(i,j).ToArgb()==Color.Black.ToArgb(),"black");
            var img="work/panorama-test.png";
            using(var bmp=new Bitmap(500,450)){
                using(Graphics g=Graphics.FromImage(bmp))g.Clear(Color.SlateBlue);
                bmp.Save(img,ImageFormat.Png);
            }
            o.LocalSky=img;o.Background=5;o.FitPhoto=false;
            using(var fill=surface.Capture(testTime)){
                o.FitPhoto=true;
                using(var fit=surface.Capture(testTime))Verify(Difference(fill,fit)>100000,"cover and contain");
            }
            using(File.Open(img,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){}
            o.LocalSky="work/no-such-image.jpg";
            using(var frame=surface.Capture(testTime))Verify(scene.SkyLayer.Warning!=null,"missing file");
            Find<Button>(desk,"恢复默认").PerformClick();
            o.Layout(0);
            Find<RangeControl>(desk,"星点密度").Edit(196);
            Find<RangeControl>(desk,"星点亮度").Edit(172);
            Find<RangeControl>(desk,"漂移速度").Edit(0);
            Find<RangeControl>(desk,"底图亮度").Edit(55);
            Verify(o.Drift==0&&o.SkyLight==55&&o.StarLight==172&&o.StarCount==196,"slider");
            Verify(scene.U==sim&&sim.Time==t,"changed simulation");
            o.Clean=true;o.Suns=o.Planet=false;o.Twinkle=false;
            using(var still=surface.Capture(testTime)){
                scene.Advance(.25,false);
                using(var second=surface.Capture(testTime))Verify(Difference(still,second)==0,"stationary");
                o.Drift=100;scene.Advance(2,false);
                using(var third=surface.Capture(testTime))Verify(Difference(still,third)>2000,"dynamic");
            }
            o.Layout(0);
            foreach(int n in new[]{1280,3840,0}){
                surface.SetResolution(n);
                using(var shot=surface.PreviewFrame(testTime))Verify(shot.Width==864&&shot.Height==486,"preview size");
                Verify(GL.glGetError()==0,"preview fault");
            }
            var xml=new XmlSerializer(typeof(Options));
            using(var ms=new MemoryStream()){
                xml.Serialize(ms,o);ms.Position=0;
                string saved=System.Text.Encoding.UTF8.GetString(ms.ToArray());
                foreach(string oldTag in new[]{"Readings","Tally","Board","LogPanel"})
                    Verify(!saved.Contains("<"+oldTag+">"),"retired sidebar "+oldTag);
                Options clone=(Options)xml.Deserialize(ms);
                Verify(clone.Background==0&&clone.StarCount==196&&!clone.Twinkle&&clone.SkyLight==55&&clone.LayoutVersion==5&&!clone.Minimal,"persistence");
            }
            desk.Page(2);
            ToolStripMenuItem coverMenu=null;
            foreach(ToolStripItem item in menu.Items)if(item.Text=="桌面完全被遮挡时")coverMenu=(ToolStripMenuItem)item;
            Verify(coverMenu!=null&&coverMenu.DropDownItems.Count==3,"cover menu missing");
            foreach(int mode in new[]{1,2,0}){
                Find<Button>(desk,CoverModes[mode]).PerformClick();
                PrepareMenu();
                Verify(o.CoverMode==mode&&((ToolStripMenuItem)coverMenu.DropDownItems[mode]).Checked,"cover menu sync");
                using(var ms=new MemoryStream()){
                    xml.Serialize(ms,o);ms.Position=0;
                    Verify(((Options)xml.Deserialize(ms)).CoverMode==mode,"cover mode persistence");
                }
            }
            Verify(new Options().CoverMode==2&&new Options{PauseCovered=false}.CoverMode==0,"legacy cover choices");
            var camera=Find<CheckBox>(desk,"自动终结特写");
            Verify(camera!=null&&!camera.Checked,"focus option");
            camera.Checked=true;Verify(o.EndFocus,"enable");
            camera.Checked=false;Verify(!o.EndFocus,"disable");
            Find<Button>(desk,"预览终结特写").PerformClick();Verify(scene.Example==8&&scene.PreviewFocus&&!o.EndFocus,"one-shot preview");
            camera.Checked=true;camera.Checked=false;Verify(!scene.PreviewFocus&&!o.EndFocus,"cancel close-up");
            Find<Button>(desk,"结束预览 · 回实况").PerformClick();Verify(scene.Example<0&&!o.EndFocus,"exit preview");
            var more=Find<Button>(desk,"更多特写  ▾").ContextMenuStrip;
            var original=scene.U;
            for(int i=1;i<=3;i++){
                more.Items[i].PerformClick();
                Verify(scene.Example==12+i&&scene.U.Shot.Kind==i&&scene.Live==original,"system preview");
                scene.Advance(6.01,false);
                Verify(scene.U==original&&scene.Example<0,"back from system preview");
            }
            bool wasDead=scene.U.Dead;
            scene.U.Dead=true;scene.U.EndSeconds=6;
            camera.Checked=true;Verify(scene.U.EndSeconds==0,"re-enable during extinction");
            camera.Checked=false;scene.U.Dead=wasDead;
            Find<Button>(desk,"2×").PerformClick();Verify(o.Speed==2,"speed");
            Find<Button>(Find<Button>(desk,"八字轨道").Parent,"主星更替").PerformClick();Verify(o.Mode==4&&surface.World.U.Exchange,"exchange mode");
            Find<Button>(desk,"八字轨道").PerformClick();Verify(o.Mode==1&&surface.World.U.Mode==1,"mode");
            Console.WriteLine("PASS: 16 toggles, 6 backgrounds, fallbacks, dynamic/paused stars, state and previews");
            save=0;desk.Close();desk=null;
            // Exercise the covered paths without ever attaching this test to Explorer.
            check=double.MaxValue;covered=true;paused=hidden=dirty=false;last=watch.Elapsed.TotalSeconds-.05;
            sim=surface.World.U;t=sim.Time;
            surface.World.QuickPage=1;quickUntil=-1;
            Tick(null,EventArgs.Empty);
            Verify(surface.World.QuickPage==0,"covered menu");
            dirty=false;last=watch.Elapsed.TotalSeconds-.05;
            Tick(null,EventArgs.Empty);
            Verify(!reset&&sim.Time>t&&timer.Interval==52,"hidden with live orbit");
            t=sim.Time;hidden=true;SetCoverMode(1);check=double.MaxValue;
            var context=surface.Gl;releaseAt=0;last=watch.Elapsed.TotalSeconds-60;
            Tick(null,EventArgs.Empty);
            Verify(sim.Time==t&&!surface.Sleeping&&surface.HasGL&&context==surface.Gl,"fast pause lost GL or advanced");
            SetCoverMode(2);check=double.MaxValue;releaseAt=0;Tick(null,EventArgs.Empty);
            Verify(sim.Time==t&&surface.Sleeping&&!surface.HasGL&&surface.retained==null,"full window did not release graphics");
            SetCoverMode(1);check=double.MaxValue;Tick(null,EventArgs.Empty);
            Verify(sim.Time==t&&!surface.Sleeping&&surface.HasGL,"deep to fast failed to prepare frame");
            surface.Sleep();
            o=Options.Load();
            o.Minimal=true;
            using(var real=new Surface(new Rectangle(0,0,1920,1080),o,false)){
                for(int n=0;n<220;n++)real.World.Advance(1.0/60,false);
                var screenTime=DateTime.Now;
                using(var frame=real.Capture(screenTime)){
                    frame.Save("work/desktop23.png",ImageFormat.Png);
                    real.World.QuickPage=1;
                    using(var menuShot=real.Capture(screenTime))menuShot.Save("work/quick24.png",ImageFormat.Png);
                    real.World.QuickPage=0;
                    using(var after=real.Capture(screenTime))Verify(Difference(frame,after)==0,"menu leaves no residuals");
                }
                o.Minimal=false;real.World.Refresh();
                using(var frame=real.Capture(screenTime))frame.Save("work/observe24.png",ImageFormat.Png);
            }
            surface.Dispose();surface=null;tray.Visible=false;
        }
        [STAThread] public static void Main(){
            Surface.SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            try{
                using(var a=new EventWaitHandle(false,EventResetMode.AutoReset))
                using(var b=new EventWaitHandle(false,EventResetMode.AutoReset))
                using(var test=new Wallpaper(a,b))test.TestDesk();
            }catch(Exception e){Console.WriteLine(e);Environment.ExitCode=1;}
        }
    }
}
