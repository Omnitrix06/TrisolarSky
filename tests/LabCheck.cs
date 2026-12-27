using System;
using System.Linq;
using Trisolar;
class LabCheck {
    static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
    static int Main(){
        try{
            Universe baseRun=new Universe(0,1,0);
            var novel=new Universe(2,1,0,1,new Options{Mode=2});
            Check(novel.Mass.SequenceEqual(new[]{1.0,1.0,1.0,Flight.EARTH}),"novel approximations");
            var real=new Universe(2,1,0,1,new Options{Mode=2,MassModel=2});
            Check(real.Mass.SequenceEqual(new[]{1.0788,.9092,.1221,1.07*Flight.EARTH}),"Alpha Cen");
            Check(new Universe(1,1,0,1,new Options{Mode=1,MassModel=2}).Mass[2]==1,"figure eight");
            var config=new Options{Custom=true,Elements=Elements.Format(baseRun.F)};
            Universe clone=new Universe(2,53,0,1,config);
            Check(clone.Custom,"no custom");
            for(int i=0;i<4;i++){
                Check((baseRun.P[i]-clone.P[i]).Length<1e-10,"AU");
                Check((baseRun.Speed[i]-clone.Speed[i]).Length<1e-10,"km/s");
                Check(Math.Abs(baseRun.Mass[i]-clone.Mass[i])<1e-12,"mass");
            }
            Check(!Elements.Read("NaN",new Flight())&&!Elements.Read(config.Elements+" 7",new Flight()),"parse");
            config.LightA=2;
            var brighter=new Universe(2,53,0,1,config);
            Check(Math.Abs(brighter.SolarFlux-clone.SolarFlux-clone.Solar[0])<1e-10,"light");
            clone.Advance(.75);brighter.Advance(.75);
            Check(brighter.P.SequenceEqual(clone.P)&&brighter.Temperature>clone.Temperature,"non gravitational light");
            var open=new Universe(2,740,0);var closed=new Universe(2,740,0,1,new Options{Cage=true,EvolutionMode=Evolution.Loop});
            open.Advance(6);closed.Advance(6);
            Check(open.F.Escaped&&!closed.Escape&&closed.F.Clock>=5.99,"boundary");
            var compact=new Universe(2,9004,.02);
            Check(compact.F.Radius[0]<.015*Flight.SUN&&compact.F.Substeps>0,"white dwarf");
            Check(compact.F.Substeps>compact.Time/Flight.DT,"adaptive refinement");
            Check(Math.Abs(Flight.YEAR*2*Math.PI-Math.Pow(2.5,1.5))<.001,"time");
            var history=new Chronicle();
            for(int i=0;i<100;i++)history.Finish(i,800,i,"end");
            Check(history.Used==8&&history.Days[0]==99&&history.Days[7]==92,"board");
            history.Note("Three suns","0 d  ");history.Note("Three suns","1 d  ");history.Note("Night","2 d  ");
            Check(history.Events==2&&history.Notes[1]=="1 d  Three suns  ×2","coalesced notices");
            Check(Terms.UI("现象统计")=="Statistics","translation");
            Console.WriteLine("PASS seed round trip, units, brightness, boundary, adaptive steps, leaderboard and language");
            return 0;
        }catch(Exception ex){Console.WriteLine(ex);return 1;}
    }
}
