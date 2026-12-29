using System;
using System.Linq;
using Trisolar;
class PhysicsCheck {
    static void Check(bool ok,string label){if(!ok)throw new Exception(label);}
    static V Momentum(Particles p){
        V v=new V();
        for(int i=0;i<Particles.N;i++)v+=new V(p.V[i*3],p.V[i*3+1],p.V[i*3+2])*p.Mass[i];
        return v;
    }
    static void Main(){
        var grid=new ClimateGrid(255);
        grid.Orient(0,1,0,0,0,0,0,0,0,0);
        grid.Step(.006,255,1);
        Check(grid.At(1,0,0)>grid.At(-1,0,0),"hot side");
        var reverse=new ClimateGrid(255);
        reverse.Orient(0,-1,0,0,0,0,0,0,0,0);
        reverse.Step(.006,255,1);
        Check(reverse.At(1,0,0)<reverse.At(-1,0,0),"reverse illumination");
        var field=new FieldMap(192);field.Camera(1,0,0,0,1,0,0,0,1);
        field.Thermal(grid,1);int[] pixels=field.Pixels.ToArray();
        grid.Spin+=1.9;field.Camera(0,0,1,1,0,0,0,1,0);
        field.Thermal(grid,1);Check(pixels.SequenceEqual(field.Pixels),"body-fixed view changed with spin");
        field.Thermal(reverse,1);Check(!pixels.SequenceEqual(field.Pixels),"raster insensitive to flux");
        var view=new FinaleView();var sky=new Universe(0,1,0).F;
        view.Frame(sky);double anchorX=view.X[1],anchorY=view.Y[1];
        sky.P[9]=1000;view.Frame(sky);
        Check(anchorX==view.X[1]&&anchorY==view.Y[1]&&view.Outside==8,"overview rescaled");
        sky.P[3]+=.01;view.Frame(sky);Check(view.X[1]!=anchorX,"overview frozen");
        view.Frame(null);view.Frame(sky);Check(view.Outside==0,"new shot reuses old scale");
        Console.WriteLine("PASS reversing illumination changes both the temperature gradient and pixels");
        var earth=new Universe(0,1,0);
        Check(Math.Abs(earth.F.Radius[3]*Flight.KM-6371)<.01,"Earth radius");
        double e0=earth.Energy();earth.Advance(22.0);
        Check(Math.Abs((earth.Energy()-e0)/e0)<1e-9,"energy");
        foreach(int seed in new[]{9003,9001,9002,9004}){
            var u=new Universe(2,seed,0);u.Advance(.1);
            var p=u.F.Cloud;
            Check(p!=null&&u.F.Active&&!u.Shattered&&!u.Escape,"premature decision");
            Check((new Breakup(u).Centre-u.P[3]).Length<1e-10,"centroid");
            double dm=Math.Abs(p.Mass.Skip(3).Sum()-u.Mass[3])/u.Mass[3];
            V initial=Momentum(p);u.Encounter(16);
            double err=(Momentum(p)-initial).Length;
            Check(dm<1e-12&&err<2e-10,"mass and momentum");
            field.Density(p);Check(field.Peak>0&&field.Markers.All(x=>Math.Abs(x)<1),"density");
            if(seed==9001)Check(!u.Escape&&p.Bound<.99&&p.Bound>.05&&u.Mass[3]<Flight.EARTH&&u.Counts.Current[EventCounts.PART]==1,"surviving remnant");
            if(seed==9003)Check(!u.Escape&&p.Bound>.99,"intact");
            if(seed==9002)Check(u.F.Consumed&&u.Escape&&!u.F.Dispersed,"engulfed");
            if(seed==9004)Check(!u.F.Consumed&&u.F.Dispersed&&u.Escape,"disruption");
            Console.WriteLine("{0}  mass rel={1:E2} momentum abs={2:E2} largest={3:F5} closest={4:F3} star radii regroup={5} core={6:F3}",seed,dm,err,p.Bound,p.Closest,p.Rejoined,p.Core);
            var asyncRun=new Universe(2,seed,0);
            asyncRun.F.Pipeline=true;asyncRun.Advance(.1);
            var cloud=asyncRun.F.Cloud;
            var watch=System.Diagnostics.Stopwatch.StartNew();
            while(asyncRun.F.Active&&watch.Elapsed.TotalSeconds<30){
                asyncRun.Encounter(1.0/60);
                System.Threading.Thread.Sleep(1);
            }
            Check(!asyncRun.F.Active&&asyncRun.Time==u.Time&&asyncRun.F.LastFraction==u.F.LastFraction&&
                cloud.P.SequenceEqual(p.P)&&cloud.V.SequenceEqual(p.V)&&asyncRun.F.M.SequenceEqual(u.F.M)&&
                asyncRun.Counts.Current.SequenceEqual(u.Counts.Current),"async encounter differs "+seed);
            if(!u.Escape){double t=u.Time;u.Advance(.02);Check(u.Time>t,"orbit continuation");}
        }
        var a=new Universe(2,9001,.02);var b=new Universe(2,9001,.02);
        a.Encounter(2);for(int i=0;i<30;i++)b.Encounter(1.0/15);
        Check(a.F.Cloud.P.SequenceEqual(b.F.Cloud.P),"frame rate dependent trajectory");
        var slow=new Universe(2,9004,.02);var fast=new Universe(2,9004,.02);
        for(int i=0;i<7*15;i++)slow.Encounter(1.0/15);
        for(int i=0;i<7*60;i++)fast.Encounter(1.0/60);
        Check(slow.F.Dispersed&&fast.F.Dispersed&&slow.F.Cloud.P.SequenceEqual(fast.F.Cloud.P),"close pass at 15 vs 60 Hz");
        Check(Math.Abs(slow.F.LastFraction-.01956)<.00001,"reference largest group");
        Console.WriteLine("PASS Earth scale, drift, four distinct outcomes, post-encounter survival, particle steps");
    }
}
