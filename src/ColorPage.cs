using System;
using System.Drawing;
using System.Windows.Forms;

namespace Trisolar {
sealed partial class Wallpaper {
    sealed partial class ControlDesk {
        int activeBody;
        void ColorPage(Panel p){
            bool en=opt.English;
            Txt(p,en?"Body colors":"天体配色",0,0,237,36,Ink,title);
            Btn(p,en?"Reset all":"恢复全部原色",267,0,137,36,()=>{
                for(int i=0;i<4;i++)opt.BodyColors[i]=-1;
                ApplyColor(-1);
            });
            string[] labels=en?new[]{"Star α","Star β","Star γ","Planet"}:new[]{"恒星  α","恒星  β","恒星  γ","行星"};
            for(int i=0;i<4;i++){
                int j=i,x=i*103;
                var b=Btn(p,labels[i],x,53,95,65,()=>activeBody=j);
                b.TextAlign=ContentAlignment.BottomCenter;
                b.Padding=new Padding(0,0,0,S(5));
                b.Paint+=(sender,e)=>{
                    using(var fill=new SolidBrush(opt.BodyColor(j))){
                        e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                        e.Graphics.FillEllipse(fill,S(37),S(10),S(21),S(21));
                    }
                };
                updates.Add(()=>{AccentButton(b,j==activeBody);b.Invalidate();});
            }
            var code=Txt(p,"",0,137,166,38,Ink,title);
            updates.Add(()=>code.Text="#"+(opt.BodyColor(activeBody).ToArgb()&0xffffff).ToString("X6"));
            Btn(p,en?"Pick color…":"自选颜色…",169,137,120,38,()=>{
                using(var dialog=new ColorDialog{Color=opt.BodyColor(activeBody),FullOpen=true,AnyColor=true})
                    if(dialog.ShowDialog(this)==DialogResult.OK)ApplyColor(dialog.Color.ToArgb()&0xffffff);
            });
            Btn(p,en?"Reset":"本星原色",297,137,107,38,()=>ApplyColor(-1));
            int[] palette={0xffead3,0xff855f,0xffc550,0x7af2af,0x65e1ec,0x478dff,0xac92ff,0xf082c5};
            for(int i=0;i<palette.Length;i++){
                int rgb=palette[i];
                var tile=Btn(p,"",i*51,193,46,29,()=>ApplyColor(rgb));
                tile.AccessibleName="#"+rgb.ToString("X6");
                tile.BackColor=Color.FromArgb(rgb|unchecked((int)0xff000000));
                tile.FlatAppearance.MouseOverBackColor=ControlPaint.Light(tile.BackColor,.22f);
            }
            string[] channels=en?new[]{"Red","Green","Blue"}:new[]{"红   R","绿   G","蓝   B"};
            Color[] hues={Color.Salmon,Color.MediumAquamarine,Color.CornflowerBlue};
            for(int i=0;i<3;i++){
                int shift=16-8*i,y=243+i*43;
                Txt(p,channels[i],0,y,65,32,Soft);
                var bar=new RangeControl(0,255){AccessibleName=channels[i],Accent=hues[i],Bounds=R(60,y,285,32)};
                var v=Txt(p,"",346,y,58,32,Ink,body,true);
                p.Controls.Add(bar);
                bar.Edited+=n=>ApplyColor((opt.BodyColor(activeBody).ToArgb()&0xffffff&~(255<<shift))|(n<<shift));
                updates.Add(()=>{int n=opt.BodyColor(activeBody).ToArgb()>>shift&255;bar.Value=n;v.Text=n.ToString();});
            }
            var note=Txt(p,"",0,381,404,36,Accent,caption);
            updates.Add(()=>note.Text=!(activeBody==3?opt.Planet:opt.Suns)?
                (en?"Hidden. Enable it in Display to see changes.":"该天体已隐藏，可在「桌面元素」中打开。"):
                opt.BodyColors[activeBody]==0?(en?"Black emits no light.":"黑色不发光，在星空中可能不可见。"):
                en?"Default trails follow the body. Custom trails stay independent.":"原色尾迹跟随天体，单独设过颜色的尾迹保持不变。");
            Txt(p,en?"Colors affect appearance only. Mass, light output and\ntemperature calculations stay the same.":"颜色仅改变外观，不影响质量、光度和温度演算。\n特写中的温度与碎片密度仍按各自的图例着色。",0,420,404,63,Soft,caption);
        }
        void ApplyColor(int rgb){
            opt.BodyColors[activeBody]=rgb;
            if(app.editor!=null)app.editor.Reload();
            app.dirty=true;app.nextPreview=0;app.save=app.watch.Elapsed.TotalSeconds+.2;
            Sync();
        }
    }
}
}
