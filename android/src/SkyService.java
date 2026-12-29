package app.trisolar.sky;

import android.content.*;
import android.graphics.*;
import android.os.*;
import android.service.wallpaper.WallpaperService;
import android.view.*;
import java.util.ArrayList;

public final class SkyService extends WallpaperService {
    // All engines and the controls share the main looper, including on dual displays.
    private static final ArrayList<SkyEngine> engines=new ArrayList<>();
    static void sessionChanged(){for(SkyEngine e:engines)e.changed();}
    static void continueAfterEnd(){
        for(SkyEngine e:engines){
            World w=e.world;
            if(w!=null&&w.owner&&w.awaiting()){
                w.nextSystem();e.changed();
            }
        }
    }
    @Override public Engine onCreateEngine(){return new SkyEngine();}
    @Override public void onTrimMemory(int level){
        super.onTrimMemory(level);
        if(level>=TRIM_MEMORY_BACKGROUND||level>=TRIM_MEMORY_RUNNING_LOW&&level<TRIM_MEMORY_UI_HIDDEN)
            for(SkyEngine e:engines)if(e.state!=RunPolicy.DRAW)e.release();
    }

    final class SkyEngine extends Engine implements Runnable,SharedPreferences.OnSharedPreferenceChangeListener {
        final Handler handler=new Handler(Looper.getMainLooper());
        final SharedPreferences prefs=World.settings(SkyService.this);
        final PowerManager power=(PowerManager)getSystemService(POWER_SERVICE);
        final android.app.KeyguardManager lock=(android.app.KeyguardManager)getSystemService(KEYGUARD_SERVICE);
        final RunPolicy pacing=new RunPolicy();
        final Runnable refresh=this::update,drop=this::release;
        final BroadcastReceiver screen=new BroadcastReceiver(){
            public void onReceive(Context c,Intent intent){update();}
        };
        boolean shown,ready,clockDown,disposed,saving;
        float downX,downY;
        final int slop=ViewConfiguration.get(SkyService.this).getScaledTouchSlop();
        int state;
        long last;
        World world;
        SkyPaint brush;
        @Override public void onCreate(SurfaceHolder holder){
            super.onCreate(holder);holder.setFormat(PixelFormat.RGB_565);
            // Changing touch flags inside onSurfaceCreated can re-enter that callback on Android 7.
            setTouchEventsEnabled(!isPreview());setOffsetNotificationsEnabled(false);
            IntentFilter filter=new IntentFilter(Intent.ACTION_SCREEN_ON);
            filter.addAction(Intent.ACTION_SCREEN_OFF);filter.addAction(Intent.ACTION_USER_PRESENT);
            filter.addAction(PowerManager.ACTION_POWER_SAVE_MODE_CHANGED);
            registerReceiver(screen,filter);
            prefs.registerOnSharedPreferenceChangeListener(this);engines.add(this);
        }
        public void onSharedPreferenceChanged(SharedPreferences p,String key){
            if(state!=RunPolicy.DRAW&&(key==null||"bg".equals(key)||"quality".equals(key)||"imageId".equals(key)))release();
            changed();
        }
        void changed(){
            handler.removeCallbacks(refresh);handler.post(refresh);
        }
        void release(){
            handler.removeCallbacks(drop);
            if(brush!=null){brush.close();brush=null;}
        }
        void update(){
            if(disposed)return;
            handler.removeCallbacks(refresh);
            handler.removeCallbacks(this);
            boolean active=power.isInteractive()&&(shown||!lock.isKeyguardLocked());
            int mode=prefs.getInt("covered",RunPolicy.LOW);
            if(active&&shown&&ready&&world==null)world=new World(SkyService.this,!isPreview());
            else if(active&&world!=null)world.configure();
            int next=RunPolicy.state(ready,shown,active,isPreview(),world!=null,mode,World.paused);
            if(next!=state){last=pacing.next=0;handler.removeCallbacks(drop);}
            state=next;
            if(state!=RunPolicy.DRAW){
                clockDown=false;
                if(brush!=null)brush.releaseGlobe();
                if(state==RunPolicy.COOL){
                    if(brush!=null&&!cooling){cooling=true;handler.postDelayed(drop,RunPolicy.RELEASE_MS);}
                    return;
                }
                cooling=false;
                if(state==RunPolicy.HOLD)return;
                release();
                if(state!=RunPolicy.COMPUTE)return;
            }else{
                cooling=false;
                if(brush==null)brush=new SkyPaint(world);else brush.configure();
            }
            saving=world.on("powerAware")&&power.isPowerSaveMode();
            pacing.next=0;handler.post(this);
        }
        boolean cooling;
        @Override public void onTouchEvent(MotionEvent e){
            if(brush==null||isPreview()||state!=RunPolicy.DRAW||(!world.on("clockTap")&&!world.awaiting()&&world.view!=2))return;
            int action=e.getActionMasked();
            if(action==MotionEvent.ACTION_CANCEL){clockDown=false;return;}
            if(action==MotionEvent.ACTION_DOWN){
                downX=e.getX();downY=e.getY();clockDown=brush.clockAt(downX,downY);return;
            }
            Rect r=getSurfaceHolder().getSurfaceFrame();
            float y=e.getY()/Math.max(1,r.height()),x=e.getX()/Math.max(1,r.width())-.5f;
            boolean dragged=Math.abs(e.getX()-downX)>slop||Math.abs(e.getY()-downY)>slop;
            if(dragged)clockDown=false;
            if(action==MotionEvent.ACTION_MOVE&&world.view==2&&dragged){
                world.touchAngle=x*1.2;world.touchTilt=(y-.5)*.9;
                if(World.paused){handler.removeCallbacks(this);handler.post(this);}
            }
            if(action!=MotionEvent.ACTION_UP||dragged)return;
            if(Math.abs(x)<.21f&&world.awaiting()&&Math.abs(y-.5f)<.085f){
                continueAfterEnd();
            }else if(clockDown&&world.on("clockTap")&&brush.clockAt(e.getX(),e.getY()))
                try{startActivity(new Intent(SkyService.this,Control.class).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK));}
                catch(SecurityException ignored){ /* A launcher can reject activity starts. */ }
        }
        @Override public void onVisibilityChanged(boolean visible){shown=visible;update();}
        @Override public void onSurfaceCreated(SurfaceHolder h){super.onSurfaceCreated(h);ready=true;update();}
        @Override public void onSurfaceChanged(SurfaceHolder h,int f,int w,int y){super.onSurfaceChanged(h,f,w,y);update();}
        @Override public void onSurfaceDestroyed(SurfaceHolder h){ready=false;update();super.onSurfaceDestroyed(h);}
        @Override public void onDestroy(){
            disposed=true;engines.remove(this);handler.removeCallbacksAndMessages(null);
            if(world!=null&&world.owner&&World.stats==world.now.counts){World.stats=null;World.history=null;World.waiting=false;World.liveExchangeSeed=0;}
            release();world=null;unregisterReceiver(screen);
            prefs.unregisterOnSharedPreferenceChangeListener(this);super.onDestroy();
        }
        @Override public void run(){
            if(disposed||state!=RunPolicy.DRAW&&state!=RunPolicy.COMPUTE)return;
            long start=SystemClock.uptimeMillis();
            double dt=last==0?0:Math.min(state==RunPolicy.COMPUTE?.5:.15,(start-last)*.001);
            last=start;
            // Batch background wakeups without changing the integrator's step.
            boolean visible=state==RunPolicy.DRAW;
            while(dt>.125){world.step(.125,visible);dt-=.125;}
            world.step(dt,visible);
            boolean hold=world.awaiting();
            if(world.owner)World.waiting=hold;
            boolean idle=World.paused||hold;
            if(state==RunPolicy.COMPUTE){
                if(!idle)handler.postAtTime(this,start+(world.now.f.Active?100:250));
                else last=0;
                return;
            }
            SurfaceHolder holder=getSurfaceHolder();
            try{
                Canvas canvas=holder.getSurface().isValid()?holder.lockCanvas():null;
                if(canvas==null){handler.postDelayed(this,250);return;}
                try{brush.draw(canvas,start,canvas.getWidth(),canvas.getHeight());}
                finally{holder.unlockCanvasAndPost(canvas);}
            }catch(IllegalArgumentException | IllegalStateException | Surface.OutOfResourcesException e){
                handler.postDelayed(this,250);return;
            }
            if(idle){
                last=0;
                if(brush.show(0)||brush.show(1))handler.postDelayed(this,RunPolicy.clockDelay(System.currentTimeMillis()));
            }else{
                int fps=RunPolicy.fps(world.fps,saving,isPreview());
                handler.postAtTime(this,pacing.schedule(start,SystemClock.uptimeMillis(),fps));
            }
        }
    }
}
