package app.trisolar.sky;

import android.app.*;
import android.graphics.*;
import android.text.InputType;
import android.view.*;
import android.widget.*;
import java.io.*;
import java.util.Locale;
import static java.lang.Math.*;
import static app.trisolar.sky.Control.*;

// Lives only while the user edits a draft. The service never owns this dialog or its trial.
final class OrbitEditor extends Dialog {
    final Control host;
    final boolean en;
    final String original;
    final String[] names;
    final Sky sky;
    final TextView[] bodies=new TextView[4],planes=new TextView[3],fields=new TextView[7];
    final TextView info,status,trialButton,apply;
    final String[] keys={"M","X","Y","Z","Vx","Vy","Vz"};
    final int[] colors={0xffffca73,0xffd3ecff,0xffff8c61,0xff54d3ff};
    SeedSpace d;
    SeedSpace.Trial trial;
    boolean valid;
    String l(String cn,String english){return en?english:cn;}
    String fmt(double v){return String.format(Locale.ROOT,"%.6g",v);}
    int dp(int v){return host.dp(v);}
    TextView btn(LinearLayout row,String label,Runnable click){
        TextView b=host.button(row,label,false,click);
        b.setTextSize(13);b.setPadding(dp(1),0,dp(1),0);
        return b;
    }
    OrbitEditor(Control h,String rows){
        super(h,android.R.style.Theme_Material_NoActionBar);
        host=h;en=h.get("english",0)==1;
        requestWindowFeature(Window.FEATURE_NO_TITLE);
        original=rows;d=new SeedSpace(rows);
        names=new String[]{"α","β","γ",l("行星","Planet")};
        LinearLayout root=h.column();root.setBackgroundColor(NIGHT);
        root.setPadding(dp(12),dp(8),dp(12),dp(6));
        root.setOnApplyWindowInsetsListener((v,i)->{
            Insets bars=i.getInsets(WindowInsets.Type.systemBars()|WindowInsets.Type.displayCutout());
            v.setPadding(dp(12)+bars.left,bars.top+dp(6),dp(12)+bars.right,bars.bottom+dp(5));return i;
        });
        root.addView(h.label(l("三维摆放   /   初始状态","3D placement   /   Initial state"),17,CYAN));
        ScrollView scroll=new ScrollView(h);
        root.addView(scroll,new LinearLayout.LayoutParams(-1,0,1));
        LinearLayout content=h.column();scroll.addView(content,-1,-2);
        LinearLayout row=h.row(content);
        for(int i=0;i<3;i++){
            int n=i;planes[i]=btn(row,SeedSpace.PLANES[i],()->{d.plane=n;update();});
        }
        sky=new Sky();
        btn(row,l("正视","Face"),()->{d.yaw=0;d.pitch=PI/2;sky.invalidate();});
        btn(row,l("全景","Fit"),()->{d.fit(trial);sky.invalidate();});
        content.addView(sky,-1,dp(266));
        content.addView(h.label(l("拖动天体移动，空白处旋转，双指缩放。箭头表示初速度方向。","Drag a body to move. Drag empty space to rotate. Pinch to zoom. Arrows show initial velocity."),12,MUTE));
        row=h.row(content);
        for(int i=0;i<4;i++){
            int n=i;bodies[i]=btn(row,names[i],()->{d.selected=n;update();});
        }
        info=h.label("",13,WHITE);content.addView(info);
        row=h.row(content);
        for(int i=0;i<7;i++){
            if(i==4)row=h.row(content);
            int n=i;fields[i]=btn(row,"",()->edit(n));fields[i].setTextSize(12);
        }
        content.addView(h.label(l("点数字修改质量、位置 (AU) 与初速度 (km/s)。只拖位置会保留原速度，应用时按质心重新对齐。","Tap to edit mass, position (AU) and velocity (km/s). Moving keeps velocity. Applied positions are recentred."),12,MUTE));
        row=h.row(content);
        btn(row,l("恢复初值","Reset"),()->{d=new SeedSpace(original);changed();});
        btn(row,l("主星更替示例","Host change"),()->{
            try{d=SeedSpace.exchange(h.getAssets().open("orbits"));changed();}
            catch(IOException e){host.note(l("无法读取初值","Cannot read orbit data"));}
        });
        trialButton=btn(row,l("试算 12 年","Try 12 yr"),this::preview);
        status=h.label("",13,CYAN);content.addView(status);
        row=h.row(root);btn(row,l("取消","Cancel"),this::dismiss);
        apply=btn(row,l("应用并重开","Apply & restart"),this::confirm);h.style(apply,true);
        setContentView(root);changed();
    }
    void edit(int k){
        int j=7*d.selected+k;
        EditText box=new EditText(getContext());
        box.setSingleLine();box.setInputType(InputType.TYPE_CLASS_NUMBER|InputType.TYPE_NUMBER_FLAG_DECIMAL|InputType.TYPE_NUMBER_FLAG_SIGNED);
        box.setText(Double.toString(d.row[j]));box.selectAll();
        AlertDialog dialog=new AlertDialog.Builder(getContext()).setTitle(names[d.selected]+"  /  "+keys[k]+(k==0?(d.selected==3?"  M⊕":"  M☉"):k<4?"  AU":"  km/s"))
            .setView(box).setNegativeButton(l("取消","Cancel"),null).setPositiveButton(l("确定","OK"),null).show();
        dialog.getButton(AlertDialog.BUTTON_POSITIVE).setOnClickListener(v->{
            double value=Double.NaN;
            try{value=Double.parseDouble(box.getText().toString());}catch(NumberFormatException ignored){}
            if(!(abs(value)<=500)||k==0&&(value<.08||value>10)){box.setError(k==0?"0.08 … 10":"−500 … 500");return;}
            d.row[j]=value;changed();dialog.dismiss();
        });
    }
    void update(){
        for(int i=0;i<3;i++)host.style(planes[i],d.plane==i);
        for(int i=0;i<4;i++)host.style(bodies[i],d.selected==i);
        for(int i=0;i<7;i++)fields[i].setText(keys[i]+"\n"+fmt(d.row[d.selected*7+i]));
        double r=Double.MAX_VALUE;int near=0;
        for(int i=0;i<4;i++)if(i!=d.selected){
            double dist=SeedSpace.distance(d.row,7*i+1,d.row,7*d.selected+1);
            if(dist<r){r=dist;near=i;}
        }
        int v=7*d.selected+4;
        double speed=hypot(hypot(d.row[v],d.row[v+1]),d.row[v+2]);
        info.setText((d.selected==3?l("地球质量","Earth masses"):l("太阳质量","Solar masses"))+
            l("    /    最近天体  ","    /    Nearest  ")+names[near]+"   "+fmt(r)+" AU\n"+
            l("初速 ","Speed ")+fmt(speed)+" km/s   ·   "+l("相对 ","Rel. ")+names[near]+"  "+
            fmt(SeedSpace.distance(d.row,v,d.row,7*near+4))+" km/s");
        sky.invalidate();
    }
    void changed(){
        sky.removeCallbacks(advance);trial=null;
        valid=Orbit.parse(d.text(),new Flight());
        trialButton.setText(l("试算 12 年","Try 12 yr"));
        trialButton.setEnabled(valid);apply.setEnabled(valid);apply.setAlpha(valid?1:.4f);
        status.setTextColor(valid?CYAN:0xffff9488);
        status.setText(valid?l("试算不影响桌面实况，首次进入近掠或终局时停止。","Preview stops at a close encounter or the end of this system."):l("天体实体重叠，请把它们分开。","Bodies overlap. Increase separation."));
        update();
    }
    void confirm(){
        if(!valid)return;
        new AlertDialog.Builder(getContext()).setTitle(l("应用自定义初值？","Apply custom initial state?"))
            .setMessage(l("从第 0 年重开，清空当前演算的排行、日志和统计。","Restart at year 0 and clear current ranking, log and statistics."))
            .setNegativeButton(l("取消","Cancel"),null).setPositiveButton(l("应用","Apply"),(dialog,k)->{
                host.prefs.edit().putString("rows",d.text()).putInt("custom",1).putInt("config",host.get("config",0)+1).apply();
                dismiss();host.refresh();host.select(2);
            }).show();
    }
    void preview(){
        if(trial!=null){changed();return;}
        if(!valid||host.world==null)return;
        try{
            World w=host.world;
            double[] light={w.get("L0",100)*.01,w.get("L1",100)*.01,w.get("L2",100)*.01};
            Orbit u=new Orbit(host.getAssets().open("orbits"),w.mode,1,0,1,d.text(),light,1);
            w.evolution(u);
            trial=new SeedSpace.Trial(u,d,w.keepAfterDeath);trialButton.setText(l("清除试算","Clear"));
            advance.run();
        }catch(IOException e){host.note(l("无法读取轨道数据","Cannot read orbit data"));}
    }
    final Runnable advance=new Runnable(){
        public void run(){
            if(trial==null||!isShowing())return;
            long stop=System.nanoTime()+4500000;
            for(int i=0;i<16&&!trial.done()&&System.nanoTime()<stop;i++)trial.step();
            Orbit u=trial.orbit;
            String state=u.f.Active?l("进入近掠","Close encounter"):u.ended(trial.keep)?l("本轮终局","End of run"):
                u.host<0?l("自由漂移","Unbound"):l("主星 ","Host ")+Orbit.HOST[u.host];
            status.setText(String.format(Locale.ROOT,"%.2f",u.time*Flight.YEAR)+l(" 年  ·  "," yr  ·  ")+state+
                (trial.transfer.isEmpty()?"":l("  ·  首次更替 ","  ·  Transfer ")+trial.transfer+l(" 年"," yr")));
            sky.invalidate();if(!trial.done())sky.postDelayed(this,30);
        }
    };
    @Override public void dismiss(){
        if(sky!=null)sky.removeCallbacks(advance);trial=null;super.dismiss();
    }
    final class Sky extends View {
        final Paint p=new Paint(Paint.ANTI_ALIAS_FLAG);
        final Path line=new Path();
        final double[] proj=new double[2],xyz=new double[3];
        final ScaleGestureDetector zoom;
        float x,y,lastX,lastY,unit;
        boolean moving,multi;
        Sky(){
            super(host);setBackgroundColor(0xff070f1d);
            setContentDescription(l("拖动天体，旋转视角或双指缩放","Drag bodies, orbit view or pinch to zoom"));
            zoom=new ScaleGestureDetector(host,new ScaleGestureDetector.SimpleOnScaleGestureListener(){
                public boolean onScale(ScaleGestureDetector detector){
                    d.span=max(.0001,min(2500,d.span/detector.getScaleFactor()));invalidate();return true;
                }
            });
        }
        void point(double[] data,int i){
            d.project(data,i,proj);
            x=getWidth()*.5f+(float)proj[0]*unit;y=getHeight()*.5f+(float)proj[1]*unit;
        }
        void grid(double a,double b){
            xyz[d.a()]=a+d.center[d.a()];xyz[d.b()]=b+d.center[d.b()];
            xyz[d.h()]=d.row[d.selected*7+1+d.h()];point(xyz,0);
        }
        @Override public boolean onTouchEvent(MotionEvent event){
            zoom.onTouchEvent(event);
            int action=event.getActionMasked();float tx=event.getX(),ty=event.getY();
            if(action==MotionEvent.ACTION_DOWN){
                getParent().requestDisallowInterceptTouchEvent(true);
                lastX=tx;lastY=ty;moving=multi=false;
                double best=dp(23);int pick=-1;
                for(int j=0;j<4;j++){
                    int i=(d.selected+j)%4;point(d.row,i*7+1);
                    double r=hypot(tx-x,ty-y);
                    if(r<best){pick=i;best=r;}
                }
                if(pick>=0){d.selected=pick;moving=true;update();}
            }else if(action==MotionEvent.ACTION_CANCEL||action==MotionEvent.ACTION_UP){
                getParent().requestDisallowInterceptTouchEvent(false);moving=false;
            }else if(event.getPointerCount()>1)multi=true;
            else if(action==MotionEvent.ACTION_MOVE&&!multi&&unit>0){
                if(moving){d.move((tx-lastX)/unit,(ty-lastY)/unit);changed();}
                else{d.yaw+=(tx-lastX)/dp(110);d.pitch=max(.16,min(PI/2,d.pitch+(ty-lastY)/dp(110)));invalidate();}
                lastX=tx;lastY=ty;
            }
            return true;
        }
        void segment(Canvas c,float sx,float sy){c.drawLine(sx,sy,x,y,p);}
        void drawBody(Canvas c,int i){
            int k=7*i+1;point(d.row,k);float bx=x,by=y;
            float r=dp(i==3?5:8);double len=hypot(hypot(d.row[k+3],d.row[k+4]),d.row[k+5]);
            if(len>0){
                for(int j=0;j<3;j++)xyz[j]=d.row[k+j]+d.row[k+j+3]*d.span*.27/len;
                point(xyz,0);
                if(hypot(x-bx,y-by)>dp(6)){
                    p.setColor(colors[i]);p.setStrokeWidth(dp(1));segment(c,bx,by);
                    double angle=atan2(y-by,x-bx);
                    for(int dir=-1;dir<=1;dir+=2)segment(c,x-(float)cos(angle+.5*dir)*dp(5),y-(float)sin(angle+.5*dir)*dp(5));
                }
            }
            p.setStyle(Paint.Style.FILL);p.setColor(colors[i]);p.setAlpha(35);
            c.drawCircle(bx,by,2*r,p);p.setAlpha(255);c.drawCircle(bx,by,r,p);
            p.setColor(WHITE);p.setAlpha(195);c.drawCircle(bx-.25f*r,by-.25f*r,.5f*r,p);
            if(i==d.selected){
                p.setStyle(Paint.Style.STROKE);p.setColor(CYAN);
                c.drawCircle(bx,by,r+dp(5),p);p.setStyle(Paint.Style.FILL);
            }
            p.setColor(i==d.selected?CYAN:WHITE);p.setTextSize(dp(13));
            c.drawText(names[i],bx+dp(11),by-dp(9),p);
        }
        @Override protected void onDraw(Canvas c){
            unit=(float)(min(getHeight(),getWidth())*.5/d.span);
            double step=pow(10,floor(log10(d.span*.27)));
            if(d.span/step>15)step*=5;else if(d.span/step>7)step*=2;
            double edge=step*12;
            p.setStrokeWidth(1);
            for(int j=-12;j<=12;j++){
                p.setColor(j==0?0x8073bcd3:0x355383a3);
                grid(j*step,-edge);float sx=x,sy=y;grid(j*step,edge);segment(c,sx,sy);
                grid(-edge,j*step);sx=x;sy=y;grid(edge,j*step);segment(c,sx,sy);
            }
            if(trial!=null){
                p.setStyle(Paint.Style.STROKE);p.setStrokeWidth(dp(1)*.75f);
                for(int i=0;i<4;i++){
                    p.setColor(colors[i]);p.setAlpha(154);line.rewind();
                    for(int j=0;j<trial.count;j++){
                        point(trial.points,j*12+3*i);if(j==0)line.moveTo(x,y);else line.lineTo(x,y);
                    }
                    c.drawPath(line,p);c.drawCircle(x,y,dp(2),p);
                }
                p.setStyle(Paint.Style.FILL);
            }
            for(int i=0;i<4;i++)if(i!=d.selected)drawBody(c,i);
            drawBody(c,d.selected);
            p.setTextSize(dp(11));p.setColor(MUTE);
            c.drawText(SeedSpace.PLANES[d.plane]+"  /  "+Double.toString(step)+l(" AU 每格"," AU per step"),dp(9),dp(17),p);
            c.drawText(l("圆点仅供定位","Symbolic sizes"),dp(9),getHeight()-dp(10),p);
            for(int i=0;i<3;i++){
                for(int j=0;j<3;j++)xyz[j]=d.center[j]+(j==i?1:0);
                d.project(xyz,0,proj);
                float a=getWidth()-dp(39),b=getHeight()-dp(38);
                p.setColor(i==0?0xffff9687:i==1?CYAN:0xff9abafa);
                c.drawLine(a,b,a+dp(19)*(float)proj[0],b+dp(19)*(float)proj[1],p);
                c.drawText(keys[1+i],a+dp(26)*(float)proj[0]-dp(4),b+dp(26)*(float)proj[1]+dp(4),p);
            }
        }
    }
}
