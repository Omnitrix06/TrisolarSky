package app.trisolar.sky;
import java.io.*;
import java.util.Arrays;
class CoreCheck {
    static String file;
    static Orbit make(int mode,int seed,double time)throws Exception{return new Orbit(new FileInputStream(file),mode,seed,time);}
    static void verify(boolean b,String s){if(!b)throw new AssertionError(s);}
    public static void main(String[] args)throws Exception{
        file=args[0];
        for(int n=0;n<10;n++){
            Orbit o=make(2,Seeds.ID[n],Seeds.START[n]);
            for(int step=0;step<18000&&!o.hit(n)&&!o.gone;step++){
                if(o.f.Active)o.encounter(1./15);
                else o.advance(Orbit.DT);
            }
            System.out.printf("Demo %d hit %s time %.6f%n",n,o.hit(n),o.time);
            verify(o.hit(n),"event "+n);
        }
        Orbit novel=new Orbit(new FileInputStream(file),2,1,0,1,null,null,1);
        verify(novel.m[0]==1&&novel.m[1]==1&&novel.m[2]==1&&novel.m[3]==Flight.EARTH,"novel");
        Orbit cen=new Orbit(new FileInputStream(file),2,1,0,1,null,null,2);
        verify(cen.m[2]==.1221&&cen.m[3]==1.07*Flight.EARTH,"alpha cen");
        Orbit reference=make(0,1,0);
        verify(Orbit.parse(reference.elements(),new Flight())&&!Orbit.parse("NaN",new Flight()),"custom inputs");
        for(int m=0;m<4;m++){
            Orbit start=make(m,m==3?740:1,0);
            verify(start.time==0&&start.serial==1&&start.count==1,"fresh start");
        }
        for(int seed:new int[]{9003,9001,9002,9004}){
            Orbit o=make(2,seed,.05);
            verify(o.f.Active&&!o.gone,"pass "+seed);
            Particles p=o.f.Cloud;
            double mass=0;
            for(int i=3;i<p.Mass.length;i++)mass+=p.Mass[i];
            verify(Math.abs(mass/Flight.EARTH-1)<1e-10,"mass");
            o.encounter(14);
            System.out.printf("Encounter %d largest %.5f closest %.4f end %s%n",seed,p.Bound,p.Closest,o.gone);
            if(seed==9003)verify(p.Bound>.99&&!o.gone,"intact");
            if(seed==9001)verify(p.Bound<.99&&p.Bound>=.05&&!o.gone,"stripping");
            if(seed==9002)verify(o.gone&&o.f.Consumed,"engulf");
            if(seed==9004)verify(o.gone&&o.f.Dispersed,"dispersal");
            FieldMap map=new FieldMap(104);map.Camera(1,0,0,0,1,0,0,0,1);map.Density(p);
            verify(map.Peak>0,"density");
        }
        Orbit last=null;
        for(int seed:Seeds.SERIES){
            Orbit o=new Orbit(new FileInputStream(file),3,seed,0,last==null?1:last.serial+1);
            if(last!=null)o.counts.Inherit(last.counts);
            for(int i=0;i<3000&&!o.gone;i++){
                if(o.f.Active)o.encounter(.1);else o.advance(.04);
            }
            verify(o.gone,"rollover "+seed);
            System.out.println("seed "+seed+" "+Arrays.toString(o.counts.Current));
            last=o;
        }
        verify(last.counts.Total[EventCounts.REBIRTH]>0&&last.counts.Total[EventCounts.PART]>0&&last.counts.Total[EventCounts.EAT]>0,"carry");
        EventCounts tally=last.counts;tally.Sky(2,1,1);tally.Clear();tally.Sky(2,1,1);
        for(long n:tally.Total)verify(n==0,"mid-event reset");
        reference.advance(600*Orbit.RATE);
        verify(reference.count==Orbit.CAP&&reference.stable&&reference.f.Error<1e-7,"long run");
        System.out.println("PASS 10 demos, 7 systems, 4 close encounters, 40 counters, fresh starts and 600 s");
    }
}
