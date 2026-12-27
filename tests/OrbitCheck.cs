using System;
namespace Trisolar {
class OrbitCheck {
    static void Main() {
        for(int mode=0;mode<3;mode++) for(int seed=1;seed<=4;seed++) {
            Universe u=new Universe(mode,seed);
            double start=u.Time;
            double e=u.Energy(), max=0, low=u.Temperature, high=u.Temperature,r=0; int n=0;
            for(int i=0;i<4;i++)r=Math.Max(r,u.P[i].Length);
            for(;n<2000 && !u.Escape;n++) {
                u.Advance(.11);
                max=Math.Max(max,Math.Abs(u.Energy()/e-1));
                low=Math.Min(low,u.Temperature);high=Math.Max(high,u.Temperature);
                for(int i=0;i<4;i++)r=Math.Max(r,u.P[i].Length);
            }
            Console.WriteLine("mode={0},seed={1}  t={2:F1}s  dE={3:E2}, maxR={4:F2}  T={5:F1}..{6:F1}  civ={7}",mode,seed,(u.Time-start)/Universe.Rate,max,r,low,high,u.Civilization);
            if(mode==0 && (u.Escape||max>1e-6))throw new Exception("Unexpected orbital drift");
        }
    }
}
}
