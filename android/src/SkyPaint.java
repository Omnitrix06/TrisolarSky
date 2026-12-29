package app.trisolar.sky;

import android.graphics.*;
import android.net.Uri;
import android.text.format.DateFormat;
import java.io.*;
import java.util.Random;
import java.util.Date;
import static java.lang.Math.*;

/** Draw straight into the wallpaper buffer. No full-size offscreen canvas. */
final class SkyPaint {
    static final int[] COLORS={0xffffe6c8,0xffff6744,0xffffb854,0xff4db8ff};
    static final String[] BODIES={"白星 α","红星 β","金星 γ","蓝色行星"};
    static final int WHITE=0xffe9f3ff,ICE=0xffa5defb,DIM=0xff9bb5d4;
    final World world;
    final Paint paint=new Paint(Paint.ANTI_ALIAS_FLAG|Paint.FILTER_BITMAP_FLAG|Paint.DITHER_FLAG);
    final RectF box=new RectF();
    final int[] bodies=new int[4];
    final RadialGradient[] halos=new RadialGradient[4];
    final float[] x=new float[4],y=new float[4],radius={4.6f,3.6f,4.1f,2.6f};
    float[] points,starXY;
    short[] order;
    float starW,starH;
    final int[] length=new int[4],width=new int[4],luma=new int[4],hue=new int[4],fade=new int[4];
    int mask,opacity,stars,light,density,drift,background=-1,detail;
    int backdropKey,clockPosition,solid;
    boolean blink,fit,en,minimal,compact,audit,clean,beacons,fitBodies;
    final AutoFrame framing=new AutoFrame();
    final PairTracker pair=new PairTracker();
    boolean pairInset;
    final PairLabel[] insetLabels={new PairLabel(),new PairLabel()};
    final Bitmap[] discs=new Bitmap[4];
    final double[] levels=new double[3];
    final int[] discRGB=new int[4],starStyles=new int[3];
    int[] discPixels;
    float[] insetStars;
    long planetStamp;
    boolean pin;
    Evolution framed;
    double ox,oy,oz;
    final int[] flagKeys={-1,-1,-1,-1};
    final String[] flags=new String[4];
    final float[] flagX=new float[4],flagY=new float[4];
    final int[] left=new int[7],top=new int[7],scale=new int[7];
    final float[] px=new float[7],py=new float[7];
    int infoX,infoY,infoSize;
    Bitmap sky,globe;
    // Immutable software bitmap, shared only while a preview and the wallpaper
    // use exactly the same image. No bitmap remains cached without an owner.
    static final class Plate {
        final int bg,quality,id;
        final Bitmap pixels;
        int users;
        Plate(int b,int q,int i,Bitmap image){bg=b;quality=q;id=i;pixels=image;}
    }
    static Plate shared;
    Plate plate;
    boolean endFocus;
    FieldMap map;
    Orbit plotted;
    long nextField;
    String legend="";
    float focus;
    boolean closeupActive;
    final FinaleView finale=new FinaleView();
    boolean lockedField;
    float sw,sh,s,cx,cy,ratio;
    double ca,sa,ct,st;
    long minute=-1,labels=-1;
    long ageKey,activeKey,systemKey;
    int ageSerial,systemNumber,temperatureTenth;
    boolean groupYears;
    float ageSize,systemSize;
    String clock,date,weekday,age,systemAge,temp,stage,era,banner,lastReason;
    SkyPaint(World w){
        world=w;
        configure();
    }
    boolean show(int i){return (mask&(1<<i))!=0&&(!compact||i<=2||i>=13);}
    void positions(){
        float clock=max(45*s,sh*(clockPosition-(sw>sh?7:0))*.01f);
        for(int i=0;i<7;i++){
            px[i]=sw*left[i]*.01f;py[i]=sh*top[i]*.01f;
        }
        if(world.view==AutoFrame.CenteredZoom&&world.demo<0){px[0]=sw*.5f;py[0]=sh*.5f;}
        if(top[1]<0)py[1]=clock;
        if(top[2]<0)py[2]=py[1]+s*(show(0)?23:0)*scale[1]*.01f+s*(show(1)?42:0)*scale[1]*.01f;
        for(int i=3;i<7;i++)if(top[i]<0)
            py[i]=sh*(.766f+infoY*.01f)+s*infoSize*.01f*(i==3?0:i==4?20:i==5?56:78);
    }
    boolean clockAt(float px,float py){
        float k=s*scale[1]*.01f;
        return k>0&&show(0)&&abs(px-this.px[1])<70*k&&abs(py-this.py[1]+15*k)<26*k;
    }
    void configure(){
        groupYears=world.on("groupYears");
        endFocus=world.get("endFocus",0)!=0;en=world.get("english",0)==1;minimal=world.on("minimal");audit=world.on("audit");
        clean=world.get("clean",0)==1;
        infoX=world.get("hudX",0);infoY=world.get("hudY",0);infoSize=world.get("hudSize",100);
        int clockX=world.get("clockX",0),clockSize=world.get("clockSize",100);
        for(int i=0;i<7;i++){
            left[i]=world.get("placeX"+i,i==0?world.get("systemX",50):50+(i<=2?clockX:infoX));
            top[i]=world.get("placeY"+i,i==0?world.get("systemY",50):-1);
            scale[i]=world.get("placeSize"+i,i==0?world.get("systemSize",100):i<=2?clockSize:infoSize);
        }
        minute=-1;solid=world.get("solid",0);
        mask=world.get("elements",World.DEFAULT);
        clockPosition=world.get("clockPosition",22);
        if(clean)mask&=0xe000;
        pairInset=world.on("pairInset");fitBodies=world.on("fitBodies");beacons=world.on("beacons");java.util.Arrays.fill(flagKeys,-1);
        opacity=world.get("opacity",100);stars=world.get("density",70);
        light=world.get("light",100);density=world.get("starLight",70);
        drift=world.get("drift",15);blink=world.on("blink");fit=world.get("fit",0)==1;
        int key=world.get("imageId",0),bg=world.get("bg",0),quality=world.get("quality",0);
        if(background!=bg||detail!=quality||backdropKey!=key){
            close();background=bg;detail=quality;backdropKey=key;
            if(bg!=4){
                if(shared!=null&&shared.bg==bg&&shared.quality==quality&&shared.id==key)plate=shared;
                else try{plate=shared=new Plate(bg,quality,key,decode(bg));}
                catch(Exception | OutOfMemoryError failure){
                    try{plate=new Plate(1,quality,0,decode(1));}catch(Exception | OutOfMemoryError ignored){}
                }
                if(plate!=null){plate.users++;sky=plate.pixels;}
            }
        }
        int count=density>0?min(1200,stars*8):0;
        if(count==0){points=starXY=null;order=null;}
        else if(order==null||order.length!=count){
            order=new short[count];starXY=new float[2*count];
            points=new float[3*count];Random rng=new Random(398);
            for(int i=0;i<points.length;i++)points[i]=rng.nextFloat();
        }
        for(int j=0;j<4;j++){
            int rgb=world.get("body"+j,COLORS[j]);
            if(!show(13))halos[j]=null;
            else if(rgb!=bodies[j]||halos[j]==null){
                int c=rgb&0xffffff;
                halos[j]=new RadialGradient(0,0,1,new int[]{rgb,c|0xfe000000,c|0x63000000,c|0x20000000,c},
                    new float[]{0,.054f,.14f,.42f,1},Shader.TileMode.CLAMP);
            }
            bodies[j]=rgb;
            length[j]=world.get("show"+j,0)==1?world.get("length"+j,16):0;
            width[j]=world.get("width"+j,100);luma[j]=world.get("luma"+j,100);
            hue[j]=world.get("hue"+j,bodies[j]);fade[j]=world.get("fade"+j,100);
        }
        labels=-1;age=systemAge=temp=null;binTime=Double.NaN;
    }
    InputStream open(int i)throws IOException{
        if(i<2&&detail==0)return world.context.getAssets().open("dim"+i+".png");
        if(i!=5)return world.context.getAssets().open("sky"+i+".jpg");
        return world.context.getContentResolver().openInputStream(Uri.parse(world.prefs.getString("photo","")));
    }
    Bitmap decode(int bg)throws IOException{
        BitmapFactory.Options opt=new BitmapFactory.Options();
        // Dark gradients need more than five bits per channel. A smaller
        // 320x320 full-colour asset still costs less than 480x480 RGB565.
        opt.inPreferredConfig=bg<2&&detail==0?Bitmap.Config.ARGB_8888:Bitmap.Config.RGB_565;
        opt.inScaled=false;
        opt.inJustDecodeBounds=true;
        try(InputStream in=open(bg)){BitmapFactory.decodeStream(in,null,opt);}
        if(opt.outWidth<=0||opt.outHeight<=0)throw new IOException("image");
        int limit=detail==0?480:detail==1?960:1440;
        int edge=max(opt.outWidth,opt.outHeight);opt.inSampleSize=1;
        while(edge>limit){opt.inSampleSize*=2;edge=(edge+1)/2;}
        opt.inJustDecodeBounds=false;
        try(InputStream in=open(bg)){
            Bitmap map=BitmapFactory.decodeStream(in,null,opt);
            if(map==null)throw new IOException("decode");
            return map;
        }
    }
    void releaseGlobe(){if(globe!=null){globe.recycle();globe=null;}map=null;plotted=null;}
    void close(){
        if(plate!=null&&--plate.users==0){
            if(shared==plate)shared=null;
            plate.pixels.recycle();
        }
        for(int i=0;i<4;i++)if(discs[i]!=null){discs[i].recycle();discs[i]=null;}
        sky=null;plate=null;releaseGlobe();
    }
    void tint(int rgb,int a){paint.setColor(rgb);paint.setAlpha(max(0,min(255,a)));}
    void backdrop(Canvas c){
        if(sky==null||fit||light<100||sky.hasAlpha())c.drawColor(background==4?0xff000000|solid:Color.BLACK);
        if(sky!=null&&light>0){
            float a=sw/sky.getWidth(),b=sh/sky.getHeight(),k=fit?min(a,b):max(a,b);
            float w=k*sky.getWidth()/2,h=k*sky.getHeight()/2;
            box.set(cx-w,sh/2-h,cx+w,sh/2+h);paint.setAlpha(light*255/100);
            c.drawBitmap(sky,null,box,paint);
        }
        if(stars==0||density==0)return;
        starField(c,world.now.time);
    }
    // Trails, speed graph and debris use the same scratch buffer.
    final float[] dots=new float[Particles.Count*2];
    final int[] bins=new int[16];
    double binTime;
    void starField(Canvas c,double t){
        // Reuse the 16 batches between twinkles, or until drift moves by a fraction of a pixel.
        double elapsed=abs(t-binTime);
        if(starW!=sw||starH!=sh||Double.isNaN(binTime)||(blink&&elapsed>.075)||
                elapsed*drift*.000035*max(sw,sh)>.32){
            binTime=t;starW=sw;starH=sh;
            java.util.Arrays.fill(bins,-1);
            for(int i=0;i<order.length;i++){
                float z=points[i*3+2],a=z*z*z;
                if(blink&&z>.7f)a*=.81+.19*sin(t*4+i);
                int bin=(int)(7.99*a)+(i%7==0?8:0);
                order[i]=(short)bins[bin];bins[bin]=i;
            }
            float distance=(float)(t*drift*.000035);
            int n=0;
            for(int b=0;b<16;b++){
                for(int i=bins[b];i>=0;i=order[i]){
                    float dx=distance*(points[i*3+2]+.28f);
                    starXY[n++]=(points[i*3]+dx)%1*sw;starXY[n++]=(points[i*3+1]+dx*.31f)%1*sh;
                }
                bins[b]=n;
            }
        }
        paint.setStrokeCap(Paint.Cap.ROUND);
        for(int b=0;b<16;b++){
            int first=b==0?0:bins[b-1],n=bins[b]-first;
            if(n==0)continue;
            float a=(b%8+.25f)/8;
            paint.setStrokeWidth(max(1.08f,s*(.72f+1.38f*a)));
            tint(b>=8?0xffffdbc5:0xffc3deff,(int)((56+156*a)*density*.01));
            c.drawPoints(starXY,first,n,paint);
        }
        paint.setStrokeCap(Paint.Cap.BUTT);
    }
    float fitTime(String str,float size){
        paint.setTextSize(size*s);
        float room=max(1,2*min(px[2],sw-px[2])-8*s);
        return size*min(1,room/max(1,paint.measureText(str)));
    }
    void text(Canvas c,String str,float u,float v,float size,int rgb,int alpha){
        paint.setTextSize(size*s);tint(rgb,alpha*opacity/100);
        c.drawText(str,u,v,paint);
    }
    void project(int j,double a,double b,double d){
        a-=ox;b-=oy;d-=oz;
        double xx=a*ca-b*sa,yy=a*sa+b*ca;
        float fac=(float)(ratio/(1-max(-.33,min(.33,.064*(d*ct-yy*st)))));
        x[j]=cx+(float)xx*fac;y[j]=cy+(float)(yy*ct+d*st)*fac;
    }
    void trail(Canvas c,Orbit o,int j){
        if(length[j]<=0)return;
        int n=min(o.count,Orbit.trailSamples(length[j]));
        if(n==0)return;
        paint.setStrokeCap(Paint.Cap.ROUND);
        int used=0,batch=(n+39)/40;
        for(int k=0;k<n;k++){
            int a=((o.head+Orbit.CAP-1-k)%Orbit.CAP)*12+j*3;
            float px=x[j],py=y[j];
            project(j,o.history[a],o.history[a+1],o.history[a+2]);
            dots[used++]=px;dots[used++]=py;dots[used++]=x[j];dots[used++]=y[j];
            if(used>=batch*4||k==n-1){
                double t=1.-(k-(used/4-1)*.5)/n;
                tint(hue[j],(int)(2.3*luma[j]*(1-focus)*pow(t,fade[j]*.01)));
                paint.setStrokeWidth((float)(s*width[j]*.012*(.4+t)));
                c.drawLines(dots,0,used,paint);used=0;
            }
        }
        project(j,o.p[3*j],o.p[3*j+1],o.p[3*j+2]);
    }
    void sun(Canvas c,int i){
        float a=x[i],b=y[i],r=radius[i]*s;
        if(show(13)){
            c.save();c.translate(a,b);c.scale(15*r,15*r);
            paint.setShader(halos[i]);paint.setAlpha(round(255*(1-focus)));c.drawCircle(0,0,1,paint);
            paint.setShader(null);c.restore();
        }
        paint.setColor(bodies[i]);paint.setAlpha(round(255*(1-focus)));c.drawCircle(a,b,r*1.23f,paint);
        if(bodies[i]==COLORS[i]){paint.setColor(WHITE);paint.setAlpha(round(255*(1-focus)));c.drawCircle(a,b,r*.73f,paint);}
        if(focus>.05f)return;
        if(i<3&&show(12))text(c,Orbit.HOST[i],a+13*s,b-10*s,13,bodies[i],237);
        if(i==3&&show(11)){
            paint.setStrokeWidth(.65f*s);paint.setStyle(Paint.Style.STROKE);tint(ICE,opacity);
            c.drawCircle(a,b,12*s,paint);c.drawLine(a+9*s,b-9*s,a+22*s,b-21*s,paint);
            paint.setStyle(Paint.Style.FILL);text(c,en?"Planet":"行星",min(sw-12*s,a+32*s),b-21*s,9,ICE,217);
        }
    }
    void track(Orbit o){
        closeupActive=o.shot!=null||(endFocus||world.previewFocus)&&show(15)&&o.inCloseup();
        focus=o.shot!=null?o.shot.Opacity():closeupActive?o.focus():0;
        finale.Frame(closeupActive?o.f:null);
        if(focus<=0&&(o.debris==null||!show(15)))releaseGlobe();
    }
    void field(Canvas c,Orbit o,long ms){
        int size=o.debris!=null?104:144;
        if(map==null||map.Size!=size){
            releaseGlobe();
            map=new FieldMap(size);
            globe=Bitmap.createBitmap(size,size,Bitmap.Config.ARGB_8888);
        }
        if(plotted!=o||ms>=nextField||lockedField!=closeupActive){
            lockedField=closeupActive;
            map.Camera(ca,-sa,0,sa*ct,ca*ct,st,-sa*st,-ca*st,ct);
            if(o.debris!=null)map.Density(o.debris,lockedField);
            else map.Thermal(o.grid,o.air);
            globe.setPixels(map.Pixels,0,size,0,0,size,size);
            plotted=o;nextField=ms+65;
            legend=o.debris!=null?(en?"0     Density     ":"0     相对初始均值     ")+round(map.Peak*100)/100.+" ×"
                :round((o.grid.Min-273.15)*10)/10.+(en?"    °C    ":"     表温 °C     ")+round((o.grid.Max-273.15)*10)/10.;
        }
        if(o.debris!=null&&focus<1){
            float wide=s*(float)min(25,max(3,map.Extent*1.4));
            box.set(x[3]-wide,y[3]-wide,x[3]+wide,y[3]+wide);
            paint.setAlpha(round(255*(1-focus)));c.drawBitmap(globe,null,box,paint);
        }
        if(focus<=0)return;
        float r=s*(o.debris!=null?93:84.6f),a=sw*.5f,b=sh*.5f;
        box.set(a-r,b-r,a+r,b+r);
        paint.setAlpha(round(255*focus));c.drawBitmap(globe,null,box,paint);
        if(o.debris!=null&&focus>.05f){
            tint(WHITE,(int)(220*focus));
            for(int i=0;i<map.Markers.length;i+=2){
                dots[i]=a+(float)map.Markers[i]*r;dots[i+1]=b+(float)map.Markers[i+1]*r;
            }
            paint.setStrokeCap(Paint.Cap.ROUND);paint.setStrokeWidth(max(1.5f,s*1.78f));
            c.drawPoints(dots,0,map.Markers.length,paint);paint.setStrokeCap(Paint.Cap.BUTT);
        }
        if(focus>.25&&show(8)){
            float start=a-78*s,y0=min(b+102*s,sh*.739f-20*s);
            for(int j=0;j<64;j++){
                tint(map.Ramp[j*4],(int)(2.35*opacity*focus));
                c.drawRect(start+j*2.44f*s,y0,start+(j+1)*2.44f*s+1,y0+3*s,paint);
            }
            text(c,legend,a,y0+17*s,10,ICE,(int)(245*focus));
        }
    }
    SystemShot replay;
    boolean replayEnglish;
    String replayTitle,replayDetail;
    void systemFrame(Canvas c,Orbit o,long ms){
        SystemShot q=o.shot;
        boolean impact=q.Kind==SystemShot.Contact;
        double frame=q.Cursor();
        float a=sw*.5f,b=sh*.5f,r=126*s;
        int alpha=round(255*focus);
        paint.setStyle(Paint.Style.FILL);
        for(int i=0;i<4;i++)if((q.Mask&(1<<i))!=0){
            int last=(int)ceil(frame);
            float u=0,v=0;
            paint.setStrokeWidth(max(1,1.15f*s));
            for(int j=0;j<=last;j++){
                double n=min(j,frame);
                float x0=a+r*(float)q.At(n,i,0),y0=b+r*(float)q.At(n,i,1);
                if(j>0){
                    tint(bodies[i],(int)(alpha*(.16+.78*j/last)));
                    c.drawLine(u,v,x0,y0,paint);
                }
                u=x0;v=y0;
            }
            if(impact){
                pair.X[i]=u;pair.Y[i]=v;pair.R[i]=o.f.Radius[i]*r/q.Span;
                pairBody(c,o,i,1,alpha,ms);
            }else{
                if(show(13)){
                    c.save();c.translate(u,v);c.scale(31*s,31*s);
                    paint.setShader(halos[i]);paint.setAlpha(alpha);c.drawCircle(0,0,1,paint);
                    paint.setShader(null);c.restore();
                }
                tint(bodies[i],alpha);c.drawCircle(u,v,(i==3?3.1f:4.4f)*s,paint);
                tint(WHITE,alpha);c.drawCircle(u,v,(i==3?1.6f:2.7f)*s,paint);
                if(!clean&&show(8)&&i==q.A){
                    tint(ICE,(int)(alpha*.7*opacity/100));paint.setStrokeWidth(max(1,.62f*s));
                    c.drawLine(u+5*s,v+5*s,u+17*s,v+17*s,paint);
                    text(c,name(i),u+18*s,v+31*s,11,ICE,alpha);
                }
            }
        }
        if(clean||!show(8))return;
        if(replay!=q||replayEnglish!=en){
            replay=q;replayEnglish=en;
            boolean planet=q.Kind==SystemShot.Planet;
            String what=impact?(en?"Contact  ":"恒星相撞  ")+name(q.A)+" × "+name(q.B):
                planet?(en?"Planet escape":"行星持续逃逸"):(en?"Breakup  ·  ":"三星瓦解  ·  ")+name(q.A)+(en?" departs":" 星逃逸");
            replayTitle=(world.demo>=13?(en?"Preview  /  ":"预览  /  "):(en?"Replay  /  ":"轨迹回放  /  "))+what;
            replayDetail=impact?(en?"At contact  ":"接触时星心距  ")+round(q.Distance*Flight.KM/Flight.AU)+" km"+(en?"   ·   Relative  ":"   ·   相对速度  "):
                (planet?(en?"From stars  ":"确认时距三星质心  "):(en?"From pair  ":"确认时距双星质心  "))+round(q.Distance*100)/100.+" AU"+(en?"   ·   Outward  ":"   ·   径向远离  ");
            replayDetail+=round(q.Speed*100)/100.+" km/s";
        }
        text(c,replayTitle,a,b+119*s,14,WHITE,alpha);
        text(c,replayDetail,a,b+141*s,10,ICE,alpha);
        paint.setStrokeWidth(max(1,.7f*s));tint(ICE,alpha*opacity/400);
        c.drawLine(a-64*s,b+154*s,a+64*s,b+154*s,paint);
        tint(WHITE,alpha*opacity/115);
        c.drawLine(a-64*s,b+154*s,a-64*s+128*s*(float)min(1,q.Seconds/5),b+154*s,paint);
    }
    void overview(Canvas c){
        float a=sw-47*s,b=sh*.5f-(world.now.shot==null?82:112)*s,r=37*s;
        int alpha=(int)(focus*opacity*2.4f);
        tint(0xff071627,alpha*2/3);c.drawCircle(a,b,r,paint);
        paint.setStyle(Paint.Style.STROKE);paint.setStrokeWidth(.6f*s);
        tint(ICE,alpha/2);c.drawCircle(a,b,r,paint);c.drawCircle(a,b,r/2,paint);
        paint.setStyle(Paint.Style.FILL);
        for(int j=0;j<4;j++){
            float dx=(float)finale.X[j],dy=(float)finale.Y[j];
            tint(bodies[j],alpha);
            c.drawCircle(a+dx*r*.92f,b+dy*r*.92f,2.2f*s,paint);
            if((finale.Outside&(1<<j))!=0){
                paint.setStrokeWidth(s);
                c.drawLine(a+dx*r*.92f,b+dy*r*.92f,a+dx*r*1.09f,b+dy*r*1.09f,paint);
            }
        }
    }
    void draw(Canvas c,long ms,int w,int h){
        boolean simple=minimal&&world.demo<0&&world.now.debris==null&&focus<.05f;
        if(simple!=compact){compact=simple;labels=-1;}
        sw=w;sh=h;cx=sw/2;cy=sh*.5f;s=min(sw/385f,sh/520f);
        paint.setTextAlign(Paint.Align.CENTER);paint.setStyle(Paint.Style.FILL);
        backdrop(c);Orbit o=world.now;
        positions();
        if(world.demo<0){cx=px[0];cy=py[0];}
        double range=o.mode==1?2.12:1.75;
        boolean centered=world.view==AutoFrame.CenteredZoom&&world.demo<0;
        if(centered||(world.view==0&&world.demo<0)){
            // The fixed and centered cameras both observe the system barycentre.
            ox=oy=oz=0;
        }else if(o.f.Path.Policy==Evolution.Loop){
            ox=oy=oz=0;
            for(int i=0;i<12;i+=3)range=max(range,Orbit.norm(o.p,i));
        }else{
            range=o.f.Path.Frame(o.f,range);
            double[] centre=o.f.Path.Centre;ox=centre[0];oy=centre[1];oz=centre[2];
        }
        double angle=.35+o.angle+(world.demo<0?world.touchAngle:0);
        ca=cos(angle);sa=sin(angle);ct=.645;st=.764;
        if(world.demo<0&&world.touchTilt!=0){ct=cos(.87+world.touchTilt);st=sin(.87+world.touchTilt);}
        ratio=(float)(min(sw*.391,sh*.294)/range)*(world.demo<0?scale[0]*.01f:1);
        if(centered||(fitBodies&&world.view!=0&&world.demo<0)){
            if(framed!=o.f.Path){framing.Reset();framed=o.f.Path;}
            framing.Begin();
            for(int j=0;j<4;j++)if(show(j==3?15:14)){
                project(j,o.p[j*3],o.p[j*3+1],o.p[j*3+2]);
                framing.Add((x[j]-cx)/sw,(y[j]-cy)/sh);
            }
            framing.Fit(ms*.001,cx/sw,cy/sh,centered);
            cx+=framing.X*sw;cy+=framing.Y*sh;
            ratio*=framing.Scale;
        }else framing.Reset();
        track(o);
        if(show(10)){
            tint(ICE,(int)(opacity*.40*(1-focus)));paint.setStrokeWidth(max(.55f,s*.52f));paint.setStyle(Paint.Style.STROKE);
            c.drawCircle(cx,cy,ratio*1.40f,paint);c.drawCircle(cx,cy,ratio*.30f,paint);
            c.drawLine(cx-ratio*.39f,cy,cx+ratio*.39f,cy,paint);paint.setStyle(Paint.Style.FILL);
        }
        for(int j=0;j<4;j++){
            project(j,o.p[j*3],o.p[j*3+1],o.p[j*3+2]);if(focus<1&&show(j==3?15:14))trail(c,o,j);
        }
        if(!o.broken&&focus<.2&&show(9)&&show(14)&&show(15)&&(o.triple||o.aligned||o.still!=0)){
            paint.setStrokeWidth(.8f*s);tint(ICE,opacity);
            for(int j=0;j<3;j++)c.drawLine(x[j],y[j],x[3],y[3],paint);
        }
        if(focus<1){
            if(show(14))for(int j=0;j<3;j++)sun(c,j);
            if(show(15)&&o.debris==null)sun(c,3);
        }
        if(o.shot!=null)systemFrame(c,o,ms);
        else {
            replay=null;
            if(show(15)&&(focus>0||o.debris!=null))field(c,o,ms);
        }
        if(focus>0&&show(14)&&(mask&0x1fff)!=0)overview(c);
        if(!clean&&o.shot==null&&beacons&&focus<.05f&&o.debris==null)edge(c,o);
        cx=sw/2;
        if(!clean&&(mask&(compact?7:0x1fff))!=0)hud(c,o,ms);
        if(pairInset&&world.demo<0&&!clean&&!compact&&show(6)&&show(14)&&!closeupActive)
            closePair(c,o,ms);
        else pair.Clear();
        if(world.awaiting()){
            String msg=o.endReason(en)+(en?" · Tap to restart":"  ·  点此重启星系");
            float y=sh*.5f;
            paint.setTextAlign(Paint.Align.CENTER);paint.setStyle(Paint.Style.FILL);paint.setTextSize(15*s);
            float half=min(sw*.48f,paint.measureText(msg)/2+15*s);
            paint.setColor(0xe0132031);
            c.drawRoundRect(cx-half,y-19*s,cx+half,y+19*s,8*s,8*s,paint);
            text(c,msg,cx,y+5*s,15*min(1,(2*half-16*s)/max(1,paint.measureText(msg))),WHITE,240);
        }
    }
    static final String[] CN_PAIR={"静止","靠近","远离","投影遮掩","相撞","近掠","吞噬","解体","残余行星"};
    static final String[] EN_PAIR={"Still","Closing","Receding","Overlap","Contact","Flyby","Consumed","Disrupted","Remnant"};
    static final class PairLabel {
        int key=-1;
        long readAt,reading;
        String caption,distance;
        boolean km;
    }
    String name(int i){return i==3?(en?"Planet":"行星"):Orbit.HOST[i];}
    void pairCaption(PairLabel label,PairTracker.Group g,long ms){
        boolean km=g.Distance*Flight.AU<.01;
        long value=round(g.Distance*(km?Flight.KM:Flight.AU*1000));
        int key=(en?256:0)+g.Status*16+4*g.Leading()+g.Following();
        if(label.key==key&&km==label.km&&(value==label.reading||(ms>=label.readAt&&ms-label.readAt<100)))return;
        if(label.key!=key)label.caption=name(g.Leading())+" · "+name(g.Following())+"  "+(en?EN_PAIR:CN_PAIR)[g.Status];
        label.key=key;label.km=km;label.readAt=ms;label.reading=value;
        long part=value%1000;
        label.distance=km?value+" km":value/1000+"."+(part<10?"00":part<100?"0":"")+part+" AU";
    }
    void pairBody(Canvas c,Orbit o,int i,float k,int a,long ms){
        float r=(float)pair.R[i],u=(float)pair.X[i],v=(float)pair.Y[i];
        if(i==3&&o.f.Consumed)return;
        if(i==3&&o.debris!=null){
            float span=(float)(r*max(1,map.Extent));
            box.set(u-span,v-span,u+span,v+span);paint.setAlpha(a);
            c.drawBitmap(globe,null,box,paint);
            if(o.f.Dispersed||r>=1)return;
        }
        boolean dot=i==3&&r<=1;
        double level=i==3?0:PairTracker.Surface(o.f,i);
        boolean small=r<=8;
        int style=(small?1:0)+(show(13)?2:0);
        if(discs[i]==null||discRGB[i]!=bodies[i]||(i==3?dot!=pin||!dot&&(ms-planetStamp>=66||ms<planetStamp):levels[i]!=level||starStyles[i]!=style)){
            int n=PairTracker.Size;
            if(discs[i]==null)discs[i]=Bitmap.createBitmap(n,n,Bitmap.Config.ARGB_8888);
            if(discPixels==null)discPixels=new int[n*n];
            if(i==3){
                pin=dot;planetStamp=ms;
                pair.Disc(discPixels,bodies[i],dot?1:level,!dot);
            }else{
                levels[i]=level;starStyles[i]=style;
                pair.Star(discPixels,bodies[i],level,i,small,show(13));
            }
            discRGB[i]=bodies[i];
            discs[i].setPixels(discPixels,0,n,0,0,n,n);
        }
        r=dot?max(1.55f,1.35f/k):i==3?r:max(r,max(1.92f,1.55f/k));
        if(i!=3)r*=PairTracker.StarExtent(small);
        box.set(u-r,v-r,u+r,v+r);paint.setAlpha(a);c.drawBitmap(discs[i],null,box,paint);
    }
    void closePair(Canvas c,Orbit o,long ms){
        for(int i=0;i<4;i++){pair.ScreenX[i]=x[i];pair.ScreenY[i]=y[i];}
        if(!pair.Find(show(15)&&(!o.broken||o.debris!=null)?4:3,sw,sh,26*s,35*s,ms))return;
        int n=pair.Second.Mask==0?1:2;
        float k=min(s*.71f*max(.8f,min(1.45f,scale[5]*.01f)),sw/(244*n));
        float half=(n*242-10)*k*.5f,mid=max(half+5*k,min(sw-half-5*k,px[5]));
        float bottom=py[5]-9*k;
        for(int i=4;i>=3;i--){
            if(i==4?!(show(3)||show(4)||show(5)):!show(8))continue;
            float u=s*scale[i]*.01f;
            if(abs(px[i]-mid)<half+100*u&&py[i]-16*u<bottom&&py[i]+28*u>bottom-164*k)
                bottom=py[i]-16*u;
        }
        float top=bottom>=170*k?bottom-164*k:min(sh-170*k,py[5]+14*k);
        if(insetStars==null){
            insetStars=new float[296];Random random=new Random(821);
            for(int j=0;j<insetStars.length;j+=2){
                insetStars[j]=3+random.nextInt(226);insetStars[j+1]=3+random.nextInt(158);
            }
        }
        for(int m=0;m<n;m++){
            PairTracker.Group g=m==0?pair.First:pair.Second;
            int a=(int)(2.55f*g.Opacity*opacity);
            if(a<=0)continue;
            pair.Project(g,o.f,ca,-sa,0,sa*ct,ca*ct,st,-sa*st,-ca*st,ct,
                         o.debris==null?1:max(1,map.Extent));
            PairLabel label=insetLabels[m];pairCaption(label,g,ms);
            c.save();c.translate(mid-half+242*m*k,top);c.scale(k,k);
            box.set(1,1,231,163);paint.setStyle(Paint.Style.FILL);
            tint(0xff040914,a);c.drawRect(box,paint);
            c.save();if(m!=0){c.translate(232,0);c.scale(-1,1);}
            if(sky!=null&&background!=5){paint.setAlpha(a*3/4);c.drawBitmap(sky,null,box,paint);}
            paint.setStrokeWidth(1.18f);tint(ICE,a/3);c.drawPoints(insetStars,paint);
            c.restore();
            tint(0xff030810,a/2);c.drawRect(1,1,231,30,paint);
            paint.setStyle(Paint.Style.STROKE);tint(DIM,a/3);paint.setStrokeWidth(1);
            c.drawRect(box,paint);paint.setStyle(Paint.Style.FILL);
            tint(WHITE,a);paint.setTextAlign(Paint.Align.LEFT);paint.setTextSize(en?13:15);
            c.drawText(label.caption,10,22,paint);
            paint.setTextAlign(Paint.Align.RIGHT);paint.setTextSize(15);c.drawText(label.distance,222,22,paint);
            paint.setTextAlign(Paint.Align.CENTER);
            for(int j=0;j<g.Count;j++){
                int i=pair.Order[j];
                if(i==3&&o.f.Consumed)continue;
                if(pair.Pin[i]){
                    float px=(float)pair.X[i],py=(float)pair.Y[i];
                    int sx=(pair.Label[i]&1)==0?-1:1,sy=pair.Label[i]<2?-1:1;
                    float edge=PairTracker.Ring*.7071068f,arm=sx*PairTracker.Shelf(i);
                    float elbowX=px+sx*PairTracker.Bend,elbowY=py+sy*PairTracker.Bend;
                    tint(bodies[i],a*65/100);paint.setStrokeWidth(1);paint.setStyle(Paint.Style.STROKE);
                    c.drawCircle(px,py,PairTracker.Ring,paint);
                    c.drawLine(px+sx*edge,py+sy*edge,elbowX,elbowY,paint);
                    c.drawLine(elbowX,elbowY,elbowX+arm,elbowY,paint);
                    paint.setStyle(Paint.Style.FILL);tint(ICE,a*91/100);paint.setTextSize(i==3?(en?13:14):18);
                    c.drawText(name(i),elbowX+arm*.5f,elbowY-PairTracker.Rise(i)+5,paint);
                    continue;
                }
                float tx=PairTracker.AnchorX(pair.Label[i]),ty=PairTracker.AnchorY(pair.Label[i]);
                float dx=tx-(float)pair.X[i],dy=ty-(float)pair.Y[i];
                float len=(float)hypot(dx,dy),end=i==3?19:10,start=(float)pair.R[i]+4;
                if(len>start+end){
                    tint(ICE,a/2);paint.setStrokeWidth(1);
                    c.drawLine(tx-dx*end/len,ty-dy*end/len,tx-dx*(1-start/len),ty-dy*(1-start/len),paint);
                }
                tint(bodies[i],a);paint.setTextSize(i==3?(en?13:15):20);
                c.drawText(i==3&&o.f.Dispersed?(en?"Debris":"碎片"):name(i),tx,ty+5,paint);
            }
            for(int j=0;j<g.Count;j++)pairBody(c,o,pair.Order[j],k,a,ms);
            c.restore();
        }
    }
    void edge(Canvas c,Orbit o){
        float mx=s*53,my=s*24,a=min(sw-mx,max(mx,cx)),b=min(sh-my,max(my,cy));
        int used=0;
        for(int i=0;i<4;i++){
            if(!show(i==3?15:14)||x[i]>=0&&x[i]<sw&&y[i]>=0&&y[i]<sh)continue;
            float dx=x[i]-a,dy=y[i]-b;
            float t=min((dx>=0?sw-mx-a:a-mx)/max(.001f,abs(dx)),(dy>=0?sh-my-b:b-my)/max(.001f,abs(dy)));
            float u=a+t*dx,v=b+t*dy,base=v;
            for(int n=0;n<7;n++){
                boolean clear=true;
                for(int m=0;m<used;m++)if(abs(u-flagX[m])<101*s&&abs(v-flagY[m])<21*s)clear=false;
                if(clear&&v>=my&&v<=sh-my)break;
                v=base+(n%2==0?1:-1)*(1+n/2)*23*s;
            }
            flagX[used]=u;flagY[used++]=v;
            int j=i*3,dist=(int)min(999999,round(Orbit.norm(o.p,j)*Flight.AU*10));
            boolean back=o.p[j]*o.v[j]+o.p[j+1]*o.v[j+1]+o.p[j+2]*o.v[j+2]<0;
            int key=dist*2+(back?1:0);
            if(key!=flagKeys[i]){
                flags[i]=(i==3?(en?"P":"行星"):Orbit.HOST[i])+(back?" ↘ ":" ↗ ")+(dist/10.)+" AU";
                flagKeys[i]=key;
            }
            tint(0xff08111e,170*opacity/100);c.drawRect(u-50*s,v-10*s,u+50*s,v+10*s,paint);
            c.save();c.translate(u-41*s,v);c.rotate((float)toDegrees(atan2(dy,dx)));
            tint(bodies[i],230*opacity/100);paint.setStrokeWidth(1.4f*s);
            c.drawLine(-2*s,-3*s,2*s,0,paint);c.drawLine(2*s,0,-2*s,3*s,paint);c.restore();
            text(c,flags[i],u+5*s,v+3.5f*s,10,bodies[i],240);
        }
    }
    void hud(Canvas c,Orbit o,long ms){
        long tick=System.currentTimeMillis()/60000;
        if(minute!=tick){
            minute=tick;Date d=new Date();
            clock=DateFormat.format("HH:mm",d).toString();
            date=DateFormat.format("yyyy-MM-dd",d).toString();
            weekday=en?new java.text.SimpleDateFormat("EEEE",java.util.Locale.ENGLISH).format(d):
                "星期"+"日一二三四五六".charAt(java.util.Calendar.getInstance().get(java.util.Calendar.DAY_OF_WEEK)-1);
        }
        float size=scale[1]*.01f,row=py[1];
        if(show(0)){text(c,clock,px[1],row,44*size,WHITE,223);row+=23*s*size;}
        if(show(1)){
            text(c,weekday,px[1],row,12*size,ICE,182);
            text(c,date,px[1],row+17*s*size,11.5f*size,ICE,178);
        }
        if(o.shot!=null)return;
        // The clock and temperature use independent display cadences.
        if(show(2)){
            long elapsed=Orbit.durationKey(o.time/Flight.DAY);
            String reason=world.demo<0&&world.noticeSeconds>0&&!world.ended()?world.previousEnd:null;
            if(systemAge==null||systemNumber!=o.counts.SystemNumber||systemKey!=elapsed||lastReason!=reason){
                lastReason=reason;
                systemKey=elapsed;systemNumber=o.counts.SystemNumber;
                systemAge=o.counts.systemLabel(en)+(en?"    ·    Age ":"    ·    已存在 ")+Orbit.durationText(elapsed,en,groupYears);
                if(reason!=null)systemAge+=(en?"    ·    Previous system: ":"    ·    上轮")+reason;
                systemSize=fitTime(systemAge,.105f*scale[2]);
            }
            long key=Orbit.durationKey(((o.life>=4?o.died:o.time)-o.born)/Flight.DAY);
            long active=Orbit.durationKey(o.activeTime/Flight.DAY);
            if(age==null||ageSerial!=o.serial||ageKey!=key||activeKey!=active){
                ageSerial=o.serial;ageKey=key;activeKey=active;
                age=(en?"CIV "+o.serial+"  /  Survived ":"第 "+o.serial+" 号文明  ·  已延续 ")+Orbit.durationText(key,en,groupYears)
                    +(en?"  /  Active ":"  ·  已发展 ")+Orbit.durationText(active,en,groupYears);
                ageSize=fitTime(age,.11f*scale[2]);
            }
        }
        if(show(5)){
            int tenth=o.displayTemperature(ms,world.demo<0&&World.paused);
            if(temp==null||temperatureTenth!=tenth){
                temperatureTenth=tenth;temp=o.broken?"—":tenth/10.+" °C";
            }
        }
        if(labels!=ms/350){
            labels=ms/350;
            if(show(4))era=en?Terms.Text(o.era())+"   "+(o.host<0?(o.handingOver()?"Transition":"Free"):Orbit.HOST[o.host]):
                o.era()+"    "+(o.host<0?(o.handingOver()?"主星交接中":"自由漂移"):"环绕 "+Orbit.HOST[o.host]);
            if(show(3))stage=en?Terms.Text(o.lifeText()):(o.life>=4?"毁于":"")+o.lifeText();
            if(show(8)){
                String event=o.debris!=null?o.state()+"  ·  最大束缚团 "+round(o.debris.Bound*100)+"%":focus>.2f?"文明终结  ·  "+Orbit.LIFE[o.life]:o.sky();
                if(world.demo==7&&o.debris==null&&o.counts.Current[EventCounts.PASS]!=0)event=(o.f.LastFraction<.99?"部分剥离":"完整幸存")+"   "+round(o.f.LastFraction*100)+"%";
                if(world.demo==9)event=world.preroll>0?"演算中…":o.serial>1?"新文明诞生":"等待重建";
                if(world.demo>=10)event=world.preroll>0?"演算中…":o.f.Path.Ejected>=0?o.state():world.demo==10?
                    "γ "+round(Orbit.norm(o.p,6)*Flight.AU*10)/10.+" AU"+(o.f.Path.Returns>0?" 已返回":""):world.demo==11?"主星更替 "+o.transfers:"α "+round(Orbit.norm(o.p,0)*Flight.AU*10)/10.+" AU";
                banner=world.demo<0||world.demo==7?event:"演示   /   "+world.title()+"   ·   "+event;
                if(en)banner=o.debris==null?Terms.Text(o.sky()):Terms.Text(o.state())+"   "+round(100*o.debris.Bound)+"%";
            }
        }
        if(!compact&&audit&&(o.f.Cage||o.custom||o.f.Error>.001||o.f.Lum[0]!=1||o.f.Lum[1]!=1||o.f.Lum[2]!=1)&&world.demo<0)text(c,o.f.Cage?"CAGE":o.f.Error>.001?"ΔE > 0.1%":o.custom?"CUSTOM":"LUMINOSITY",cx,.067f*sh,11,ICE,220);
        if(show(2)){
            text(c,age,px[2],py[2],ageSize,WHITE,158);
            text(c,systemAge,px[2],py[2]+.16f*s*scale[2],systemSize,ICE,170);
        }
        if(compact)return;
        if(show(8))text(c,banner,px[3],py[3],.13f*scale[3],ICE,224);
        size=scale[4]*.01f;
        if(show(4))text(c,era,px[4],py[4],11*size,WHITE,200);
        if(show(3))text(c,stage,px[4]-59*s*size,py[4]+21*s*size,11*size,DIM,212);
        if(show(5))text(c,temp,px[4]+59*s*size,py[4]+21*s*size,11*size,DIM,212);
        if(show(6)||show(7)){
            for(int j=0;j<3;j++){
                double speed=Orbit.norm(o.v,j*3);
                tint(bodies[j],opacity*2);paint.setStrokeWidth(1.3f*s);
                if(show(6)){
                    float k=s*scale[5]*.01f,x0=px[5]+((j-1)*67-23)*k;
                    c.drawLine(x0,py[5],x0+(float)min(51,21*speed)*k,py[5],paint);
                }
                if(show(7)){
                    float unit=s*scale[6]*.01f;paint.setStrokeWidth(.78f*unit);
                    int n=o.speedLines(j,px[6]+94*unit,py[6],unit,speed,dots);
                    if(n>0)c.drawLines(dots,0,n,paint);
                }
            }
        }
    }
}
