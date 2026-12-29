package app.trisolar.sky;

import android.content.*;
import java.io.*;

final class World {
    static final int[] FPS={10,15,24,30,60};
    static final double[] SPEED={.25,.5,1,2,4,8,.002};
    static final String[] MODES={"双星伴行","八字轨道","混沌三体","纪元变迁","主星更替"};
    static final String[] INTRO={"两星互绕，行星围绕第三颗恒星运行，适合长期观察。","三颗等质量恒星沿近似八字轨道追逐，行星从外围出发。","三颗恒星相互扰动，行星可能更换主星或飞离。","7 组初值，包括红矮星掠过、恒星吞噬、白矮星潮汐解体。","默认随机生成四颗天体的位置和速度，可能换主或逃逸。小说模式下确认行星持续逃逸后换组。可在自动重启条件中调整。"};
    static final String[] SKIES={"经典银河","微光银河","冷暖星云","旋涡星系","纯黑底色","本地图片"};
    static final String[] ELEMENTS={"时钟","日期与星期","文明纪年","文明状态","纪元与主星","全球均温","恒星速度条","速度曲线","天象提示","天象连线","轨道参考线","行星标记","恒星标记","天体光晕","三颗恒星","蓝色行星"};
    static final int DEFAULT=0xffff ^ (1<<12);
    final Context context;
    final SharedPreferences prefs;
    // Session controls never go into SharedPreferences.
    static int selection,liveExchangeSeed;
    static boolean paused;
    // The service and controls run on the main thread. Never retain the wallpaper bitmap or Orbit.
    static EventCounts stats;
    static Chronicle history;
    static boolean waiting;
    final boolean owner;
    Orbit now,live;
    int mode,generation,fps,demo=-1,config,view;
    double speed,clock,freeze,preroll;
    static final String[] PATHS={"远星回归","主星更替","三星瓦解","行星持续逃逸","恒星相撞","三星系统瓦解"};
    static final int[] PATH_IDS={3,4,1};
    static final double[] YEARS={6.2,26,13.3},RATE={5.4,2.1,2.8};
    String title(){return demo<10?Seeds.TITLE[demo]:PATHS[demo-10];}
    boolean cycle,hit,manual,previewFocus,keepAfterDeath=true,restartPlanet=true;
    boolean awaiting(){return demo<0&&now.shot==null&&now.waitForUser(keepAfterDeath,manual,restartPlanet);}
    double noticeSeconds;
    String previousEnd;
    boolean ended(){return demo<0&&now.ended(keepAfterDeath);}
    double touchAngle,touchTilt;

    static SharedPreferences settings(Context c){return c.getSharedPreferences("sky",0);}
    World(Context c,boolean real){
        context=c.getApplicationContext();prefs=settings(c);owner=real;
        for(String name:new String[]{"sky.bin","sky.bin.bak","sky.bin.new"})context.deleteFile(name);
        if(prefs.contains("gen")||prefs.contains("pause")||prefs.contains("readings")||prefs.contains("tally")||prefs.contains("board")||prefs.contains("log"))
            prefs.edit().remove("gen").remove("pause").remove("readings").remove("tally").remove("board").remove("log").apply();
        configure();
    }
    int get(String name,int def){return prefs.getInt(name,def);}
    boolean on(String name){return get(name,1)!=0;}
    void evolution(Orbit u){
        int mode=get("evolution",get("cage",0)==1?Evolution.Loop:Evolution.Novel);
        int visible=get("elements",DEFAULT);
        u.replay=get("endFocus",0)!=0&&(visible&(1<<14))!=0;
        if(u.shot!=null&&(!u.replay||u.shot.Kind==SystemShot.Planet&&(visible&(1<<15))==0))u.shot=null;
        u.f.Path.Configure(mode);
        u.f.Cage=u.mode!=4&&mode==Evolution.Loop&&get("cage",0)==1;
        u.f.Range=get("range",1075)/250.;
        if(u.f.Escaped&&mode!=Evolution.Loop)u.gone=u.f.Escaped=false;
        u.configureRules(on("restartBreakup"),get("restartDrift",0)==1?get("driftYears",5):0,
            get("restartSameHost",0)==1?get("sameHostYears",10):0,on("restartRunaway"));
        if(!u.ended(keepAfterDeath))u.ending=0;
        if(owner&&u==now)waiting=u.shot==null&&u.waitForUser(keepAfterDeath,manual,restartPlanet);
    }
    void nextSystem(){
        if(ended())now=create(mode,startSeed(now.next(),true),0,true);
    }
    int startSeed(int fixed,boolean successor){
        if(mode!=4||get("custom",0)!=0)return fixed;
        if(!owner&&!successor&&liveExchangeSeed>0)return liveExchangeSeed;
        return on("randomExchange")?Orbit.freshExchange(now==null?0:now.seed):fixed;
    }
    Orbit create(int kind,int seed,double pre,boolean successor){
        try{
            boolean run=demo<0;
            String rows=run&&get("custom",0)==1?prefs.getString("rows",""):null;
            double[] lights=run?new double[]{get("L0",100)*.01,get("L1",100)*.01,get("L2",100)*.01}:null;
            int first=successor?now.serial+1:1;
            Orbit next=new Orbit(context.getAssets().open("orbits"),kind,seed,pre,first,rows,lights,run?get("massModel",1):demo>=10?1:0);
            if(run)evolution(next);
            noticeSeconds=0;
            if(successor){
                next.inherit(now);
                boolean en=get("english",0)==1;
                previousEnd=now.endReason(en);
                noticeSeconds=2.6;
            }
            if(owner){
                liveExchangeSeed=next.exchange()?seed:0;
                next.note((successor?now.endReason(false)+" → ":"")+next.counts.systemLabel(false)+" · "+(next.custom?"自定义":"种子 "+seed));history=next.book;waiting=false;
                stats=next.counts;
            }
            return next;
        }
        catch(IOException ex){throw new IllegalStateException(ex);}
    }
    void configure(){
        fps=FPS[get("fps",3)];speed=SPEED[get("speed",2)];
        view=get("view",get("rotate",0));manual=get("manual",0)!=0;keepAfterDeath=on("keepAfterDeath");restartPlanet=on("restartPlanet");
        if(view!=2){touchAngle=touchTilt=0;}
        if(now!=null&&mode==get("mode",0)&&generation==selection&&config==get("config",0)){
            Orbit u=demo<0?now:live;evolution(u);
            if(u.mode<2||u.seed!=9004||u.custom)for(int i=0;i<3;i++)u.f.Lum[i]=get("L"+i,100)*.01;
            return;
        }
        mode=get("mode",0);generation=selection;config=get("config",0);
        demo=-1;cycle=previewFocus=false;live=null;
        int fixed=mode==4?generation%Seeds.EXCHANGE_COUNT+1:mode==3?Seeds.SERIES[generation%Seeds.SERIES.length]:generation%32+1;
        now=create(mode,startSeed(fixed,false),0,false);
    }
    void example(int n,boolean tour){
        if(owner)return;
        previewFocus=false;
        if(n<0){if(live!=null)now=live;live=null;cycle=false;demo=-1;return;}
        if(demo<0)live=now;
        demo=n;cycle=tour;hit=false;clock=freeze=0;
        if(n>=13){
            previewFocus=true;preroll=0;
            now=create(2,1,0,false);
            now.shot=SystemShot.Demo(now.f,n-12);
        }else if(n>=10){
            now=create(2,PATH_IDS[n-10],0,false);
            now.f.Path.Configure(Evolution.Natural);
            preroll=YEARS[n-10]/Flight.YEAR;
        }else{
            preroll=Seeds.ID[n]==Seeds.RECOVERY?Seeds.START[n]:0;
            now=create(2,Seeds.ID[n],preroll>0?0:Seeds.START[n],false);
        }
    }
    void encounterDemo(int seed){
        if(owner)return;
        if(demo<0)live=now;
        previewFocus=true;demo=7;cycle=hit=false;clock=freeze=0;
        now=create(2,seed,0,false);
    }
    void step(double dt,boolean visible){
        if(generation!=selection)configure();
        if(paused&&demo<0)return;
        if(now.closeSeconds<6)now.closeSeconds+=dt;
        if(now.shot!=null){
            now.shot.Seconds+=dt;
            if(now.shot.Seconds>=6||demo<0&&get("endFocus",0)==0){
                now.shot=null;
                if(demo>=13){example(-1,false);return;}
            }else if(demo>=13||ended())return;
        }
        if(demo>=0){
            if((demo>=10||now.seed==Seeds.RECOVERY)&&preroll>0){
                // Warm up in small batches, never block the launcher on a whole orbit.
                long stop=System.nanoTime()+3000000;
                do{
                    double warm=Math.min(preroll,Orbit.DT*64);
                    now.advance(warm);preroll-=warm;
                }while(preroll>0&&System.nanoTime()<stop);
                return;
            }
            clock+=dt;
            if(clock>=14){example(cycle?(demo+1)%10:-1,cycle);return;}
            if(now.f.Active){now.encounter(dt);if(!now.f.Active){hit=true;freeze=14;if(!cycle&&now.gone)clock=Math.max(13,clock);}return;}
            if(now.gone)return;
            if(demo>=10){now.advance(dt*Orbit.RATE*RATE[demo-10]);return;}
            if(freeze>0){freeze-=dt;return;}
            double x=dt*Orbit.RATE*Seeds.SPEED[demo];
            while(x>0&&!now.gone&&!now.f.Active){
                double inc=Math.min(Orbit.DT,x);
                now.advance(inc);x-=inc;
                if(!hit&&now.hit(demo)){hit=true;if(demo<8){freeze=3.6;break;}}
            }
            return;
        }
        if(visible&&noticeSeconds>0)noticeSeconds-=dt;
        if(view==1||view==AutoFrame.CenteredZoom)now.angle+=.042*dt;
        if(ended()){
            if(awaiting()){if(owner)waiting=true;return;}
            now.ending+=dt;
            if(now.ending>=(now.broken&&get("endFocus",0)!=0?1.15:.54)){
                nextSystem();
            }
        }else if(now.f.Active)now.encounter(dt);
        else {
            now.advance(dt*speed*Orbit.RATE,keepAfterDeath);
            if(now.shot!=null&&(now.f.Active||now.shot.Kind==SystemShot.Planet&&(get("elements",DEFAULT)&(1<<15))==0))now.shot=null;
        }
    }
}
