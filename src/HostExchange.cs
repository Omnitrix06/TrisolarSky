using System;

namespace Trisolar {
    sealed partial class Universe {
        // Only initial conditions are chosen offline. There is no end time.
        // Flight.Step and Orbit still determine every position and host.
        static readonly int[] exchangeSeeds={23160,4921,1691,14026,917,17478,19685,21854};
        internal static int ExchangeCount {get{return exchangeSeeds.Length;}}
        internal static int NextExchange(int seed){return seed%ExchangeCount+1;}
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
        // Preserve the v4 counter layout. "lastChange" starts at confirmed capture.
        // A release interrupts the stay even if the next host is the same star.
        int driftLimit,hostLimit;
        internal bool HandingOver {get{return Exchange&&freeSteps*Dt*Flight.YEAR<.6;}}
        void ConfigureExchange(Options o){
            if(!Exchange)return;
            driftLimit=o.RestartDrift?(int)Math.Ceiling(o.DriftYears/(Dt*Flight.YEAR)):0;
            hostLimit=o.RestartSameHost?(int)Math.Ceiling(o.SameHostYears/(Dt*Flight.YEAR)):0;
            // 3.0.15 also set this flag at the end of a verified segment.
            // Only currently enabled rules may stop a resumed system.
            ExchangeDone=LimitReached();
        }
        bool LimitReached(){
            return Host<0?driftLimit>0&&freeSteps>=driftLimit:
                hostLimit>0&&(uint)(steps-lastChange)>=hostLimit;
        }
        internal string ExchangeReason(bool en){
            return Host<0?(en?"Prolonged drift":"持续未被捕获"):(en?"Same host limit":"持续环绕同一主星");
        }
        void CheckExchange(){
            if(Host<0){
                if(freeSteps<int.MaxValue)freeSteps++;
            }else{
                if(freeSteps>0)lastChange=steps;
                freeSteps=0;
            }
            if(!LimitReached())return;
            ExchangeDone=true;
            Record("主星更替 · "+ExchangeReason(false));
        }
    }
}
