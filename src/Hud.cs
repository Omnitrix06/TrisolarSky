using System;
using System.Drawing;
using System.Collections.Generic;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;

namespace Trisolar
{
    sealed class Layer:IDisposable
    {
        Bitmap canvas;
        internal Bitmap Canvas {get{return canvas;}}
        uint tex;
        int revision,uploaded;
        float scale;
        readonly int W,H;
        public Layer(float w,float h,float s)
        {
            W=(int)Math.Ceiling(w*s);H=(int)Math.Ceiling(h*s);scale=s;
        }
        // Round outward and keep a pixel for the antialiased edge. An empty
        // rectangle requests a full upload on a new or repurposed surface.
        internal static Rectangle Damage(RectangleF area,float zoom,int width,int height){
            if(area.IsEmpty)return Rectangle.Empty;
            return Rectangle.Intersect(new Rectangle(0,0,width,height),Rectangle.FromLTRB(
                (int)Math.Floor(area.Left*zoom)-1,(int)Math.Floor(area.Top*zoom)-1,
                (int)Math.Ceiling(area.Right*zoom)+1,(int)Math.Ceiling(area.Bottom*zoom)+1));
        }
        Rectangle damage;
        internal void SetPixels(int[] pixels){
            if(canvas==null)canvas=new Bitmap(W,H,PixelFormat.Format32bppPArgb);
            var bits=canvas.LockBits(new Rectangle(0,0,W,H),ImageLockMode.WriteOnly,canvas.PixelFormat);
            try{System.Runtime.InteropServices.Marshal.Copy(pixels,0,bits.Scan0,pixels.Length);}
            finally{canvas.UnlockBits(bits);}
            damage=Rectangle.Empty;revision++;
        }
        public void Redraw(Action<Graphics> fn){Paint(fn,RectangleF.Empty);}
        public void Paint(Action<Graphics> fn,RectangleF region)
        {
            if(canvas==null)canvas=new Bitmap(W,H,PixelFormat.Format32bppPArgb);
            using(Graphics g=Graphics.FromImage(canvas)){
                g.ScaleTransform(scale,scale);
                if(region.IsEmpty)g.Clear(Color.Transparent);
                else{
                    g.SetClip(region);
                    g.CompositingMode=CompositingMode.SourceCopy;
                    g.FillRectangle(Brushes.Transparent,region);
                    g.CompositingMode=CompositingMode.SourceOver;
                }
                g.TextRenderingHint=TextRenderingHint.AntiAlias;
                g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                fn(g);
            }
            damage=Damage(region,scale,W,H);
            revision++;
        }
        float[] tiles;
        int used;
        // Keep one reusable mesh per layer. Rebuild only when the label changes.
        unsafe void BuildTiles(){
            int step=Math.Max(14,(int)(24*scale));
            if(tiles==null)tiles=new float[((W+step-1)/step)*((H+step-1)/step)*16];
            used=0;
            var data=canvas.LockBits(new Rectangle(0,0,W,H),ImageLockMode.ReadOnly,canvas.PixelFormat);
            try{
                for(int y=0;y<H;y+=step)for(int x=0;x<W;x+=step){
                    int b=Math.Min(H,y+step),r=Math.Min(W,x+step);
                    bool found=false;
                    for(int j=Math.Max(y-1,0);j<Math.Min(H,b+1)&&!found;j++){
                        int* row=(int*)((byte*)data.Scan0+data.Stride*j);
                        for(int i=Math.Max(x-1,0);i<Math.Min(W,r+1);i++)if(row[i]!=0){found=true;break;}
                    }
                    if(found)for(int k=0;k<4;k++){
                        float px=k==0||k==3?x:r,py=k<2?y:b;
                        tiles[used++]=px;tiles[used++]=py;tiles[used++]=px/W;tiles[used++]=py/H;
                    }
                }
            }finally{canvas.UnlockBits(data);}
        }
        internal float Left(float x,float zoom){return (float)Math.Round(x-W*.5f*zoom);}
        internal float Top(float y,float zoom){return (float)Math.Round(y-H*.5f*zoom);}
        public void At(float x,float y,float alpha=1,float zoom=1,float shift=0)
        {
            Place(Left(x,zoom)+shift,Top(y,zoom),alpha,zoom);
        }
        internal void Place(float x,float y,float alpha,float zoom)
        {
            if(canvas==null||alpha<=0)return;
            if(Composition.Current!=null){
                Composition.Current.Image(this,revision,canvas,x,y,zoom,alpha,damage);return;
            }
            if(uploaded!=revision){
                tex=GL.Upload(canvas,tex);uploaded=revision;
                if(W*H>=12000)BuildTiles();
            }
            GL.Over();GL.Bind(tex);GL.Tint(alpha,alpha,alpha,alpha);
            if(tiles==null)GL.Box(x,y,W*zoom,H*zoom);else GL.Tiles(x,y,zoom,tiles,used/4);
        }
        public void Dispose(){if(canvas!=null)canvas.Dispose();GL.Free(ref tex);}
    }
    // The HUD and observatory share readings. Climate and event checks always use the live values.
    sealed partial class Universe
    {
        long sampledAt=-1;
        int sampledCivilization;
        bool sampledDead;
        internal int DisplayTemperature,DisplayLocal;
        internal void SampleTemperatures(long ticks,bool paused){
            if(!paused&&!Escape&&sampledAt>=0&&ticks>=sampledAt&&ticks-sampledAt<250*TimeSpan.TicksPerMillisecond
                &&sampledCivilization==Civilization&&sampledDead==Dead)return;
            sampledAt=ticks;sampledCivilization=Civilization;sampledDead=Dead;
            DisplayTemperature=Shattered?int.MinValue:(int)Math.Round(Temperature*10);
            DisplayLocal=Shattered?int.MinValue:(int)Math.Round(LocalTemperature*10);
        }
        internal static string TemperatureText(int tenth){
            return tenth==int.MinValue?"—":(tenth*.1).ToString("0.0",CultureInfo.InvariantCulture)+" °C";
        }
    }
    sealed partial class Hud:IDisposable
    {
        readonly int w,h;
        float scale;
        Layer clock,summary,systemAge,orbit,status,velocity,graph,axis,marker,signal;
        readonly Bitmap[] inks=new Bitmap[3];
        bool layered;
        double graphStamp=-1;
        float graphShift;
        Layer[] names=new Layer[3];
        string lastSummary,lastSignal,lastStatus,lastEra,lastCause,lastReason;
        int lastSerial,lastHost;
        long lastAge=-1,lastSystemAge=long.MinValue,lastActive=long.MinValue;
        bool lastYears;
        int lastTemperature=int.MinValue;
        readonly float[] spans=new float[3];
        bool velocityReady;
        readonly Dictionary<KeyValuePair<string,float>,Font> fonts=new Dictionary<KeyValuePair<string,float>,Font>();
        long lastMinute=-1;
        double last=-50,nextSignal;
        // Only background decoration and occasional text share this slow clock.
        internal static long DecorationTick(long ticks){return ticks/(TimeSpan.TicksPerMillisecond*400);}
        long dataTick=-1;
        static readonly Color Ice=Color.FromArgb(219,236,255), White=Color.FromArgb(244,247,255), Muted=Color.FromArgb(167,193,216);
        readonly Color[] Hues=new Color[3];
        Color planetInk=Color.FromArgb(152,212,255);
        public void SetColor(int i,Options o){
            flagKey[i]=-1;
            ClearDot(i);
            if(i==3){planetInk=o.LabelColor(i,Color.FromArgb(152,212,255));planetReady=false;}
            else{
                Hues[i]=o.LabelColor(i,original[i]);velocityReady=false;
                if(inks[i]!=null){inks[i].Dispose();inks[i]=null;}
                graphStamp=-1;
                if(names[i]!=null){names[i].Dispose();names[i]=null;}
                last=-50;
            }
        }
        static readonly Color[] original={Color.FromArgb(255,238,213),Color.FromArgb(255,149,119),Color.FromArgb(255,203,121)};
        public Hud(int width,int height,float s)
        {
            w=width;h=height;scale=s;
            clock=new Layer(460,176,s); summary=new Layer(460,68,s);systemAge=new Layer(460,28,s);
            status=new Layer(338,134,s);
            signal=new Layer(680,78,s);
            velocity=new Layer(240,134,s); graph=new Layer(388,70,s);marker=new Layer(246,110,s);
        }
        public void Names(V[] pos,float alpha){
            for(int j=0;j<3;j++)if(names[j]==null){
                names[j]=new Layer(36,36,scale);
                names[j].Redraw(g=>Label(g,"αβγ"[j].ToString(),18,17,21,"Segoe UI",Hues[j],230));
            }
            for(int j=0;j<3;j++)names[j].At((float)pos[j].X+scale*22,(float)pos[j].Y-scale*22,alpha);
        }
        void Label(Graphics g,string txt,float x,float y,float size,string font,Color color,int opacity,StringAlignment align=StringAlignment.Center,float maxWidth=0)
        {
            var key=new KeyValuePair<string,float>(font,size);
            Font f;
            if(!fonts.TryGetValue(key,out f))fonts.Add(key,f=new Font(font,size,FontStyle.Regular,GraphicsUnit.Pixel));
            using(SolidBrush ink=new SolidBrush(Color.FromArgb(opacity,color)))
            using(StringFormat fmt=StringFormat.GenericTypographic){
                fmt.Alignment=align;fmt.LineAlignment=StringAlignment.Center;
                if(maxWidth>0&&txt.Length*size>maxWidth){
                    float width=g.MeasureString(txt,f,Int32.MaxValue,fmt).Width;
                    if(width>maxWidth){
                        var saved=g.Save();
                        g.TranslateTransform(x,y);g.ScaleTransform(maxWidth/width,1);
                        g.DrawString(txt,f,ink,PointF.Empty,fmt);
                        g.Restore(saved);return;
                    }
                }
                g.DrawString(txt,f,ink,new PointF(x,y),fmt);
            }
        }
        void Graticule(Graphics g)
        {
            g.TranslateTransform(GridPivot,GridPivot);
            using(Pen line=new Pen(Color.FromArgb(31,Muted),1/gridDensity)){
                g.DrawArc(line,-354,-354,708,708,210,27);g.DrawArc(line,-354,-354,708,708,303,27);
                g.DrawArc(line,-354,-354,708,708,-26,232);
                line.Color=Color.FromArgb(45,Muted);
                for(int i=0;i<120;i++){
                    if((i>=10&&i<20)|| (i>40&&i<=110))g.DrawLine(line,0,-354,0,i%10==0?-344:i%5==0?-348:-352);
                    g.RotateTransform(3);
                }
                float inner=354*.75f/3.5f;
                g.DrawEllipse(line,-inner,-inner,inner*2,inner*2);
                line.Color=Color.FromArgb(49,Ice);g.DrawLine(line,-102,0,102,0);
                g.DrawLine(line,0,-6,0,6);g.DrawEllipse(line,-2,-2,4,4);
                line.Color=Color.FromArgb(23,Muted);
                g.DrawEllipse(line,-inner,-17,inner*2,34);
            }
        }
        void Clock(DateTime now,Options o)
        {
            long key=now.Ticks/TimeSpan.TicksPerMinute;
            if(key==lastMinute)return;
            lastMinute=key;
            string t=now.ToString("HH:mm",CultureInfo.InvariantCulture);
            string day=o.English?now.ToString("dddd",CultureInfo.InvariantCulture):"星期"+"日一二三四五六"[(int)now.DayOfWeek];
            clock.Redraw(g=>{
                if(!o.Place.Stacked){
                    if(o.Clock)Label(g,t,230,55,87,"Segoe UI Light",White,216);
                    if(o.Date)Label(g,now.ToString("yyyy   /   MM   /   dd",CultureInfo.InvariantCulture)+"      "+day,230,o.Clock?123:55,18,"Microsoft YaHei UI",Ice,187);
                    return;
                }
                if(o.Clock)Label(g,t,230,44,69,"Segoe UI Light",White,173);
                if(o.Date){
                    Label(g,day,230,o.Clock?106:44,25,"Microsoft YaHei UI Light",Ice,184);
                    Label(g,now.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),230,o.Clock?144:82,22,"Segoe UI",Ice,226);
                }
            });
        }
        static long DurationKey(double time){
            double days=time/Flight.DAY;
            return days<365?(long)days:-(long)Math.Round(days*100/365.25,MidpointRounding.AwayFromZero);
        }
        static string DurationText(long key,Options o){
            return key<0?YearFormat.Format(-key,o.English,o.GroupYears):key+(o.English?" days":" 日");
        }
        // The live clock survives civilization changes. Only a new system resets it.
        void SystemAge(Universe u,Options o){
            long key=DurationKey(u.Time);
            string reason=u.NoticeSeconds>0&&!u.Ended(o)?u.PreviousEnd:null;
            if(lastSystemAge==key&&lastReason==reason)return;
            lastSystemAge=key;lastReason=reason;
            string line=u.Counts.SystemLabel(o.English)+(o.English?"     ·     Age ":"     ·     已存在 ")+DurationText(key,o);
            if(reason!=null)line+=(o.English?"     ·     Previous system: ":"     ·     上轮")+reason;
            systemAge.Redraw(g=>Label(g,line,230,14,15,"Microsoft YaHei UI",Muted,170,maxWidth:452));
        }
        void Summary(Universe u,Options o)
        {
            double days=u.Days;
            bool years=days>=365;
            long age=u.Dead?-1:years?(long)Math.Round(days*100/365.25,MidpointRounding.AwayFromZero):(long)days;
            string cause=u.Dead?u.DeathCause:null;
            bool sameLine=lastSummary!=null&&lastSerial==u.Civilization&&lastCause==cause;
            long active=DurationKey(u.ActiveTime);
            if(sameLine&&lastAge==age&&lastYears==years&&lastActive==active)return;
            lastActive=active;
            if(!sameLine)lastSummary=o.English?"Civilization "+u.Civilization+(u.Dead?" ended":" active"):"第 "+u.Civilization+" 号文明"+(u.Dead?"已终结":"运行中");
            lastSerial=u.Civilization;lastCause=cause;lastAge=age;lastYears=years;
            string detail=u.Dead?(o.English?Terms.Text(u.DeathCause):u.DeathCause):
                (o.English?"Survived ":"已延续 ")+DurationText(years?-age:age,o);
            string title=u.PartialActivity?(o.English?"Active since update ":"升级后发展 "):(o.English?"Active ":"已发展 ");
            detail+="   ·   "+title+DurationText(active,o);
            bool lowerOnly=sameLine&&o.Place.Stacked;
            summary.Paint(g=>{
                if(!o.Place.Stacked){
                    Label(g,(o.English?"CIV ":"第 ")+u.Civilization.ToString("D2")+(o.English?"":" 号文明")+"   ·   "+detail,230,34,o.English&&u.PartialActivity?14:16,"Microsoft YaHei UI",Muted,188,maxWidth:452);
                    return;
                }
                if(!lowerOnly)Label(g,lastSummary,230,16,19,"Microsoft YaHei UI",Muted,155);
                Label(g,detail,230,48,o.English&&u.PartialActivity?15:18,"Microsoft YaHei UI",Muted,123,maxWidth:452);
            },lowerOnly?new RectangleF(0,32,460,36):sameLine?new RectangleF(0,16,460,36):RectangleF.Empty);
        }
        void Signal(Universe u,int example,bool close,Options opt)
        {
            bool burst=u.Time-u.LastSkyTime<.75;
            string title=u.SkyText;
            string detail=burst?u.LastSky:u.Time-u.LastRecordTime<.68?u.LastRecord:"";
            if(u.Aligned)detail="最大夹角  "+u.Spread.ToString("0.0")+"°";
            else if(u.Triple)detail="高度角     α "+u.Altitude[0].ToString("0.0")+"°     β "+u.Altitude[1].ToString("0.0")+"°     γ "+u.Altitude[2].ToString("0.0")+"°";
            else if(u.StillMask!=0)detail="远方恒星视方向近似不变，距离正在缩短";
            if(close){
                title="文明终结    /    "+u.DeathCause;
                detail="第 "+u.Civilization+" 号文明    ·    延续 "+u.DisplayAge(opt.GroupYears)+"    ·    "+u.Level+"阶段";

            }
            if(opt.English){
                title=close?"Civilization lost · "+Terms.Text(u.DeathCause):Terms.Text(u.SkyText);
                detail=u.DisplayTime(true,opt.GroupYears)+"     /     "+Universe.TemperatureText(u.DisplayTemperature)+"     /     "+u.SolarFlux.ToString("G4")+" S⊕";
            }
            if(u.F.Cloud!=null){
                title=(opt.English?Terms.Text(u.Status):u.Status)+(u.F.Consumed?"":opt.English?"   /   Column density":"   /   投影面密度");
                detail=u.F.Consumed?(opt.English?"Planet centre crossed the stellar surface":"行星质心已进入恒星表面"):
                    (opt.English?"Largest bound group  ":"最大束缚团  ")+u.F.Cloud.Bound.ToString("P1")+(opt.English?"    ·    Span  ":"    ·    最远距离  ")+u.F.Cloud.Span.ToString("F1")+" R";
            }
            if(example==7&&u.F.Cloud==null&&u.Counts.Current[EventCounts.PASS]>0){
                title=u.F.LastFraction<.99?"部分剥离":"完整幸存";
                if(opt.English)title=Terms.Text(title);
                detail=(opt.English?"Bound mass  ":"主体保留质量  ")+u.F.LastFraction.ToString("P1");
            }
            if(example>=0&&opt.English)title="Preview   /   "+title;
            else if(example>=0&&(close||example==7))title="演示  /  "+title;
            else if(example>=0){
                string name=ExampleOrbit.Get(example).Title;
                title="演示  /  "+(title.StartsWith(name)||u.Shattered?title:name+"     ·     "+title);
            }
            if(example>=ExampleOrbit.All.Length){
                string name=opt.English?new[]{"Return","Change of host","Breakup"}[example-ExampleOrbit.All.Length]:ExampleOrbit.Get(example).Title;
                title=(opt.English?"Replay   /   ":"演化预览   /   ")+name+"    ·    "+YearFormat.Years(u.Years,opt.English,opt.GroupYears);
                detail=u.F.Path.Ejected>=0?(opt.English?"Star "+Universe.Stars[u.F.Path.Ejected]+" unbound":u.Status):
                    example==10?"γ    "+(u.P[2].Length*Flight.AU).ToString("F2")+" AU   ·   "+
                      (u.F.Path.Returns>0?(opt.English?"Returned":"已返回"):V.Dot(u.P[2],u.Speed[2])<0?(opt.English?"Inbound":"返回中"):(opt.English?"Outbound":"远离中")):
                    example==11?(opt.English?Terms.Text(u.HostText):u.HostText)+"    /    "+Universe.TemperatureText(u.DisplayTemperature):
                    "α    "+(u.P[0].Length*Flight.AU).ToString("F2")+" AU    ·    "+(opt.English?"Tracking":"持续观测");
            }
            if(lastSignal==title+detail)return;
            lastSignal=title+detail;
            signal.Redraw(g=>{
                var color=u.Shattered||u.Tide>.25||u.StillMask!=0?Color.FromArgb(255,167,116):
                    u.Aligned||u.Triple?Color.FromArgb(255,216,150):Ice;
                Label(g,title,340,18,close?23:18,"Microsoft YaHei UI",color,close?245:217);
                Label(g,detail,340,close?55:49,close?17:15,"Microsoft YaHei UI",Muted,close?224:192);
            });
        }
        readonly PointF[] graphPoints=new PointF[VelocityTrace.Capacity+1];
        void Stats(Universe u,Options o)
        {
            if(o.Stats||o.People||o.Weather){
                int tenth=u.DisplayTemperature;
                int hostKey=u.Host<0&&u.HandingOver?-2:u.Host;
                bool full=lastStatus==null||o.Stats&&(lastEra!=u.Era||lastHost!=hostKey)||o.People&&lastStatus!=u.State;
                if(full||o.Weather&&lastTemperature!=tenth){
                    string temperature=Universe.TemperatureText(tenth);
                    if(full)Status(u,o,temperature);
                    else{
                        float y=(o.Stats?72:30)+(o.People?36:0)-1;
                        status.Paint(g=>Label(g,temperature,145,y,19,"Segoe UI",Ice,216,StringAlignment.Near),
                            new RectangleF(139,y-15,140,30));
                    }
                    lastStatus=u.State;lastEra=u.Era;lastHost=hostKey;lastTemperature=tenth;
                }
            }
            if(o.SpeedBars)Bars(u);
            if(!o.SpeedGraph)return;
            // Slide the measured history between samples. Only the three short
            // connections at the right edge depend on the current velocities.
            double stamp=layered?u.Trace.Stamp:u.Time;
            graphShift=VelocityTrace.Distance(u.Time-stamp);
            if(graphStamp==stamp)return;
            graphStamp=stamp;
            if(axis==null){
                axis=new Layer(388,70,scale);
                axis.Redraw(g=>{
                    using(Pen pen=new Pen(Color.FromArgb(88,Muted),1)){
                        g.DrawLine(pen,8,35,380,35);g.DrawLine(pen,8,22,8,48);g.DrawLine(pen,380,22,380,48);
                        for(int i=1;i<20;i++)g.DrawLine(pen,8+18.6f*i,33,8+18.6f*i,37);
                    }
                });
            }
            graph.Redraw(g=>{
                using(Pen pen=new Pen(Muted,1)){
                    for(int j=0;j<3;j++){
                        float tip=layered?u.Trace.Tip(j):VelocityTrace.Y(u.Speed[j].Length);
                        if(u.Trace.Path(j,stamp,tip,graphPoints)<2)continue;
                        pen.Color=Color.FromArgb(117,Hues[j]);g.DrawLines(pen,graphPoints);
                    }
                }
            });
        }
        void Bars(Universe u){
            bool changed=!velocityReady;
            float left=154,right=0;
            for(int j=0;j<3;j++){
                float length=154*(float)Math.Min(1,u.Speed[j].Length/2.45);
                if(layered||!velocityReady||Math.Abs(length-spans[j])*scale>=.05f){
                    left=Math.Min(left,Math.Min(length,spans[j]));
                    right=Math.Max(right,Math.Max(length,spans[j]));
                    changed=true;spans[j]=length;
                }
            }
            if(!changed||layered&&velocityReady)return;
            velocity.Paint(g=>{
                for(int j=0;j<3;j++){
                    float y=29+39*j;
                    using(Pen pen=new Pen(Color.FromArgb(60,Muted),1.2f)){
                        g.DrawLine(pen,31,y,185,y);
                        if(!layered){pen.Color=Color.FromArgb(182,Hues[j]);pen.Width=3;g.DrawLine(pen,31,y,31+spans[j],y);}
                    }
                    if(!velocityReady)Label(g,"αβγ"[j].ToString(),214,y-2,24,"Segoe UI",Hues[j],215);
                }
                velocityReady=true;
            },velocityReady?new RectangleF(27+left,20,right-left+8,100):RectangleF.Empty);
        }
        Bitmap Ink(int j){
            if(inks[j]==null){
                inks[j]=new Bitmap(4,4,PixelFormat.Format32bppPArgb);
                using(Graphics g=Graphics.FromImage(inks[j]))g.Clear(Hues[j]);
            }
            return inks[j];
        }
        void Speeds(Universe u,Options o,float alpha,float info){
            if(o.SpeedBars){
                float x=Px(o,5),y=Py(o,5),z=info*o.Magnify(5)*.01f,k=z*scale;
                velocity.At(x,y,alpha,z);
                if(layered)for(int j=0;j<3;j++)
                    Composition.Current.Stroke(Ink(j),velocity.Left(x,z)+31*k,velocity.Top(y,z)+(29+39*j)*k,
                        spans[j]*k,0,3*k,alpha*(182f/255));
            }
            if(o.SpeedGraph){
                float x=Px(o,6),y=Py(o,6),z=info*o.Magnify(6)*.01f,k=z*scale;
                axis.At(x,y,alpha,z);
                graph.At(x,y,alpha,z,-graphShift*k);
                if(layered)for(int j=0;j<3;j++){
                    float tip=u.Trace.Tip(j);
                    Composition.Current.Stroke(Ink(j),graph.Left(x,z)+(380-graphShift)*k,graph.Top(y,z)+tip*k,
                        graphShift*k,(VelocityTrace.Y(u.Speed[j].Length)-tip)*k,k,alpha*(117f/255));
                }
            }
        }
        void Status(Universe u,Options o,string temperature){
            status.Redraw(g=>{
                if(o.Stats){
                Color hue=u.Stable&&!u.Shattered?Color.FromArgb(169,224,255):Color.FromArgb(255,182,132);
                using(Pen pen=new Pen(Color.FromArgb(185,hue),1.3f)){
                    g.DrawEllipse(pen,48,23,13,13);
                    if(!u.Stable||u.Shattered)g.DrawLine(pen,47,37,63,21);
                    else using(SolidBrush dot=new SolidBrush(hue))g.FillEllipse(dot,52,27,5,5);
                }
                Label(g,o.English?Terms.Text(u.Era):u.Era,77,28,o.English?19:25,"Microsoft YaHei UI",hue,230,StringAlignment.Near);
                if(!u.Shattered)Label(g,o.English?Terms.Text(u.HostText):u.HostText,172,30,15,"Microsoft YaHei UI",hue,181,StringAlignment.Near);
                }
                float y=o.Stats?72:30;
                if(o.People){
                    Label(g,o.English?"Civilization":"文明状态",48,y,16,"Microsoft YaHei UI",Muted,168,StringAlignment.Near);
                    Label(g,o.English?Terms.Text(u.State):u.State,145,y,16,"Microsoft YaHei UI",Ice,202,StringAlignment.Near);y+=36;
                }
                if(o.Weather){
                    Label(g,o.English?"Mean temp":"全球均温",48,y,16,"Microsoft YaHei UI",Muted,168,StringAlignment.Near);
                    Label(g,temperature,145,y-1,19,"Segoe UI",Ice,216,StringAlignment.Near);
                }
            });
        }
        static void Locator(Graphics g,float x,float y,float radius,float dx,float dy,float arm,Color ink){
            float edge=(float)Math.Round(radius*.7071068f);
            using(var pen=new Pen(ink,1)){
                g.DrawEllipse(pen,x-radius,y-radius,radius*2,radius*2);
                g.DrawLine(pen,x+Math.Sign(dx)*edge,y+Math.Sign(dy)*edge,x+dx,y+dy);
                g.DrawLine(pen,x+dx,y+dy,x+dx+arm,y+dy);
            }
        }
        void Planet()
        {
            marker.Redraw(g=>{
                Locator(g,123,55,22,35,-35,42,Color.FromArgb(110,planetInk));
                Label(g,"行 星",159,10,12,"Microsoft YaHei UI",Ice,171,StringAlignment.Near);
            });
        }
        Layer notice,quick;
        string lastNotice,quickStamp;
        // The clock and the temporary menu share drawing and hit-test geometry.
        const int QuickW=640,QuickH=108;
        static readonly int[] Actions={4,5,11,8,10,2,3,6,7,9};
        static readonly string[] Items={"简约","暂停","倍速","星球尾迹","设置","文明排行","文明日志","演算参数","现象统计","观测台"};
        static readonly string[] EnglishItems={"Minimal","Pause","Rate","Trails","Settings","Rank","Log","Orbit Lab","Events","Sky"};
        float Px(Options o,int part){return w*o.Pos(part,true)*.001f;}
        float Py(Options o,int part){return h*o.Pos(part,false)*.001f;}
        float MenuY(Options o){
            float y=Py(o,1),s=scale*o.ClockSize*.01f;
            return y+(o.Date?(o.Place.Stacked?146:105):82)*s+54*scale<h-60*scale?
                y+(o.Date?(o.Place.Stacked?146:105):82)*s+54*scale:y-54*s-64*scale;
        }
        float MenuX(Options o){return Math.Max(328*scale,Math.Min(w-328*scale,Px(o,1)));}
        public int QuickHit(double nx,double ny,Options o,int page){
            double x=nx*w,y=ny*h,z=scale*o.ClockSize*.01;
            if(o.Clock&&!o.Clean&&Math.Abs(x-Px(o,1))<=(o.Place.Stacked?94:116)*z&&Math.Abs(y-Py(o,1))<=(o.Place.Stacked?37:45)*z)return 1;
            if(page!=1)return 0;
            int col=(int)Math.Floor(((x-MenuX(o))/scale+310)/124);
            int row=(int)Math.Floor(((y-MenuY(o))/scale+44)/44);
            return col>=0&&col<5&&row>=0&&row<2?Actions[row*5+col]:0;
        }
        void QuickMenu(Universe u,Options o,int page,bool paused,float alpha){
            if(page==0){
                if(quick!=null){quick.Dispose();quick=null;quickStamp=null;}
                return;
            }
            bool en=o.English;
            var bk=u.Book;
            string key=page+"|"+en+"|"+o.Minimal+"|"+paused+"|"+o.Speed+"|"+(page==1?"":bk.Used+"|"+bk.Notes[0]);
            if(quick==null||key!=quickStamp){
                if(quick==null)quick=new Layer(QuickW,QuickH+66,scale);
                quickStamp=key;
                quick.Redraw(g=>{
                    const string f="Microsoft YaHei UI";
                    if(page==1){
                        using(var brush=new SolidBrush(Color.FromArgb(205,8,15,26)))
                        using(var pen=new Pen(Color.FromArgb(63,Muted),1)){
                            g.FillRectangle(brush,2,34,636,106);
                            g.DrawLine(pen,14,87,626,87);
                            for(int i=1;i<5;i++)g.DrawLine(pen,10+124*i,47,10+124*i,127);
                        }
                        for(int i=0;i<10;i++){
                            string label=(en?EnglishItems:Items)[i];
                            if(i==0&&o.Minimal)label=en?"Observe":"观测";
                            if(i==1&&paused)label=en?"Resume":"继续";
                            if(i==2)label=o.Speed+" ×";
                            Label(g,label,72+i%5*124,65+i/5*44,17,f,i==0||i==2?Color.FromArgb(152,224,249):Ice,235);
                        }
                    }else{
                        bool rank=page==2;
                        Label(g,rank?(en?"CIVILIZATION  /  LIFESPAN  /  ACTIVE":"文明排行    /    延续年数    /    发展年数"):(en?"CIVILIZATION  /  LOG":"文明日志    /    近期记录"),320,15,16,f,Ice,208);
                        int n=Math.Min(5,rank?bk.Used:bk.Events);
                        if(n==0)Label(g,rank?(en?"Waiting for the first completed civilization":"首个文明终结后，按生存年数入榜"):(en?"No events yet":"暂无记录"),320,48,16,f,Muted,184);
                        for(int i=0;i<n;i++){
                            string t=rank?(i+1).ToString("D2")+"       #"+bk.Number[i]+"       "+bk.Lifespan(i,en,o.GroupYears)+"   /   "+bk.Development(i,en,o.GroupYears)+"       "+(en?Terms.Text(bk.End[i]):bk.End[i]):(en?TranslateNote(bk.Notes[i]):bk.Notes[i]);
                            Label(g,t,320,46+i*27,16,f,i==0?White:Ice,226-i*30,maxWidth:620);
                        }
                    }
                });
            }
            float y=Py(o,1);
            quick.At(MenuX(o),page==1?MenuY(o):y>=226*scale?94*scale:Math.Min(h-94*scale,MenuY(o)+45*scale),alpha);
        }
        void RestartNotice(Universe u,Options o,int demo){
            if(demo>=0||!u.WaitingForUser(o))return;
            string alert=u.EndReason(o.English)+(o.English?" · Click to restart":"  ·  点此重启星系");
            if(notice==null)notice=new Layer(420,52,scale);
            if(lastNotice!=alert){
                lastNotice=alert;
                notice.Redraw(g=>{
                    using(var brush=new SolidBrush(Color.FromArgb(205,14,29,44)))g.FillRectangle(brush,15,3,390,46);
                    Label(g,alert,210,26,18,"Microsoft YaHei UI",Ice,230,maxWidth:366);
                });
            }
            notice.At(w*.5f,h*.5f);
        }
        static string TranslateNote(string note){
            string s=Terms.Text(note).Replace(" 年"," y").Replace(" 日"," d").Replace("第 ","#").Replace(" 号文明","").Replace("毁于"," lost to ");
            int end=0;
            while(end<s.Length&&(s[end]<0x4e00||s[end]>0x9fff))end++;
            if(end<5)return "Orbital update";
            return s.Substring(0,Math.Min(end,46));
        }
        readonly Layer[] flags=new Layer[4];
        readonly int[] flagKey=new int[4];
        readonly PointF[] flagAt=new PointF[4];
        internal int VisibleFlags;
        internal void Beacons(Universe u,Options o,V[] points,float cx,float cy,float fade){
            float sx=93*scale,sy=34*scale;
            float ox=Math.Min(w-sx,Math.Max(sx,cx)),oy=Math.Min(h-sy,Math.Max(sy,cy));
            for(int i=0;i<4;i++){
                if(i==3?!o.Planet:!o.Suns)continue;
                V p=points[i];
                if(p.X>=0&&p.X<w&&p.Y>=0&&p.Y<h)continue;
                double dx=p.X-ox,dy=p.Y-oy;
                double t=Math.Min((dx>=0?w-sx-ox:ox-sx)/Math.Max(1e-6,Math.Abs(dx)),
                                  (dy>=0?h-sy-oy:oy-sy)/Math.Max(1e-6,Math.Abs(dy)));
                float x=ox+(float)(t*dx),y=oy+(float)(t*dy);
                // Stack nearby tags along the same edge without moving the camera.
                float baseY=y;
                for(int n=0;n<7;n++){
                    bool clear=true;
                    for(int m=0;m<VisibleFlags;m++)if(Math.Abs(x-flagAt[m].X)<171*scale&&Math.Abs(y-flagAt[m].Y)<38*scale)clear=false;
                    if(clear&&y>=sy&&y<=h-sy)break;
                    y=baseY+(n%2==0?1:-1)*(1+n/2)*40*scale;
                }
                flagAt[VisibleFlags++]=new PointF(x,y);
                int direction=(int)Math.Round(Math.Atan2(dy,dx)*8/Math.PI);
                bool inward=V.Dot(u.P[i],u.Speed[i])<0;
                int distance=(int)Math.Min(999999,Math.Round(u.P[i].Length*Flight.AU*10));
                int key=distance*64+(direction+8)*2+(inward?1:0);
                if(flags[i]==null||flagKey[i]!=key){
                    if(flags[i]==null)flags[i]=new Layer(172,36,scale);
                    var hue=o.LabelColor(i,i==3?Color.FromArgb(111,196,255):original[i]);
                    string label=(i==3?(o.English?"P":"行星"):"αβγ"[i].ToString())+"  "+(inward?"↘ ":"↗ ")+(distance*.1).ToString("F1")+" AU";
                    flags[i].Redraw(g=>{
                        using(var b=new SolidBrush(Color.FromArgb(170,8,17,30)))g.FillRectangle(b,1,1,170,34);
                        var saved=g.Save();g.TranslateTransform(18,18);g.RotateTransform(direction*22.5f);
                        using(var pen=new Pen(hue,2)){g.DrawLine(pen,-4,-6,3,0);g.DrawLine(pen,3,0,-4,6);}
                        g.Restore(saved);Label(g,label,96,17,15,"Microsoft YaHei UI",hue,245);
                    });
                    flagKey[i]=key;
                }
                flags[i].At(x,y,fade*o.InfoOpacity*.01f);
            }
        }
        bool planetReady;
        const float GridPivot=380;
        float gridDensity=1;
        public void Grid(float x,float y,float alpha,double pixelsPerUnit){
            // The guide has radii 0.75 and 3.50 AU. Avoid undersampling thin lines
            // during wide shots. Overlapping bands keep the same texture near a cutoff.
            float size=(float)(3.5*pixelsPerUnit/(Flight.AU*354*scale));
            float density=gridDensity;
            while(size<.64f*density&&density>1f/32)density*=.5f;
            while(size>1.50f*density&&density<1)density*=2;
            if(orbit==null||gridDensity!=density){
                if(orbit!=null)orbit.Dispose();
                gridDensity=density;
                orbit=new Layer(GridPivot*2,GridPivot*2,scale*density);
                orbit.Redraw(Graticule);
            }
            // Only text is pixel-snapped. Anchor to the drawn centre, not the
            // rounded texture bounds, so sub-pixel zoom never shifts the crosshair.
            float zoom=size/density,pivot=GridPivot*scale*size;
            orbit.Place(x-pivot,y-pivot,alpha*Math.Min(1,Math.Max(.55f,size)/zoom),zoom);
        }
        public void Draw(Universe u,Options o,DateTime now,float px,float py,float opacity,float clearance,int example,bool close,int page,bool paused)
        {
            bool demo=example>=0||close;
            if(u.Shot==null){
                if(shownShot!=null)ReleaseShot();
                RestartNotice(u,o,example);
            }
            QuickMenu(u,o,page,paused,1);
            if(o.Clean)return;
            float info=o.InfoSize*.01f;
            float strength=o.InfoOpacity*.01f,z=o.ClockSize*.01f;
            opacity*=strength;
            float center=Px(o,1),y=Py(o,1);
            if(o.Clock||o.Date){
                Clock(now,o);
                clock.At(center,y+(o.Place.Stacked?44:33)*scale*z,strength,z);
            }
            if(u.Shot!=null||page==1||(page>1&&y<226*scale))return;
            float next=y+scale*z*(o.Clock?(o.Date?(o.Place.Stacked?148:104):60):o.Date?77:0);
            // Keep fast feedback in close-ups and for the preview/GL path.
            long tick=Composition.Current!=null&&!demo?DecorationTick(now.Ticks):
                now.Ticks/(TimeSpan.TicksPerMillisecond*220);
            bool update=tick!=dataTick||last<0||u.Time<last;
            dataTick=tick;
            if(o.Chronicle&&!(close&&o.SkyEvents)){
                if(last!=u.Time||lastSummary==null)Summary(u,o);
                SystemAge(u,o);
                float x=demo?center:Px(o,2),row=demo?next+34*scale:Py(o,2),mag=o.Magnify(2)*.01f;
                summary.At(x,row,opacity,mag);
                systemAge.At(x,row+(o.Place.Stacked?42:27)*scale*mag,opacity,mag);
            }
            if(o.Minimal&&(!demo||(u.F.Cloud!=null&&!close))){last=u.Time;return;}
            if(o.Weather||example==11||o.English&&o.SkyEvents)u.SampleTemperatures(now.Ticks,paused);
            if(o.SkyEvents){
                if(lastSignal==null||u.Time<last||(update&&(example>=0||u.F.Cloud!=null||close||u.Time>=nextSignal))){
                    Signal(u,example,close,o);nextSignal=u.Time+.38*Universe.Rate*o.Speed;
                }
                signal.At(demo?center:Px(o,3),demo?next+(close?27:o.Chronicle?78+(o.Place.Stacked?59:44)*o.Magnify(2)*.01f:35)*scale:Py(o,3),opacity,o.Magnify(3)*.01f);
            }
            if(o.Minimal&&close){last=u.Time;return;}
            if(layered!=(Composition.Current!=null)){
                layered=Composition.Current!=null;velocityReady=false;graphStamp=last=-1;
            }
            if(last!=u.Time||o.SpeedGraph&&axis==null||o.Weather&&lastTemperature!=u.DisplayTemperature)
            {
                if(o.Bottom)Stats(u,o);
                last=u.Time;
            }
            if(o.Bottom)
            {
                if(o.Stats||o.People||o.Weather)status.At(Px(o,4),Py(o,4),opacity,info*o.Magnify(4)*.01f);
                Speeds(u,o,opacity,info);
            }
            if(o.Planet&&o.Marker&&!u.Shattered&&clearance>0){if(!planetReady){Planet();planetReady=true;}marker.At(px,py,opacity*clearance);}
        }
        public void NewOrbit(){pair.Clear();lastSystemAge=long.MinValue;quickStamp=null;last=-50;graphStamp=-1;lastStatus=lastSummary=lastSignal=null;}
        public void Invalidate(){NewOrbit();lastMinute=-1;for(int i=0;i<4;i++)flagKey[i]=-1;}
        public void Dispose(){
            ReleaseShot();
            foreach(var panel in windows)panel.Dispose();
            if(leadInk!=null)leadInk.Dispose();
            for(int i=0;i<4;i++)ClearDot(i);
            if(quick!=null)quick.Dispose();if(notice!=null)notice.Dispose();
            foreach(var f in fonts.Values)f.Dispose();
            fonts.Clear();
            foreach(var n in names)if(n!=null)n.Dispose();
            foreach(var flag in flags)if(flag!=null)flag.Dispose();
            foreach(var ink in inks)if(ink!=null)ink.Dispose();
            if(axis!=null)axis.Dispose();
            if(orbit!=null)orbit.Dispose();
            foreach(Layer l in new Layer[]{clock,summary,systemAge,status,velocity,graph,marker,signal})l.Dispose();
        }
    }
}
