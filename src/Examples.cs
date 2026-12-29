using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Trisolar
{
    // Windows in measured numerical trajectories. No event flags are set here.
    sealed class ExampleOrbit
    {
        public readonly int Seed;
        public readonly string Title;
        public readonly double Start,Speed;
        public readonly Func<Universe,bool> At;
        ExampleOrbit(string title,int seed,double start,double speed,Func<Universe,bool> at)
        {Title=title;Seed=seed;Start=start;Speed=speed;At=at;}
        internal static readonly ExampleOrbit[] Paths={
            new ExampleOrbit("远星回归",3,6.2/Flight.YEAR,5.4,u=>u.F.Path.Returns>0),
            new ExampleOrbit("主星更替",4,26/Flight.YEAR,2.1,u=>u.Transfers>0),
            new ExampleOrbit("三星瓦解",1,13.3/Flight.YEAR,2.8,u=>u.F.Path.Ejected>=0),
            new ExampleOrbit("行星持续逃逸",1,0,0,null),
            new ExampleOrbit("恒星相撞",1,0,0,null),
            new ExampleOrbit("三星系统瓦解",1,0,0,null)
        };
        internal static ExampleOrbit Get(int i){return i<All.Length?All[i]:Paths[i-All.Length];}
        // A separate replay with two receding hot stars. No deaths, clock offsets or
        // recoveries are scripted. The other star retains the planet after the passage.
        internal const int RecoverySeed=-9006;
        internal static Universe Recovery(double start){
            const string initial="4 0 0 3 0 0 110;4 0 0 -3 0 0 -110;1 0 0 0 0 0 0;1 .99 0 0 0 29 0";
            return new Universe(2,RecoverySeed,start,1,new Options{Mode=2,Custom=true,Elements=initial,EvolutionMode=Evolution.Natural});
        }
        internal Universe Create(int index,int encounter){
            if(Seed==RecoverySeed&&encounter==0)return Recovery(Start);
            if(index<All.Length)return new Universe(2,encounter>0?encounter:Seed,encounter>0?0:Start);
            return new Universe(2,Seed,Start,1,new Options{Mode=2,MassModel=1,EvolutionMode=Evolution.Natural});
        }
        public static readonly ExampleOrbit[] All={
            new ExampleOrbit("三日凌空",851,.53,.10,u=>u.Triple),
            new ExampleOrbit("三日连珠",158,8.93,.24,u=>u.Aligned),
            new ExampleOrbit("飞星不动",4,9.55,.35,u=>u.StillMask!=0),
            new ExampleOrbit("主星更替",4,5.66,.70,u=>u.Transfers>0),
            new ExampleOrbit("恒乱交替",4,2.37,.68,u=>!u.Stable&&u.StableCount>0),
            new ExampleOrbit("脱水与浸泡",740,1.25,.22,u=>u.Rehydrations>0),
            new ExampleOrbit("大气流失",9005,.60,.7,u=>u.Air<.32),
            new ExampleOrbit("潮汐撕裂",9004,0,.5,u=>u.F.Dispersed),
            new ExampleOrbit("文明毁灭",627,6.65,.40,u=>u.Dead),
            new ExampleOrbit("文明重生",RecoverySeed,2.76,.62,u=>u.Civilization>=2)
        };
    }

    sealed partial class Scene
    {
        // Curated initial conditions run from near t=0 at the user's own speed.
        // This mode does not use the demonstration windows or their pauses.
        static readonly int[] eventSeeds={740,627,158,9001,4,9002,9004};
        public static int NextEventSeed(int current){
            if(current==1036)return 158; // 3.0.8 series save
            return eventSeeds[(Array.IndexOf(eventSeeds,current)+1)%eventSeeds.Length];
        }
        public int Example=-1;
        public bool Tour,Observed,PreviewFocus;
        internal bool Interactive;
        Task<Universe> preparing;
        public readonly Queue<string> History=new Queue<string>();
        Universe live;
        Breakup savedSplit;
        double savedExtent,clipClock,hold,savedAngle;
        float savedFade;
        public void StartSample(int index,bool tour,int encounter=0,bool close=false){
            var shot=ExampleOrbit.Get(index);
            if(Example<0){
                live=U;savedSplit=Split;savedExtent=extent;savedAngle=angle;savedFade=fade;
            }
            Tour=tour;Observed=false;Example=index;clipClock=hold=0;
            PreviewFocus=close||encounter>0;
            preparing=null;
            if(index>=13){
                var preview=new Universe(2,1,0);
                preview.PreviewSystem(index-12);
                UseSample(preview);PreviewFocus=true;
                return;
            }
            // Prepare later portions of each orbit without blocking the desktop.
            if(Interactive&&encounter==0&&shot.Start>0){
                preparing=Task.Factory.StartNew(()=>shot.Create(index,0));
                return;
            }
            UseSample(shot.Create(index,encounter));
        }
        void UseSample(Universe sample){
            U=sample;Split=null;fade=1;extent=Framing();
            hud.NewOrbit();
        }
        public void EndSample(){
            if(Example<0)return;
            preparing=null;PreviewFocus=false;U=live;live=null;Split=savedSplit;savedSplit=null;
            extent=savedExtent;angle=savedAngle;fade=savedFade;Tour=false;Observed=false;Example=-1;
            hud.NewOrbit();
        }
        void Archive(){
            foreach(string s in U.Log){
                while(History.Count>=96)History.Dequeue();
                History.Enqueue("种子 "+U.Seed+"    "+s);
            }
        }
        double waiting;
        public bool Waiting {get{return Example<0&&U.Shot==null&&U.WaitingForUser(O);}}
        public void RestartLive(){
            if(!Live.Ended(O))return;
            EndSample();Archive();
            O.Seed=O.Mode==4?Universe.NextExchange(O.Seed):O.Mode==3?NextEventSeed(O.Seed):1+(O.Seed%10000000);
            NewSystem(successor:true);
        }
        void Evolve(double seconds)
        {
            if(U.Shot!=null&&preparing==null){
                var shot=U.Shot;
                shot.Seconds+=seconds;
                if(shot.Seconds>=6||Example<0&&(!O.EndFocus||!O.Suns||shot.Kind==SystemShot.Planet&&!O.Planet)){
                    U.Shot=null;
                    if(Example>=13){EndSample();return;}
                }else if(Example>=13||U.Ended(O))return;
            }
            if(Example>=0){
                if(preparing!=null){
                    if(!preparing.IsCompleted)return;
                    var task=preparing;preparing=null;
                    if(task.IsFaulted){EndSample();return;}
                    UseSample(task.Result);
                }
                clipClock+=seconds;
                if(clipClock>=14&&!U.F.Active){
                    if(Tour)StartSample((Example+1)%ExampleOrbit.All.Length,true);else EndSample();
                    return;
                }
            }
            if(Example<0&&U.Ended(O)){
                if(Waiting){fade=1;return;}
                waiting+=seconds;
                fade=(float)(1-waiting/(U.Shattered&&O.EndFocus?1.15:.54));
                if(fade<=0){RestartLive();fade=0;}
                return;
            }
            if(U.F.Active){
                fade=Math.Min(1,fade+(float)seconds*2.5f);
                U.Encounter(seconds);
                if(U.F.Cloud==null)Split=null;
                else {if(Split==null)Split=new Breakup(U);Split.Update();}
                if(Example>=0&&!U.F.Active){
                    Observed=true;
                    if(!Tour&&U.Escape)clipClock=Math.Max(clipClock,13);
                    else hold=10;
                }
                return;
            }
            if(Example>=0){
                if(U.Escape){if(!Tour)fade=(float)Math.Min(1,14-clipClock);return;}
                if(hold>0){hold-=seconds;return;}
                var shot=ExampleOrbit.Get(Example);
                double t=seconds*Universe.Rate*shot.Speed;
                while(t>0&&!U.Escape&&!U.F.Active){
                    double dt=Math.Min(t,Universe.Dt);
                    U.Advance(dt);t-=dt;
                    if(!Observed&&shot.At(U)){Observed=true;if(Example<8){hold=3.6;break;}}
                }
            }else{
                fade=Math.Min(1,fade+(float)seconds*1.25f);
                U.Advance(seconds*Universe.Rate*O.Speed,!O.ContinueAfterDeath,O.EndFocus&&O.Suns);
                if(U.Shot!=null){
                    if(!O.Planet&&U.Shot.Kind==SystemShot.Planet||U.F.Active)U.Shot=null;
                    else fade=1;
                }
            }
            if(U.F.Active)Split=new Breakup(U);
        }
    }
}
