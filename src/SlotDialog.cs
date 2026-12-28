using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Trisolar {
    sealed partial class Wallpaper {
        // Own windows are modal so the selected slot cannot change underneath the prompt.
        void BrowseSlots(){
            if(!o.ResumeEvolution||surface==null)return;
            using(var grid=new SlotDialog(this)){
                if(grid.ShowDialog(desk)==DialogResult.OK)ChangeSlot(grid.Mode,grid.Policy);
            }
        }
        void ChangeSlot(int mode,int policy){
            if(surface==null||progressFolder==null||mode==o.Mode&&policy==o.EvolutionMode)return;
            try{
                bool load=false;
                if(File.Exists(Checkpoint.Slot(progressFolder,mode,policy))){
                    using(var prompt=new SlotDialog(this,mode,policy)){
                        var result=prompt.ShowDialog(desk!=null&&desk.Visible?desk:null);
                        if(result!=DialogResult.Yes&&result!=DialogResult.No)return;
                        load=result==DialogResult.Yes;
                    }
                }
                bool preview=surface.World.Example>=0;
                Checkpoint.Switch(surface.World,progressFolder,mode,policy,load);
                if(preview)paused=pauseBefore;
                if(lab!=null)lab.Close();
                last=watch.Elapsed.TotalSeconds;
                DeskChanged();FlushSettings();
                if(desk!=null)desk.Sync();
            }catch(Exception e){
                MessageBox.Show(o.English?"Could not change mode. "+e.Message:"未能切换存档，当前实况已保留。\n"+e.Message,
                    o.English?"Mode saves":"模式存档",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            }
        }

        sealed class SlotDialog:Form {
            internal int Mode,Policy;
            readonly bool en;
            readonly float scale;
            readonly Font body,heading;
            readonly Color ink=Color.FromArgb(232,240,251),muted=Color.FromArgb(168,188,209),
                accent=Color.FromArgb(116,221,237),tile=Color.FromArgb(29,44,65),chosen=Color.FromArgb(26,79,100);
            readonly string[] orbits,policies;
            string L(string cn,string english){return en?english:cn;}
            int S(int x){return (int)Math.Round(x*scale);}
            Rectangle Box(int x,int y,int w,int h){return new Rectangle(S(x),S(y),S(w),S(h));}
            void TextLine(string value,int x,int y,int w,int h,Color color,bool large=false,bool center=false){
                Controls.Add(new Label{Text=value,Bounds=Box(x,y,w,h),ForeColor=color,Font=large?heading:body,
                    TextAlign=center?ContentAlignment.MiddleCenter:ContentAlignment.MiddleLeft,UseMnemonic=false});
            }
            Button ActionButton(string value,int x,int y,int w,int h,DialogResult result,bool primary=false){
                var b=new Button{Text=value,AccessibleName=value,Bounds=Box(x,y,w,h),FlatStyle=FlatStyle.Flat,Font=body,
                    BackColor=primary?chosen:tile,ForeColor=primary?accent:ink,DialogResult=result,Cursor=Cursors.Hand,UseMnemonic=false};
                b.FlatAppearance.BorderSize=primary?1:0;b.FlatAppearance.BorderColor=accent;
                b.FlatAppearance.MouseOverBackColor=Color.FromArgb(46,79,103);
                Controls.Add(b);return b;
            }
            internal SlotDialog(Wallpaper app,int mode=-1,int policy=-1){
                Mode=mode;Policy=policy;en=app.o.English;
                bool grid=mode<0;
                orbits=en?new[]{"Binary","Figure eight","Chaotic","Eras","Exchange"}:new[]{"双星伴行","八字轨道","混沌三体","纪元变迁","主星更替"};
                policies=en?new[]{"Novel","Natural","Loop"}:EvolutionNames;
                Text=L("三体星轨    ·    模式存档","Trisolar    ·    Mode saves");
                FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=MinimizeBox=ShowInTaskbar=false;
                StartPosition=FormStartPosition.CenterScreen;BackColor=Color.FromArgb(12,18,29);
                AutoScaleMode=AutoScaleMode.None;
                var area=Screen.PrimaryScreen.WorkingArea;
                using(var g=CreateGraphics())scale=Math.Min(Math.Min((area.Height-60)/505f,(area.Width-32)/766f),Math.Max(1,g.DpiX/96));
                ClientSize=new Size(S(grid?766:520),S(grid?505:230));
                body=new Font("Microsoft YaHei UI",14*scale,GraphicsUnit.Pixel);
                heading=new Font(body.FontFamily,20*scale,FontStyle.Bold,GraphicsUnit.Pixel);
                if(grid)Grid(app);else Prompt(app);
            }
            void Grid(Wallpaper app){
                TextLine(L("模式存档","Mode saves"),24,12,186,38,ink,true);
                TextLine(L("每个组合保留一份实况。切换或退出时保存，下次启动自动继续。","One save per pair. Switching or quitting saves the live orbit. Launch resumes it."),24,50,720,26,muted);
                for(int j=0;j<3;j++)TextLine(policies[j],129+206*j,84,198,29,accent,false,true);
                for(int i=0;i<orbits.Length;i++){
                    int y=120+63*i;
                    TextLine(orbits[i],24,y,104,55,ink);
                    for(int j=0;j<3;j++){
                        int m=i,p=j,x=129+206*j;
                        if(i==app.o.Mode&&j==app.o.EvolutionMode){
                            var live=app.surface.World.Live;
                            TextLine(Checkpoint.Identifiers(live.Counts.SystemNumber,live.Civilization,en)+"\n"+
                                L("实况","Live")+"   ·   "+YearFormat.Years(live.Years,en,app.o.GroupYears),x,y,198,55,accent,false,true);
                            continue;
                        }
                        string path=Checkpoint.Slot(app.progressFolder,i,j);
                        bool exists=File.Exists(path);
                        var b=ActionButton(exists?Checkpoint.Summary(path,en,false,app.o.GroupYears):L("＋  新开存档","+  New save"),x,y,198,55,DialogResult.OK);
                        if(!exists)b.ForeColor=muted;
                        b.AccessibleName=orbits[i]+" "+policies[j]+" "+b.Text;
                        b.Click+=delegate{Mode=m;Policy=p;};
                    }
                }
                TextLine(L("选择已有记录可继续或新开，其他组合不受影响。","Choose an existing save to continue or start over."),24,448,556,34,muted);
                CancelButton=ActionButton(L("返回","Back"),602,447,138,36,DialogResult.Cancel);
            }
            void Prompt(Wallpaper app){
                string path=Checkpoint.Slot(app.progressFolder,Mode,Policy);
                TextLine(orbits[Mode]+"    /    "+policies[Policy],24,15,472,36,ink,true);
                TextLine(Checkpoint.Summary(path,en,true,app.o.GroupYears)+"     ·     "+File.GetLastWriteTime(path).ToString("yyyy-MM-dd HH:mm"),24,59,472,32,accent);
                TextLine(L("继续演化会恢复这份星系和文明记录。\n新开存档会覆盖这一个组合的进度，从第 0 年开始。",
                    "Continue restores the orbit and civilization.\nNew save replaces only this combination, starting at year 0."),24,94,472,58,muted);
                AcceptButton=ActionButton(L("继续演化","Continue"),24,169,154,39,DialogResult.Yes,true);
                ActionButton(L("新开存档","New save"),188,169,154,39,DialogResult.No);
                CancelButton=ActionButton(L("取消","Cancel"),352,169,144,39,DialogResult.Cancel);
            }
            protected override void Dispose(bool disposing){
                if(disposing){body.Dispose();heading.Dispose();}
                base.Dispose(disposing);
            }
        }
    }
}
