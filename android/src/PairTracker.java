package app.trisolar.sky;

import static java.lang.Math.*;

// Screen-space selection only. No extra integration, history buffers or timers.
final class PairTracker {
    int a=-1,b=-1;
    float dx,dy,opacity;
    boolean overlap;
    private long onset,previous=-1;
    void clear(){a=b=-1;opacity=0;previous=-1;}
    boolean find(float[] x,float[] y,int count,float w,float h,float unit,long ms){
        long elapsed=previous<0?Long.MAX_VALUE:ms-previous;previous=ms;
        float nearest=Float.POSITIVE_INFINITY,held=nearest;
        int first=-1,second=-1;
        for(int i=0;i<count;i++){
            if(x[i]<0||x[i]>w||y[i]<0||y[i]>h)continue;
            for(int j=i+1;j<count;j++){
                if(x[j]<0||x[j]>w||y[j]<0||y[j]>h)continue;
                float u=x[j]-x[i],v=y[j]-y[i],q=u*u+v*v;
                if(i==a&&j==b)held=q;
                if(q<nearest){nearest=q;first=i;second=j;}
            }
        }
        float enter=26*26*unit*unit,leave=35*35*unit*unit;
        if(held<leave&&(nearest>enter||nearest>=held*.64f)){first=a;second=b;nearest=held;}
        else if(nearest>enter){a=b=-1;opacity=0;return false;}
        if(elapsed>180||elapsed<0)onset=ms-120;
        else if(a<0)onset=ms;
        a=first;b=second;
        float d=(float)sqrt(nearest)/unit;
        opacity=min(min(1,(ms-onset)/120f),(35-d)/9);
        overlap=d<.25f;
        if(overlap){dx=36;dy=0;}
        else{
            float u=x[b]-x[a],v=y[b]-y[a];
            float k=(20+.15f*d)/(float)sqrt(u*u*.27f+v*v);
            dx=u*k;dy=v*k;
        }
        return true;
    }
}
