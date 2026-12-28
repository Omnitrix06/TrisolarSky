using System;

namespace Trisolar {
    sealed partial class Universe {
        // Only the initial conditions and validated horizon are selected offline.
        // Flight.Step and Orbit still determine every position and host.
        static readonly int[] exchangeSeeds={23160,4921,1691,14026,917,17478,19685,21854};
        internal static readonly int[] ExchangeSteps={4201,18301,7901,14801,5001,10201,11301,9801};
        internal static int NextExchange(int seed){return seed%ExchangeSteps.Length+1;}
        internal bool Exchange {get{return Mode==4&&!Custom;}}
        internal bool ExchangeDone;
        int lastChange,freeSteps;

        void StartExchange(){
            int n=exchangeSeeds[Seed-1];
            var random=new Random(n+345611);
            Func<double> rand=random.NextDouble;
            for(int i=0;i<3;i++){
                Mass[i]=1;
                double a=2*Math.PI/3*i+(rand()-.5)*.4;
                P[i]=new V(.55+.75*rand(),0,(rand()-.5)*.48).Rz(a);
                Speed[i]=new V((rand()-.5)*.76,.36+.69*rand(),(rand()-.5)*.45).Rz(a);
            }
            double r=.24+.32*rand(),v=Math.Sqrt(1/r)*(.89+rand()*.42);
            double ang=2*Math.PI*rand(),tilt=(rand()-.5)*1.7;
            P[3]=P[n%3]+new V(r,0,0).Rz(ang);
            Speed[3]=Speed[n%3]+new V((rand()-.5)*.6,v).Rx(tilt).Rz(ang);
        }
        void CheckExchange(){
            freeSteps=Host<0?freeSteps+1:0;
            // Guard against numerical divergence. Instantaneous energy is a screen,
            // not a prediction of permanent binding in a time-varying potential.
            if(steps<ExchangeSteps[Seed-1] && (steps-lastChange)*Dt*Flight.YEAR<2.1
                &&freeSteps*Dt*Flight.YEAR<.6 && P[3].Sq<9
                &&Math.Min(Range[0],Math.Min(Range[1],Range[2]))*Flight.AU<3.4
                &&.5*Speed[3].Sq<1/Range[0]+1/Range[1]+1/Range[2])return;
            ExchangeDone=true;
            Record("主星更替 · 本组结束");
        }
    }
}
