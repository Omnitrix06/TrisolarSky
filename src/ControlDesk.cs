using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Collections.Generic;

namespace Trisolar
{
    sealed partial class Wallpaper
    {
        sealed partial class ControlDesk:Form
        {
            static readonly Color Night=Color.FromArgb(12,18,29),Ink=Color.FromArgb(232,240,251),
                Soft=Color.FromArgb(162,182,205),Accent=Color.FromArgb(110,213,235),Dark=Color.FromArgb(21,32,48),
                Tile=Color.FromArgb(31,46,66),Chosen=Color.FromArgb(29,77,100),Line=Color.FromArgb(43,60,80);
            sealed class Switch:CheckBox
            {
                public Switch(){
                    FlatStyle=FlatStyle.Flat;Cursor=Cursors.Hand;
                    SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);
                }
                protected override void OnPaint(PaintEventArgs e){
                    var g=e.Graphics;
                    // Owner-drawn CheckBox can reuse a buffer containing a previous control.
                    g.Clear(BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;
                    float k=Height/36f,cy=Height/2f;
                    using(var p=new Pen(Checked?Color.FromArgb(49,144,171):Color.FromArgb(63,78,97),16*k)){
                        p.StartCap=p.EndCap=LineCap.Round;
                        g.DrawLine(p,Width-34*k,cy,Width-19*k,cy);
                    }
                    float center=Width-(Checked?19:34)*k;
                    using(var brush=new SolidBrush(Checked?Color.White:Soft))g.FillEllipse(brush,center-5.5f*k,cy-5.5f*k,11*k,11*k);
                    TextRenderer.DrawText(g,Text,Font,new Rectangle((int)(10*k),0,(int)(Width-55*k),Height),Checked?Ink:Soft,
                        TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix);
                    if(Focused)ControlPaint.DrawFocusRectangle(g,new Rectangle(2,2,Width-4,Height-4),Accent,BackColor);
                }
            }
            readonly Wallpaper app;
            readonly Options opt;
            readonly float scale;
            readonly Font body,caption,title;
            readonly PictureBox picture;
            readonly Label state,details,skyStatus;
            readonly Button pause,tour;
            readonly Panel[] pages=new Panel[6];
            readonly Button[] tabs=new Button[6];
            readonly List<Action> updates=new List<Action>();
            readonly List<Bitmap> images=new List<Bitmap>();
            bool syncing;
            internal int Selected;
            string Local(string s){return opt.English?Terms.UI(s):s;}
            int S(int n){return (int)Math.Round(n*scale);}
            Rectangle R(int x,int y,int w,int h){return new Rectangle(S(x),S(y),S(w),S(h));}
            Label Txt(Control box,string label,int x,int y,int w,int h,Color color,Font font=null,bool right=false){
                var l=new Label{Text=Local(label),Font=font??body,ForeColor=color,Bounds=R(x,y,w,h),TextAlign=right?ContentAlignment.MiddleRight:ContentAlignment.MiddleLeft,UseMnemonic=false,AutoEllipsis=true};
                box.Controls.Add(l);return l;
            }
            Button Btn(Control box,string text,int x,int y,int w,int h,Action run){
                var b=new Button{Text=Local(text),AccessibleName=text,FlatStyle=FlatStyle.Flat,BackColor=Tile,Cursor=Cursors.Hand,Bounds=R(x,y,w,h),UseMnemonic=false,TabStop=true};
                b.FlatAppearance.BorderSize=0;b.FlatAppearance.MouseOverBackColor=Color.FromArgb(44,78,103);
                b.Click+=delegate{run();Sync();};
                box.Controls.Add(b);return b;
            }
            void AccentButton(Button b,bool selected){
                b.BackColor=selected?Chosen:Tile;b.ForeColor=selected?Accent:Ink;
                b.FlatAppearance.BorderColor=selected?Accent:Tile;b.FlatAppearance.BorderSize=selected?1:0;
            }
            void Changed(){
                app.DeskChanged();Sync();
            }
            Switch Toggle(Control box,string label,int x,int y,Func<bool> get,Action<bool> set,bool info=false){
                var sw=new Switch{Text=Local(label),AccessibleName=label,BackColor=Dark,Bounds=R(x,y,198,36)};
                box.Controls.Add(sw);
                sw.CheckedChanged+=delegate{
                    if(syncing)return;
                    if(info){opt.Clean=false;if(label!="时钟"&&label!="日期与星期"&&label!="文明纪年")opt.Minimal=false;}
                    set(sw.Checked);Changed();
                };
                updates.Add(()=>{sw.Checked=(!info||(!opt.Clean&&(!opt.Minimal||label=="时钟"||label=="日期与星期"||label=="文明纪年")))&&get();});
                return sw;
            }
            RangeControl Slider(Control box,string label,int y,int lo,int hi,Func<int> get,Action<int> set){
                Txt(box,label,0,y,108,31,Soft);
                var bar=new RangeControl(lo,hi){Accent=Accent,AccessibleName=label,Bounds=R(106,y,234,31)};
                var number=Txt(box,"",340,y,64,31,Ink,body,true);
                box.Controls.Add(bar);
                bar.Edited+=v=>{set(v);Changed();};
                updates.Add(()=>{int v=get();if(bar.Value!=v)bar.Value=v;number.Text=v+" %";});
                return bar;
            }
            public ControlDesk(Wallpaper owner)
            {
                app=owner;opt=owner.o;
                Text=opt.English?"Trisolar   /   Controls":"三体星轨   ·   控制中心";Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                AutoScaleMode=AutoScaleMode.None;FormBorderStyle=FormBorderStyle.FixedSingle;
                BackColor=Night;ForeColor=Ink;DoubleBuffered=true;MaximizeBox=false;
                StartPosition=FormStartPosition.CenterScreen;
                var screen=Screen.PrimaryScreen.WorkingArea;
                using(var g=CreateGraphics())scale=Math.Min(Math.Min((screen.Height-65)/576f,(screen.Width-24)/908f),Math.Max(1,g.DpiX/96));
                body=new Font("Microsoft YaHei UI",14f*scale,FontStyle.Regular,GraphicsUnit.Pixel);
                caption=new Font("Microsoft YaHei UI",12.5f*scale,FontStyle.Regular,GraphicsUnit.Pixel);
                title=new Font("Microsoft YaHei UI",18f*scale,FontStyle.Bold,GraphicsUnit.Pixel);
                Font=body;ClientSize=new Size(S(908),S(576));
                Txt(this,"壁纸预览",22,17,124,32,Ink,title);
                details=Txt(this,"",143,17,310,32,Soft,caption,true);
                picture=new PictureBox{Bounds=R(22,62,432,243),SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.Black};
                Controls.Add(picture);
                state=Txt(this,"正在连接星系…",22,313,304,36,Accent);
                pause=Btn(this,"暂停演算",348,314,106,33,app.TogglePause);
                Txt(this,"常用界面",22,362,132,36,Ink,title);
                Btn(this,"演算实验室   /   文明种子",213,362,241,36,app.ShowLab);
                Btn(this,"天象观测台",22,409,211,40,app.ShowSky);
                Btn(this,"星球尾迹",243,409,211,40,app.EditTrails);
                tour=Btn(this,"轮播全部天象",22,458,211,40,app.ToggleTour);
                Btn(this,"保存当前画面",243,458,211,40,app.Snapshot);
                Button all=null;
                Btn(this,"现象统计",22,507,137,40,app.ShowCounts);
                all=Btn(this,"全部菜单",169,507,138,40,()=>app.menu.Show(all,new Point(0,0),ToolStripDropDownDirection.AboveRight));
                var done=Btn(this,"完成",317,507,137,40,Close);
                done.BackColor=Chosen;done.ForeColor=Accent;CancelButton=done;
                Controls.Add(new Label{Bounds=R(474,18,1,530),BackColor=Line});
                string[] names=opt.English?new[]{"Display","Sky","System","Layout","Colors","Evolve"}:new[]{"桌面元素","宇宙背景","演算与系统","布局","配色","演化"};
                int[] offsets={0,76,152,242,298,354,410};
                for(int j=0;j<tabs.Length;j++){
                    int i=j;tabs[j]=Btn(this,names[j],488+offsets[j],16,offsets[j+1]-offsets[j]-6,38,()=>Page(i));tabs[j].Font=caption;
                    pages[j]=new Panel{Bounds=R(488,70,404,494)};Controls.Add(pages[j]);
                }
                Elements(pages[0]);
                skyStatus=Backgrounds(pages[1]);
                SystemPage(pages[2]);
                LayoutPage(pages[3]);ColorPage(pages[4]);EvolutionPage(pages[5]);
                Page(0);
            }
            public void UpdatePicture(Bitmap frame){
                Image old=picture.Image;picture.Image=frame;if(old!=null)old.Dispose();
                var sc=app.surface.World;
                string status=sc.Waiting?"等待重启":app.paused?"暂停":app.hidden?"遮挡暂停":sc.Example>=0?"天象演示":"实况";
                state.Text=opt.English?(app.paused||app.hidden?"Paused":sc.Example>=0?"Preview":"Live")+"   /   "+Terms.Text(sc.U.Era)+"   /   "+sc.U.DisplayTime(true,opt.GroupYears):"●   "+status+"   ·   "+sc.U.Era+"   ·   "+sc.U.DisplayTime(false,opt.GroupYears);
                details.Text=Local(Backdrop.Names[opt.Background])+"    /    "+Pixels(app.surface.RenderSize);
                pause.Text=Local(app.paused?"继续演算":"暂停演算");
                tour.Text=Local(sc.Example>=0?"回到实况":"轮播全部天象");
                if(Selected==1)SkyHint();
                if(Selected==2)UpdatePreviewAction();
                if(Selected==5)EvolutionState(sc);
            }
            public void Page(int n){
                Selected=n;picture.Cursor=n==3?Cursors.SizeAll:Cursors.Default;picture.Invalidate();
                for(int i=0;i<tabs.Length;i++){
                    AccentButton(tabs[i],n==i);pages[i].Visible=n==i;
                }
                Sync();
            }
            public void Sync(){
                if(syncing||IsDisposed)return;
                syncing=true;
                try{foreach(var action in updates)action();if(Selected==1)SkyHint();}
                finally{syncing=false;}
            }
            void Elements(Panel p){
                Btn(p,"完整信息",0,0,129,34,()=>{opt.Layout(0);Changed();});
                Btn(p,"仅时钟日期",137,0,130,34,()=>{opt.Layout(1);Changed();});
                var clean=Btn(p,"隐藏信息",275,0,129,34,()=>{opt.Clean=!opt.Clean;Changed();});
                updates.Add(()=>{clean.Text=Local(opt.Clean?"恢复信息":"隐藏信息");AccentButton(clean,opt.Clean);});
                Toggle(p,"时钟",0,41,()=>opt.Clock,v=>opt.Clock=v,true);
                Toggle(p,"日期与星期",206,41,()=>opt.Date,v=>opt.Date=v,true);
                Toggle(p,"文明纪年",0,79,()=>opt.Chronicle,v=>opt.Chronicle=v,true);
                Toggle(p,"文明状态",206,79,()=>opt.People,v=>opt.People=v,true);
                Toggle(p,"纪元与主星",0,117,()=>opt.Stats,v=>opt.Stats=v,true);
                Toggle(p,"全球均温",206,117,()=>opt.Weather,v=>opt.Weather=v,true);
                Toggle(p,"恒星速度条",0,155,()=>opt.SpeedBars,v=>opt.SpeedBars=v,true);
                Toggle(p,"速度曲线",206,155,()=>opt.SpeedGraph,v=>opt.SpeedGraph=v,true);
                Toggle(p,"天象提示",0,193,()=>opt.SkyEvents,v=>opt.SkyEvents=v,true);
                Toggle(p,"天象连线",206,193,()=>opt.EventLines,v=>opt.EventLines=v,true);
                Toggle(p,"轨道参考线",0,231,()=>opt.Guide,v=>opt.Guide=v,true);
                Toggle(p,"行星标记",206,231,()=>opt.Marker,v=>opt.Marker=v,true);
                Toggle(p,"恒星标记  α β γ",0,269,()=>opt.StarNames,v=>opt.StarNames=v,true);
                Toggle(p,"天体光晕",206,269,()=>opt.Halos,v=>opt.Halos=v);
                Toggle(p,"三颗恒星",0,307,()=>opt.Suns,v=>opt.Suns=v);
                Toggle(p,"蓝色行星",206,307,()=>opt.Planet,v=>opt.Planet=v);
                var quiet=Btn(p,"简约",0,351,97,34,()=>{opt.Minimal=true;opt.Clean=false;Changed();});
                var detail=Btn(p,"观测",103,351,97,34,()=>{opt.Minimal=false;opt.Clean=false;Changed();});
                Btn(p,"文明排行",206,351,96,34,()=>app.ShowRecords(2));
                Btn(p,"文明日志",308,351,96,34,()=>app.ShowRecords(3));
                updates.Add(()=>{AccentButton(quiet,opt.Minimal&&!opt.Clean);AccentButton(detail,!opt.Minimal&&!opt.Clean);});
                Toggle(p,"近星观测窗",0,387,()=>opt.PairInset&&opt.SpeedBars,v=>{opt.PairInset=v;if(v)opt.SpeedBars=true;},true);
                var years=Toggle(p,opt.English?"Group years":"年份分段显示",206,387,()=>opt.GroupYears,v=>opt.GroupYears=v);
                Slider(p,"信息不透明度",424,10,100,()=>opt.InfoOpacity,v=>{opt.InfoOpacity=v;opt.Clean=false;});
                var note=Txt(p,"",0,457,403,32,Soft,caption);
                bool showYears=false;
                years.MouseEnter+=delegate{showYears=true;Sync();};
                years.MouseLeave+=delegate{showYears=false;Sync();};
                updates.Add(()=>note.Text=showYears?(opt.English?"Example    ":"示例    ")+YearFormat.Years(12500.65,opt.English,opt.GroupYears):
                    opt.English?"Observation restores your layer choices.":opt.Clean?"点「恢复信息」找回原来的组合。":"单击桌面时钟可展开快捷菜单，再次单击收起。");
            }
            void SkyHint(){
                string warning=app.surface==null?null:app.surface.World.SkyLayer.Warning;
                skyStatus.ForeColor=warning==null?Soft:Color.FromArgb(245,183,130);
                skyStatus.Text=opt.English?(warning==null?"Image settings apply immediately.":"Picture unavailable. Select a different file."):warning??(opt.Background==5?"本地图片  ·  "+Path.GetFileName(opt.LocalSky)+"   请保留原文件":
                    opt.Background==4?"关闭叠加星点即可得到纯黑背景。":"星点仅控制叠加层。将漂移调至 0 可停止移动。");
            }
            void ChooseFile(){
                using(var pick=new OpenFileDialog{Title="选择一张本地图片",Filter="背景图片|*.jpg;*.jpeg;*.png;*.bmp",CheckFileExists=true,RestoreDirectory=true}){
                    if(pick.ShowDialog(this)!=DialogResult.OK)return;
                    try{
                        using(var check=Backdrop.Artwork(5,pick.FileName)){}
                        opt.LocalSky=pick.FileName;opt.Background=5;
                        if(app.surface!=null)app.surface.World.SkyLayer.Reload();
                        Changed();
                    }catch(Exception){
                        MessageBox.Show(this,"无法载入这张图片。请选择有效的 JPG、PNG 或 BMP 文件，像素总数不超过 6800 万。","保留原背景",MessageBoxButtons.OK,MessageBoxIcon.Information);
                    }
                }
            }
            Label Backgrounds(Panel p){
                int[] order={0,2,3,1,4,5};
                for(int j=0;j<6;j++){
                    int n=order[j],x=j%3*137,y=j/3*90;
                    var b=Btn(p,Backdrop.Names[n],x,y,129,82,()=>{
                        if(n==5&&!File.Exists(opt.LocalSky)){ChooseFile();return;}
                        opt.Background=n;Changed();
                    });
                    b.Font=caption;b.TextAlign=ContentAlignment.BottomCenter;
                    b.Padding=new Padding(0,0,0,S(2));
                    if(n!=5)b.VisibleChanged+=delegate{
                        if(!b.Visible||b.Image!=null)return;
                        var thumb=new Bitmap(S(121),S(51));images.Add(thumb);
                        using(Graphics g=Graphics.FromImage(thumb)){
                            g.Clear(Color.Black);
                            try{
                                using(var scene=n==4?null:n<2?Sky.Galaxy(360,162,n):Backdrop.Artwork(n,null)){
                                    if(scene!=null)g.DrawImage(scene,new Rectangle(0,0,thumb.Width,thumb.Height));
                                }
                            }catch{}
                            if(n<2){
                                var rand=new Random(46);
                                for(int i=0;i<164;i++)
                                    using(var brush=new SolidBrush(Color.FromArgb(rand.Next(15,160),196,215,255)))g.FillRectangle(brush,rand.Next(thumb.Width),rand.Next(thumb.Height),scale,scale);
                            }
                        }
                        b.Image=thumb;b.ImageAlign=ContentAlignment.TopCenter;
                    };else{b.Text=opt.English?"+\nYour photo":"＋\n本地图片";b.TextAlign=ContentAlignment.MiddleCenter;b.Font=body;}
                    updates.Add(()=>AccentButton(b,opt.Background==n));
                }
                Btn(p,"选择图片…",0,182,129,35,ChooseFile);
                Button fit=Btn(p,"",137,182,129,35,()=>{opt.FitPhoto=!opt.FitPhoto;Changed();});
                updates.Add(()=>{fit.Text=Local(opt.FitPhoto?"适应全图":"填满屏幕");fit.Enabled=opt.Background==2||opt.Background==3||opt.Background==5;});
                Btn(p,"恢复默认",274,182,129,35,()=>{opt.ResetSky();Changed();});
                Slider(p,"底图亮度",230,0,100,()=>opt.SkyLight,v=>opt.SkyLight=v);
                Slider(p,"星点密度",268,0,200,()=>opt.StarCount,v=>{opt.StarCount=v;opt.StarField=true;});
                Slider(p,"星点亮度",306,0,180,()=>opt.StarLight,v=>{opt.StarLight=v;opt.StarField=true;});
                Slider(p,"漂移速度",344,0,100,()=>opt.Drift,v=>{opt.Drift=v;opt.StarField=true;});
                Toggle(p,"叠加星点",0,388,()=>opt.StarField,v=>opt.StarField=v);
                Toggle(p,"星点闪烁",206,388,()=>opt.Twinkle,v=>{opt.Twinkle=v;if(v)opt.StarField=true;});
                return Txt(p,"",0,431,404,44,Soft,caption);
            }
            void ChoiceRow(Panel p,int y,string[] labels,Func<int> read,Action<int> selected){
                int step=411/labels.Length;
                for(int j=0;j<labels.Length;j++){
                    int i=j;
                    var b=Btn(p,labels[i],step*i,y,step-7,35,()=>{selected(i);Changed();});
                    b.Font=caption;updates.Add(()=>AccentButton(b,read()==i));
                }
            }
            Button endPreview;
            void UpdatePreviewAction(){
                bool active=app.surface!=null&&app.surface.World.Example>=0;
                endPreview.Text=active?(opt.English?"Stop preview":"结束预览 · 回实况"):Local("预览终结特写");
                AccentButton(endPreview,active);
            }
            Label evolutionStatus;
            void EvolutionState(Scene sc){
                Universe u=sc.U;var path=u.F.Path;
                string line=u.Escape||path.Ejected>=0?u.Status:path.Outside==0?"观测范围内":"远距跟踪中";
                if(opt.English)line=u.Escape||path.Ejected>=0?(path.Ejected>=0?"Triple disrupted":Terms.Text(line)):path.Outside==0?"In range":"Tracking";
                if(sc.Example<0&&u.Ended(opt))line=u.EndReason(opt.English);
                else if(sc.Example<0&&u.Exchange&&path.Ejected<0)line=opt.English?Terms.Text(u.HostText):u.HostText;
                evolutionStatus.Text=(sc.Example>=0?(opt.English?"Preview":"预览"):(opt.English?"Live":"实况"))+"   ·   "+line+
                    (opt.English?"     Out ":"     越界 ")+path.Departures+(opt.English?"   Back ":"   返回 ")+path.Returns;
            }
            void EvolutionPage(Panel p){
                bool en=opt.English;
                var titleLine=Txt(p,"",0,0,318,26,Ink);Explain(p,2,2);
                updates.Add(()=>titleLine.Text=opt.ResumeEvolution?(en?"Evolution   /   Separate mode saves":"星系演化    /    各模式独立存档"):(en?"Evolution   /   Live system":"星系演化    /    切换策略保留当前轨道"));
                ChoiceRow(p,34,en?new[]{"Novel","Natural","Loop"}:EvolutionNames,()=>opt.EvolutionMode,app.SetEvolution);
                var desc=Txt(p,"",0,76,404,48,Accent,caption);
                string[] tips=en?new[]{"Distant stars can return. Restart after a sustained escape from a bound pair.","Keep following the binary, escaping star and planet after breakup.","End at the observation radius. Only Loop allows a reflecting cage."}:
                    new[]{"越界后继续演算。判定恒星脱离双星、三星瓦解后换星系。","三星瓦解后仍跟踪双星、远星与行星。碰撞、吞噬或完全解体仍结束本轮。","天体越过设定半径即结束本轮。只在此模式下可开启反射边界。"};
                updates.Add(()=>desc.Text=opt.EvolutionMode==Evolution.Novel&&!opt.RestartBreakup?
                    (en?"Stellar escape no longer restarts this system.":"已关闭三星瓦解重启。确认恒星逃逸后，继续追踪剩余天体。"):tips[opt.EvolutionMode]);
                Toggle(p,en?"Edge tracking":"远距天体指示",0,134,()=>opt.TrackDistant,v=>opt.TrackDistant=v);
                Toggle(p,en?"Manual restart":"终局后手动重启",206,134,()=>opt.Manual,v=>{opt.Manual=v;if(app.surface!=null)app.surface.World.ConfigureEvolution();});
                var autoFit=Toggle(p,en?"Fit all four":"四星自动入镜",0,174,()=>opt.View==AutoFrame.CenteredZoom||opt.FitBodies,v=>opt.FitBodies=v);
                updates.Add(()=>autoFit.Enabled=opt.View!=AutoFrame.CenteredZoom);
                var fitHint=Txt(p,"",210,178,194,27,Soft,caption);
                updates.Add(()=>fitHint.Text=opt.View==AutoFrame.CenteredZoom?(en?"Always on · zoom only":"居中缩放下始终开启"):opt.View==0?(en?"Fixed view stays locked":"固定视角下保持锁定"):opt.FitBodies?(en?"Pan first, then zoom out":"先平移，放不下再拉远"):(en?"↗ outward   ↘ inward":"屏外指示 ↗ 远离 ↘ 靠近"));
                Toggle(p,en?"After loss: run on":"文明毁灭后继续演化",0,215,()=>opt.ContinueAfterDeath,v=>{
                    opt.ContinueAfterDeath=v;
                    if(app.surface!=null)app.surface.World.ConfigureEvolution();
                });
                var range=Btn(p,"",206,215,198,36,app.ShowLab);
                range.Font=caption;
                updates.Add(()=>range.Text=(en?"Radius   ":"观测半径   ")+opt.EscapeAU.ToString("F2")+" AU    ›");
                evolutionStatus=Txt(p,"",0,259,404,32,Accent,caption);
                updates.Add(()=>{if(app.surface!=null)EvolutionState(app.surface.World);});
                Toggle(p,en?"Resume on launch":"下次启动续演",0,295,()=>opt.ResumeEvolution,app.SetResume);
                var saves=Btn(p,en?"Mode saves   ›":"模式存档   ›",206,295,198,36,app.BrowseSlots);
                var resumeHint=Txt(p,"",210,292,194,42,Soft,caption);
                resumeHint.Text=en?"Fresh start on launch":"从第 0 年重新演算";
                updates.Add(()=>{saves.Visible=opt.ResumeEvolution;resumeHint.Visible=!opt.ResumeEvolution;});
                Txt(p,en?"Replay    /    14 s each":"真实轨道预览    /    每段 14 秒",0,342,404,27,Ink,title);
                for(int j=0;j<3;j++){
                    int n=j;
                    var b=Btn(p,en?new[]{"Return","New host","Breakup"}[n]:ExampleOrbit.Paths[n].Title,137*n,375,130,34,()=>{
                        app.SelectSample(ExampleOrbit.All.Length+n,false);
                        WindowState=FormWindowState.Minimized;
                    });
                    b.Font=caption;
                }
                Txt(p,en?"Isolated simulations. Return to live automatically.":"独立初值，按自然演化回放，结束后自动返回原实况。",0,411,404,30,Soft,caption);
                Btn(p,en?"Back to live":"结束预览，回到实况",0,447,198,37,()=>app.SelectSample(-1,false));
                var rules=Btn(p,en?"Restart rules   ›":"自动重启条件   ›",206,447,198,37,()=>{
                    using(var f=RestartRules())f.ShowDialog(this);
                });
                rules.ForeColor=Accent;
            }
            void SystemPage(Panel p){
                var orbitTitle=Txt(p,"",0,0,318,21,Soft,caption);Explain(p,0,0);
                updates.Add(()=>orbitTitle.Text=opt.ResumeEvolution?(opt.English?"Orbit    /    Continue or start fresh":"轨道模式    切换时可读档或新开"):Local("轨道模式    切换模式会从第 1 号文明开始"));
                ChoiceRow(p,22,new[]{"双星伴行","八字轨道","混沌三体","纪元变迁","主星更替"},()=>opt.Mode,app.SetMode);
                var orbit=Txt(p,"",0,58,404,21,Accent,caption);
                string[] descriptions={"两星互绕，蓝色行星环绕第三颗恒星，适合长期观察。","三颗等质量恒星沿近似八字轨道追逐，行星从外围出发。","三颗恒星相互扰动，行星可能更换主星或飞离。","7 组初值，含红矮星近掠、恒星吞噬和白矮星潮汐解体。","8 组引力初值，三颗恒星先后捕获行星，允许短暂交接。"};
                updates.Add(()=>orbit.Text=opt.Custom?(opt.English?"Custom seed · select a preset to leave":"正在使用自定义初值，点击任一预设可退出。"):opt.English?new[]{"A planet orbits the distant third star.","Three stars on a figure-eight trajectory.","Changing hosts, scattering and close encounters.","Seven live systems including close passes.","Eight systems with short host handovers."}[opt.Mode]:descriptions[opt.Mode]);
                Txt(p,"时间流速     1× 约为每秒 49 个模拟日",0,81,404,22,Soft,caption);
                ChoiceRow(p,104,Array.ConvertAll(Speeds,n=>n<.01?"慢放":n+"×"),()=>Array.IndexOf(Speeds,opt.Speed),i=>opt.Speed=Speeds[i]);
                var camera=Txt(p,"观测视角",0,142,318,22,Soft,caption);Explain(p,142,1);
                string[] cameraHints=opt.English?new[]{"Fixed center and scale","One turn in 150 s · auto framing","Pointer and auto framing","Orbit · fixed center, auto zoom"}:new[]{"锁定中心与比例，旧尾迹保持原位","约 150 秒转一圈，自动取景","随指针转动，自动取景","中心固定，缓慢环绕，自动缩放"};
                updates.Add(()=>camera.Text=(opt.English?"Camera    ·    ":"观测视角    ·    ")+cameraHints[opt.View]);
                ChoiceRow(p,165,Views,()=>opt.View,app.SetView);
                Txt(p,"帧率上限",0,203,404,22,Soft,caption);
                ChoiceRow(p,226,Array.ConvertAll(FrameRates,n=>n+" fps"),()=>Array.IndexOf(FrameRates,opt.Fps),i=>opt.Fps=FrameRates[i]);
                Button resolution=null;
                resolution=Btn(p,"",0,269,261,35,()=>{
                    app.PrepareMenu();
                    foreach(ToolStripItem item in app.menu.Items)if(item.Text=="壁纸分辨率")
                        ((ToolStripMenuItem)item).DropDown.Show(resolution,new Point(0,0),ToolStripDropDownDirection.AboveRight);
                });
                updates.Add(()=>resolution.Text=(opt.English?"Resolution    ":"分辨率    ")+(opt.RenderEdge==0?(opt.English?"Auto":"跟随屏幕"):Pixels(Options.RenderSize(Screen.PrimaryScreen.Bounds.Size,opt.RenderEdge)))+"    ▾");
                Btn(p,"自定义尺寸…",269,269,134,35,()=>{app.CustomResolution();Changed();});
                Txt(p,opt.English?"When the desktop is fully covered":"桌面完全被遮挡时",0,310,404,23,Soft,caption);
                ChoiceRow(p,335,opt.English?new[]{"Keep running","Pause · Fast","Pause · Low RAM"}:CoverModes,()=>opt.CoverMode,app.SetCoverMode);
                var hint=Txt(p,"",0,372,404,24,Accent,caption);
                string[] hints=opt.English?new[]{"Time advances without desktop rendering.","Freeze time and keep the frame ready to resume.","Free graphics after 3 s. Resuming may take longer."}:
                    new[]{"停止绘图，模拟时间继续走，文明和天象照常演变。","演算和绘图都暂停，保留画面，返回桌面更快。","暂停演算和绘图，3 秒后释放绘图资源，恢复时需重新加载。"};
                updates.Add(()=>hint.Text=hints[opt.CoverMode]);
                Toggle(p,"登录时自启动",206,403,()=>app.AutoStart,v=>app.AutoStart=v);
                Toggle(p,opt.English?"Auto close-up":"自动终结特写",0,403,()=>opt.EndFocus,app.SetAutoFocus);
                endPreview=Btn(p,"预览终结特写",137,448,130,37,()=>{
                    if(app.surface.World.Example>=0)app.SelectSample(-1,false);
                    else app.SelectSample(8,false,0,true);
                });
                updates.Add(UpdatePreviewAction);
                var mass=Btn(p,"质量设置",0,448,130,37,app.ShowLab);
                updates.Add(()=>mass.Text=(opt.English?"Mass  ·  ":"质量  ·  ")+(opt.Custom?(opt.English?"Custom":"自定义"):opt.Mode==4?(opt.English?"Equal":"更替等质量"):opt.Mode==3?(opt.English?"Series":"纪元预设"):opt.Mode==1?(opt.English?"Equal":"八字等质量"):(opt.English?new[]{"Legacy","Novel","α Cen"}:new[]{"旧版","小说近似","南门二参考"})[opt.MassModel]));
                var choices=new ContextMenuStrip{ShowImageMargin=false,Font=body};
                var more=Btn(p,opt.English?"More views  ▾":"更多特写  ▾",274,448,130,37,()=>
                    choices.Show(p,R(274,448,0,0).Location,ToolStripDropDownDirection.AboveRight));
                more.ContextMenuStrip=choices;
                more.Disposed+=delegate{choices.Dispose();};
                choices.Items.Add(opt.English?"Tidal disruption":"潮汐解体",null,(sender,args)=>{WindowState=FormWindowState.Minimized;app.SelectSample(7,false,9004);});
                for(int i=0;i<3;i++){
                    int index=13+i;
                    string label=opt.English?new[]{"Planet escape","Stellar collision","Triple breakup"}[i]:ExampleOrbit.Get(index).Title;
                    choices.Items.Add(label,null,(sender,args)=>app.SelectSample(index,false));
                }
            }
            protected override void Dispose(bool disposing){
                if(disposing){
                    if(picture!=null&&picture.Image!=null){picture.Image.Dispose();picture.Image=null;}
                    foreach(var b in images)b.Dispose();
                    body.Dispose();caption.Dispose();title.Dispose();
                }
                base.Dispose(disposing);
            }
        }
    }
}
