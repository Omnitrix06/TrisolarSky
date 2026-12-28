using System;

namespace Trisolar
{
    sealed partial class Universe
    {
        public double LocalTemperature,Air=1,Water=1,Damage,Progress;
        // Simulation time while fully awake, independent of technological progress.
        internal double ActiveTime;
        internal bool PartialActivity;
        public ClimateGrid Grid;
        public int Dehydrations,Rehydrations,Extinctions;
        // Presentation time only. It never enters the integrator.
        internal double EndSeconds=6;
        public string DeathCause="",State="维持生存";
        public string Level {get{return Progress<.8?"采集":Progress<2.2?"农耕":Progress<4.5?"工业":Progress<8?"信息":"星际";}}
        const double Blackbody=5.670374419e-8;
        double relief,stress,sterile,safe,ground,bulk;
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
            Society(dt);
        }
        // Physiology and dry-store tolerances are fictional parameters. The time step
        // can shrink during close passes, so every threshold uses elapsed simulation time.
        internal void Society(double dt)
        {
            const double day=Flight.DAY;
            bool warning=StillMask!=0||(Triple&&SolarFlux>1.48);
            bool danger=warning||Temperature< -12||Temperature>48||Air<=.38||Tide>=.12||Grid.Habitable<.20;
            bool warm=Stable&&!danger&&Temperature>=0&&Temperature<=40&&Air>.50&&Grid.Habitable>=.35;
            safe=warm?safe+dt:0;

            // A frozen biosphere can remain dormant. Prolonged sterilizing heat or loss
            // of atmosphere affects the ecosystem separately from the stored population.
            bool barren=Grid.Habitable<.001&&(Temperature>110||Air<.10);
            sterile=barren?sterile+dt:Math.Max(0,sterile-dt*.35);
            if(!BioLost&&sterile*Flight.YEAR>=1){BioLost=true;Counts.Hit(EventCounts.ECO);Record("生态崩溃");}
            if(BioLost&&safe>=(Dead?2.5:180*day)&&Grid.Habitable>.40){
                BioLost=false;sterile=0;Counts.Hit(EventCounts.GREEN);Record("生态恢复");
            }
            if(Dead){
                // Both timers overlap. Only the continuous warm spell resets on a bad day.
                if(!BioLost&&Time-died>=.96&&safe>=.82){
                    Dead=false;born=Time;ActiveTime=0;PartialActivity=false;Civilization++;Counts.Hit(EventCounts.REBIRTH);
                    Water=1;Damage=Progress=stress=0;relief=30*day;shelter=false;DeathCause="";
                    State="生存繁衍";Record("第 "+Civilization+" 号文明诞生 · 生态重建");
                }
                return;
            }

            // A brief break in stable motion is tolerated, but interrupt an unsafe soak.
            stress=(!Stable||danger||BioLost)?stress+dt:0;
            bool urgent=warning||Tide>=.20||Air<.26||Temperature< -40||Temperature>70;
            if(!shelter&&(urgent||stress>=(danger?1:7)*day||Water<1&&!warm)){
                shelter=true;Dehydrations++;Counts.Hit(EventCounts.DRY);
                string why=StillMask!=0?"飞星逼近":warning?"三日凌空":Tide>=.12?"潮汐":Air<=.38?"缺气":
                    Temperature>48?"炎热":Temperature< -12?"严寒":!Stable?"乱纪元":"环境恶化";
                Record(why+" · 开始脱水");
            }
            if(shelter&&!BioLost&&safe>=30*day){shelter=false;Counts.Hit(EventCounts.SOAK);Record("温暖恒纪元 · 开始浸泡");}
            double old=Water;
            Water=Clamp(Water+dt/day*(shelter?(urgent?-2:-.5):.5),0,1);
            if(old>0&&Water==0)Counts.Hit(EventCounts.SLEEP);
            if(old<1&&Water==1){Rehydrations++;Counts.Hit(EventCounts.AWAKE);Record("浸泡完成 · 文明复苏");}

            // Model protected stores in the coolest region. 10 days at 300 C consumes
            // the heat budget. Cold and loss of air alone never destroy sealed stores.
            double coolest=Grid.Min-273.15;
            Damage=Clamp(Damage+dt/day*(Math.Max(0,coolest-200)/1000-(coolest<100?.05:0)),0,1);
            if(Damage>=1){Record("干仓焚毁");Destroy(EventCounts.HOT);return;}
            // If soaking ends within this step, only its fully hydrated remainder counts.
            if(!shelter&&Water>=1)ActiveTime+=Math.Max(0,dt-(1-old)*2*day);
            relief=!shelter&&Water>=1&&!BioLost&&warm?relief+dt:0;
            bool growing=relief>=30*day&&safe>=60*day;
            State=shelter?(Water>0?"正在脱水":"脱水休眠"):(Water<1?"浸泡复苏":growing?"生存繁衍":"维持生存");
            if(growing){
                string prev=Level;
                Progress+=dt*Flight.YEAR*Grid.Habitable/125;
                if(prev!=Level)Record("文明进入"+Level+"阶段");
            }
        }
        void Destroy(int reason)
        {
            Counts.Hit(EventCounts.DEATH);Counts.Hit(reason);
            string cause=reason==EventCounts.BURN?"恒星吞噬":reason==EventCounts.TORN?"潮汐撕裂":"干仓焚毁";
            Dead=true;died=Time;DeathCause=cause;Damage=1;Extinctions++;
            Book.Finish(Civilization,Seed,Days,cause,ActiveTime/Flight.DAY,PartialActivity);State="文明毁灭";safe=relief=0;Water=0;
            Record("第 "+Civilization+" 号文明毁于"+cause+"，延续 "+AgeText);
        }
    }
}
