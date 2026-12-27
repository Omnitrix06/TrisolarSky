package app.trisolar.sky;

import android.app.AlertDialog;
import android.content.SharedPreferences;
import android.graphics.*;
import android.view.MotionEvent;
import android.widget.LinearLayout;

/** One set of normalized anchors for the preview and the wallpaper. */
final class LayoutEditor {
    static final String[] NAMES={"星系","时钟与日期","文明纪年","天象提示","纪元与环境","恒星速度条","速度曲线"};
    static final String[] EN={"System","Clock and date","Civilization","Phenomena","Era and climate","Speed bars","Speed graph"};
    final Control app;
    final Paint guide=new Paint(Paint.ANTI_ALIAS_FLAG);
    final RectF frame=new RectF();
    final boolean english;
    int group;
    boolean moving;
    LayoutEditor(Control owner){
        app=owner;english=app.get("english",0)==1;
        guide.setStrokeWidth(app.dp(1));guide.setStyle(Paint.Style.STROKE);
        app.preview.setContentDescription(english?"Drag to position the selected item":"在预览中拖动当前元素");
        app.preview.getLayoutParams().height=app.dp(Math.min(350,app.getResources().getConfiguration().screenHeightDp* .42f));
        app.preview.requestLayout();
    }
    boolean pinned(){return group==0&&app.world.view==AutoFrame.CenteredZoom;}
    void show(int selected){
        group=selected;
        SkyPaint art=app.art;
        if(art.sh>0)art.positions();
        app.panel.removeAllViews();
        String[] names=english?EN:NAMES;
        LinearLayout header=app.row(app.panel);
        app.button(header,names[group]+"  ▾",true,()->new AlertDialog.Builder(app)
            .setSingleChoiceItems(names,group,(d,i)->{d.dismiss();show(i);}).show());
        app.button(header,english?"Done":"完成布局",false,()->app.select(0));
        if(pinned())app.hint(english?"Centered zoom locks position. You can still adjust size.":"居中缩放锁定星系位置，仍可调整大小。");
        else app.hint(english?"Drag inside the preview. Hidden items stay hidden.":"在预览内拖动定位，十字线标示锚点。隐藏的元素可回桌面页开启。");
        int y=art.top[group];
        if(y<0)y=art.sh>0?Math.round(art.py[group]*100/art.sh):50;
        if(!pinned())app.slider(english?"Horizontal":"水平","placeX"+group,art.left[group],0,100,"%");
        if(!pinned())app.slider(english?"Vertical":"垂直","placeY"+group,y,0,100,"%");
        app.slider(english?"Size":"大小","placeSize"+group,art.scale[group],50,160,"%");
        LinearLayout row=app.row(app.panel);
        if(!pinned())app.button(row,english?"Center":"当前居中",false,()->{
            app.prefs.edit().putInt("placeX"+group,50).putInt("placeY"+group,50).apply();apply();
        });
        app.button(row,english?"Reset item":"重置当前项",false,()->{if(pinned())app.prefs.edit().remove("placeSize0").apply();else reset(app.prefs.edit(),group).apply();apply();});
        app.button(app.row(app.panel),english?"Reset all positions":"恢复全部默认布局",false,()->{
            SharedPreferences.Editor edit=app.prefs.edit();
            for(int i=0;i<NAMES.length;i++)reset(edit,i);
            for(String k:new String[]{"systemX","systemY","systemSize","clockX","clockSize","clockPosition","hudX","hudY","hudSize"})edit.remove(k);
            edit.apply();apply();
        });
        app.scroll.scrollTo(0,0);app.preview.invalidate();
    }
    SharedPreferences.Editor reset(SharedPreferences.Editor e,int i){
        return e.remove("placeX"+i).remove("placeY"+i).remove("placeSize"+i);
    }
    void apply(){app.refresh();show(group);}
    void slide(String key,int value){
        SkyPaint a=app.art;
        if(key.startsWith("placeX"))a.left[group]=value;
        else if(key.startsWith("placeY"))a.top[group]=value;
        else a.scale[group]=value;
        app.preview.invalidate();
    }
    void draw(Canvas c,long time,int w,int h){
        int dw=app.getResources().getDisplayMetrics().widthPixels,dh=app.getResources().getDisplayMetrics().heightPixels;
        float s=Math.min((w-2f)/dw,(h-2f)/dh);
        int x=Math.max(1,(int)(dw*s)),y=Math.max(1,(int)(dh*s));
        float l=(w-x)*.5f,t=(h-y)*.5f;frame.set(l,t,l+x,t+y);
        c.drawColor(Control.NIGHT);c.save();c.clipRect(frame);c.translate(l,t);
        SkyPaint a=app.art;a.draw(c,time,x,y);
        guide.setColor(0x5584dfee);
        c.drawLine(x*.5f,0,x*.5f,y,guide);c.drawLine(0,y*.5f,x,y*.5f,guide);
        guide.setColor(Control.CYAN);
        float u=a.px[group],v=a.py[group],r=app.dp(9);
        c.drawCircle(u,v,r,guide);c.drawLine(u-r,v,u+r,v,guide);c.drawLine(u,v-r,u,v+r,guide);
        c.restore();c.drawRect(frame,guide);
    }
    boolean touch(MotionEvent e){
        if(pinned())return true;
        int action=e.getActionMasked();
        if(action==MotionEvent.ACTION_DOWN)moving=frame.contains(e.getX(),e.getY());
        if(!moving)return true;
        if(action==MotionEvent.ACTION_CANCEL){moving=false;app.refresh();return true;}
        int x=percent((e.getX()-frame.left)/frame.width()),y=percent((e.getY()-frame.top)/frame.height());
        app.art.left[group]=x;app.art.top[group]=y;app.preview.invalidate();
        if(action==MotionEvent.ACTION_UP){
            moving=false;
            app.prefs.edit().putInt("placeX"+group,x).putInt("placeY"+group,y).apply();apply();
        }
        return true;
    }
    int percent(float f){return Math.max(0,Math.min(100,Math.round(100*f)));}
}
