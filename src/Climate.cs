using System;

namespace Trisolar
{
    sealed partial class Universe
    {
        public double LocalTemperature,Air=1,Water=1,Damage,Progress;
        public ClimateGrid Grid;
        public int Dehydrations,Rehydrations,Extinctions;
        // Presentation time only. It never enters the integrator or an old save.
        internal double EndSeconds=6;
        public string DeathCause="",State="生存繁衍";
        public string Level {get{return Progress<.8?"采集":Progress<2.2?"农耕":Progress<4.5?"工业":Progress<8?"信息":"星际";}}
        const double Blackbody=5.670374419e-8;
        double relief,stress,sterile,safe,loss,ground,bulk;
        bool shelter,thin;
        void InitClimate()
        {
            bulk=Clamp(Math.Pow(SolarFlux*1361*.7/4/(Blackbody*.61),.25),100,580);
            ground=bulk;
            Temperature=LocalTemperature=bulk-273.15;
            Grid=new ClimateGrid(bulk);
        }
        static double Radiate(double kelvin){double t=kelvin*kelvin;return Blackbody*t*t;}
        void Climate(double dt)
        {
            // Global heat reservoir and diurnal surface layer at a rotating station.
            // Timescales and air loss are parameters of this fictional, scaled world.
            double albedo=.30+.17*Clamp((275-bulk)/50,0,1);
            double emissivity=1-.39*Air;
            double global=1361*(1-albedo)*SolarFlux*.25;
            double local=1361*(1-albedo)*LocalFlux;
            double exchange=(ground-bulk)*(6+8*Air);
            bulk=Clamp(bulk+dt*(global-emissivity*Radiate(bulk))/1.85,36,3500);
            ground=Clamp(ground+dt*(local-emissivity*Radiate(ground)-exchange)/3.1,36,3500);
            Temperature=bulk-273.15;LocalTemperature=ground-273.15;
            V l0=direction[0]*Solar[0],l1=direction[1]*Solar[1],l2=direction[2]*Solar[2];
            Grid.Orient(Time,l0.X,l0.Y,l0.Z,l1.X,l1.Y,l1.Z,l2.X,l2.Y,l2.Z);
            if(steps%4==0||F.Cloud!=null)Grid.Step(F.Cloud!=null?dt:4*dt,bulk,Air);
            double strip=Math.Max(0,Tide-.14)*13+Math.Max(0,Temperature-215)*.003;
            Air=Clamp(Air*Math.Exp(-strip*dt)+(strip==0&&Temperature<85?.022*dt:0),0,1);
            if(Air<.32&&!thin){thin=true;Counts.Hit(EventCounts.THIN);Record("大气流失 · 剩余 "+Air.ToString("P0"));}
            if(Air>.55&&thin){thin=false;Counts.Hit(EventCounts.AIR);Record("大气逐渐恢复");}
            sterile=(Grid.Habitable<.001&&(Temperature>110||Temperature< -110||Air<.1))?sterile+dt:Math.Max(0,sterile-dt*.35);
            if(!BioLost&&sterile>1.6){BioLost=true;Counts.Hit(EventCounts.ECO);Record("生态崩溃");}
            bool mild=Temperature>=-12 && Temperature<=48 && LocalTemperature>-68 && LocalTemperature<108 && Tide<.12 && Air>.38;
            bool danger=!mild || StillMask!=0 || (Triple&&SolarFlux>1.48);
            safe=mild && !danger?safe+dt:0;
            if(BioLost&&safe>2.5&&Grid.Habitable>.4){BioLost=false;Counts.Hit(EventCounts.GREEN);Record("生态恢复");}
            if(Dead){
                if(!BioLost&&safe>.82 && Time-died>.96 && Air>.42){
                    Dead=false;born=Time;Civilization++;Counts.Hit(EventCounts.REBIRTH);Water=1;Damage=0;Progress=0;
                    relief=loss=stress=0;shelter=false;State="生存繁衍";
                    Record("第 "+Civilization+" 号文明诞生 · 环境恢复");
                }
                return;
            }
            stress=danger?stress+dt:0;
            relief=!danger?relief+dt:0;
            if(!shelter && (stress>.045 || Tide>.20 || StillMask!=0)){
                shelter=true;Dehydrations++;Counts.Hit(EventCounts.DRY);
                string why=Tide>.12?"潮汐":StillMask!=0?"飞星逼近":Triple?"三日凌空":Air<=.38?"缺气":Temperature>48||LocalTemperature>=108?"炎热":"严寒";
                Record(why+" · 开始脱水");
            }
            if(shelter && relief>.19){shelter=false;Counts.Hit(EventCounts.SOAK);Record("环境缓和 · 开始浸泡");}
            double old=Water;
            Water=Clamp(Water+(shelter?-5.4:3.6)*dt,0,1);
            if(old>0&&Water==0)Counts.Hit(EventCounts.SLEEP);
            if(old<1&&Water==1){Rehydrations++;Counts.Hit(EventCounts.AWAKE);Record("浸泡完成 · 文明复苏");}
            State=shelter?(Water>0?"正在脱水":"脱水休眠"):(Water<1?"浸泡复苏":"生存繁衍");
            double hot=Math.Max(0,(Temperature-95)/115);
            double cold=Math.Max(0,(-82-Temperature)/85);
            double vacuum=Math.Max(0,(.26-Air)*9);
            double harm=(hot+cold+vacuum)*(.53+.94*Water);
            loss=harm>.03?loss+dt:0;
            Damage=Clamp(Damage+dt*(harm*1.86-(harm<.03?.42:0)),0,1);
            if(Damage>=1 && loss>.055){
                Destroy(vacuum>=hot&&vacuum>=cold?EventCounts.VACUUM:cold>hot?EventCounts.COLD:EventCounts.HOT);
                return;
            }
            if(!shelter && Water>=1){
                string prev=Level;
                Progress+=dt*(Stable?1:.45);
                if(prev!=Level)Record("文明进入"+Level+"阶段");
            }
        }
        void Destroy(int reason)
        {
            Counts.Hit(EventCounts.DEATH);Counts.Hit(reason);
            string cause=reason==EventCounts.BURN?"恒星吞噬":reason==EventCounts.TORN?"潮汐撕裂":reason==EventCounts.VACUUM?"大气流失":
                reason==EventCounts.COLD?"极寒":Triple?"三日高温":"高温灼烧";
            Dead=true;died=Time;DeathCause=cause;Damage=1;Extinctions++;
            Book.Finish(Civilization,Seed,Days,cause);State="文明毁灭";safe=0;Water=0;
            Record("第 "+Civilization+" 号文明毁于"+cause+"，延续 "+AgeText);
        }
    }
}
