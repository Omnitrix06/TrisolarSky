using System;
using System.Drawing;

namespace Trisolar
{
    sealed partial class Scene:IDisposable
    {
        int w,h;
        float scale, cx, cy;
        public Options O;
        public Universe U;
        Hud hud;
        public Backdrop SkyLayer;
        uint[] tex=new uint[5];
        double azimuth,tilt,roll,zoom,extent,angle;
        double lookX,lookY;
        float fade=1;
        V[] points=new V[Universe.Capacity+2],normal=new V[Universe.Capacity+2],star=new V[4];
        float[] mesh=new float[(Universe.Capacity+2)*14];
        int[] order={0,1,2,3};
        readonly float[,] color=new float[4,3];
        readonly int[] applied={-2,-2,-2,-2};
        void SyncColors(){
            for(int i=0;i<4;i++)if(applied[i]!=O.BodyColors[i]){
                applied[i]=O.BodyColors[i];
                Color c=O.BodyColor(i);
                color[i,0]=c.R/255f;color[i,1]=c.G/255f;color[i,2]=c.B/255f;
                hud.SetColor(i,O);
            }
        }
        readonly float[] sizes={8.5f,6.1f,7.3f,3.75f};
        V right,down,front;
        double k;
        V origin;
        // In a fixed live view, a historical point always has the same screen coordinates.
        bool CenteredZoom {get{return O.View==AutoFrame.CenteredZoom&&Example<0;}}
        bool LockedOrigin {get{return (O.View==0&&Example<0)||CenteredZoom;}}
        double Framing(){
            double minimum=U.Mode==1?2.1:1.75;
            if(LockedOrigin)return minimum;
            if(U.F.Path.Policy!=Evolution.Loop)return U.F.Path.Frame(U.F,minimum);
            for(int i=0;i<4;i++)minimum=Math.Max(minimum,U.P[i].Length);
            return minimum;
        }
        internal void ConfigureEvolution(){
            Live.ConfigureEvolution(O);
            if(!Live.Ended(O)||Live.WaitingForUser(O)){waiting=0;if(Example<0)fade=1;}
            Refresh();
        }
        public Scene(int width,int height,Options settings)
        {
            O=settings;O.InitTails();
            Resize(width,height);
            NewSystem(); azimuth=O.Azimuth;tilt=O.Incline;roll=O.Roll;
            zoom=O.Zoom;
        }
        public void Resize(int width,int height)
        {
            if(w==width && h==height)return;
            float nextScale=Math.Min(height/1080f,width/1340f);
            var nextHud=new Hud(width,height,nextScale);
            if(hud!=null)hud.Dispose();
            var previous=SkyLayer;
            SkyLayer=new Backdrop(width,height);
            if(previous!=null){
                SkyLayer.seconds=previous.seconds;SkyLayer.phase=previous.phase;
                previous.Dispose();
            }
            w=width;h=height;scale=nextScale;cx=w*.5f;cy=h*.553f;
            hud=nextHud;
            for(int i=0;i<4;i++)applied[i]=-2;
        }
        public void Refresh(){hud.Invalidate();}
        public int QuickPage;
        public bool Suspended;
        public int QuickHit(double x,double y){return hud.QuickHit(x,y,O,QuickPage);}
        bool ObserveHud {get{return !O.Clean&&focus<1&&(!O.Minimal||(Example>=0&&Split==null&&focus==0));}}
        public Universe Live {get{return Example<0?U:live;}}
        public void NewSystem(bool successor=false){
            QuickPage=0;EndSample();Split=null;fade=1;waiting=0;
            var old=U;
            int firstCivilization=successor?old.Civilization+1:1;
            if(O.Mode==4){
                if(!O.Custom&&O.RandomExchange)O.Seed=Universe.FreshExchange(old==null?O.Seed:old.Seed);
                else if(O.Seed>Universe.ExchangeCount)O.Seed=1;
            }
            U=new Universe(O.Mode==3?2:O.Mode,O.Seed,0,firstCivilization,O,old==null?null:old.Track);
            // A manual restart has the same empty history as a new save.
            if(!successor)History.Clear();
            else{
                U.Counts.Inherit(old.Counts);U.Book=old.Book;
                U.PreviousEnd=old.EndReason(O.English)+"  →  "+U.Counts.SystemLabel(O.English);U.NoticeSeconds=2.6;
                U.Book.Note(old.EndReason(false)+" → "+U.Counts.SystemLabel(false)+" · "+(U.Custom?"自定义":"种子 "+U.Seed)+" · 第 "+U.Civilization+" 号文明");
            }
            extent=Framing();
            hud.NewOrbit();
        }
        // A new graphics context is still the same running process.
        public void ContinueFrom(Scene old){
            U=old.U;O.Seed=U.Seed;Split=old.Split;waiting=old.waiting;extent=old.extent;fade=old.fade;angle=old.angle;
            azimuth=old.azimuth;tilt=old.tilt;roll=old.roll;zoom=old.zoom;
            SkyLayer.seconds=old.SkyLayer.seconds;SkyLayer.phase=old.SkyLayer.phase;
            foreach(var line in old.History)History.Enqueue(line);
        }
        const double FollowX=.60,FollowY=.45;
        public void Pointer(double x,double y,int dx,int dy)
        {
            // Keep the orbit phase and framing. Count pointer motion only once in follow mode.
            if(dx!=0||dy!=0){
                O.Azimuth+=dx*.005-(O.View==2?(x-lookX)*FollowX:0);
                double delta=dy*.005-(O.View==2?(y-lookY)*FollowY:0);
                O.Incline=Math.Max(-1.51,Math.Min(1.51,O.Incline+delta));
            }
            if(O.View==2){lookX=x;lookY=y;}
        }
        public void Advance(double seconds,bool paused,bool dragging=false,bool visible=true)
        {
            double smooth=1-Math.Exp(-seconds*4);
            if(!paused){
                var previous=U;
                bool dead=U.Dead,broken=U.Shattered;
                if(visible&&Example<0&&U.NoticeSeconds>0)U.NoticeSeconds-=seconds;
                Evolve(seconds);
                if(previous==U&&preparing==null){
                    if((!dead&&U.Dead)||(!broken&&U.Shattered))U.EndSeconds=0;
                    else if(U.EndSeconds<6)U.EndSeconds+=seconds;
                }
                SkyLayer.Advance(seconds,O);
                if(!dragging&&(O.View==1||CenteredZoom))angle+=seconds*.042;
            }
            double target=Framing();
            extent=LockedOrigin?target:extent+(target-extent)*(1-Math.Exp(-seconds*(target>extent?2.7:.25)));
            zoom+=(O.Zoom-zoom)*smooth;
            azimuth+=(O.Azimuth+angle+(O.View==2?lookX*FollowX:0)-azimuth)*smooth;
            tilt+=(O.Incline+(O.View==2?lookY*FollowY:0)-tilt)*smooth;
            roll+=(O.Roll-roll)*smooth;
        }
        public void FreezeView()
        {
            O.Azimuth=azimuth;O.Incline=tilt;O.View=0;angle=0;
        }
        readonly AutoFrame fit=new AutoFrame();
        Evolution framed;
        void Camera(double now)
        {
            var centre=U.F.Path.Centre;
            origin=LockedOrigin||U.F.Path.Policy==Evolution.Loop?new V():new V(centre[0],centre[1],centre[2]);
            double inc=U.Mode==1?tilt-.4:tilt;
            right=new V(1,0,0).Rz(-roll).Rx(-inc).Rz(-azimuth);
            down=new V(0,1,0).Rz(-roll).Rx(-inc).Rz(-azimuth);
            front=new V(0,0,1).Rx(-inc).Rz(-azimuth);
            k=Math.Min(w*.366,h*.426)*zoom/extent;
            if(!LockedOrigin&&!O.Clean && (O.Top||O.Bottom)) {
                double bound=.0;
                for(int i=0;i<4;i++) {
                    V s=Project(U.P[i]);
                    double weight=U.F.Path.Policy==Evolution.Loop?1:Math.Max(0,Math.Min(1,2-(U.P[i]-origin).Length/extent));
                    bound=Math.Max(bound,Math.Abs(s.Y-cy)*weight*weight);
                }
                double limit=h*(O.Place.Stacked?.222:.265);
                if(bound>limit)k*=limit/bound;
            }
            k*=O.Magnify(0)*.01;
            if(Example>=0||O.View==0||(!CenteredZoom&&!O.FitBodies)){fit.Reset();return;}
            if(framed!=U.F.Path){fit.Reset();framed=U.F.Path;}
            fit.Begin();
            for(int i=0;i<4;i++)if(i==3?O.Planet:O.Suns){
                V p=Wide(Split==null?U.P[i]:Split.Location(i));
                fit.Add((p.X-cx)/w,(p.Y-cy)/h);
            }
            fit.Fit(now,cx/w,cy/h,CenteredZoom);
            double wide=1-EndFocus;
            cx+=(float)(fit.X*w*wide);cy+=(float)(fit.Y*h*wide);
            k*=1+(fit.Scale-1)*wide;
        }
        V Project(V p){
            V q=Wide(p);
            if(focus<=0)return q;
            return new V(cx+(q.X-cx-pan.X*focus)*lens,cy+(q.Y-cy-pan.Y*focus)*lens,q.Z);
        }
        V Wide(V p){
            p-=origin;
            double x=right.X*p.X+right.Y*p.Y+right.Z*p.Z;
            double y=down.X*p.X+down.Y*p.Y+down.Z*p.Z;
            double z=front.X*p.X+front.Y*p.Y+front.Z*p.Z;
            double depth=1/(1-.165*Math.Max(-2,Math.Min(2,z/extent)));
            return new V(cx+x*depth*k,cy+y*depth*k,depth);
        }
        void Pair(int idx,V p,V n,double d,float r,float g,float b)
        {
            int a=idx*14;
            mesh[a]=mesh[a+7]=r;mesh[a+1]=mesh[a+8]=g;mesh[a+2]=mesh[a+9]=b;mesh[a+3]=mesh[a+10]=1;
            mesh[a+4]=(float)(p.X+n.X*d);mesh[a+5]=(float)(p.Y+n.Y*d);
            mesh[a+11]=(float)(p.X-n.X*d);mesh[a+12]=(float)(p.Y-n.Y*d);
            mesh[a+6]=0;mesh[a+13]=1;
        }
        uint Sprite(int id){
            if(tex[id]==0)using(var b=Sky.Sprite(id==0?512:192,id))tex[id]=GL.Upload(b);
            return tex[id];
        }
        void Trail(int body)
        {
            TailStyle style=O.Tails[body];
            int count=Math.Min(U.Count,style.Samples);
            if(count<2)return;
            float r=color[body,0],g=color[body,1],b=color[body,2];
            if(style.Rgb>=0){
                r=(style.Rgb>>16&255)/255f;g=(style.Rgb>>8&255)/255f;b=(style.Rgb&255)/255f;
            }
            for(int i=0;i<count;i++)points[i]=Project(U.Track[body,(U.Head-count+i+Universe.Capacity)%Universe.Capacity]);
            if((star[body]-points[count-1]).Sq>.00001)points[count++]=star[body];
            for(int i=0;i<count;i++){
                V diff=points[Math.Min(i+1,count-1)]-points[Math.Max(0,i-1)];
                double len=Math.Max(.00001,Math.Sqrt(diff.X*diff.X+diff.Y*diff.Y));
                normal[i]=new V(-diff.Y/len,diff.X/len,len);
            }
            GL.Bind(Sprite(4));
            for(int i=0;i<count;i++){
                double t=i/(double)(count-1);
                double width=scale*(2.75+4.64*t)*points[i].Z;
                float lum=(float)(style.Intensity(t)*fade*(1-.85*focus)*Math.Min(1,width/4.05));
                if(i>0 && i<count-2)lum*=(float)Math.Min(1,.21+normal[i].Z/(scale*.72));
                Pair(i,points[i],normal[i],Math.Max(1.85,Math.Max(4.05,width)*style.Width*.01),lum*r,lum*g,lum*b);
            }
            GL.Strip(mesh,count*2);
        }
        void Flare(int id,float x,float y,float rad,float r,float g,float b,float gain)
        {
            if(Composition.Current!=null){
                var path=Composition.Current;
                path.Light(path.Next(),id,x,y,rad,r*gain,g*gain,b*gain,fade);return;
            }
            GL.Bind(Sprite(id));GL.Tint(r*gain,g*gain,b*gain);GL.Box(x-rad,y-rad,rad*2,rad*2);
        }
        void Sun(int i)
        {
            float x=(float)star[i].X,y=(float)star[i].Y;
            float s=(float)star[i].Z*sizes[i]*scale;
            float r=color[i,0],g=color[i,1],b=color[i,2],a=Composition.Current==null?fade*(1-focus):1;
            if(applied[i]>=0){
                if(O.Halos)Flare(i==3?3:0,x,y,s*(i==3?11:24),r,g,b,a*.30f);
                Flare(1,x,y,s*(i==3?2.4f:3.35f),r,g,b,a*.34f);
                Flare(2,x,y,s*1.46f,r,g,b,a*(O.Halos?.54f:.76f));
            }else if(i!=3){
                if(O.Halos){
                    float pulse=(float)(.98+.026*Math.Sin(U.Time*2.5+i*2.8)+.026*Math.Sin(U.Time*3.4+i*1.7));
                    Flare(0,x,y,s*24*pulse,r,g*.84f,b*.73f,a*.95f);
                }
                Flare(1,x,y,s*3.35f,r,g*.82f,b*.76f,a*.80f);
                Flare(2,x,y,s*1.46f,1,1,.99f,a);
            }else{
                if(O.Halos)Flare(3,x,y,s*11,.14f,.52f,1,a);
                Flare(1,x,y,s*2.4f,.20f,.84f,1f,a*.8f);
                Flare(2,x,y,s*1.46f,.63f,.98f,1,a);
            }
        }
        internal bool VisibleTrails {
            get{
                for(int i=0;i<4;i++)if(O.Tails[i].Visible&&(i==3?O.Planet:O.Suns))return true;
                return false;
            }
        }
        internal bool CanCompose {
            get{return O.Background<2&&EndFocus==0&&!O.FullRedraw&&!VisibleTrails;}
        }
        public void Draw(DateTime now)
        {
            SyncColors();
            var retained=Composition.Current;
            if(retained==null)SkyLayer.Draw(O);else SkyLayer.Compose(O,retained,now.Ticks);
            if(CenteredZoom){cx=w*.5f;cy=h*.5f;}
            else{cx=w*O.Pos(0,true)*.001f;cy=h*O.Pos(0,false)*.001f;}
            focus=0;Camera(now.Ticks*1e-7);FocusCamera();
            if(ObserveHud&&O.Guide)hud.Grid(cx,cy,O.InfoOpacity*.01f*(1-focus),k);
            if(retained==null)GL.Plus();
            for(int i=0;i<4;i++){
                star[i]=Project(Split==null?U.P[i]:Split.Location(i));
                if((i==3?O.Planet:O.Suns)&&O.Tails[i].Visible)Trail(i);
            }
            for(int i=1;i<4;i++)for(int j=i;j>0&&star[order[j]].Z<star[order[j-1]].Z;j--){
                int tmp=order[j];order[j]=order[j-1];order[j-1]=tmp;
            }
            // Keep the expensive light textures in stable slots when an event starts.
            if(retained!=null){for(int i=0;i<4;i++)if(i==3?(O.Planet&&Split==null):O.Suns)Sun(i);}
            if(ObserveHud && O.EventLines && O.Suns && O.Planet && Split==null&&focus<.2f)Signals();
            if(retained==null&&focus<1)foreach(int i in order)if(i==3?(O.Planet&&Split==null&&focus==0):O.Suns)Sun(i);
            if(O.Planet&&(focus>0||Split!=null))DrawField();else ReleaseField();
            if(ObserveHud&&O.StarNames&&O.Suns)hud.Names(star,O.InfoOpacity*.01f*fade*(1-focus));
            if(focus>.08f&&!O.Clean&&O.Suns)Overview();
            hud.VisibleFlags=0;
            if(!O.Clean&&O.TrackDistant&&focus<.05f&&QuickPage==0&&Split==null)
                hud.Beacons(U,O,star,cx,cy,fade);
            V tag=star[3]+new V(51,-42)*scale;
            double clearance=5000;
            if(ObserveHud&&O.Suns&&O.Marker)for(int i=0;i<3;i++)clearance=Math.Min(clearance,(tag-star[i]).Length/scale);
            hud.Draw(U,O,now,(float)star[3].X,(float)star[3].Y,fade,(float)Math.Min(1,Math.Max(0,(clearance-49)/40))*(1-focus),preparing==null?Example:-1,focus>.2f,QuickPage,Suspended);
            hud.ClosePair(this,star,now.Ticks,fade,Example<0&&preparing==null&&!CloseupActive&&QuickPage==0);
        }
        internal void ReleaseGraphics(bool disposing=false){
            hud.Dispose();SkyLayer.ReleaseGraphics();
            ReleaseField();
            if(map!=null){map.Dispose();map=null;}
            for(int i=0;i<tex.Length;i++)GL.Free(ref tex[i]);
            if(disposing)return;
            // Hud allocates its bitmaps lazily. Keep the simulation, camera and
            // sample state intact even if an orbit is edited while sleeping.
            hud=new Hud(w,h,scale);
            for(int i=0;i<4;i++)applied[i]=-2;
        }
        public void Dispose(){ReleaseGraphics(true);SkyLayer.Dispose();}
    }
}
