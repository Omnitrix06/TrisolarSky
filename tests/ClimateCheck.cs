using System;
using Trisolar;

// Controlled environments exercise the survival model. The last case integrates a
// separate four-body trajectory end to end, including the original heat pulse.
class ClimateCheck {
    static void Check(bool ok,string label){if(!ok)throw new Exception(label);}
    static void Expose(Universe u,double days,double temperature,double air=1,bool stable=true,double coolest=double.NaN){
        u.Stable=stable;u.StillMask=0;u.Triple=false;u.Tide=0;
        u.Temperature=temperature;u.Air=air;
        u.Grid.Min=273.15+(double.IsNaN(coolest)?temperature:coolest);
        u.Grid.Habitable=temperature< -20||temperature>60?0:.80;
        double left=days*Flight.DAY;
        while(left>1e-12){
            double dt=Math.Min(Flight.DT,left);
            u.Time+=dt;u.Society(dt);left-=dt;
        }
    }
    static void Main(){
        var u=new Universe(2,23,0);
        Expose(u,100*365.25,-200);
        Check(u.Water==0&&u.Damage==0&&!u.Dead&&u.Dehydrations==1,"long winter");
        Expose(u,180,20,1,false);
        Check(u.Water==0&&u.Progress==0,"warm but chaotic");
        Expose(u,29,20);
        Check(u.Water==0,"short warm spell");
        Expose(u,2,20);
        Check(u.Water>0&&u.Water<1,"first soak");
        Expose(u,1,-100);
        Check(u.Water==0&&u.Rehydrations==0,"interrupted soak");
        Expose(u,35,20);
        Check(u.Water==1&&u.Progress==0&&u.State=="维持生存","recovery before growth");
        Expose(u,40,20);
        double progress=u.Progress;
        Check(progress>0&&u.State=="生存繁衍"&&u.Civilization==1&&u.Rehydrations==1,"original civilization");
        Expose(u,100*365.25,180);
        Expose(u,90,500,.03,true,125);
        Check(!u.Dead&&u.Water==0&&u.Damage==0&&progress==u.Progress,"hot and airless but protected");
        Expose(u,9,300);
        Check(u.Damage>.89&&!u.Dead,"finite heat budget");
        Expose(u,21,-100);
        Check(!u.Dead&&u.Damage==0,"heat dissipated");
        Expose(u,11,300);
        Check(u.Dead&&u.BioLost&&u.Book.Used==1&&u.Counts.Current[EventCounts.HOT]==1,"burned stores");
        Expose(u,573,20);
        Check(u.Dead&&u.BioLost,"no premature ecological recovery");
        Expose(u,3,20);
        Check(!u.Dead&&!u.BioLost&&u.Civilization==2&&u.Counts.Current[EventCounts.REBIRTH]==1,"ecosystem and civilization recover");

        var intact=new Universe(2,1,0);
        Expose(intact,36525,200);
        Check(!intact.Dead&&intact.Damage==0&&intact.Water==0,"200 C storage");
        Expose(intact,101,210);
        Check(intact.Dead,"above 200 C eventually destroys storage");
        var early=new Universe(2,1,0);
        Expose(early,10.2,300);Expose(early,219,20);
        Check(early.Dead&&!early.BioLost,"minimum waiting time");
        Expose(early,2,20);
        Check(!early.Dead&&early.Civilization==2&&early.Book.Used==1,"overlapping timers");
        var interrupted=new Universe(2,1,0);
        Expose(interrupted,11,300);Expose(interrupted,180,20);Expose(interrupted,1,-80);
        Expose(interrupted,187,20);Check(interrupted.Dead,"interrupted warm spell");
        Expose(interrupted,2,20);Check(!interrupted.Dead,"warm spell restored");

        var run=ExampleOrbit.Recovery(0);
        run.Advance(2/Flight.YEAR);
        Check(run.Dead&&run.Book.Used==1&&!run.BioLost&&!run.Escape,"unsuitable years do not force birth");
        run.Advance(.2/Flight.YEAR);
        Check(!run.Dead&&run.Civilization==2&&run.Counts.SystemNumber==1&&run.Counts.Current[EventCounts.HOT]==1,"post-fire recovery on same planet");
        Console.WriteLine("PASS cold, heat, storage, soaking, growth, loss, ecology, overlapping recovery timers and orbital replay");
    }
}
