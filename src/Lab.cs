using System;
using System.Drawing;
using System.Windows.Forms;
using System.Globalization;
namespace Trisolar {
sealed partial class Wallpaper {
    Lab lab;
    void ShowLab(){
        if(surface==null)return;
        if(lab==null||lab.IsDisposed){lab=new Lab(this);lab.FormClosed+=delegate{lab=null;};}
        Present(lab);
    }
    void ResetAll(){
        if(MessageBox.Show(lab,"恢复默认画面、演算和尾迹设置并重开星系？开机自启与续演开关保持不变。\nReset appearance, motion and trails? Login settings are retained.","三体星轨",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
        if(editor!=null)editor.Close();if(desk!=null)desk.Close();
        var defaults=new Options{ResumeEvolution=o.ResumeEvolution};defaults.InitTails();
        foreach(var field in typeof(Options).GetFields())if(!field.IsStatic)field.SetValue(o,field.GetValue(defaults));
        NewUniverse(0,1);ApplyResolution(0);SaveSettings();lab.Close();
    }
    sealed class Lab:Form {
        readonly Wallpaper app;
        readonly Options opt;
        readonly float scale;
        readonly Color panel=Color.FromArgb(24,39,58),cyan=Color.FromArgb(126,224,230),muted=Color.FromArgb(176,195,218);
        readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer{Interval=500};
        internal void RefreshLive(bool on){timer.Enabled=on;}
        readonly Label readout,ranking;
        readonly TextBox seed;
        readonly ComboBox mass;
        readonly CheckBox custom,cage,manual,english,quick,audit,loading;
        readonly NumericUpDown range,a,b,c,dx,dy,ds,tx,ty,ts;
        internal void SyncPolicy(){
            cage.Enabled=opt.Mode!=4&&opt.EvolutionMode==Evolution.Loop;
            cage.Checked=opt.Mode!=4&&opt.Cage;manual.Checked=opt.Manual;
        }
        int solid;bool applyColor;
        readonly Font heading;
        int S(int n){return (int)Math.Round(n*scale);}
        Rectangle Rect(int x,int y,int w,int h){return new Rectangle(S(x),S(y),S(w),S(h));}
        string L(string cn,string en){return opt.English?en:cn;}
        Label Txt(string s,int x,int y,int w,int h,bool title=false){
            var l=new Label{Text=s,TextAlign=ContentAlignment.MiddleLeft,Bounds=Rect(x,y,w,h),
                Font=title?heading:Font,ForeColor=title?cyan:muted,UseMnemonic=false};Controls.Add(l);return l;
        }
        CheckBox Flag(string cn,string en,int x,int y,bool on){
            var t=new CheckBox{Text=L(cn,en),Bounds=Rect(x,y,185,30),Checked=on,Cursor=Cursors.Hand};
            Controls.Add(t);return t;
        }
        Button Btn(string s,int x,int y,int w,Action click){
            var b=new Button{Text=s,BackColor=panel,ForeColor=ForeColor,FlatStyle=FlatStyle.Flat,Bounds=Rect(x,y,w,34),Cursor=Cursors.Hand};
            b.FlatAppearance.BorderSize=0;b.FlatAppearance.MouseOverBackColor=Color.FromArgb(39,79,105);
            b.Click+=delegate{click();};Controls.Add(b);return b;
        }
        NumericUpDown Input(string name,int x,int y,double value,int min,int max,int digits=0){
            Txt(name,x,y,69,26);
            var n=new NumericUpDown{BackColor=panel,ForeColor=ForeColor,BorderStyle=BorderStyle.FixedSingle,Bounds=Rect(x+69,y,78,28),
                Minimum=min,Maximum=max,DecimalPlaces=digits,Increment=digits==0?1:.05m,Value=(decimal)Math.Max(min,Math.Min(max,value))};
            Controls.Add(n);return n;
        }
        public Lab(Wallpaper parent){
            app=parent;opt=app.o;solid=opt.Solid;
            Text="三体星轨   ·   演算实验室   /   Orbit Lab";Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;
            AutoScaleMode=AutoScaleMode.None;DoubleBuffered=true;BackColor=Color.FromArgb(12,19,31);ForeColor=Color.FromArgb(227,237,248);
            var area=Screen.PrimaryScreen.WorkingArea;
            using(var g=CreateGraphics())scale=Math.Min(Math.Min((area.Height-58)/642f,(area.Width-24)/980f),Math.Max(1,g.DpiX/96));
            ClientSize=new Size(S(980),S(642));Font=new Font("Microsoft YaHei UI",13.5f*scale,GraphicsUnit.Pixel);
            heading=new Font(Font.FontFamily,17*scale,FontStyle.Bold,GraphicsUnit.Pixel);
            Txt(L("轨道与光度","Dynamics and luminosity"),22,12,390,32,true);
            range=Input(L("边界 AU","Limit AU"),22,55,opt.EscapeAU,1,2000,2);
            manual=Flag("终局后手动重启","Manual restart",194,52,opt.Manual);
            cage=Flag("引力牢笼 · 仅循环","Cage · Loop only",370,52,opt.Mode!=4&&opt.Cage);
            cage.Enabled=opt.Mode!=4&&opt.EvolutionMode==Evolution.Loop;
            a=Input("α  ×",22,94,opt.LightA,0,20,2);b=Input("β  ×",192,94,opt.LightB,0,20,2);c=Input("γ  ×",362,94,opt.LightC,0,20,2);
            Txt(L("距离以质心为原点。光度是相对各星本征光度的倍率。","Escape distance from barycentre. Light factors scale intrinsic luminosity."),22,124,544,25);
            Txt(L("质量与初值","Mass model"),22,157,126,32,true);
            mass=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Bounds=Rect(150,159,204,32),FlatStyle=FlatStyle.Flat,BackColor=panel,ForeColor=ForeColor};
            mass.Items.AddRange(opt.English?new[]{"Legacy","Novel · approximate","Alpha Cen · masses only"}:new[]{"旧版质量","小说近似 · 三星等质量","南门二参考 · 仅质量"});
            mass.SelectedIndex=opt.MassModel;
            Controls.Add(mass);
            custom=Flag("使用自定义初值","Custom seed",370,158,opt.Custom);
            var massHint=Txt("",22,195,541,25);
            Txt(L("质量用太阳质量，行星用地球质量。位置用 AU，速度用 km/s。","Mass in solar units (planet in Earth masses), AU, km/s."),22,218,540,25);
            seed=new TextBox{Bounds=Rect(22,250,531,110),Multiline=true,WordWrap=false,ScrollBars=ScrollBars.Both,
                BackColor=panel,ForeColor=ForeColor,BorderStyle=BorderStyle.FixedSingle,Font=new Font("Consolas",13*scale,GraphicsUnit.Pixel)};
            Controls.Add(seed);seed.Text=opt.Custom?opt.Elements:DefaultRows();
            Action hint=()=>{
                mass.Enabled=!custom.Checked&&opt.Mode!=1&&opt.Mode!=3&&opt.Mode!=4;
                massHint.Text=custom.Checked?L("按 α、β、γ、行星排列。每行填写质量、XYZ 位置与速度。","Order: α, β, γ, planet. Columns: mass, position, velocity."):
                    !mass.Enabled?L("本轨道有专用质量。双星伴行、混沌三体可切换质量。","Fixed masses for this orbit. Use Binary or Chaotic."):
                    mass.SelectedIndex==1?L("α / β / γ 各 1 个太阳质量，行星 1 个地球质量。均为模拟假设。","Three solar analogues and one Earth mass. Assumed."):
                    mass.SelectedIndex==2?L("α 1.0788    β 0.9092    γ 0.1221    行星 1.07（取比邻星 b 质量下限）","α 1.0788   β 0.9092   γ 0.1221   Planet 1.07 (minimum)"):
                    L("α 1.12    β 0.84    γ 1.06    行星 1","α 1.12   β 0.84   γ 1.06   Planet 1");
            };
            mass.SelectedIndexChanged+=delegate{seed.Text=DefaultRows();hint();};
            custom.CheckedChanged+=delegate{hint();};hint();
            var spatial=Btn(L("三维摆放","3D editor"),22,372,105,EditSpace);spatial.BackColor=Color.FromArgb(25,91,111);spatial.ForeColor=cyan;
            Btn(L("载入初值","Base seed"),133,372,99,()=>seed.Text=DefaultRows());
            Btn(L("复制种子","Copy"),238,372,82,()=>{try{Clipboard.SetText(seed.Text);}catch{System.Media.SystemSounds.Beep.Play();}});
            Btn(L("粘贴种子","Paste"),326,372,82,()=>{try{seed.Text=Clipboard.GetText();custom.Checked=true;}catch{System.Media.SystemSounds.Beep.Play();}});
            Btn(L("重开当前星系","Restart now"),413,372,140,()=>Apply(true));
            Txt(L("近掠演算   /   独立预览，结束后回实况","Close encounters   /   Preview only"),22,427,550,28,true);
            string[] names=opt.English?new[]{"Survival","Stripping","Engulfment","Disruption"}:new[]{"完整幸存","部分剥离","恒星吞噬","潮汐解体"};
            int[] ids={9003,9001,9002,9004};
            for(int j=0;j<4;j++){int index=j;Btn(names[j],22+135*j,466,126,()=>{
                if(app.desk!=null)app.desk.WindowState=FormWindowState.Minimized;
                WindowState=FormWindowState.Minimized;
                app.SelectSample(7,false,ids[index]);app.ShowSky();
            });}
            readout=Txt("",22,511,540,90);
            Controls.Add(new Label{BackColor=panel,Bounds=Rect(570,19,1,602)});
            Txt(L("桌面与显示","Display and panels"),592,12,360,32,true);
            Btn(L("查看文明排行","Leaderboard"),592,43,176,()=>app.ShowRecords(2));
            Btn(L("查看文明日志","Event log"),780,43,176,()=>app.ShowRecords(3));
            english=Flag("English  /  英文桌面","English  /  英文桌面",592,82,opt.English);
            quick=Flag("启动时显示控制中心","Show at launch",780,82,opt.Quick);
            audit=Flag("物理检查提示","Physics warnings",592,114,!opt.NoAudit);
            loading=Flag("显示加载提示","Startup notice",780,114,!opt.HideLoading);
            Txt(L("位置与缩放   /   百分比","Position and scale  /  %"),592,158,370,24,true);
            dx=Input(L("信息 X","HUD X"),592,201,opt.InfoX,-20,20);dy=Input(L("信息 Y","HUD Y"),780,201,opt.InfoY,-30,8);
            tx=Input(L("时钟 X","Clock X"),592,240,opt.ClockX,-36,36);ty=Input(L("时钟 Y","Clock Y"),780,240,opt.ClockY,-8,65);
            ds=Input(L("信息 %","HUD %"),592,279,opt.InfoSize,50,160);ts=Input(L("时钟 %","Clock %"),780,279,opt.ClockSize,50,160);
            Btn(L("选择纯色背景","Solid background"),592,320,176,()=>{
                using(var picker=new ColorDialog{Color=Color.FromArgb(solid|unchecked((int)0xff000000)),FullOpen=true})
                    if(picker.ShowDialog(this)==DialogResult.OK){solid=picker.Color.ToArgb()&0xffffff;applyColor=true;}
            });
            Btn(L("恢复出厂设置","Factory reset"),778,320,178,app.ResetAll);
            Txt(L("文明排行   /   延续年数   /   发展年数","Ranking   /   Lifespan   /   Active"),592,370,370,28,true);
            ranking=Txt("",592,404,369,141);
            Txt(L("在「演化」中开启退出续演，可保留排行。","Enable Resume on launch to keep the ranking."),592,548,370,37);
            Btn(L("返回实况","Return to live"),22,598,149,()=>app.SelectSample(-1,false));
            Txt(L("重开或改初值、光度会清空排行、日志和统计","Restarts and initial value edits clear all run records"),185,600,380,28);
            Btn(L("取消","Cancel"),592,595,170,Close);
            var ok=Btn(L("应用设置","Apply"),774,595,183,()=>Apply(false));ok.BackColor=Color.FromArgb(25,91,111);
            timer.Tick+=delegate{if(Visible&&WindowState!=FormWindowState.Minimized)RefreshValues();};timer.Start();RefreshValues();
        }
        void EditSpace(){
            if(Elements.Values(seed.Text)==null){
                MessageBox.Show(this,L("初值格式有误，请检查每行的七个数或先载入初值。","Check all 28 values or load the base seed first."));return;
            }
            var setup=new Options{Mode=opt.Mode,English=opt.English,EvolutionMode=opt.EvolutionMode,
                EscapeAU=(double)range.Value,Cage=cage.Checked,ContinueAfterDeath=opt.ContinueAfterDeath,RestartBreakup=opt.RestartBreakup,
                LightA=(double)a.Value,LightB=(double)b.Value,LightC=(double)c.Value};
            using(var dialog=new OrbitEditor(seed.Text,setup)){
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                seed.Text=dialog.Result;custom.Checked=true;
            }
        }
        string DefaultRows(){
            var u=app.surface.World.Live;
            if(u.LaunchState!=null){
                var original=new Flight();
                Array.Copy(u.LaunchState,original.P,12);Array.Copy(u.LaunchState,12,original.V,0,12);
                original.M[0]=original.M[1]=original.M[2]=1;original.M[3]=Flight.EARTH;
                return Elements.Format(original);
            }
            return Elements.Format(new Universe(u.Mode,u.Seed,0,1,new Options{Mode=opt.Mode,MassModel=mass.SelectedIndex}).F);
        }
        void RefreshValues(){
            if(app.surface==null)return;
            Universe u=app.surface.World.U;Flight f=u.F;
            readout.Text=L("演算年 ","Years ")+u.YearText+"     "+L("行星半径 ","Radius ")+(f.Radius[3]*Flight.KM).ToString("F0")+" km     "+L("质量 ","Mass ")+(f.M[3]/Flight.EARTH).ToString("F3")+" M⊕\n"+
              L("最近恒星 ","Nearest ")+(Math.Min(u.Range[0],Math.Min(u.Range[1],u.Range[2]))*Flight.AU).ToString("F5")+" AU     "+L("潮汐比 ","Tidal ratio ")+u.Tide.ToString("G3")+"\n"+
              (opt.NoAudit?"":L("轨道相对能量偏差 ","Relative energy drift ")+f.Error.ToString("E2")+"   "+(u.Custom?"CUSTOM   ":"")+(f.Cage?"CAGE   ":"")+(f.Active?"N-BODY":""));
            var book=app.surface.World.Live.Book;
            string s=book.Used==0?L("等待首个文明终结","No completed civilization yet"):"";
            for(int i=0;i<Math.Min(6,book.Used);i++)s+=(i+1)+"  #"+book.Number[i]+"   "+book.Lifespan(i,opt.English)+" / "+book.Development(i,opt.English)+"   "+(opt.English?Terms.Text(book.End[i]):book.End[i])+"  /  "+book.Seed[i]+"\n";
            ranking.Text=s;
        }
        void Apply(bool force){
            if(custom.Checked&&!Elements.Read(seed.Text,new Flight())){
                MessageBox.Show(this,L("请填 4 行，每行 7 个数字。质量范围 0.08～10，位置和速度各分量绝对值不超过 500，天体不能重叠。","Enter 4 rows of 7 numbers. Mass 0.08–10, absolute coordinates and speeds ≤500. No overlaps."));return;
            }
            bool restart=force||opt.MassModel!=mass.SelectedIndex||opt.Custom!=custom.Checked||(custom.Checked&&opt.Elements!=seed.Text)||
                opt.LightA!=(double)a.Value||opt.LightB!=(double)b.Value||opt.LightC!=(double)c.Value;
            if(applyColor){opt.Solid=solid;opt.Background=4;}
            opt.MassModel=mass.SelectedIndex;
            opt.Elements=custom.Checked?seed.Text:"";opt.Custom=custom.Checked;
            opt.LightA=(double)a.Value;opt.LightB=(double)b.Value;opt.LightC=(double)c.Value;
            opt.EscapeAU=(double)range.Value;opt.Cage=opt.EvolutionMode==Evolution.Loop&&cage.Checked;opt.Manual=manual.Checked;
            bool reopen=opt.English!=english.Checked&&app.desk!=null;
            opt.English=english.Checked;opt.Quick=quick.Checked;opt.NoAudit=!audit.Checked;opt.HideLoading=!loading.Checked;
            opt.ClockSize=(int)ts.Value;opt.ClockX=(int)tx.Value;opt.ClockY=(int)ty.Value;
            opt.InfoSize=(int)ds.Value;opt.InfoX=(int)dx.Value;opt.InfoY=(int)dy.Value;
            if(restart)app.NewUniverse(opt.Mode,opt.Seed);
            else if(app.surface!=null)app.surface.World.Live.ConfigureEvolution(opt);
            app.DeskChanged();if(app.desk!=null)app.desk.Sync();app.SaveSettings();if(reopen){var old=app.desk.Selected;app.desk.Close();app.ShowDesk(old);}Close();
        }
        protected override void Dispose(bool disposing){
            if(disposing){timer.Dispose();heading.Dispose();seed.Font.Dispose();Font.Dispose();}
            base.Dispose(disposing);
        }
    }
}
}
