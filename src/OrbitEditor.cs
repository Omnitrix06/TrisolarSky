using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;
namespace Trisolar {
    sealed class OrbitEditor:Form {
        static readonly Color Ink=Color.FromArgb(230,241,251),Soft=Color.FromArgb(160,184,207),
            PanelColor=Color.FromArgb(24,40,59),Accent=Color.FromArgb(115,228,222),Selected=Color.FromArgb(37,74,94);
        readonly Button[] planes=new Button[3],bodies=new Button[4];
        readonly TextBox[] fields=new TextBox[7];
        readonly Label mass,detail,notice;
        readonly Button save,preview;
        readonly Timer timer=new Timer{Interval=30};
        readonly Options settings;
        readonly string original;
        readonly View view;
        readonly string[] names;
        readonly float scale;
        readonly Font title;
        SeedSpace draft;
        OrbitTrial trial;
        bool filling,valid;
        internal string Result {get;private set;}
        string L(string cn,string en){return settings.English?en:cn;}
        int S(int n){return (int)Math.Round(n*scale);}
        Rectangle Box(int x,int y,int w,int h){return new Rectangle(S(x),S(y),S(w),S(h));}
        Label Caption(string text,int x,int y,int w,int h,bool big=false){
            var l=new Label{Text=text,Bounds=Box(x,y,w,h),TextAlign=ContentAlignment.MiddleLeft,
                Font=big?title:Font,UseMnemonic=false,ForeColor=big?Ink:Soft};
            Controls.Add(l);return l;
        }
        Button Btn(string text,int x,int y,int w,Action action){
            var b=new Button{Text=text,Bounds=Box(x,y,w,35),BackColor=PanelColor,ForeColor=Ink,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand};
            b.FlatAppearance.BorderSize=0;b.Click+=delegate{action();};Controls.Add(b);return b;
        }
        void Field(int k,string text,int x,int y,int w){
            Caption(text,x,y,w,22);
            var t=fields[k]=new TextBox{Bounds=Box(x,y+24,w,30),Font=Font,BackColor=PanelColor,ForeColor=Ink,
                TextAlign=HorizontalAlignment.Center,BorderStyle=BorderStyle.FixedSingle,MaxLength=32};
            t.TextChanged+=delegate{if(!filling)Edit(k);};
            t.Enter+=delegate{t.SelectAll();};Controls.Add(t);
        }
        internal OrbitEditor(string text,Options o){
            settings=o;original=text;draft=new SeedSpace(text);
            names=new[]{"α","β","γ",L("行星","Planet")};
            Text=L("三体星轨   /   三维摆放","Trisolar Sky   /   3D initial conditions");
            AutoScaleMode=AutoScaleMode.None;FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;
            StartPosition=FormStartPosition.CenterParent;BackColor=Color.FromArgb(12,20,32);
            var a=Screen.PrimaryScreen.WorkingArea;
            using(var g=CreateGraphics())scale=Math.Min(Math.Min((a.Height-60)/660f,(a.Width-30)/1050f),Math.Max(1,g.DpiX/96));
            ClientSize=new Size(S(1050),S(660));Font=new Font("Microsoft YaHei UI",14*scale,GraphicsUnit.Pixel);
            title=new Font(Font.FontFamily,18*scale,FontStyle.Bold,GraphicsUnit.Pixel);
            Caption(L("三维摆放","3D placement"),22,14,172,36,true);
            Caption(L("拖动平面","Move in"),210,14,78,36);
            for(int i=0;i<3;i++){
                int n=i;planes[i]=Btn(SeedSpace.Planes[i],290+65*i,15,59,()=>{draft.Plane=n;RefreshView();});
            }
            Btn(L("正视","Face on"),497,15,84,()=>{draft.Yaw=0;draft.Pitch=Math.PI/2;view.Invalidate();});
            Btn(L("全景","Fit"),588,15,84,()=>{
                draft.Fit();
                if(trial!=null)for(int i=0;i<4;i++)for(int j=0;j<trial.Count;j++)
                    draft.Span=Math.Max(draft.Span,1.12*(trial.Path[i,j]-draft.Center).Length);
                view.Invalidate();
            });
            view=new View(this){Bounds=Box(22,64,650,439)};Controls.Add(view);
            Caption(L("拖动天体移动  ·  拖动空白旋转  ·  滚轮缩放  ·  箭头表示初速度方向","Drag bodies to move, empty space to orbit, wheel to zoom. Arrows show initial velocity."),22,507,660,31);
            notice=Caption("",22,541,659,44);
            Caption(L("选择天体","Select body"),700,14,310,36,true);
            for(int i=0;i<4;i++){int n=i;bodies[i]=Btn(names[i],700+83*i,64,78,()=>Choose(n));}
            mass=Caption("",700,119,170,31);Field(0,"",878,99,150);
            Caption(L("位置    /    AU","Position    /    AU"),700,170,317,28,true);
            Caption(L("初速度    /    km/s","Initial velocity    /    km/s"),700,269,330,28,true);
            for(int i=0;i<3;i++){
                Field(i+1,"XYZ"[i].ToString(),700+i*111,202,105);
                Field(i+4,"V"+"xyz"[i],700+i*111,302,105);
            }
            detail=Caption("",700,362,330,61);
            Caption(L("只移动位置会保留原速度。应用时按质心重新对齐，天体之间的相对位置和速度保持不变。",
                "Moving a body keeps its velocity. Recentring preserves relative positions and velocities."),700,425,329,71);
            Btn(L("恢复初值","Reset draft"),700,507,154,()=>LoadDraft(new SeedSpace(original)));
            Btn(L("主星更替示例","Host change"),861,507,167,()=>LoadDraft(SeedSpace.Exchange()));
            preview=Btn("",700,551,328,TryOrbit);preview.ForeColor=Accent;
            Caption(L("这里只编辑草稿。返回实验室后点击「应用设置」才会重开当前组合。","Draft only. Apply in Orbit Lab to restart the current combination."),22,599,631,45);
            CancelButton=Btn(L("取消","Cancel"),700,602,110,Close);
            save=Btn(L("填回实验室","Use in Orbit Lab"),818,602,210,()=>{
                if(!valid)return;Result=draft.Text();DialogResult=DialogResult.OK;
            });
            save.BackColor=Accent;save.ForeColor=BackColor;
            timer.Tick+=delegate{AdvancePreview();};
            Fill();Changed();
        }
        void Choose(int n){if(InputValid()){draft.Selected=n;Fill();RefreshView();}}
        void LoadDraft(SeedSpace value){draft=value;Fill();Changed();}
        void Fill(){
            filling=true;
            for(int i=0;i<7;i++){
                fields[i].ForeColor=Ink;
                fields[i].Text=draft.Row[7*draft.Selected+i].ToString("G8",CultureInfo.InvariantCulture);
            }
            filling=false;
        }
        bool InputValid(){foreach(var f in fields)if(f.ForeColor!=Ink)return false;return true;}
        void Edit(int k){
            var t=fields[k];double v;
            bool ok=double.TryParse(t.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out v)
                &&Math.Abs(v)<=500&&(k!=0||v>=.08&&v<=10);
            t.ForeColor=ok?Ink:Color.Salmon;
            if(ok)draft.Row[7*draft.Selected+k]=v;
            Changed();
        }
        void RefreshView(){
            for(int i=0;i<3;i++)planes[i].BackColor=draft.Plane==i?Selected:PanelColor;
            for(int i=0;i<4;i++){
                bodies[i].BackColor=draft.Selected==i?Selected:PanelColor;
                bodies[i].ForeColor=draft.Selected==i?Accent:Ink;
            }
            mass.Text=draft.Selected==3?L("质量  /  地球质量","Mass  /  Earth"):L("质量  /  太阳质量","Mass  /  Sun");
            int near;double d=draft.Nearest(out near);
            var velocity=draft.Vector(draft.Selected,4);
            detail.Text=L("初速度大小   ","Initial speed   ")+velocity.Length.ToString("F3")+" km/s\n"+
                L("最近天体   ","Nearest   ")+names[near]+"    ·    "+d.ToString("G6")+" AU\n"+
                L("相对 ","Relative to ")+names[near]+L(" 的速度   ","   ")+(velocity-draft.Vector(near,4)).Length.ToString("F3")+" km/s";
            view.Invalidate();
        }
        void Changed(){
            timer.Stop();trial=null;
            bool ok=InputValid();
            valid=ok&&Elements.Read(draft.Text(),new Flight());
            save.Enabled=preview.Enabled=valid;
            notice.ForeColor=valid?Soft:Color.Salmon;
            notice.Text=!ok?L("质量范围 0.08 至 10，位置和速度各分量范围 −500 至 500。","Mass 0.08 to 10. Each coordinate and velocity component must be within ±500."):
                !valid?L("天体实体发生重叠，请把它们分开。","Bodies overlap. Increase the distance."):
                L("试算会绘制四颗天体的轨迹，并在首次近掠或终局时停止。","Preview all four paths up to the first close encounter or end of this system.");
            preview.Text=L("试算 12 年","Preview 12 years");RefreshView();
        }
        void TryOrbit(){
            if(trial!=null){Changed();return;}
            if(!valid)return;
            trial=new OrbitTrial(draft,settings);timer.Start();preview.Text=L("清除试算","Clear preview");AdvancePreview();
        }
        void AdvancePreview(){
            var t=trial;if(t==null)return;
            int start=Environment.TickCount;
            for(int i=0;i<16&&!t.Done&&Environment.TickCount-start<6;i++)t.Step();
            if(t.Done)timer.Stop();
            var u=t.Run;
            string state=u.F.Active?L("进入近掠","Close encounter"):u.Escape||!settings.ContinueAfterDeath&&u.Dead?L("本轮终局","End of run"):
                settings.English?(u.Host<0?"Unbound":"Host "+Universe.Stars[u.Host]):u.HostText;
            notice.ForeColor=Accent;
            notice.Text=L("轨迹试算    ","Preview    ")+u.Years.ToString("F2")+L(" 年    ·    "," yr    ·    ")+state+
               (t.Transfer!=""?L("    ·    首次更替  ","    ·    Transfer  ")+t.Transfer+L(" 年"," yr"):"");
            view.Invalidate();
        }
        protected override void Dispose(bool disposing){
            if(disposing){timer.Dispose();if(title!=null)title.Dispose();Font.Dispose();}
            base.Dispose(disposing);
        }
        sealed class View:Control {
            readonly OrbitEditor ui;
            readonly Color[] palette={Color.FromArgb(255,202,115),Color.FromArgb(211,236,255),Color.FromArgb(255,140,97),Color.FromArgb(84,211,255)};
            SeedSpace D {get{return ui.draft;}}
            float Z {get{return (float)(Height*.5/D.Span);}}
            Point last;
            bool moving;
            internal View(OrbitEditor editor){
                ui=editor;DoubleBuffered=true;BackColor=Color.FromArgb(6,13,25);
                SetStyle(ControlStyles.ResizeRedraw|ControlStyles.Selectable,true);Cursor=Cursors.Cross;
            }
            PointF ScreenPoint(V p){
                var r=D.Project(p);return new PointF(Width*.5f+(float)r.X*Z,Height*.5f+(float)r.Y*Z);
            }
            protected override void OnMouseDown(MouseEventArgs e){
                if(e.Button!=MouseButtons.Left||!ui.InputValid()){Capture=false;return;}
                Focus();last=e.Location;moving=false;
                double best=20*ui.scale;
                int pick=-1;
                for(int j=0;j<4;j++){
                    int i=(D.Selected+j)%4;var p=ScreenPoint(D.Vector(i));
                    double d=Math.Sqrt(Math.Pow(p.X-e.X,2)+Math.Pow(p.Y-e.Y,2));
                    if(d<best){pick=i;best=d;}
                }
                if(pick>=0){ui.Choose(pick);moving=true;}
                Capture=true;
            }
            protected override void OnMouseUp(MouseEventArgs e){Capture=false;moving=false;}
            protected override void OnMouseMove(MouseEventArgs e){
                if(!Capture||e.Button!=MouseButtons.Left)return;
                int x=e.X-last.X,y=e.Y-last.Y;last=e.Location;
                if(moving){D.Move(x/Z,y/Z);ui.Fill();ui.Changed();}
                else{D.Rotate(x*.008/ui.scale,y*.008/ui.scale);Invalidate();}
            }
            protected override void OnMouseWheel(MouseEventArgs e){D.Zoom(Math.Pow(1.16,-e.Delta/120.0));Invalidate();}
            void Line(Graphics g,Pen pen,V a,V b){g.DrawLine(pen,ScreenPoint(a),ScreenPoint(b));}
            void Body(Graphics g,int i){
                V v=D.Vector(i);var p=ScreenPoint(v);float s=ui.scale,r=(i==3?6:10)*s;
                Color c=palette[i];bool selected=i==D.Selected;
                var tip=ScreenPoint(v+D.Vector(i,4).Unit*(D.Span*.24));
                if(Math.Abs(tip.X-p.X)+Math.Abs(tip.Y-p.Y)>4*s){
                    using(var pen=new Pen(Color.FromArgb(203,c),1.6f*s){EndCap=LineCap.ArrowAnchor})g.DrawLine(pen,p,tip);
                }
                using(var path=new GraphicsPath()){
                    path.AddEllipse(p.X-r*3,p.Y-r*3,6*r,6*r);
                    using(var glow=new PathGradientBrush(path){CenterColor=Color.FromArgb(150,c),SurroundColors=new[]{Color.Transparent}})g.FillPath(glow,path);
                }
                using(var fill=new LinearGradientBrush(new PointF(p.X-r,p.Y-r),new PointF(p.X+r,p.Y+r),Color.White,c)){
                    g.FillEllipse(fill,p.X-r,p.Y-r,r*2,r*2);
                }
                using(var pen=new Pen(selected?Accent:Color.FromArgb(90,c),1.3f*s)){
                    float rr=r+(selected?7:3)*s;g.DrawEllipse(pen,p.X-rr,p.Y-rr,rr*2,rr*2);
                }
                using(var ink=new SolidBrush(selected?Accent:Ink))
                    g.DrawString(ui.names[i],ui.title,ink,p.X+14*s,p.Y-31*s);
            }
            protected override void OnPaint(PaintEventArgs e){
                var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
                float s=ui.scale;
                using(var dust=new SolidBrush(Color.FromArgb(76,142,177,215))){
                    var rnd=new Random(102);for(int i=0;i<185;i++)g.FillEllipse(dust,rnd.Next(Width),rnd.Next(Height),s*1.5f,s*1.5f);
                }
                string axes=SeedSpace.Planes[D.Plane];
                double step=Math.Pow(10,Math.Floor(Math.Log10(D.Span*.27)));
                if(D.Span/step>15)step*=5;else if(D.Span/step>7)step*=2;
                double span=step*15;
                var v=D.Vector(D.Selected)-D.Center;
                double height=D.Plane==0?v.Z:D.Plane==1?v.Y:v.X;
                V center=D.Center+D.Axes(0,0,height);
                using(var grid=new Pen(Color.FromArgb(34,112,162,201)))
                using(var axis=new Pen(Color.FromArgb(106,107,187,210),s)){
                    for(int i=-15;i<=15;i++){
                        var pen=i==0?axis:grid;
                        Line(g,pen,center+D.Axes(-span,i*step,0),center+D.Axes(span,i*step,0));
                        Line(g,pen,center+D.Axes(i*step,-span,0),center+D.Axes(i*step,span,0));
                    }
                    grid.DashStyle=DashStyle.Dash;grid.Color=Color.FromArgb(128,136,185,217);
                    for(int i=0;i<4;i++){
                        V b=D.Vector(i),d=b-center;
                        Line(g,grid,b,b-D.Axes(0,0,D.Plane==0?d.Z:D.Plane==1?d.Y:d.X));
                    }
                }
                var t=ui.trial;
                if(t!=null)for(int i=0;i<4;i++){
                    using(var p=new Pen(Color.FromArgb(156,palette[i]),s)){
                        var q=ScreenPoint(t.Path[i,0]);
                        for(int j=1;j<t.Count;j++){
                            var r=ScreenPoint(t.Path[i,j]);g.DrawLine(p,q,r);q=r;
                        }
                        using(var dot=new SolidBrush(palette[i]))g.FillEllipse(dot,q.X-3*s,q.Y-3*s,6*s,6*s);
                    }
                }
                for(int i=0;i<4;i++)if(i!=D.Selected)Body(g,i);
                Body(g,D.Selected);
                using(var ink=new SolidBrush(Soft)){
                    g.DrawString(axes+"   /   "+step.ToString("G4")+ui.L(" AU 每格"," AU per grid step"),Font,ink,15*s,13*s);
                    g.DrawString(ui.L("圆点大小仅供定位","Marker sizes are symbolic"),Font,ink,15*s,Height-33*s);
                }
                for(int k=0;k<3;k++){
                    V a=D.Project(D.Center+(k==0?new V(1,0):k==1?new V(0,1):new V(0,0,1)));
                    var origin=new PointF(Width-63*s,Height-61*s);
                    Color c=k==0?Color.Salmon:k==1?Accent:Color.LightSkyBlue;
                    using(var p=new Pen(c,1.5f*s))g.DrawLine(p,origin.X,origin.Y,origin.X+(float)a.X*30*s,origin.Y+(float)a.Y*30*s);
                    using(var ink=new SolidBrush(c))g.DrawString("XYZ"[k].ToString(),Font,ink,origin.X+(float)a.X*42*s-6*s,origin.Y+(float)a.Y*42*s-9*s);
                }
            }
        }
    }
}
