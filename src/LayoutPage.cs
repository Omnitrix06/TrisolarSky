using System;
using System.Drawing;
using System.Windows.Forms;
namespace Trisolar {
sealed partial class Wallpaper {
    sealed partial class ControlDesk {
        int part;
        bool moving;
        string[] partNames;
        bool VisiblePart(int i){
            if(i==0)return opt.Suns||opt.Planet;
            if(opt.Clean)return false;
            if(i==1)return opt.Clock||opt.Date;
            if(i==2)return opt.Chronicle;
            if(opt.Minimal)return false;
            return i==3?opt.SkyEvents:i==4?opt.Stats||opt.Weather||opt.People:i==5?opt.SpeedBars:opt.SpeedGraph;
        }
        Rectangle Viewport(){
            var b=picture.ClientRectangle;
            if(picture.Image==null)return b;
            float f=Math.Min((float)b.Width/picture.Image.Width,(float)b.Height/picture.Image.Height);
            int w=(int)(picture.Image.Width*f),h=(int)(picture.Image.Height*f);
            return new Rectangle((b.Width-w)/2,(b.Height-h)/2,w,h);
        }
        bool Pinned(int i){return i==0&&opt.View==AutoFrame.CenteredZoom;}
        int Position(int i,bool horizontal){return Pinned(i)?500:opt.Pos(i,horizontal);}
        Point HandlePoint(int i,Rectangle r){
            return new Point(r.Left+r.Width*Position(i,true)/1000,r.Top+r.Height*Position(i,false)/1000);
        }
        void DrawAnchors(object sender,PaintEventArgs e){
            if(Selected!=3)return;
            var g=e.Graphics;var r=Viewport();
            using(var axis=new Pen(Color.FromArgb(110,Accent))){
                axis.DashStyle=System.Drawing.Drawing2D.DashStyle.Dash;
                g.DrawLine(axis,r.Left+r.Width/2,r.Top,r.Left+r.Width/2,r.Bottom);
                g.DrawLine(axis,r.Left,r.Top+r.Height/2,r.Right,r.Top+r.Height/2);
            }
            for(int i=0;i<=7;i++){
                int n=i==7?part:i;if(i<7&&(n==part||!VisiblePart(n)))continue;
                Point a=HandlePoint(n,r);int rad=S(n==part?8:4);
                using(var pen=new Pen(n==part?Accent:Soft,n==part?2:1))
                    g.DrawEllipse(pen,a.X-rad,a.Y-rad,2*rad,2*rad);
                if(n==part){
                    int w=TextRenderer.MeasureText(partNames[n],caption).Width+S(10),h=S(22);
                    int x=Math.Max(0,Math.Min(r.Right-w,a.X-w/2));
                    int y=a.Y>r.Top+S(38)?a.Y-S(36):a.Y+S(12);
                    TextRenderer.DrawText(g,partNames[n],caption,new Rectangle(x,y,w,h),Accent,Chosen,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
                }
            }
        }
        static int FromPixels(int location,int start,int length){
            int n=(int)Math.Round(1000.0*(location-start)/Math.Max(1,length));
            return Math.Abs(n-500)<10?500:Placement.Clamp(n,30,970);
        }
        void MovePart(Point p){
            if(Pinned(part))return;
            var r=Viewport();opt.SetPos(part,true,FromPixels(p.X,r.Left,r.Width));
            opt.SetPos(part,false,FromPixels(p.Y,r.Top,r.Height));Changed();
        }
        void LayoutPage(Panel p){
            bool en=opt.English;
            string[] preset=en?new[]{"Centered","Original","Stacked date"}:new[]{"经典居中","初版布局","日期分行"};
            for(int i=0;i<3;i++){
                int n=i;var b=Btn(p,preset[i],i*137,0,130,36,()=>{opt.Arrange(n);Changed();});
                updates.Add(()=>AccentButton(b,n==(opt.Place.Stacked?2:opt.Pos(0,false)==553?1:0)));
            }
            Txt(p,en?"Drag a handle in the preview or select a layer":"拖动预览中的圆点，或先选择要调整的元素",0,49,403,28,Soft,caption);
            partNames=en?new[]{"System","Clock","Civilization","Events","Climate","Speed bars","Graph"}:new[]{"星系","时钟日期","文明纪年","天象提示","纪元与温度","恒星速度条","速度曲线"};
            for(int i=0;i<7;i++){
                int n=i,x=i<4?103*i:137*(i-4);
                var b=Btn(p,partNames[n],x,i<4?83:126,i<4?95:130,36,()=>{part=n;});
                b.Font=caption;
                updates.Add(()=>{AccentButton(b,n==part);if(!VisiblePart(n)&&part!=n)b.ForeColor=Soft;});
            }
            var pos=Txt(p,"",0,176,400,28,Accent);
            var horizontal=Slider(p,en?"Horizontal":"水平位置",211,0,100,()=> (Position(part,true)+5)/10,v=>opt.SetPos(part,true,v*10));
            var vertical=Slider(p,en?"Vertical":"垂直位置",252,0,100,()=> (Position(part,false)+5)/10,v=>opt.SetPos(part,false,v*10));
            Slider(p,en?"Size":"大小",293,50,160,()=>opt.Magnify(part),v=>opt.SetSize(part,v));
            var centerX=Btn(p,en?"Center X":"水平居中",0,343,130,36,()=>{opt.SetPos(part,true,500);Changed();});
            var centerY=Btn(p,en?"Center Y":"垂直居中",137,343,130,36,()=>{opt.SetPos(part,false,500);Changed();});
            Btn(p,en?"Reset layer":"重置此项",274,343,130,36,()=>{
                var d=new Options();if(opt.Place.Stacked)d.Arrange(2);
                if(!Pinned(part)){opt.SetPos(part,true,d.Pos(part,true));opt.SetPos(part,false,d.Pos(part,false));}
                opt.SetSize(part,100);Changed();
            });
            var note=Txt(p,"",0,392,404,49,Soft,caption);
            Btn(p,en?"Display settings":"桌面元素",0,448,197,36,()=>Page(0));
            var centerSystem=Btn(p,en?"Center system":"星系回到正中",206,448,197,36,()=>{
                part=0;opt.SetPos(0,true,500);opt.SetPos(0,false,500);Changed();
            });
            updates.Add(()=>{
                if(Selected!=3)return;
                horizontal.Enabled=vertical.Enabled=centerX.Enabled=centerY.Enabled=!Pinned(part);
                centerSystem.Enabled=!Pinned(0);
                pos.Text=partNames[part]+"     X "+(Position(part,true)*.1).ToString("0.0")+"%     Y "+(Position(part,false)*.1).ToString("0.0")+"%";
                note.Text=Pinned(part)?(en?"Centered zoom locks the system to the screen centre. Size remains adjustable.":"居中缩放将星系锁在屏幕正中，可调节大小。切换视角后恢复原位置。"):VisiblePart(part)?(en?"Guides appear here only. Changes are saved automatically.":"靠近中线自动对齐，设置自动保存。辅助线仅在预览中显示。"):(en?"Hidden on desktop. Enable it in Display to see the result.":"这项已隐藏。可在「桌面元素」打开，或切换到「观测」后预览。");
                picture.Invalidate();
            });
            picture.Paint+=DrawAnchors;
            picture.MouseDown+=(sender,e)=>{
                if(Selected!=3||e.Button!=MouseButtons.Left)return;
                var r=Viewport();if(!r.Contains(e.Location))return;
                double best=S(17)*S(17);int hit=-1;
                for(int i=0;i<7;i++)if(VisiblePart(i)||i==part){
                    Point a=HandlePoint(i,r);double dx=e.X-a.X,dy=e.Y-a.Y,sq=dx*dx+dy*dy;
                    if(sq<best){best=sq;hit=i;}
                }
                if(hit>=0){part=hit;Sync();}else MovePart(e.Location);
                picture.Capture=moving=true;
            };
            picture.MouseMove+=(sender,e)=>{if(Selected==3&&moving&&picture.Capture&&e.Button==MouseButtons.Left)MovePart(e.Location);};
            picture.MouseUp+=(sender,e)=>{moving=picture.Capture=false;};
        }
    }
}
}
