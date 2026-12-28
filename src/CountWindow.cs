using System;
using System.Drawing;
using System.Windows.Forms;

namespace Trisolar
{
    sealed class CountWindow:Form
    {
        static readonly Color Ink=Color.FromArgb(232,240,251),Soft=Color.FromArgb(154,177,201),
            Dim=Color.FromArgb(102,126,151),Accent=Color.FromArgb(119,222,233);
        static readonly Color[] Tints={Accent,Color.FromArgb(157,183,255),Color.FromArgb(255,198,132),Color.FromArgb(157,224,163)};
        readonly Func<Scene> world;
        readonly Func<bool> paused;
        readonly Timer timer=new Timer{Interval=400};
        internal void RefreshLive(bool on){timer.Enabled=on;Invalidate();}
        readonly float scale;
        readonly Font heading,caption;
        int S(int v){return (int)Math.Round(scale*v);}
        Rectangle Box(int x,int y,int w,int h){return new Rectangle(S(x),S(y),S(w),S(h));}

        public CountWindow(Func<Scene> source,Func<bool> stopped){
            world=source;paused=stopped;
            Text="三体星轨   ·   现象统计";Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            AutoScaleMode=AutoScaleMode.None;FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
            StartPosition=FormStartPosition.CenterScreen;DoubleBuffered=true;BackColor=Color.FromArgb(12,18,29);
            var area=Screen.PrimaryScreen.WorkingArea;
            using(var g=CreateGraphics())scale=Math.Min(Math.Min((area.Height-65)/568f,(area.Width-24)/1256f),Math.Max(1,g.DpiX/96));
            ClientSize=new Size(S(1256),S(568));
            Font=new Font("Microsoft YaHei UI",15*scale,FontStyle.Regular,GraphicsUnit.Pixel);
            heading=new Font(Font.FontFamily,18*scale,FontStyle.Bold,GraphicsUnit.Pixel);
            caption=new Font(Font.FontFamily,13*scale,FontStyle.Regular,GraphicsUnit.Pixel);
            var clear=new Button{Text="清零统计",FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,
                Bounds=Box(1124,22,110,36),ForeColor=Ink,BackColor=Color.FromArgb(32,49,69)};
            clear.FlatAppearance.BorderSize=0;
            clear.Click+=delegate{
                if(MessageBox.Show(this,"清空本星系和累计的全部次数？演算会继续。","清零统计",
                    MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                var scene=world();
                if(scene!=null)scene.Live.Counts.Clear();
                Invalidate();
            };
            Controls.Add(clear);
            timer.Tick+=delegate{if(WindowState!=FormWindowState.Minimized)Invalidate();};
            timer.Start();
        }
        void Write(Graphics g,string text,int x,int y,int w,int h,Font f,Color color,bool right=false){
            TextRenderer.DrawText(g,text,f,Box(x,y,w,h),color,TextFormatFlags.NoPadding|TextFormatFlags.VerticalCenter|
                TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|(right?TextFormatFlags.Right:TextFormatFlags.Left));
        }
        protected override void OnPaint(PaintEventArgs e){
            base.OnPaint(e);
            Scene scene=world();if(scene==null)return;
            var u=scene.Live;var counts=u.Counts;var g=e.Graphics;
            bool en=scene.O.English;
            int seen=0;
            foreach(long n in counts.Total)if(n>0)seen++;
            string status=scene.Example>=0?"演示中 · 实况暂停":paused()?"实况暂停":"桌面实况";
            Write(g,en?"Statistics":"现象统计",22,13,130,32,heading,Ink);
            Write(g,(en?"Live":status)+"    /    "+u.Counts.SystemLabel(en)+"    /    "+
                (en?u.DisplayTime(true,scene.O.GroupYears)+"    /    CIV "+u.Civilization:u.DisplayTime(false,scene.O.GroupYears)+"    /    第 "+u.Civilization+" 号文明")+
                (en?"    /    Seed ":"    /    种子 ")+u.Seed,22,43,800,26,caption,Soft);
            Write(g,(en?"Observed   ":"本次已观测   ")+seen+" / "+counts.Total.Length+(en?"":" 项"),856,20,244,40,Font,Accent,true);
            using(var panel=new SolidBrush(Color.FromArgb(20,31,47)))
            using(var stripe=new SolidBrush(Color.FromArgb(24,37,54)))
            for(int group=0;group<4;group++){
                int x=22+group*306;
                g.FillRectangle(panel,Box(x,83,294,408));
                using(var line=new SolidBrush(Tints[group]))g.FillRectangle(line,Box(x,83,294,2));
                Write(g,en?Terms.UI(EventCounts.Groups[group]):EventCounts.Groups[group],x+14,86,117,46,heading,Tints[group]);
                Write(g,en?"System":"本星系",x+128,87,63,45,caption,Soft,true);
                Write(g,scene.O.ResumeEvolution?(en?"Total":"累计"):(en?"Session":"本次运行"),x+199,87,80,45,caption,Soft,true);
                for(int row=0;row<10;row++){
                    int i=group*10+row,y=132+row*35;
                    if(row%2==0)g.FillRectangle(stripe,Box(x,y,294,35));
                    long now=counts.Current[i],all=counts.Total[i];
                    Write(g,en?Terms.UI(EventCounts.Names[i]):EventCounts.Names[i],x+14,y,116,35,en?caption:Font,all>0?Ink:Soft);
                    Write(g,now.ToString(),x+125,y,66,35,Font,now>0?Ink:Dim,true);
                    Write(g,all.ToString(),x+198,y,81,35,Font,all>0?Tints[group]:Dim,true);
                }
            }
            Write(g,en?"One count per event. Previews are excluded. Session totals span all systems.":"同一现象持续期间只计一次。换星系后保留本次累计，演示与轮播不计入。",22,504,760,24,caption,Soft);
            Write(g,scene.O.ResumeEvolution?(en?"Counts resume with the live system. Reset leaves the orbit unchanged.":"已开启退出续演，累计次数随实况保存。清零不影响演算。"):(en?"Reset clears counts only. Session data is discarded on exit.":"近掠按最大束缚团的质量分类，生态与文明分别计数。清零不影响演算，退出程序后统计自动清空。"),22,529,900,24,caption,Soft);
        }
        protected override void Dispose(bool disposing){
            if(disposing){timer.Dispose();heading.Dispose();caption.Dispose();Font.Dispose();}
            base.Dispose(disposing);
        }
    }
}
