using System;
using System.Drawing;
using System.Reflection;
using Trisolar;

class ReadoutCheck {
    static void Check(bool ok,string cause){if(!ok)throw new Exception(cause);}
    static T Field<T>(object item,string name){
        return (T)item.GetType().GetField(name,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(item);
    }
    static int Revision(Hud h,string layer){return Field<int>(Field<Layer>(h,layer),"revision");}
    [STAThread] static void Main(){
        Surface.SetProcessDPIAware();
        var path=new PointF[VelocityTrace.Capacity+1];
        var orbit=new Universe(0,1,0);
        Check(orbit.Trace.Path(0,0,VelocityTrace.Y(orbit.Speed[0].Length),path)==1,"premature history");
        for(int step=1;step<=9000;step++){
            orbit.Advance(Universe.Dt);
            int n=orbit.Trace.Path(0,orbit.Time,VelocityTrace.Y(orbit.Speed[0].Length),path);
            Check(n>1&&path[0].X==380,"live endpoint");
            double x=Math.Max(8,380-372*orbit.Time/VelocityTrace.Window);
            Check(Math.Abs(path[n-1].X-x)<.001,"history stretched or left edge jumped");
            for(int k=1;k<n;k++)Check(path[k].X<=path[k-1].X&&path[k].Y>=9&&path[k].Y<=61,"invalid path");
        }
        foreach(bool layers in new[]{false,true}){
            var o=new Options{Mode=0,Minimal=false,SpeedBars=true,SpeedGraph=true,Chronicle=true,Weather=true};
            o.InitTails();o.SetAllLengths(0);
            using(var s=new Surface(new Rectangle(0,0,960,540),o,false)){
                s.AllowLayers=layers;
                DateTime now=DateTime.Now;
                var u=s.World.U;
                var h=Field<Hud>(s.World,"hud");
                s.Frame(now);
                int first=Revision(h,"graph"),age=Revision(h,"summary"),bars=Revision(h,"velocity");
                // Intentionally hold wall-clock time constant. Live values must still follow the simulation.
                double previous=-1;
                for(int i=0;i<120;i++){
                    s.World.Advance(1.0/60,false);s.Frame(now);
                    Check(Field<int>(h,"lastTemperature")==Math.Round(10*u.Temperature),"stale temperature");
                    Check(Field<long>(h,"lastAge")==Math.Floor(u.Days),"stale age");
                    double cursor=Field<double>(h,"graphStamp")+Field<float>(h,"graphShift")*VelocityTrace.Window/372;
                    Check(cursor>previous&&Math.Abs(cursor-u.Time)<1e-7,"stale graph");
                    previous=cursor;
                    for(int j=0;j<3;j++){
                        double actual=154*Math.Min(1,u.Speed[j].Length/2.45);
                        Check(Math.Abs(Field<float[]>(h,"spans")[j]-actual)<.102,"stale bar");
                    }
                }
                int end=Revision(h,"graph");
                Check(Revision(h,"summary")-age>90,"held display");
                Check(s.Composed?end-first>10&&end-first<16&&Revision(h,"velocity")==bars:end-first==120&&Revision(h,"velocity")>bars,"unexpected texture updates");
                s.Frame(now.AddSeconds(2));
                Check(Revision(h,"graph")==end,"paused redraw");
                s.World.NewSystem();s.Frame(now);
                Check(Field<long>(h,"lastAge")==0,"age survived restart");
                Console.WriteLine("{0}: live display 120/120, graph texture uploads {1}, age updates {2}",
                    s.Composed?"DComp":"GL",end-first,Revision(h,"summary")-age-1);
            }
        }
    }
}
