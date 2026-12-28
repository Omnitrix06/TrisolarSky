using System;
using Trisolar;

// Compare the unmodified production integrator to an independent RK4 calculation.
// This is a short-horizon consistency check, not an exact solution.
class OrbitAccuracy {
    readonly double[] mass;
    readonly double[] a=new double[24],b=new double[24],c=new double[24],d=new double[24],tmp=new double[24];
    OrbitAccuracy(Flight f){mass=f.M;}
    void Rates(double[] y,double[] result){
        Array.Copy(y,12,result,0,12);
        Array.Clear(result,12,12);
        for(int i=0;i<12;i+=3)for(int j=0;j<12;j+=3)if(i!=j){
            double r2=0;
            for(int k=0;k<3;k++){double x=y[j+k]-y[i+k];r2+=x*x;}
            double factor=mass[j/3]/Math.Pow(r2,1.5);
            for(int k=0;k<3;k++)result[12+i+k]+=(y[j+k]-y[i+k])*factor;
        }
    }
    void Stage(double[] y,double[] k,double h,double[] result){
        for(int i=0;i<24;i++)tmp[i]=y[i]+k[i]*h;
        Rates(tmp,result);
    }
    void Step(double[] y,double h){
        Rates(y,a);
        Stage(y,a,h*.5,b);Stage(y,b,h*.5,c);Stage(y,c,h,d);
        for(int i=0;i<24;i++)y[i]+=h/6*(a[i]+2*b[i]+2*c[i]+d[i]);
    }
    static V Momentum(Flight f,bool angular){
        var total=new V();
        for(int i=0;i<12;i+=3){
            var p=new V(f.P[i],f.P[i+1],f.P[i+2]);
            var v=new V(f.V[i],f.V[i+1],f.V[i+2]);
            total+=(angular?V.Cross(p,v):v)*f.M[i/3];
        }
        return total;
    }
    static double MaxDistance(double[] x,double[] y){
        double max=0;
        for(int i=0;i<12;i+=3){
            var v=new V(x[i]-y[i],x[i+1]-y[i+1],x[i+2]-y[i+2]);
            max=Math.Max(max,v.Length);
        }
        return max*Flight.KM;
    }
    static void Audit(Flight f,int seed){
        var rk=new OrbitAccuracy(f);
        var y=new double[24];Array.Copy(f.P,y,12);Array.Copy(f.V,0,y,12,12);
        var z=(double[])y.Clone();V p=Momentum(f,false),l=Momentum(f,true);
        double e=f.Energy(),energy=0,linear=0,angular=0,delta=0,reference=0;
        int n=(int)Math.Round(1/(Flight.DT*Flight.YEAR));
        for(int j=0;j<n;j++){
            double h=f.Step();
            if(f.Collision||f.Active||f.Escaped)throw new Exception("invalid reference trajectory");
            for(int k=0;k<32;k++)rk.Step(y,h/32);
            for(int k=0;k<64;k++)rk.Step(z,h/64);
            energy=Math.Max(energy,Math.Abs(f.Energy()/e-1));
            linear=Math.Max(linear,(Momentum(f,false)-p).Length);
            angular=Math.Max(angular,(Momentum(f,true)-l).Length/l.Length);
            delta=Math.Max(delta,MaxDistance(f.P,z));reference=Math.Max(reference,MaxDistance(y,z));
        }
        Console.WriteLine("Seed {0}, dE/E {1:E3}, |dP| {2:E3}, dL/L {3:E3}, RK4/64 {4:F4} km, RK4/32 vs /64 {5:F5} km",seed,energy,linear,angular,delta,reference);
        if(!(energy<1e-9&&linear<1e-10&&angular<1e-10&&delta<150&&reference<.1))
            throw new Exception("regression on seed "+seed);
    }
    public static void Main(){
        var o=new Options{Mode=2,MassModel=1,EvolutionMode=Evolution.Novel};
        foreach(int seed in new[]{1,2,3,4,5,6,23})Audit(new Universe(2,seed,0,1,o).F,seed);
    }
}
