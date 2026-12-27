using System;
using System.Drawing;
using System.Windows.Forms;

namespace Trisolar
{
    sealed partial class Wallpaper
    {
        static readonly int[] presets={0,960,1280,1600,1920,2560,3200,3840};
        static string Pixels(Size size){return size.Width+" × "+size.Height;}
        void ResolutionMenu(ToolStripItemCollection root)
        {
            var items=Add(root,"壁纸分辨率").DropDownItems;
            foreach(int preset in presets){
                int edge=preset;
                var it=Add(items,"",()=>ApplyResolution(edge),()=>o.RenderEdge==edge);
                updates.Add(delegate{
                    Size monitor=Screen.PrimaryScreen.Bounds.Size;
                    Size size=Options.RenderSize(monitor,edge);
                    it.Text=(edge==0?"跟随屏幕    ":"")+Pixels(size)+
                         (edge==0?"":size==monitor?"    原生":size.Width>monitor.Width?"    超采样":"");
                });
                if(edge==0)items.Add(new ToolStripSeparator());
            }
            items.Add(new ToolStripSeparator());
            var custom=Add(items,"自定义…",CustomResolution,()=>Array.IndexOf(presets,o.RenderEdge)<0);
            updates.Add(()=>custom.Text=Array.IndexOf(presets,o.RenderEdge)<0
                ?"自定义    "+Pixels(Options.RenderSize(Screen.PrimaryScreen.Bounds.Size,o.RenderEdge))+"…"
                :"自定义…");
        }
        void ApplyResolution(int edge)
        {
            try{
                if(surface==null)o.RenderEdge=edge;
                else surface.SetResolution(edge);
            }catch(Exception ex){Warn("未能切换分辨率",ex.Message);}
        }
        void CustomResolution()
        {
            Size screen=Screen.PrimaryScreen.Bounds.Size;
            using(var box=new Form()){
                box.Text="自定义壁纸分辨率";
                box.StartPosition=FormStartPosition.CenterScreen;
                box.FormBorderStyle=FormBorderStyle.FixedDialog;
                box.MinimizeBox=false;box.MaximizeBox=false;
                box.ShowIcon=false;box.ShowInTaskbar=true;
                box.BackColor=Color.FromArgb(21,28,40);box.ForeColor=text;
                box.AutoScaleMode=AutoScaleMode.Dpi;box.AutoScaleDimensions=new SizeF(96,96);
                box.Font=menuFont;
                box.ClientSize=new Size(400,205);
                var prompt=new Label{Text=(screen.Width>=screen.Height?"宽度":"高度")+"（800 – 4096 像素）",AutoSize=true,Location=new Point(22,28)};
                var value=new NumericUpDown{Minimum=800,Maximum=4096,Increment=1,Size=new Size(124,30),Location=new Point(250,23)};
                value.Value=o.RenderEdge==0?Math.Min(4096,Math.Max(800,Math.Max(screen.Width,screen.Height))):o.RenderEdge;
                var result=new Label{AutoSize=true,ForeColor=Color.LightSkyBlue,Location=new Point(22,73)};
                Action refreshSize=()=>result.Text="渲染尺寸    "+Pixels(Options.RenderSize(screen,(int)value.Value));
                value.ValueChanged+=delegate{refreshSize();};refreshSize();
                var hint=new Label{Text="保持主屏宽高比，Windows 显示设置不变。",AutoSize=true,Location=new Point(22,105),ForeColor=Color.LightSteelBlue};
                var ok=new Button{Text="应用",DialogResult=DialogResult.OK,Location=new Point(285,151),Size=new Size(90,33),BackColor=Color.FromArgb(64,106,153),FlatStyle=FlatStyle.Flat};
                var cancel=new Button{Text="取消",DialogResult=DialogResult.Cancel,Location=new Point(184,151),Size=new Size(90,33),FlatStyle=FlatStyle.Flat};
                ok.FlatAppearance.BorderSize=0;cancel.FlatAppearance.BorderColor=Color.FromArgb(65,81,100);
                box.Controls.AddRange(new Control[]{value,prompt,result,hint,ok,cancel});
                box.AcceptButton=ok;box.CancelButton=cancel;
                box.Shown+=delegate{value.Focus();value.Select(0,value.Text.Length);};
                if(box.ShowDialog()==DialogResult.OK)ApplyResolution((int)value.Value);
            }
        }
    }
}
