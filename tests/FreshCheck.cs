using System;
using System.Drawing;
using System.IO;
using System.Xml.Serialization;
using Trisolar;

class FreshCheck {
    static void Verify(bool value,string detail){if(!value)throw new Exception(detail);}
    [STAThread] public static void Main(){
        var opts=Options.Load();
        Verify(opts.Seed==(opts.Mode==3?740:1),"legacy seed");
        var xml=new XmlSerializer(typeof(Options));
        using(var writer=new StringWriter()){
            xml.Serialize(writer,opts);
            Verify(!writer.ToString().Contains("<Seed>"),"seed in preferences");
        }
        var bounds=new Rectangle(0,0,800,450);
        Scene old;
        using(var frame=new Surface(bounds,opts,false)){
            old=frame.World;
            Verify(old.Example<0&&old.History.Count==0,"demo or prior records");
            for(int mode=0;mode<4;mode++){
                opts.Mode=mode;opts.Seed=mode==3?740:1;
                old.NewSystem();
                Verify(old.U.Time==0&&old.U.Counts.SystemNumber==1&&old.U.Civilization==1&&old.U.Count==1,"dirty initial state");
                old.Advance(4,false);double t=old.U.Time;
                old.Advance(5,true);
                Verify(t>0&&old.U.Time==t,"pause");
            }
            Console.WriteLine("Fresh start at 0, civilization 1, single point in every mode");
        }
        using(var frame=new Surface(bounds,opts,false,s=>s.ContinueFrom(old))){
            Verify(frame.World.U==old.U&&frame.World.U.Time>0,"lost state during graphics restart");
            frame.Frame(DateTime.Now);
        }
        using(var frame=new Surface(bounds,Options.Load(),false)){
            Verify(frame.World.U.Time==0&&frame.World.U.Civilization==1&&frame.World.U.Count==1,"restart");
            frame.Frame(DateTime.Now);
        }
        Console.WriteLine("PASS graphics restart keeps active session, new process starts fresh");
    }
}
