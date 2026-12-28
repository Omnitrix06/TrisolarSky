using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace Trisolar
{
    sealed class Observatory:Form
    {
        static readonly Color Night=Color.FromArgb(14,21,33),Ink=Color.FromArgb(228,237,249),
            Muted=Color.FromArgb(145,167,193),Cyan=Color.FromArgb(134,211,247),
            Gold=Color.FromArgb(255,198,127),Edge=Color.FromArgb(44,62,83);
        static readonly Color[] Hues={Color.FromArgb(255,238,213),Color.FromArgb(255,143,110),Color.FromArgb(255,204,111)};
        readonly Func<Scene> world;
        readonly Func<bool> paused;
        readonly Action<int,bool> play;
        readonly Timer timer=new Timer();
        internal void RefreshLive(bool on){timer.Enabled=on;}
        readonly Button[] samples=new Button[ExampleOrbit.All.Length];
        readonly Button pause,tour,live;
        readonly Font buttonFont;
        readonly float scale;
        public Observatory(Func<Scene> current,Func<bool> isPaused,Action toggle,Action<int,bool> start)
        {
            world=current;paused=isPaused;play=start;
            Text="三体星轨   ·   天象观测台";Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            BackColor=Night;DoubleBuffered=true;AutoScaleMode=AutoScaleMode.None;
            FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;StartPosition=FormStartPosition.Manual;
            var area=Screen.PrimaryScreen.WorkingArea;
            using(Graphics g=CreateGraphics())scale=Math.Min(Math.Min((area.Height-65)/750f,(area.Width-30)/510f),Math.Max(1,g.DpiX/96f));
            buttonFont=new Font("Microsoft YaHei UI",13.5f*scale,FontStyle.Regular,GraphicsUnit.Pixel);
            ClientSize=new Size(Scaled(510),Scaled(750));
            Location=new Point(Math.Max(area.Left,area.Right-Width-20),area.Top+(area.Height-Height)/2);
            for(int i=0;i<samples.Length;i++){
                int n=i;
                samples[i]=Btn(19+i%5*95,594+(i/5)*40,90,34,ExampleOrbit.All[i].Title,()=>play(n,false));
            }
            pause=Btn(19,692,129,38,"暂停",toggle);
            live=Btn(156,692,152,38,"回到实况",()=>play(-1,false));
            tour=Btn(316,692,174,38,"轮播全部天象",()=>{
                var sc=world();
                if(sc!=null&&sc.Tour)play(-1,false);else play(0,true);
            });
            timer.Interval=40;
            int cycle=0;
            timer.Tick+=delegate{
                if(!Visible||WindowState==FormWindowState.Minimized)return;
                if(++cycle%4==0)UpdatePanel();
                else if(!paused())Invalidate(new Rectangle(0,Scaled(286),ClientSize.Width,Scaled(100)));
            };timer.Start();
            UpdatePanel();
        }
        int Scaled(int v){return (int)Math.Round(v*scale);}
        Button Btn(int x,int y,int w,int h,string label,Action fn)
        {
            var b=new Button{Bounds=new Rectangle(Scaled(x),Scaled(y),Scaled(w),Scaled(h)),Font=buttonFont,
                BackColor=Edge,ForeColor=Ink,FlatStyle=FlatStyle.Flat,Text=label,Cursor=Cursors.Hand,Padding=Padding.Empty};
            b.FlatAppearance.BorderSize=0;b.Click+=delegate{fn();UpdatePanel();};Controls.Add(b);return b;
        }
        internal void UpdatePanel(){
            var s=world();if(s==null){Invalidate();return;}
            pause.Text=paused()?"继续演算":"暂停演算";
            tour.Text=s.Tour?"停止轮播":"轮播全部天象";
            tour.BackColor=Color.FromArgb(34,94,132);
            live.Enabled=s.Example>=0;
            for(int i=0;i<samples.Length;i++)samples[i].BackColor=s.Example==i?Color.FromArgb(29,106,142):Color.FromArgb(32,47,68);
            Invalidate();
        }
        static void TextAt(Graphics g,string text,float x,float y,float size,Color c,bool right=false){
            using(var brush=new SolidBrush(c))
            using(var font=new Font("Microsoft YaHei UI",size,FontStyle.Regular,GraphicsUnit.Pixel))
            using(var fmt=new StringFormat{Alignment=right?StringAlignment.Far:StringAlignment.Near,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap})
                g.DrawString(text,font,brush,x,y,fmt);
        }
        static void SkyMap(Graphics g,Universe u,Pen line,Options opt){
            const float x=116,y=170,r=78;
            using(var grad=new LinearGradientBrush(new Point(0,91),new Point(0,250),Color.FromArgb(15,30,55),Color.FromArgb(29,57,84)))
                g.FillEllipse(grad,x-r,y-r,r*2,r*2);
            for(int i=1;i<4;i++){
                float d=i*r/3;g.DrawEllipse(line,x-d,y-d,2*d,2*d);
            }
            g.DrawLine(line,x-r,y,x+r,y);g.DrawLine(line,x,y-r,x,y+r);
            TextAt(g,"北",x-7,y-r-12,12,Muted);TextAt(g,"南",x-7,y+r+12,12,Muted);
            TextAt(g,"西",x-r-18,y,12,Muted);TextAt(g,"东",x+r+5,y,12,Muted);
            var used=new PointF[3];
            for(int i=0;i<3;i++){
                double dist=(90-Math.Max(u.Altitude[i],0))*r/90;
                float px=x+(float)(dist*Math.Sin(u.Azimuth[i])),py=y-(float)(dist*Math.Cos(u.Azimuth[i]));
                Color c=opt.LabelColor(i,Hues[i]);float size=u.Distant[i]?2.2f:5.1f;
                if(u.Altitude[i]<=0){
                    using(var ring=new Pen(Color.FromArgb(130,c),1.35f))g.DrawEllipse(ring,px-3,py-3,6,6);
                    continue;
                }
                for(int h=1;h<=5;h++)using(var brush=new SolidBrush(Color.FromArgb(h==1?255:24,c))){
                    float b=size*(1+.52f*(h-1));g.FillEllipse(brush,px-b,py-b,b*2,b*2);
                }
                bool near=false;
                for(int j=0;j<i;j++)if(Math.Abs(px-used[j].X)<19&&Math.Abs(py-used[j].Y)<16)near=true;
                used[i]=new PointF(px,py);
                if(!u.Aligned&&!near)TextAt(g,Universe.Stars[i].ToString(),px+6,py-6,13,c);
            }
        }
        static void Fragments(Graphics g,Breakup split,Pen line)
        {
            V axis=new V(1,0),cross=new V(0,1);
            V mid=split.Centre;
            double range=split.Model.R;
            for(int i=3;i<Breakup.N;i++)range=Math.Max(range,(split.P[i]-mid).Length);
            g.DrawEllipse(line,38,91,156,156);g.DrawEllipse(line,77,130,78,78);
            g.DrawLine(line,38,169,194,169);g.DrawLine(line,116,91,116,247);
            for(int j=Breakup.N-1;j>=3;j--){
                V r=split.P[j]-mid;
                float x=116+(float)(V.Dot(r,axis)*72/range),y=169+(float)(V.Dot(r,cross)*72/range);
                using(var brush=new SolidBrush(Color.FromArgb(158,255,184,104)))g.FillEllipse(brush,x-1.35f,y-1.35f,2.7f,2.7f);
            }
            TextAt(g,"质心参考系  ·  XY 投影",52,262,13,Gold);
        }
        protected override void OnPaint(PaintEventArgs e){
            Graphics g=e.Graphics;g.ScaleTransform(scale,scale);g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            Scene scene=world();
            if(scene==null){TextAt(g,"正在连接星系…",20,35,16,Muted);return;}
            Universe u=scene.U;
            if(e.ClipRectangle.Top>=Scaled(284)&&e.ClipRectangle.Bottom<=Scaled(389)){
                Readings(g,u,scene.O.GroupYears);return;
            }
            string mode=scene.Example<0?"实况   ·   "+u.Counts.SystemLabel(false):(scene.Tour?"轮播":"演示")+" · "+ExampleOrbit.Get(scene.Example).Title;
            TextAt(g,mode,19,25,16,Cyan);TextAt(g,"种子 "+u.Seed+"    /    "+u.DisplayTime(false,scene.O.GroupYears),490,25,14,Muted,true);
            TextAt(g,u.Era+"   ·   "+(u.F.Cloud!=null?u.Status:u.HostText),19,56,21,Ink);
            TextAt(g,u.F.Cloud!=null?"束缚团 "+u.F.Cloud.Bound.ToString("P1"):u.SkyText,490,56,16,u.Triple||u.Aligned||u.StillMask>0||u.Shattered?Gold:Cyan,true);
            using(var line=new Pen(Edge,1)){
                if(scene.Split!=null)Fragments(g,scene.Split,line);else SkyMap(g,u,line,scene.O);
                TextAt(g,u.Shattered?"解体前":"观测站",242,95,15,Ink);
                TextAt(g,"高度角",369,95,13,Muted,true);TextAt(g,"距离",423,95,13,Muted,true);TextAt(g,"视直径",490,95,13,Muted,true);
                for(int i=0;i<3;i++){
                    int y=126+28*i;
                    TextAt(g,Universe.Stars[i]+"  "+(u.Distant[i]?"飞星":"太阳"),242,y,14,scene.O.LabelColor(i,Hues[i]));
                    TextAt(g,u.Altitude[i].ToString("+0.0;-0.0;0")+"°",369,y,14,Ink,true);
                    TextAt(g,u.Range[i].ToString("0.00"),423,y,14,Ink,true);
                    TextAt(g,u.Apparent[i].ToString("0.0")+"°",490,y,14,Ink,true);
                }
                TextAt(g,"最大夹角   "+u.Spread.ToString("0.0")+"°",242,217,14,Muted);
                TextAt(g,"潮汐比   "+u.Tide.ToString("0.000"),490,217,14,u.Tide>.2?Gold:Muted,true);
                TextAt(g,u.Shattered?"右侧为地表观测结束时的读数":"圆心为天顶，空心点表示地平线以下",242,245,13,Muted);
                g.DrawLine(line,20,281,490,281);
                Readings(g,u,scene.O.GroupYears);
                g.DrawLine(line,20,391,490,391);
                TextAt(g,"观测记录",19,413,15,Cyan);
                var counts=u.Counts.Current;
                TextAt(g,"捕获 "+counts[EventCounts.CAPTURE]+" 次    换星 "+counts[EventCounts.TRANSFER]+" 次    恒纪元 "+counts[EventCounts.STABLE]+" 次",490,413,13,Muted,true);
                int row=0;
                string[] log=u.Log.ToArray();
                for(int i=log.Length-1;i>=0&&row<5;i--,row++)TextAt(g,log[i],19,441+row*23,14,row==0?Ink:Muted);
                g.DrawLine(line,20,551,490,551);
                TextAt(g,"天象演示",19,572,15,Cyan);
                TextAt(g,scene.Tour?"连续轮播中，每段 14 秒":"单段 14 秒，结束后恢复原星系",490,572,13,Muted,true);
            }
        }
        static readonly string[] labels={"全球均温","站点温度","大气留存","含水量"};
        void Readings(Graphics g,Universe u,bool grouped){
            u.SampleTemperatures(DateTime.Now.Ticks,paused());
            TextAt(g,"第 "+u.Civilization+" 号文明   ·   "+u.State,19,306,17,Ink);
            TextAt(g,u.Dead?"毁于"+u.DeathCause:u.Level+"阶段    "+u.DisplayAge(grouped),490,306,15,u.Dead?Gold:Cyan,true);
            string[] values={Universe.TemperatureText(u.DisplayTemperature),Universe.TemperatureText(u.DisplayLocal),u.Air.ToString("P0"),u.Water.ToString("P0")};
            for(int i=0;i<4;i++){
                TextAt(g,labels[i],19+124*i,338,13,Muted);TextAt(g,u.Shattered?"—":values[i],19+124*i,365,17,Ink);
            }
        }
        protected override void Dispose(bool disposing){
            if(disposing){timer.Dispose();buttonFont.Dispose();}
            base.Dispose(disposing);
        }
    }
}
