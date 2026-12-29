using System;
using System.Drawing;

namespace Trisolar {
    sealed partial class Scene {
        void SystemFrame(SystemShot shot,long ms){
            bool impact=shot.Kind==SystemShot.Contact;
            double frame=shot.Cursor();
            float x=w*.5f,y=h*.5f,r=Math.Min(342*scale,w*.345f-220*scale),alpha=focus*fade;
            GL.Plus();
            for(int i=0;i<4;i++)if((shot.Mask&(1<<i))!=0){
                int last=(int)Math.Ceiling(frame);
                for(int j=0;j<=last;j++){
                    double n=Math.Min(j,frame);
                    points[j]=new V(x+r*shot.At(n,i,0),y+r*shot.At(n,i,1));
                }
                if(last>0){
                    for(int j=0;j<=last;j++){
                        V d=points[Math.Min(last,j+1)]-points[Math.Max(0,j-1)];
                        float a=(float)((.16+.78*j/last)*alpha);
                        Pair(j,points[j],new V(-d.Y,d.X).Unit,3.8*scale,a*color[i,0],a*color[i,1],a*color[i,2]);
                    }
                    GL.Bind(Sprite(4));GL.Strip(mesh,(last+1)*2);
                }
                float u=(float)points[last].X,v=(float)points[last].Y;
                if(impact){
                    hud.pair.R[i]=U.F.Radius[i]*r/(scale*shot.Span);
                    hud.Disc(this,i,u,v,scale,alpha,ms);
                    GL.Plus();
                }else{
                    float size=(i==3?6.8f:9f)*scale;
                    if(O.Halos)Flare(i==3?3:0,u,v,15*size,color[i,0],color[i,1],color[i,2],alpha*.9f);
                    Flare(1,u,v,3.4f*size,color[i,0],color[i,1],color[i,2],alpha);
                    Flare(2,u,v,1.4f*size,1,1,1,alpha*.88f);
                }
            }
            if(O.Clean||!O.SkyEvents)return;
            float ink=alpha*O.InfoOpacity*.01f;
            hud.ShotCaption(this,shot,x,y+321*scale,ink);
            if(!impact){
                int i=shot.A;
                float u=x+r*(float)shot.At(frame,i,0),v=y+r*(float)shot.At(frame,i,1);
                GL.Leader(u+11*scale,v-11*scale,29*scale,-29*scale,1.25f*scale,ink*.8f);
                hud.ShotTag(this,shot,u+40*scale,v-40*scale,ink);
            }
            GL.Leader(x-141*scale,y+377*scale,282*scale,0,1.4f*scale,.26f*ink);
            GL.Leader(x-141*scale,y+377*scale,282*scale*(float)Math.Min(1,shot.Seconds/5),0,1.6f*scale,.9f*ink);
        }
    }
    sealed partial class Hud {
        Layer shotCaption,shotTag;
        SystemShot shownShot;
        bool shotEnglish;
        void ReleaseShot(){
            shownShot=null;
            if(shotCaption!=null){shotCaption.Dispose();shotCaption=null;}
            if(shotTag!=null){shotTag.Dispose();shotTag=null;}
        }
        internal void ShotTag(Scene scene,SystemShot s,float x,float y,float alpha){
            if(shotTag==null){
                shotTag=new Layer(112,42,scale);
                shotTag.Redraw(g=>Label(g,Body(s.A,scene.O.English),5,17,18,"Microsoft YaHei UI",Ice,243,StringAlignment.Near));
            }
            shotTag.Place((float)Math.Round(x),(float)Math.Round(y-20*scale),alpha,1);
        }
        internal void ShotCaption(Scene scene,SystemShot s,float x,float y,float alpha){
            bool en=scene.O.English,preview=scene.Example>=13;
            if(shownShot!=s||shotEnglish!=en){
                ReleaseShot();
                shotCaption=new Layer(840,88,scale);
                shownShot=s;shotEnglish=en;
                string title,detail;
                if(s.Kind==SystemShot.Contact){
                    title=(en?"Stellar collision":"恒星相撞")+"    "+Body(s.A,en)+"  ×  "+Body(s.B,en);
                    detail=(en?"At contact   ·   Centre distance  ":"接触时    ·    星心距  ")+(s.Distance*Flight.KM/Flight.AU).ToString("N0")+" km"+
                        (en?"    ·    Relative speed  ":"    ·    相对速度  ")+s.Speed.ToString("F1")+" km/s";
                }else{
                    bool planet=s.Kind==SystemShot.Planet;
                    title=planet?(en?"Planet escape":"行星持续逃逸"):(en?"Triple breakup   ·   ":"三星系统瓦解    ·    ")+Body(s.A,en)+(en?" departs":" 星逃逸");
                    detail=(en?"At confirmation   ·   ":"确认时    ·    ")+(planet?(en?"From stellar barycentre  ":"距三星质心  "):(en?"From pair barycentre  ":"距双星质心  "))+
                        s.Distance.ToString("F2")+" AU"+(en?"   ·   Outward  ":"    ·    径向远离  ")+s.Speed.ToString("F2")+" km/s";
                }
                title=(preview?(en?"Preview     /     ":"预览    /    "):(en?"Replay     /     ":"轨迹回放    /    "))+title;
                shotCaption.Redraw(g=>{
                    Label(g,title,420,21,25,"Microsoft YaHei UI",White,244);
                    Label(g,detail,420,65,18,"Microsoft YaHei UI",Ice,216,maxWidth:824);
                });
            }
            shotCaption.At(x,y,alpha);
        }
    }
}
