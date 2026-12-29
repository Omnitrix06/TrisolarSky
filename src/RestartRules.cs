using System;
using System.Drawing;
using System.Windows.Forms;

namespace Trisolar {
    sealed partial class Wallpaper {
        sealed partial class ControlDesk {
            // Edit a draft. Changing a limit must not end the live system before Apply.
            internal Form RestartRules(){
                bool en=opt.English;
                var form=new Form{Text=en?"Restart rules":"自动重启条件",ClientSize=R(0,0,612,650).Size,
                    Font=body,AutoScaleMode=AutoScaleMode.None,ShowInTaskbar=false,FormBorderStyle=FormBorderStyle.FixedDialog,
                    MaximizeBox=false,MinimizeBox=false,StartPosition=FormStartPosition.CenterParent,BackColor=Night,ForeColor=Ink};
                Txt(form,en?"When to start a new system":"何时切换到下一个星系",22,10,565,39,Ink,title);
                Func<int,string,string,bool,Switch> row=(y,name,note,value)=>{
                    var panel=new Panel{Bounds=R(22,y,568,64),BackColor=Dark};
                    var sw=new Switch{Bounds=R(4,2,350,34),Text=name,AccessibleName=name,Checked=value,BackColor=Dark};
                    panel.Controls.Add(sw);
                    Txt(panel,note,14,34,545,25,Soft,caption);
                    form.Controls.Add(panel);
                    return sw;
                };
                var planet=row(48,en?"Planet destroyed":"行星被吞噬或完全解体",
                    en?"Off holds the final frame until you choose to restart.":"关闭后停留在终局，点击提示再重启。部分剥离后仍可继续演算。",opt.RestartPlanet);
                var death=row(115,en?"Civilization lost":"文明毁灭",
                    en?"Off keeps the orbit running and allows recovery.":"关闭后星系继续演化，条件合适时文明可重生。脱水休眠不算毁灭。",!opt.ContinueAfterDeath);
                var breakup=row(182,en?"Triple disrupted in Novel mode":"三星瓦解 · 小说模式",
                    en?"Requires sustained escape. Natural mode follows the remaining stars.":"需确认恒星持续逃逸。自然演化仍继续追踪，循环观赏按观测半径结束。",opt.RestartBreakup);
                Txt(form,en?"Host exchange only    /    excludes custom starts":"仅限「主星更替」    /    不含自定义初值    /    按模拟年计时",22,247,568,34,Accent,caption);
                var random=row(282,en?"Random starts for new systems":"新星系随机初值",
                    en?"No screening for host changes. Off uses the original 8 examples.":"每轮随机生成位置和速度，不筛选是否换主。关闭后使用原 8 组。",opt.RandomExchange);
                var runaway=row(349,en?"Planet escape in Novel mode":"行星持续逃逸 · 小说模式",
                    en?"Far from all three stars, moving out at excess speed for at least 3 years.":"远离全部恒星且以超出逃逸门槛的速度持续向外至少 3 年。",opt.RestartRunaway);
                var drift=row(416,en?"No confirmed host":"连续未被主星捕获",
                    en?"A confirmed capture resets this timer.":"确认被任一恒星捕获后重新计时。短暂交接不会立即换组。",opt.RestartDrift);
                var same=row(483,en?"Same host continuously":"持续环绕同一主星",
                    en?"Release resets this timer, even if the same star later recaptures the planet.":"脱离主星后重新计时，即使回到同一颗主星也从零开始。",opt.RestartSameHost);
                Func<Switch,int,NumericUpDown> years=(sw,n)=>{
                    var value=new NumericUpDown{Bounds=R(407,5,81,27),Minimum=1,Maximum=999,Value=n,Enabled=sw.Checked,
                        AccessibleName=sw.Text+(en?" years":"年限"),BackColor=Tile,ForeColor=Ink,BorderStyle=BorderStyle.FixedSingle};
                    sw.CheckedChanged+=delegate{value.Enabled=sw.Checked;};
                    sw.Parent.Controls.Add(value);
                    Txt(sw.Parent,en?"years":"年",499,4,61,27,Accent);
                    return value;
                };
                var driftYears=years(drift,opt.DriftYears);
                var stayYears=years(same,opt.SameHostYears);
                Txt(form,opt.Manual?(en?"Manual restart is on. All endings wait for you.":"已开启「终局后手动重启」，所有终局都会等待点击。"):
                    (en?"Stellar collisions always end a system. Disabled timers have no effect.":"恒星相撞始终结束本轮。两项计时关闭时，主星更替没有固定时限。"),
                    22,548,568,33,Soft,caption);
                var cancel=Btn(form,en?"Cancel":"取消",330,597,120,34,form.Close);
                var apply=Btn(form,en?"Apply":"应用设置",463,597,127,34,()=>{
                    opt.RestartPlanet=planet.Checked;opt.ContinueAfterDeath=!death.Checked;opt.RestartBreakup=breakup.Checked;
                    opt.RandomExchange=random.Checked;opt.RestartRunaway=runaway.Checked;
                    opt.RestartDrift=drift.Checked;opt.DriftYears=(int)driftYears.Value;
                    opt.RestartSameHost=same.Checked;opt.SameHostYears=(int)stayYears.Value;
                    if(app.surface!=null)app.surface.World.ConfigureEvolution();
                    Changed();form.DialogResult=DialogResult.OK;
                });
                AccentButton(apply,true);form.AcceptButton=apply;form.CancelButton=cancel;
                return form;
            }
        }
    }
}
