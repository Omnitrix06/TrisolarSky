using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Trisolar
{
    sealed class RangeControl:Control
    {
        readonly int lo,hi;
        int value;
        public Color Accent;
        public event Action<int> Edited;
        public int Value{get{return value;} set{this.value=Math.Min(hi,Math.Max(lo,value));Invalidate();}}
        public RangeControl(int min,int max)
        {
            lo=min;hi=max; TabStop=true;Cursor=Cursors.Hand;
            SetStyle(ControlStyles.Selectable|ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
        }
        void UpdateAt(int x){Edit(lo+(int)Math.Round((hi-lo)*(x-9.0)/Math.Max(1,Width-18)));}
        internal void Edit(int next){int old=value;Value=next;if(value!=old && Edited!=null)Edited(value);}
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);if(e.Button==MouseButtons.Left){Focus();Capture=true;UpdateAt(e.X);}
        }
        protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);if(Capture&&e.Button==MouseButtons.Left)UpdateAt(e.X);}
        protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);Capture=false;}
        protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
        protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
        protected override bool IsInputKey(Keys k){return k==Keys.Left || k==Keys.Right || k==Keys.Home || k==Keys.End || base.IsInputKey(k);}
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if(e.KeyCode==Keys.Left||e.KeyCode==Keys.Right)Edit(value+(e.KeyCode==Keys.Left?-1:1));
            else if(e.KeyCode==Keys.Home)Edit(lo);else if(e.KeyCode==Keys.End)Edit(hi);
            else {base.OnKeyDown(e);return;}
            e.Handled=true;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            float y=Height/2f,x=9+(value-lo)*(Width-18f)/(hi-lo);
            using(var pen=new Pen(Color.FromArgb(61,75,94),4)){
                pen.StartCap=pen.EndCap=LineCap.Round;
                g.DrawLine(pen,9,y,Width-9,y);
                pen.Color=Accent;g.DrawLine(pen,9,y,x,y);
                if(Focused){pen.Width=1;g.DrawEllipse(pen,x-8,y-8,16,16);}
            }
            using(var dot=new SolidBrush(Accent))g.FillEllipse(dot,x-5.75f,y-5.75f,11.5f,11.5f);
        }
    }

    sealed class TrailPreview:Control
    {
        public TailStyle Style;
        public Color Hue,Star;
        public TrailPreview(){DoubleBuffered=true;BackColor=Color.FromArgb(8,14,24);}
        protected override void OnPaint(PaintEventArgs e){
            if(Style==null)return;
            Graphics g=e.Graphics;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            float s=Width/408f;g.ScaleTransform(s,Height/92f);
            Random random=new Random(349);
            for(int i=0;i<123;i++){
                using(var b=new SolidBrush(Color.FromArgb(random.Next(15,100),194,224,249)))
                    g.FillEllipse(b,random.Next(408),random.Next(92),1.4f,1.4f);
            }
            float span=30+325*(float)Math.Sqrt(Style.Seconds/90.0);
            PointF prev=new PointF();
            using(var p=new Pen(Color.White)){
                p.StartCap=p.EndCap=LineCap.Round;
                if(Style.Visible)for(int i=0;i<=180;i++){
                    double t=i/180.0;
                    float x=(float)(374-span*(1-t));
                    var point=new PointF(x,(float)(46+19*Math.Sin((374-x)*.029)));
                    if(i>0){
                        double a=Style.Intensity(t);
                        p.Width=(float)((.8+2.0*t)*Style.Width/100);
                        p.Color=Color.FromArgb((int)Math.Min(255,215*a),Hue);g.DrawLine(p,prev,point);
                    }
                    prev=point;
                }
            }
            for(int d=26;d>3;--d)using(var halo=new SolidBrush(Color.FromArgb((int)(37*Math.Exp(-d*.09)),Star)))g.FillEllipse(halo,374-d,46-d,2*d,2*d);
            g.FillEllipse(Brushes.White,369,41,10,10);
        }
    }

    sealed class TrailEditor:Form
    {
        static readonly Color baseColor=Color.FromArgb(22,30,43),button=Color.FromArgb(35,47,65),subtle=Color.FromArgb(170,191,212);
        readonly Options opt;
        readonly Action change;
        readonly Func<double> available;
        internal int Index=3;
        internal Button[] tabs=new Button[4];
        internal RangeControl[] sliders=new RangeControl[4];
        readonly Label[] numbers=new Label[4];
        readonly CheckBox enabled;
        readonly Button hue;
        readonly Label status;
        readonly TrailPreview preview;
        readonly Timer refresh=new Timer();
        internal void RefreshLive(bool on){refresh.Enabled=on;}
        readonly Font body=new Font("Microsoft YaHei UI",10f),small=new Font("Microsoft YaHei UI",9f);
        TailStyle Current{get{return opt.Tails[Index];}}
        bool busy;
        Label Caption(string label,int x,int y,int w,int h,ContentAlignment alignment=ContentAlignment.MiddleLeft)
        {
            var l=new Label{Text=label,Bounds=new Rectangle(x,y,w,h),TextAlign=alignment};
            Controls.Add(l);return l;
        }
        Button Btn(string text,int x,int y,int w,Action handler){
            var b=new Button{Text=text,Bounds=new Rectangle(x,y,w,34),FlatStyle=FlatStyle.Flat,BackColor=button,Cursor=Cursors.Hand};
            b.FlatAppearance.BorderSize=0;b.Click+=delegate{handler();};Controls.Add(b);return b;
        }
        internal TrailEditor(Options o,Action notify,Func<double> history)
        {
            opt=o;opt.InitTails();change=notify;available=history;
            Text="三体星轨   ·   星球尾迹";Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Font=body;ForeColor=Color.FromArgb(231,240,251);BackColor=baseColor;
            AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);
            FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=true;StartPosition=FormStartPosition.Manual;
            ClientSize=new Size(452,508);
            string[] names={"恒星  α","恒星  β","恒星  γ","行星"};
            for(int j=0;j<4;j++){
                int n=j; tabs[j]=Btn(names[j],22+104*j,20,96,()=>{Index=n;LoadValues();});
            }
            preview=new TrailPreview{Bounds=new Rectangle(22,68,408,92)};
            Controls.Add(preview);
            enabled=new CheckBox{Text="显示尾迹",Bounds=new Rectangle(22,173,128,31),Cursor=Cursors.Hand};Controls.Add(enabled);
            enabled.CheckedChanged+=delegate{if(!busy){Current.Visible=enabled.Checked;UpdateView(true);}};
            hue=Btn("选择颜色…",212,172,120,ChooseColor);
            var restore=Btn("原色",341,172,89,()=>{Current.Rgb=-1;UpdateView(true);});restore.ForeColor=subtle;
            var labels=new[]{"时长","粗细","亮度","渐隐强度"};
            var min=new[]{1,25,10,15};var max=new[]{90,400,200,300};
            for(int j=0;j<4;j++){
                int n=j,y=219+40*j;
                Caption(labels[j],22,y,85,30);
                var r=sliders[j]=new RangeControl(min[j],max[j]){Bounds=new Rectangle(108,y,247,30),AccessibleName=labels[j]};
                r.Edited+=v=>Edit(n,v);Controls.Add(r);
                numbers[j]=Caption("",358,y,72,30,ContentAlignment.MiddleRight);
            }
            status=Caption("",22,381,411,52);status.Font=small;status.ForeColor=subtle;
            Btn("恢复本星默认",22,452,124,()=>{opt.Tails[Index]=new TailStyle();LoadValues();change();});
            Btn("同步至全部天体",155,452,145,SyncAll);
            var close=Btn("完成",316,452,114,Close);close.BackColor=Color.FromArgb(42,96,155);
            AcceptButton=close;CancelButton=close;
            LoadValues();
            refresh.Interval=400;refresh.Tick+=delegate{UpdateStatus();};refresh.Start();
        }
        protected override void OnLoad(EventArgs e){
            base.OnLoad(e);
            Rectangle r=Screen.PrimaryScreen.WorkingArea;
            Location=new Point(Math.Max(r.Left,r.Right-Width-28),Math.Max(r.Top,r.Top+(r.Height-Height)/2));
        }
        void ChooseColor(){
            using(var dialog=new ColorDialog{FullOpen=true,Color=preview.Hue}){
                if(dialog.ShowDialog(this)==DialogResult.OK){Current.Rgb=dialog.Color.ToArgb()&0xffffff;Current.Visible=true;LoadValues();change();}
            }
        }
        internal void SyncAll(){
            TailStyle active=Current;
            for(int j=0;j<4;++j){
                int old=opt.Tails[j].Rgb;opt.Tails[j]=active.Copy();opt.Tails[j].Rgb=old;
            }
            change();UpdateView(false);
        }
        internal void Reload(){LoadValues();}
        void LoadValues(){
            TailStyle t=Current;
            busy=true;enabled.Checked=t.Visible;busy=false;
            sliders[0].Value=t.Seconds;sliders[1].Value=t.Width;sliders[2].Value=t.Brightness;sliders[3].Value=t.Fade;
            UpdateView(false);
        }
        void Edit(int which,int value){
            if(which==0)Current.Seconds=value;
            if(which==1)Current.Width=value;
            if(which==2)Current.Brightness=value;
            if(which==3)Current.Fade=value;
            Current.Visible=true;busy=true;enabled.Checked=true;busy=false;
            UpdateView(true);
        }
        void UpdateStatus(){
            double actual=available();
            string line=!Current.Visible?"此天体的尾迹已关闭。":actual+.05<Current.Seconds
                ?"已有 "+actual.ToString("0.0")+" 秒轨迹，继续演算会逐渐补足。"
                :"时长按 1 倍速计算，上方曲线为样式预览。";
            if(Current.Rgb==0&&Current.Visible)line="黑色在发光轨迹上不可见，请选择亮色或恢复原色。";
            if(Current.Visible&&!(Index==3?opt.Planet:opt.Suns))
                line="请在控制中心的「桌面元素」中开启"+(Index==3?"蓝色行星":"三颗恒星")+"。";
            status.Text=line+Environment.NewLine+"调整后即时保存。同步时保留各天体原有的颜色。";
        }
        void UpdateView(bool modified){
            for(int i=0;i<4;i++){
                tabs[i].BackColor=i==Index?Color.FromArgb(55,76,103):button;
                tabs[i].ForeColor=ControlPaint.Light(opt.BodyColor(i),.48f);
                numbers[i].Text=sliders[i].Value+(i==0?" 秒":" %");
                sliders[i].Accent=ControlPaint.Light(opt.BodyColor(Index),.4f);sliders[i].Invalidate();
            }
            preview.Style=Current;preview.Star=opt.BodyColor(Index);
            preview.Hue=Current.Rgb<0?preview.Star:Color.FromArgb(unchecked((int)0xff000000)|Current.Rgb);
            hue.ForeColor=ControlPaint.Light(preview.Hue,.42f);hue.Text="●  尾迹颜色…";
            preview.Invalidate();UpdateStatus();
            if(modified)change();
        }
        protected override void Dispose(bool disposing){
            if(disposing){refresh.Dispose();body.Dispose();small.Dispose();}
            base.Dispose(disposing);
        }
    }
}
