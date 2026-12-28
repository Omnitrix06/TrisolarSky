using System;
namespace Trisolar {
sealed partial class Chronicle {
    public readonly double[] Days=new double[8],ActiveDays=new double[8];
    public readonly bool[] Partial=new bool[8];
    public readonly int[] Number=new int[8],Seed=new int[8];
    public readonly string[] End=new string[8],Notes=new string[8];
    public int Used,Events;
    internal string Lifespan(int i,bool en,bool grouped=true){return YearFormat.Years(Days[i]/365.25,en,grouped);}
    internal string Development(int i,bool en,bool grouped=true){
        if(ActiveDays[i]<0)return "—";
        return (Partial[i]?(en?"since update ":"升级后 "):"")+YearFormat.Years(ActiveDays[i]/365.25,en,grouped);
    }
    public void Finish(int id,int seed,double days,string cause,double activeDays=-1,bool partial=false){
        int i=0;
        while(i<Used&&Days[i]>=days)i++;
        if(i>=Days.Length)return;
        if(Used<Days.Length)Used++;
        for(int j=Used-1;j>i;j--){Days[j]=Days[j-1];ActiveDays[j]=ActiveDays[j-1];Partial[j]=Partial[j-1];Number[j]=Number[j-1];Seed[j]=Seed[j-1];End[j]=End[j-1];}
        Number[i]=id;Seed[i]=seed;Days[i]=days;End[i]=cause;ActiveDays[i]=activeDays;Partial[i]=partial;
    }
    string last;
    int repeats;
    public void Note(string text,string stamp=""){
        if(text==last)repeats++;
        else{
            last=text;repeats=1;Events++;
            for(int i=Notes.Length-1;i>0;i--)Notes[i]=Notes[i-1];
        }
        Notes[0]=stamp+text+(repeats==1?"":"  ×"+repeats);
    }
}
}
