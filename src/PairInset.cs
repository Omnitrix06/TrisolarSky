using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;

namespace Trisolar {
    // Use the final projected centres, including perspective and camera zoom.
    // Distance in AU is a separate measurement of the two simulation positions.
    sealed class PairTracker {
        public int A=-1,B=-1;
        public double X,Y;
        public float Opacity;
        public bool Overlap;
        long onset,previous=-1;
        public void Clear(){A=B=-1;Opacity=0;previous=-1;}
        public bool Find(V[] pos,int count,int w,int h,double unit,long ms){
            long elapsed=previous<0?long.MaxValue:ms-previous;previous=ms;
            double nearest=double.PositiveInfinity,held=nearest;
            int a=-1,b=-1;
            for(int i=0;i<count;i++){
                if(pos[i].X<0||pos[i].X>w||pos[i].Y<0||pos[i].Y>h)continue;
                for(int j=i+1;j<count;j++){
                    if(pos[j].X<0||pos[j].X>w||pos[j].Y<0||pos[j].Y>h)continue;
                    double dx=pos[j].X-pos[i].X,dy=pos[j].Y-pos[i].Y,q=dx*dx+dy*dy;
                    if(i==A&&j==B)held=q;
                    if(q<nearest){a=i;b=j;nearest=q;}
                }
            }
            // Keep the current pair in a wider release band. Require a 20% lead to switch.
            double enter=56*56*unit*unit,leave=76*76*unit*unit;
            if(held<leave&&(nearest>enter||nearest>=held*.64)){a=A;b=B;nearest=held;}
            else if(nearest>enter){A=B=-1;Opacity=0;return false;}
            // A one-shot preview or wake-up may have no second frame to complete a fade.
            if(elapsed>180||elapsed<0)onset=ms-120;
            else if(A<0)onset=ms;
            A=a;B=b;
            double d=Math.Sqrt(nearest)/unit;
            Opacity=(float)Math.Min(Math.Min(1,(ms-onset)/120.0),(76-d)/20);
            Overlap=d<.5;
            if(Overlap){X=52;Y=0;} // Explicitly labelled comparison when no direction is resolvable.
            else{
                double dx=pos[b].X-pos[a].X,dy=pos[b].Y-pos[a].Y;
                double k=(27+.11*d)/Math.Sqrt(dx*dx*.27+dy*dy);
                X=dx*k;Y=dy*k;
            }
            return true;
        }
    }

    sealed partial class Hud {
        internal readonly PairTracker pair=new PairTracker();
        readonly Layer[] dots=new Layer[4];
        Layer pairPanel;
        int panelKey=-1;
        long readAt=-1,reading=-1;
        bool fullPanel,pairEnglish,overlap;
        void ClearDot(int i){
            if(dots[i]!=null){dots[i].Dispose();dots[i]=null;}
            panelKey=-1;
        }
        void Dot(int i,Options o){
            var color=o.BodyColor(i);
            var layer=dots[i]=new Layer(64,68,scale);
            layer.Redraw(g=>{
                float r=i==3?6:9;
                using(var path=new GraphicsPath()){
                    path.AddEllipse(4,0,56,56);
                    using(var glow=new PathGradientBrush(path)){
                        glow.CenterColor=Color.FromArgb(185,color);
                        glow.SurroundColors=new[]{Color.FromArgb(0,color)};
                        g.FillPath(glow,path);
                    }
                }
                using(var brush=new SolidBrush(color))g.FillEllipse(brush,32-r,28-r,2*r,2*r);
                using(var brush=new SolidBrush(Color.FromArgb(i==3?130:205,White)))
                    g.FillEllipse(brush,32-r*.72f,28-r*.72f,r*1.44f,r*1.44f);
                Label(g,i==3?(o.English?"Planet":"行星"):"αβγ"[i].ToString(),32,51,i==3?15:20,
                      i==3?"Microsoft YaHei UI":"Segoe UI",Ice,235);
            });
        }
        void Panel(Graphics g){
            using(var bg=new SolidBrush(Color.FromArgb(221,6,15,29)))g.FillRectangle(bg,1,1,230,162);
            if(fullPanel){
                using(var p=new Pen(Color.FromArgb(82,Muted))){
                    g.DrawRectangle(p,1,1,230,162);g.DrawLine(p,13,35,219,35);
                    for(int y=50;y<=150;y+=10){
                        float tick=y==100?10:5;
                        g.DrawLine(p,2,y,2+tick,y);g.DrawLine(p,230,y,230-tick,y);
                    }
                }
                Label(g,overlap?(pairEnglish?"Overlap":"投影重叠"):(pairEnglish?"Close-up":"局部放大"),
                      14,18,15,"Microsoft YaHei UI",Ice,225,StringAlignment.Near);
            }
            Label(g,"3D   "+(reading*.001).ToString("0.000",CultureInfo.InvariantCulture)+" AU",
                  218,18,16,"Segoe UI",White,240,StringAlignment.Far);
        }
        internal void ClosePair(Universe u,Options o,V[] pos,long ticks,float fade,bool live){
            if(!live||!o.PairInset||!o.SpeedBars||o.Clean||o.Minimal||!o.Suns){pair.Clear();return;}
            long ms=ticks/TimeSpan.TicksPerMillisecond;
            if(!pair.Find(pos,o.Planet&&!u.Shattered?4:3,w,h,scale,ms))return;
            if(pair.Opacity<=0||fade<=0)return;
            if(pairEnglish!=o.English){pairEnglish=o.English;ClearDot(3);}
            int key=pair.A*4+pair.B;
            fullPanel=panelKey<0||overlap!=pair.Overlap;
            if(fullPanel||key!=panelKey||ms-readAt>=100||ms<readAt){
                long value=(long)Math.Round((u.P[pair.A]-u.P[pair.B]).Length*Flight.AU*1000);
                if(fullPanel||value!=reading){
                    reading=value;overlap=pair.Overlap;
                    if(pairPanel==null)pairPanel=new Layer(232,164,scale);
                    pairPanel.Paint(Panel,fullPanel?RectangleF.Empty:new RectangleF(88,3,138,30));
                }
                panelKey=key;readAt=ms;
            }
            float gap=72*scale*o.InfoSize*.01f*o.Magnify(5)*.01f;
            float z=Math.Min(1.6f,Math.Max(.8f,gap/(72*scale))),k=scale*z;
            float left=Math.Max(6*k,Math.Min(w-238*k,Px(o,5)-116*k));
            float y=Py(o,5),top=y>=gap+170*k?y-gap-164*k:y+gap;
            float alpha=fade*o.InfoOpacity*.01f*pair.Opacity;
            left=(float)Math.Round(left);top=(float)Math.Round(top);
            pairPanel.Place(left,top,alpha,z);
            for(int j=0;j<2;j++){
                int i=j==0?pair.A:pair.B,sign=j==0?-1:1;
                if(dots[i]==null)Dot(i,o);
                dots[i].Place(left+(84+sign*(float)pair.X)*k,top+(62+sign*(float)pair.Y)*k,alpha,z);
            }
        }
    }
}
