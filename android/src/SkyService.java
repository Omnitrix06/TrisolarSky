package app.trisolar.sky;

import android.content.*;
import android.graphics.*;
import android.os.*;
import android.service.wallpaper.WallpaperService;
import android.view.SurfaceHolder;

public final class SkyService extends WallpaperService {
    @Override public Engine onCreateEngine(){return new SkyEngine();}
    final class SkyEngine extends Engine implements Runnable,SharedPreferences.OnSharedPreferenceChangeListener {
        final Handler handler=new Handler(Looper.getMainLooper());
        final PowerManager power=(PowerManager)getSystemService(POWER_SERVICE);
        final BroadcastReceiver screen=new BroadcastReceiver(){
            public void onReceive(Context c,Intent intent){update();}
        };
        boolean shown,ready,clockDown;
        float downX,downY;
        final int slop=android.view.ViewConfiguration.get(SkyService.this).getScaledTouchSlop();
        long last;
        World world;
        SkyPaint brush;
        @Override public void onCreate(SurfaceHolder holder){
            super.onCreate(holder);holder.setFormat(PixelFormat.RGB_565);
            setTouchEventsEnabled(true);setOffsetNotificationsEnabled(false);
            IntentFilter filter=new IntentFilter(Intent.ACTION_SCREEN_ON);filter.addAction(Intent.ACTION_SCREEN_OFF);
            registerReceiver(screen,filter);
            World.settings(SkyService.this).registerOnSharedPreferenceChangeListener(this);
        }
        public void onSharedPreferenceChanged(SharedPreferences prefs,String key){
            if(brush!=null){world.configure();brush.configure();handler.removeCallbacks(this);handler.post(this);}
        }
        void release(){
            handler.removeCallbacks(this);
            if(brush!=null){brush.close();brush=null;}
            last=0;
        }
        void update(){
            if(!ready||!shown||!power.isInteractive()){release();return;}
            if(world==null)world=new World(SkyService.this,!isPreview());
            else world.configure();
            if(brush==null)brush=new SkyPaint(world);
            handler.removeCallbacks(this);handler.post(this);
        }
        @Override public void onTouchEvent(android.view.MotionEvent e){
            if(brush==null||isPreview())return;
            if(e.getAction()==android.view.MotionEvent.ACTION_DOWN){
                downX=e.getX();downY=e.getY();clockDown=brush.clockAt(downX,downY);return;
            }
            if(Math.abs(e.getX()-downX)>slop||Math.abs(e.getY()-downY)>slop)clockDown=false;
            if(e.getAction()!=android.view.MotionEvent.ACTION_UP)return;
            android.graphics.Rect r=getSurfaceHolder().getSurfaceFrame();
            float y=e.getY()/Math.max(1,r.height());
            float x=e.getX()/Math.max(1,r.width())-.5f;
            if(Math.abs(x)<.21f&&world.now.gone&&world.get("manual",0)!=0&&Math.abs(y-.5f)<.085f){World.selection++;update();}
            else if(clockDown&&world.on("clockTap")&&brush.clockAt(e.getX(),e.getY()))
                try{startActivity(new Intent(SkyService.this,Control.class).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK));}
                catch(SecurityException ignored){ /* The launcher may block activities from a wallpaper. */ }
        }
        @Override public void onVisibilityChanged(boolean visible){shown=visible;update();}
        @Override public void onSurfaceCreated(SurfaceHolder h){super.onSurfaceCreated(h);ready=true;update();}
        @Override public void onSurfaceChanged(SurfaceHolder h,int f,int w,int y){super.onSurfaceChanged(h,f,w,y);update();}
        @Override public void onSurfaceDestroyed(SurfaceHolder h){ready=false;release();super.onSurfaceDestroyed(h);}
        @Override public void onDestroy(){
            if(world!=null&&world.owner&&World.stats==world.now.counts){World.stats=null;World.history=null;World.waiting=false;}
            release();world=null;unregisterReceiver(screen);
            World.settings(SkyService.this).unregisterOnSharedPreferenceChangeListener(this);super.onDestroy();
        }
        @Override public void run(){
            if(brush==null)return;
            long start=SystemClock.uptimeMillis();
            world.step(last==0?0:Math.min(.15,(start-last)*.001));last=start;
            SurfaceHolder holder=getSurfaceHolder();
            try{
                if(!holder.getSurface().isValid())return;
                Canvas canvas=holder.lockCanvas();
                if(canvas!=null){
                    try{brush.draw(canvas,start,canvas.getWidth(),canvas.getHeight());}
                    finally{holder.unlockCanvasAndPost(canvas);}
                }
            }catch(IllegalArgumentException | IllegalStateException | android.view.Surface.OutOfResourcesException e){
                // The system can replace the preview surface between lock and post.
                // Retry only while visible. release() cancels this callback.
                if(shown&&ready)handler.postDelayed(this,250);
                return;
            }
            long delay=World.paused?1000:world.delay;
            handler.postDelayed(this,Math.max(4,delay-(SystemClock.uptimeMillis()-start)));
        }
    }
}
