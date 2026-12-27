package app.trisolar.sky;

/** Screen and visibility transitions. No background service or wake lock. */
final class RunPolicy {
    static final int LIVE=0, QUICK=1, LOW=2;
    static final int OFF=0, DRAW=1, COMPUTE=2, HOLD=3, COOL=4;
    static final int RELEASE_MS=3000;
    static int state(boolean ready,boolean visible,boolean interactive,boolean preview,
                     boolean started,int mode,boolean stopped){
        if(!interactive)return OFF;
        if(visible&&ready)return DRAW;
        if(preview||visible||!started)return OFF;
        if(mode==LIVE)return stopped?OFF:COMPUTE;
        if(!ready)return OFF;
        return mode==QUICK?HOLD:COOL;
    }
    static int fps(int requested,boolean saving,boolean preview){
        return Math.min(requested,saving?15:preview?24:60);
    }
    static long clockDelay(long wallTime){return 60000-wallTime%60000+15;}
    // Carry fractional milliseconds across frames. Skip missed display deadlines.
    long next;
    long schedule(long start,long end,int fps){
        long period=1000000/fps;
        if(next==0||start*1000-next>period)next=start*1000;
        next+=period;
        return Math.max(end+3,(next+999)/1000);
    }
}
