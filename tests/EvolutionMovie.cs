using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Trisolar;

// Render directly from the desktop engine. No state, positions or events are scripted.
class EvolutionMovie {
    const int W=1440,H=810,Fps=30,N=360;
    static int[] seeds={3,4,23,1};
    static double[] start={5.9,25.98,4.25,13.30},end={16.55,29.42,8.44,18.30};
    static string[] headings={"远星回归","主星更替","文明重生","三星瓦解"};
    static string[] captions={"观测半径  10.75 AU","行星在多颗恒星之间转移","同一颗行星上的第二次机会","按小说模式自动换星系"};
    static Color ice=Color.FromArgb(156,222,248),snow=Color.FromArgb(241,246,252),pale=Color.FromArgb(169,189,210);
    static Color[] hues={Color.FromArgb(255,204,124),Color.FromArgb(251,164,136),Color.FromArgb(121,233,198),ice};
    static Font font(float size,bool bold=false){return new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);}
    static void Text(Graphics g,string txt,float x,float y,float size,Color ink,bool bold=false,bool right=false){
        using(var f=font(size,bold))using(var b=new SolidBrush(ink))using(var format=StringFormat.GenericTypographic){
            format.Alignment=right?StringAlignment.Far:StringAlignment.Near;
            g.DrawString(txt,f,b,x,y,format);
        }
    }
    static void Panel(Bitmap frame,Universe u,int n,int k){
        double fraction=(k+1.0)/N;
        Color accent=hues[n];
        bool rolled=u.Seed!=seeds[n];
        var path=u.F.Path;
        string metric="",detail="",line="";
        if(n==0){
            double d=u.P[2].Length*Flight.AU;
            metric="γ    "+d.ToString("F2")+" AU";
            detail=path.Returns>0?"已回到观测范围":V.Dot(u.P[2],u.Speed[2])<0?"正在靠近质心":path.Outside!=0?"已越界，继续跟踪":"向外运动";
            line=path.Returns>0?"γ 已重新越过观测线，回到三星系统近处。":V.Dot(u.P[2],u.Speed[2])<0?"距离开始减小。γ 曾经飞远，随后折返。":"看金色的 γ 星。越过观测线后，演算仍在继续。";
        }else if(n==1){
            metric="更替   "+u.Transfers+" 次";detail=u.HostText+"   /   "+u.Era;
            line=u.Host<0?"蓝色行星暂时没有主星，仍受三颗恒星的引力影响。":"蓝色行星当前环绕 "+Universe.Stars[u.Host]+"，其余两颗恒星仍在扰动轨道。";
        }else if(n==2){
            metric="第 "+u.Civilization+" 号文明";detail=u.Dead?"毁于"+u.DeathCause:u.State;
            line=u.Civilization>1?"约 2.99 年后，新文明在原来的行星上诞生。":u.Dead?"文明已毁灭。行星仍然完整，轨道与气候继续演算。":"温度正在变化。请留意文明编号和蓝色行星。";
        }else{
            metric=rolled?"新星系已生成":path.Ejected>=0?"判定三星瓦解":"α    "+(u.P[0].Length*Flight.AU).ToString("F2")+" AU";
            detail=rolled?"初值 02   /   重新演算":path.Ejected>=0?"α 逃逸   /   β 与 γ 互绕":"持续跟踪远离中的 α";
            line=rolled?"小说模式自动进入下一组初值。自然演化会保留原系统。":path.Ejected>=0?"模型判断 α 已脱离另外两颗恒星。":"β 和 γ 留在一起。观察 α 星的位置和屏幕边缘的指示。";
        }
        using(Graphics g=Graphics.FromImage(frame)){
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            var dark=Color.FromArgb(252,4,10,19);var clear=Color.FromArgb(0,4,10,19);
            using(var a=new LinearGradientBrush(new Rectangle(0,0,W,180),dark,clear,90f))g.FillRectangle(a,0,0,W,179);
            using(var a=new LinearGradientBrush(new Rectangle(0,566,W,245),clear,dark,90f))g.FillRectangle(a,0,566,W,244);
            Text(g,"三体星轨    /    轨道实录       "+(n+1).ToString("D2")+"   ─   04",55,40,18,accent,true);
            Text(g,headings[n],54,80,42,snow,true);
            Text(g,captions[n],56,145,19,pale);
            Text(g,n==3?"小说模式":"自然演化",W-55,40,18,accent,true,true);
            Text(g,"第 "+u.Years.ToString("F2")+" 年",W-52,78,37,snow,true,true);
            Text(g,"初值  "+u.Seed.ToString("D2")+"    /    三星等质量",W-55,141,18,pale,false,true);
            Text(g,metric,54,636,31,accent,true);
            Text(g,detail,55,687,20,snow);
            using(var pen=new Pen(Color.FromArgb(96,ice),1))g.DrawLine(pen,399,635,399,723);
            Text(g,line,431,641,24,snow,true);
            Text(g,"全球均温   "+u.Temperature.ToString("F1")+" °C      /      "+u.Era+"      /      "+u.SkyText,432,690,19,pale);
            for(int i=0;i<4;i++){
                float px=56+334*i;
                using(var b=new SolidBrush(Color.FromArgb(60,pale)))g.FillRectangle(b,px,765,322,3);
                if(i<=n)using(var b=new SolidBrush(i==n?accent:pale))g.FillRectangle(b,px,765,322*(i==n?(float)fraction:1),3);
            }
            int alpha=(int)(230*Math.Max(0,1-Math.Min(k,N-1-k)/11.0));
            if(alpha>0)using(var dim=new SolidBrush(Color.FromArgb(alpha,4,10,19)))g.FillRectangle(dim,0,0,W,H);
        }
    }
    [STAThread] static void Main(string[] a){
        Surface.SetProcessDPIAware();
        bool still=a.Length<3;
        var when=new DateTime(2026,12,27,18,0,0);
        byte[] bytes=new byte[W*H*4];
        using(var encoder=new Process()){
            if(!still){
                encoder.StartInfo=new ProcessStartInfo(a[1],"-loglevel error -y -f rawvideo -pixel_format bgra -video_size 1440x810 -framerate 30 -i pipe:0 -an -vcodec libx264 -threads 5 -preset fast -crf 17 -pix_fmt yuv420p -movflags +faststart \""+a[2]+"\""){UseShellExecute=false,RedirectStandardInput=true,CreateNoWindow=true};
                encoder.Start();
            }
            for(int n=0;n<4;n++){
                var o=new Options{Mode=2,MassModel=1,FitBodies=false,EvolutionMode=n==3?Evolution.Novel:Evolution.Natural,Seed=seeds[n],View=n==1||n==3?2:0,Azimuth=new double[]{1.50,-.6,-.05,-.5}[n],Incline=n==1?.44:.72,
                    Clock=false,Date=false,Stats=false,People=false,Chronicle=false,Weather=false,SpeedGraph=false,SpeedBars=false,SkyEvents=false,EventLines=false,
                    StarNames=true,Guide=true,Marker=true,Halos=true,Trails=1,SkyLight=92,Zoom=new double[]{.58,1.62,.68,1.02}[n],InfoOpacity=100};
                o.NormalizeDisplay(false);o.InitTails();o.SetAllLengths(3);
                o.Speed=(end[n]-start[n])/12/Flight.YEAR/Universe.Rate;
                using(var s=new Surface(new Rectangle(0,0,W,H),o,false)){
                    s.World.U.Advance(start[n]/Flight.YEAR);
                    s.World.Advance(20,true);
                    for(int k=0;k<N;k++){
                        if(!still||k==45||k==180||k==292||k==333){
                            using(var frame=s.Capture(when.AddSeconds(k/(double)Fps))){
                                Panel(frame,s.World.U,n,k);
                                if(still)frame.Save(Path.Combine(a[0],"movie"+n+"-"+k+".png"),ImageFormat.Png);
                                else{
                                    var data=frame.LockBits(new Rectangle(0,0,W,H),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
                                    Marshal.Copy(data.Scan0,bytes,0,bytes.Length);frame.UnlockBits(data);
                                    encoder.StandardInput.BaseStream.Write(bytes,0,bytes.Length);
                                }
                            }
                        }
                        s.World.Advance(1.0/Fps,false);
                    }
                    var u=s.World.U;
                    Console.WriteLine("chapter {0} seed={1} returns={2} transfers={3} civ={4} year={5:F2}",n,u.Seed,u.F.Path.Returns,u.Transfers,u.Civilization,u.Years);
                }
            }
            if(!still){encoder.StandardInput.Close();encoder.WaitForExit();if(encoder.ExitCode!=0)throw new Exception("encoder");}
        }
    }
}
