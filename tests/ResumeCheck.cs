using System;
using System.IO;
using System.Linq;
using Trisolar;

class ResumeCheck {
    static void Check(bool ok,string msg){if(!ok)throw new Exception(msg);}
    static Options Settings(int mode,int seed){
        return new Options{Mode=mode,Seed=seed,ResumeEvolution=true,MassModel=1,View=3,RandomExchange=false};
    }
    static void Equal(Scene a,Scene b,string path){
        Checkpoint.Save(a,path);
        var expected=File.ReadAllBytes(path);
        Checkpoint.Save(b,path);
        Check(expected.SequenceEqual(File.ReadAllBytes(path)),"mismatch "+a.U.Seed+" at "+a.U.Time);
    }
    static void Roundtrip(int mode,int seed,string path){
        using(var a=new Scene(800,450,Settings(mode,seed)))
        using(var b=new Scene(800,450,Settings(mode,1))){
            if(mode==2){a.O.MassModel=0;a.O.EvolutionMode=Evolution.Natural;b.O.EvolutionMode=Evolution.Natural;a.NewSystem();}
            a.Advance(.019,false);
            a.U.Advance((mode==2?8:1.25)/Flight.YEAR);
            a.History.Enqueue("过去的星系");
            a.StartSample(0,false);
            Checkpoint.Save(a,path);
            a.EndSample();
            Check(Checkpoint.Load(b,path)&&b.O.Seed==seed&&b.Example<0,"resume live while previewing");
            Equal(a,b,path);
            for(int i=0;i<90;i++){a.Advance(1.0/60,false);b.Advance(1.0/60,false);}
            Equal(a,b,path);
            if(mode==2){
                Check(b.U.Dead&&b.U.Civilization==1&&b.U.Book.Used==1,"reconstruction and ranking");
                // Replay the same seed. The first civilization must not appear twice in the saved ranking.
                b.NewSystem();
                var fresh=new Universe(2,seed,0,1,b.O);
                Check(b.History.Count==0&&b.U.Log.SequenceEqual(fresh.Log)&&b.U.Book.Notes.SequenceEqual(fresh.Book.Notes),"stale logs");
                Check(b.U.Counts.Total.SequenceEqual(fresh.Counts.Total)&&b.U.Book.Used==0,"old stats after manual reset");
                b.U.Advance(8/Flight.YEAR,true);
                Checkpoint.Save(b,path);
                Check(Checkpoint.Load(a,path)&&a.U.Book.Used==1&&a.U.Book.Number[0]==1&&a.U.Counts.Total[EventCounts.DEATH]==1,"duplicate civilization after save");
                Equal(a,b,path);
            }
            Console.WriteLine("Mode {0}, {1} years, {2} bytes, {3} points",mode,b.U.YearText,new FileInfo(path).Length,b.U.Count);
        }
    }
    static void Encounter(bool pipeline,string path){
        using(var a=new Scene(800,450,Settings(3,9004)))
        using(var b=new Scene(800,450,Settings(3,740))){
            a.U.F.Pipeline=pipeline;
            a.Advance(.04,false);
            Check(a.U.F.Active,"start encounter");
            for(int i=0;i<4;i++)a.U.Encounter(1.0/60);
            Checkpoint.Save(a,path);
            Check(Checkpoint.Load(b,path)&&b.Split!=null,"resume particles");
            Equal(a,b,path);
            for(int i=0;i<6;i++){
                Check(a.U.F.Pass(1.0/60)&&b.U.F.Pass(1.0/60),"advance particles");
                Equal(a,b,path);
            }
            Console.WriteLine("Partial encounter, pipeline {0}, {1} bytes",pipeline,new FileInfo(path).Length);
        }
    }
    static void Slots(){
        string folder=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString());
        try{
            Check(YearFormat.Years(12500.65,false,true)=="1万2千500.65 年"&&YearFormat.Years(12500.65,false,false)=="12500.65 年","year grouping");
            Check(YearFormat.Years(123456789.04,false,true)=="1亿2千345万6千789.04 年"&&YearFormat.Years(12500.65,true,true)=="12,500.65 yr","long years");
            var stamps=new double[15];
            using(var scene=new Scene(800,450,Settings(0,1))){
                for(int i=0;i<15;i++){
                    if(i>0)Checkpoint.Switch(scene,folder,i/3,i%3,false);
                    Check(scene.U.Time==0&&scene.U.Civilization==1&&scene.U.Book.Used==0&&scene.History.Count==0,"not a fresh slot");
                    Check(scene.U.Counts.SystemNumber==1,"fresh combination must start at one");
                    scene.U.Counts.SystemNumber=100+i;
                    scene.U.Advance(.2+i*.023);
                    stamps[i]=scene.U.Time;
                    scene.U.Book.Finish(i+1,1,i+1,"test");
                    scene.U.Counts.Total[2]=100+i;
                    scene.History.Enqueue("orbit "+i);
                }
                for(int i=0;i<15;i++){
                    Checkpoint.Switch(scene,folder,i/3,i%3,true);
                    Check(scene.U.Time==stamps[i]&&scene.O.Mode==i/3&&scene.O.EvolutionMode==i%3,"wrong slot");
                    Check(scene.U.Counts.SystemNumber==100+i,"system number from a different slot");
                    Check(scene.U.Book.Number[0]==i+1&&scene.History.Peek()=="orbit "+i&&scene.U.Counts.Total[2]==100+i,"mixed records");
                }
                Check(Directory.GetFiles(folder).Length==15,"save limit");
                var other=File.ReadAllBytes(Checkpoint.Slot(folder,0,2));
                Checkpoint.Switch(scene,folder,0,0,false);
                Check(scene.U.Time==0&&scene.U.Counts.SystemNumber==1&&scene.U.Civilization==1&&scene.U.Book.Used==0&&scene.U.Counts.Total[2]<100,"reset");
                Check(other.SequenceEqual(File.ReadAllBytes(Checkpoint.Slot(folder,0,2))),"other slot overwritten");
                Checkpoint.Switch(scene,folder,0,2,true);
                string corrupt=Checkpoint.Slot(folder,2,1);
                File.WriteAllBytes(corrupt,new byte[7]);
                try{Checkpoint.Switch(scene,folder,2,1,true);throw new Exception("accepted truncated save");}catch(InvalidDataException){}
                Check(scene.O.Mode==0&&scene.O.EvolutionMode==2&&scene.U.Time==stamps[2],"lost active slot on load error");
                Console.WriteLine("PASS 15 independent slots, replacement and rejected load, "+Directory.GetFiles(folder).Sum(p=>new FileInfo(p).Length)+" bytes after truncation");
            }
        }finally{
            if(Directory.Exists(folder)){
                for(int i=0;i<15;i++)File.Delete(Checkpoint.Slot(folder,i/3,i%3));
                Directory.Delete(folder);
            }
        }
    }
    [STAThread] static void Main(){
        Slots();
        string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".bin");
        try{
            Check(!new Options().ResumeEvolution,"default off");
            using(var a=new Scene(800,450,new Options())){
                Checkpoint.Save(a,path);Check(!File.Exists(path),"unwanted file");
            }
            using(var a=new Scene(800,450,Settings(4,1)))
            using(var b=new Scene(800,450,Settings(4,1))){
                a.U.Advance(4201*Universe.Dt);
                a.U.ExchangeDone=true; // v4 save during the old forced fade
                a.Advance(.22,false);
                Checkpoint.Save(a,path);
                Check(Checkpoint.Load(b,path)&&!b.U.ExchangeDone&&b.U.Time==a.U.Time,"resume old horizon");
                b.U.Advance(2/Flight.YEAR);
                Check(!b.U.ExchangeDone&&b.U.Years>4&&b.U.Counts.SystemNumber==1,"continued past old horizon");
                b.O.RestartDrift=true;b.O.DriftYears=2;b.ConfigureEvolution();
                Checkpoint.Save(b,path);a.O.RestartDrift=true;a.O.DriftYears=2;
                Check(Checkpoint.Load(a,path),"resume running drift counter");
                a.U.Advance(1);b.U.Advance(1);
                Check(a.U.ExchangeDone&&b.U.ExchangeDone&&a.U.Time==b.U.Time,"drift timer after resume");
                Equal(a,b,path);
            }
            using(var a=new Scene(800,450,Settings(4,8)))
            using(var b=new Scene(800,450,Settings(4,1))){
                a.U.Advance(16/Flight.YEAR);Checkpoint.Save(a,path);
                b.O.RandomExchange=true;
                Check(Checkpoint.Load(b,path)&&b.U.Seed==8&&b.U.LaunchState==null,"fixed save with random option on");
                a.U.Advance(3/Flight.YEAR);b.U.Advance(3/Flight.YEAR);
                Check(a.U.ExchangeDone&&b.U.ExchangeDone&&b.U.Years>17.20&&b.U.Years<17.24,"resume escape watch");
                Equal(a,b,path);
                b.RestartLive();int seed=b.U.Seed;
                Check(seed>=Universe.FirstRandom,"random successor");b.U.Advance(.1);
                Checkpoint.Save(b,path);Check(Checkpoint.Load(a,path)&&a.U.Seed==seed&&a.U.LaunchState.SequenceEqual(b.U.LaunchState),"random initial conditions restored");
                a.U.Advance(.08);b.U.Advance(.08);Equal(a,b,path);
            }
            var book=new Chronicle();
            book.Finish(8,1,182.625,"hot",20,true);book.Finish(7,1,365.25,"cold",91.3125);
            Check(book.Development(0,false)==.25.ToString("F2")+" 年"&&book.Partial[1]&&book.ActiveDays[1]==20,"activity follows ranked civilization");
            Check(book.Lifespan(0,false)==1.0.ToString("F2")+" 年"&&book.Lifespan(1,true)==.5.ToString("F2")+" yr","year format");
            for(int i=0;i<5;i++)Roundtrip(i,i==3?740:i==2?627:1,path);
            Encounter(false,path);Encounter(true,path);
            var rebuild=new Options{ResumeEvolution=true,Mode=2,EvolutionMode=Evolution.Natural,Custom=true,
                Elements=Elements.Format(ExampleOrbit.Recovery(0).F)};
            using(var a=new Scene(800,450,rebuild))
            using(var b=new Scene(800,450,new Options{Mode=2,EvolutionMode=Evolution.Natural,ResumeEvolution=true})){
                a.U.Advance(2/Flight.YEAR);
                Check(a.U.Dead&&a.U.Civilization==1,"start in warm spell before rebirth");
                Checkpoint.Save(a,path);
                Check(Checkpoint.Load(b,path),"reload warm spell");
                a.U.Advance(.2/Flight.YEAR);b.U.Advance(.2/Flight.YEAR);
                Check(!b.U.Dead&&b.U.Civilization==2,"reload reset recovery timers");
                Equal(a,b,path);
            }
            using(var a=new Scene(800,450,Settings(0,1))){
                a.U.Advance(21);
                Checkpoint.Save(a,path);
                Console.WriteLine("Full trail ring, {0} points, {1} bytes",a.U.Count,new FileInfo(path).Length);
                using(var b=new Scene(800,450,Settings(0,1))){
                    Check(Checkpoint.Load(b,path),"full ring load");Equal(a,b,path);
                    // The 3.0.6 header carried time and civilization but no system number.
                    byte[] current=File.ReadAllBytes(path);
                    Check(b.U.ActiveTime>0&&a.U.ActiveTime==b.U.ActiveTime&&!b.U.PartialActivity,"full activity not restored");
                    // v4 adds two current fields and eight pairs at the end of the payload.
                    int extra=9*(1+a.U.Book.Days.Length);
                    var legacy=current.Take(16).Concat(current.Skip(20).Take(current.Length-20-extra)).ToArray();
                    legacy[0]=1;
                    using(var sha=System.Security.Cryptography.SHA256.Create())
                        sha.ComputeHash(legacy,0,legacy.Length-32).CopyTo(legacy,legacy.Length-32);
                    File.WriteAllBytes(path,legacy);
                    Check(Checkpoint.Summary(path,false).Contains("星系 01")&&Checkpoint.Load(b,path)
                        &&b.U.Counts.SystemNumber==1&&b.U.Time==a.U.Time,"legacy progress");
                    Check(b.U.Progress==a.U.Progress&&b.U.Water==a.U.Water,"legacy civilization");
                    Check(b.U.ActiveTime==0&&b.U.PartialActivity,"no invented activity for legacy save");
                    b.U.Advance(.1);Checkpoint.Save(b,path);
                    double active=b.U.ActiveTime;
                    Check(Checkpoint.Load(b,path)&&b.U.PartialActivity&&b.U.ActiveTime==active,"keep partial activity across restarts");
                    a.U.Escape=true;a.RestartLive();Checkpoint.Save(a,path);
                    Check(Checkpoint.Summary(path,false).Contains("星系 02"),"slot system label");
                    Check(Checkpoint.Load(b,path)&&b.U.ActiveTime==0&&!b.U.PartialActivity&&b.U.Counts.SystemNumber==2&&b.U.Civilization==2&&b.O.Seed==a.O.Seed&&b.History.Count==a.History.Count,"rollover");
                    Equal(a,b,path);
                }
                using(var b=new Scene(800,450,Settings(1,1))){
                    try{Checkpoint.Load(b,path);throw new Exception("accepted incompatible mode");}catch(InvalidDataException){}
                }
                var bytes=File.ReadAllBytes(path);bytes[42]^=1;File.WriteAllBytes(path,bytes);
                using(var b=new Scene(800,450,Settings(0,1))){
                    try{Checkpoint.Load(b,path);throw new Exception("accepted corrupt file");}catch(InvalidDataException){}
                    Check(b.U.Time==0&&b.U.Count==1&&b.U.Civilization==1,"corruption changed fresh scene");
                    b.O.ResumeEvolution=false;Check(!Checkpoint.Load(b,path),"disabled read");
                }
            }
            Check(!File.Exists(path+".new"),"temporary file");
            Console.WriteLine("PASS default off, live-only resume, deterministic continuation, corruption, ranking");
        }finally{File.Delete(path);File.Delete(path+".new");}
    }
}
