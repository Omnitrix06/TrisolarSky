using System.Drawing;
using System.Windows.Forms;

namespace Trisolar {
    // The Android build also uses these descriptions, with touch controls instead of the mouse.
    static class ModeGuide {
        internal static string[] Lines(int page,bool en,bool touch){
            if(page==0)return en?new[]{
                "Orbit|How the system starts",
                "Binary|Two stars orbit each other. The planet starts around the third star, so you can watch long stretches with one host.",
                "Figure eight|Three equal stars follow an approximate figure eight. The planet starts outside the pattern and can disturb it.",
                "Chaotic|Three stars pull on one another. The planet can change hosts, drift away or be captured again.",
                "Eras|Seven sets of starting conditions run in sequence, including close passes and tidal disruption. Each evolves live.",
                "Exchange|Eight live systems with three equal stars. Continuous evolution by default. Optional timers limit drift or a stay with one star. Custom starts have no timers."
            }:new[]{
                "轨道模式|决定星系从什么样的轨道开始",
                "双星伴行|两颗恒星互绕，行星起初绕第三颗恒星运行。适合观察行星长期围绕同一颗太阳时，温度和纪元怎样变化。",
                "八字轨道|三颗等质量恒星沿近似八字形的路径追逐。行星从外围出发，它的引力也会扰动这条轨道。",
                "混沌三体|三颗恒星相互扰动。行星可能在恒星之间转移、远离星系，或被另一颗恒星重新捕获。",
                "纪元变迁|按顺序使用 7 组初始条件，每组都实时演算。更容易看到红矮星近掠、恒星吞噬和白矮星引起的潮汐解体。",
                "主星更替|三颗等质量恒星先后捕获行星，允许短暂交接。8 组初值只决定起点，默认不限时。可选漂移或同一主星的重启年限。自定义初值不受计时限制。"
            };
            if(page==1)return en?new[]{
                "Camera|Changes the view only. The orbit and save stay the same.",
                "Fixed|Locks the camera, centre and scale. Old trail points stay put. Distant bodies can leave the screen.",
                "Slow orbit|Turns once in about 150 seconds. Trails turn with the camera. Fit all four may pan and zoom.",
                touch?"Follow touch|Drag on the home screen to look around. Some launchers intercept swipes.":"Follow mouse|Move the pointer to tilt and turn the camera. Fit all four may pan and zoom.",
                "Centered zoom|The rings stay centred while the view rotates slowly. The camera zooms out for distant visible bodies and back in on return."
            }:new[]{
                "观测视角|只改变看星系的方式，轨道与存档保持不变",
                "固定视角|锁定朝向、中心与比例。适合对照旧尾迹，天体飞远时可能离开屏幕。四星自动入镜在这里不生效。",
                "缓慢环绕|约 150 秒绕一圈。尾迹跟着镜头一起转。开启四星自动入镜后，镜头会先平移，需要时再拉远。",
                touch?"跟随触摸|在主屏滑动，改变观察方向。部分桌面会拦截滑动手势。可配合四星自动入镜。":"跟随鼠标|移动鼠标改变观察方向，方便分辨看起来重叠的星体。可配合四星自动入镜。",
                "居中缩放|两圈和十字固定在屏幕正中，视角缓慢环绕。可见天体靠近边缘时自动拉远，返回后逐渐拉近。"
            };
            return en?new[]{
                "Evolution|When to end the current system",
                "Novel|Distant stars may return. A bound pair and a third star escaping for at least two years with 20% more separation can end the system.",
                "Natural|Continue after stellar escape. You may see a binary, an escaping star or a wandering planet for a long time.",
                "Loop|Any body crossing the observation radius ends the system. The optional cage reflects bodies at the boundary instead.",
                "All three|Stellar collisions end the run. Planet loss can hold the last frame. Civilization loss allows recovery by default. See restart rules."
            }:new[]{
                "星系演化|决定什么时候结束当前星系",
                "小说模式|越过观测半径后继续追踪。若两星仍互相束缚，第三颗达到逃逸条件至少 2 个模拟年，且距离再增至少 20%，判定三星瓦解，默认换组，可关闭。",
                "自然演化|恒星逃逸后也继续计算。你可能长期看到双星和远去的第三颗恒星，也可能看到行星流浪或重新被捕获。",
                "循环观赏|任何天体越过观测半径就结束本轮，默认半径为 10.75 AU。仅此模式可打开引力牢笼，让天体在边界人为反弹。",
                "共同规则|恒星相撞结束本轮。行星毁灭可选自动重启或等待点击。文明毁灭后默认继续，条件合适仍可重生。重启条件可单独设置。"
            };
        }
    }
    sealed partial class Wallpaper {
        sealed partial class ControlDesk {
            void Explain(Panel p,int y,int page){
                var b=new LinkLabel{Text=opt.English?"Guide":"选项说明",Bounds=R(322,y,82,21),Font=caption,
                    TextAlign=ContentAlignment.MiddleCenter,BackColor=Tile,LinkColor=Accent,ActiveLinkColor=Ink,
                    LinkBehavior=LinkBehavior.HoverUnderline};
                b.LinkClicked+=delegate{using(var f=Guide(page))f.ShowDialog(this);};
                p.Controls.Add(b);
                b.AccessibleName=ModeGuide.Lines(page,opt.English,false)[0].Split('|')[0]+" "+b.Text;
            }
            internal Form Guide(int page){
                var lines=ModeGuide.Lines(page,opt.English,false);
                int current=page==0?(opt.Custom?-1:opt.Mode):page==1?opt.View:opt.EvolutionMode;
                var header=lines[0].Split('|');
                int extra=page==0?77:0;
                var form=new Form{Text=header[0],ClientSize=R(0,0,658,428+extra).Size,AutoScaleMode=AutoScaleMode.None,
                    ShowInTaskbar=false,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,
                    StartPosition=FormStartPosition.CenterParent,BackColor=Night,ForeColor=Ink};
                Txt(form,header[0],22,13,146,39,Ink,title);
                Txt(form,header[1],170,13,468,39,Soft);
                for(int i=1;i<lines.Length;i++){
                    var row=lines[i].Split('|');
                    bool selected=i-1==current;
                    var box=new Panel{Bounds=R(20,63+77*(i-1),618,71),BackColor=selected?Chosen:Dark};
                    Txt(box,row[0],14,0,112,71,selected?Accent:Ink);
                    Txt(box,row[1],129,0,473,71,selected?Ink:Soft);
                    form.Controls.Add(box);
                }
                Txt(form,opt.English?"Highlighted row shows the active setting.":current<0?"正在使用自定义初值。":"高亮行是当前选项。查看说明不会切换模式。",22,377+extra,493,36,Soft,caption);
                var done=Btn(form,opt.English?"Close":"知道了",524,378+extra,114,34,form.Close);
                form.CancelButton=done;form.AcceptButton=done;
                return form;
            }
        }
    }
}
