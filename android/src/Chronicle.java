package app.trisolar.sky;
final class Chronicle {
    public final double[] Days=new double[8],ActiveDays=new double[8];
    public final int[] Number=new int[8],Seed=new int[8];
    public final String[] End=new String[8],Notes=new String[8];
    public int Used,Events;
    static String years(double days,boolean en){return String.format(java.util.Locale.ROOT,"%.2f",days/365.25)+(en?" yr":" 年");}
    String durations(int i,boolean en){return years(Days[i],en)+" / "+years(ActiveDays[i],en);}
    public void Finish(int id,int seed,double days,String cause,double activeDays){
        int i=0;
        while(i<Used&&Days[i]>=days)i++;
        if(i>=Days.length)return;
        if(Used<Days.length)Used++;
        for(int j=Used-1;j>i;j--){Days[j]=Days[j-1];ActiveDays[j]=ActiveDays[j-1];Number[j]=Number[j-1];Seed[j]=Seed[j-1];End[j]=End[j-1];}
        Number[i]=id;Seed[i]=seed;Days[i]=days;End[i]=cause;ActiveDays[i]=activeDays;
    }
    String last;
    int repeats;
    void Note(String text,String stamp){
        if(text.equals(last))repeats++;
        else {
            last=text;repeats=1;Events++;
            for(int i=Notes.length-1;i>0;i--)Notes[i]=Notes[i-1];
        }
        Notes[0]=stamp+text+(repeats==1?"":"  ×"+repeats);
    }
}
