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
        orbit.Temperature=21.2;orbit.LocalTemperature=12.3;
        orbit.SampleTemperatures(0,false);
        orbit.Temperature=35.6;orbit.LocalTemperature=-3.4;
        orbit.SampleTemperatures(249*TimeSpan.TicksPerMillisecond,false);
        Check(orbit.DisplayTemperature==212&&orbit.DisplayLocal==123,"early sample");
        orbit.SampleTemperatures(250*TimeSpan.TicksPerMillisecond,false);
        Check(orbit.DisplayTemperature==356&&orbit.DisplayLocal==-34,"late sample");
        orbit.Temperature=17;orbit.Civilization++;
        orbit.SampleTemperatures(251*TimeSpan.TicksPerMillisecond,false);
        Check(orbit.DisplayTemperature==170,"new civilization kept previous reading");
        orbit=new Universe(0,1,0);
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
                int expected=(int)Math.Round(u.Temperature*10),updates=0;
                double previous=-1;
                for(int i=0;i<120;i++){
                    s.World.Advance(1.0/60,false);s.Frame(now.AddMilliseconds((i+1)*1000.0/60));
                    if((i+1)%15==0){expected=(int)Math.Round(10*u.Temperature);updates++;}
                    Check(Field<int>(h,"lastTemperature")==expected,"temperature cadence");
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
                u.Temperature=42.3;s.World.Suspended=true;
                s.Frame(now.AddMilliseconds(2010));
                Check(Field<int>(h,"lastTemperature")==423,"frozen reading on pause");
                Check(Revision(h,"graph")==end,"paused redraw");
                u.ActiveTime=42.3*Flight.DAY;u.Time=1.20/Flight.YEAR;s.Frame(now.AddMilliseconds(2020));
                Check(Field<long>(h,"lastSystemAge")==-120,"system years");
                Check(Field<long>(h,"lastAge")==120&&u.AgeText=="1.20 年"&&u.Elapsed=="1.20 年","year precision");
                Check(Field<long>(h,"lastActive")==42,"active days");
                u.ActiveTime=1.11/Flight.YEAR;u.Time=1.201/Flight.YEAR;s.Frame(now.AddMilliseconds(2025));
                Check(Field<long>(h,"lastActive")==-111,"active years even when survival year text is unchanged");
                int same=Revision(h,"summary");
                u.Time=1.204/Flight.YEAR;s.Frame(now.AddMilliseconds(2030));
                Check(Revision(h,"summary")==same,"unnecessary year repaint");
                u.Time=1.256/Flight.YEAR;s.Frame(now.AddMilliseconds(2040));
                Check(Field<long>(h,"lastAge")==126&&u.AgeText=="1.26 年","year rounding");
                u.Dead=true;u.Time=1.30/Flight.YEAR;s.Frame(now.AddMilliseconds(2042));
                Check(Field<long>(h,"lastAge")==-1&&Field<long>(h,"lastSystemAge")==-130,"active system after extinction");
                s.World.Suspended=false;s.World.NewSystem();s.Frame(now.AddMilliseconds(2050));
                Check(Field<long>(h,"lastAge")==0&&Field<long>(h,"lastSystemAge")==0&&Field<long>(h,"lastActive")==0,"age survived restart");
                Check(Field<int>(h,"lastTemperature")==Math.Round(10*s.World.U.Temperature),"stale restart");
                var fresh=s.World.U;fresh.PreviousEnd="行星持续逃逸";fresh.NoticeSeconds=2.6;
                s.Frame(now.AddSeconds(3));
                Check(Field<string>(h,"lastReason")==fresh.PreviousEnd&&Field<Layer>(h,"notice")==null,"escape belongs to the chronology");
                int row=Revision(h,"systemAge");
                s.Frame(now.AddSeconds(4));Check(Revision(h,"systemAge")==row,"cached chronology");
                fresh.NoticeSeconds=0;s.Frame(now.AddSeconds(5));
                Check(Field<string>(h,"lastReason")==null&&Revision(h,"systemAge")==row+1,"notice expires even at same year");
                Console.WriteLine("{0}: speed 120/120, graph texture uploads {1}, temperature samples {2}/2s, years 1.20 -> 1.26",
                    s.Composed?"DComp":"GL",end-first,updates);
            }
        }
    }
}
