using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using Microsoft.Win32;
using System.Windows.Forms;

namespace Trisolar {
    // Only called on startup and shutdown. Fixed layout and fixed-size buffers.
    // Never construct types or allocate arrays based on names or shapes in the file.
    sealed class Checkpoint {
        const int Version=5,Limit=524288;
        internal bool HasExchangeLaunch {get;private set;}
        internal bool HasActivity {get;private set;}
        internal bool OldClimate {get;private set;}
        readonly BinaryWriter writer;
        readonly BinaryReader reader;
        internal bool Loading {get{return reader!=null;}}
        Checkpoint(BinaryWriter w){writer=w;}
        Checkpoint(BinaryReader r){reader=r;}
        internal static void Require(bool ok){if(!ok)throw new InvalidDataException("进度文件不完整，或与当前演算设置不兼容。");}
        internal void Take(ref int v){if(Loading)v=reader.ReadInt32();else writer.Write(v);}
        internal void Take(ref bool v){if(Loading)v=reader.ReadBoolean();else writer.Write(v);}
        internal void Take(ref double v){
            if(Loading)v=reader.ReadDouble();else writer.Write(v);
            Require(!double.IsNaN(v)&&!double.IsInfinity(v));
        }
        internal void Take(ref V v){Take(ref v.X);Take(ref v.Y);Take(ref v.Z);}
        internal void Take(ref string v){
            if(Loading)v=reader.ReadBoolean()?reader.ReadString():null;
            else {writer.Write(v!=null);if(v!=null)writer.Write(v);}
        }
        internal void Take(Queue<string> lines){
            int n=lines.Count;Take(ref n);Require(n>=0&&n<=96);
            if(Loading){
                lines.Clear();
                for(int i=0;i<n;i++)lines.Enqueue(reader.ReadString());
            }else foreach(string line in lines)writer.Write(line);
        }
        internal void Take(Array a){
            int n=Buffer.ByteLength(a);
            if(Loading){
                var bytes=reader.ReadBytes(n);Require(bytes.Length==n);
                Buffer.BlockCopy(bytes,0,a,0,n);
            }else{
                var bytes=new byte[n];Buffer.BlockCopy(a,0,bytes,0,n);writer.Write(bytes);
            }
        }
        internal static string Slot(string folder,int mode,int policy){
            Require(mode>=0&&mode<5&&policy>=0&&policy<3);
            return Path.Combine(folder,"orbit-"+mode+"-"+policy+".bin");
        }
        internal static string Identifiers(int system,int civilization,bool en){
            return (en?"System ":"星系 ")+system.ToString("D2")+(en?"  ·  CIV ":"  ·  文明 ")+civilization.ToString("D2");
        }
        internal static string Summary(string path,bool en,bool singleLine=false,bool grouped=true){
            // The grid only needs the small fixed header. Validate the entire file before use.
            try{
                using(var r=new BinaryReader(File.OpenRead(path))){
                    int version=r.ReadInt32();Require(version>=1&&version<=Version);
                    double years=r.ReadDouble();int id=r.ReadInt32();
                    int system=version==1?1:r.ReadInt32();
                    Require(system>0);
                    return Identifiers(system,id,en)+(singleLine?"   ·   ":"\n")+YearFormat.Years(years,en,grouped);
                }
            }catch(IOException){return en?"Unreadable save":"进度不可读";}
            catch(UnauthorizedAccessException){return en?"No access":"无法访问";}
        }
        int Header(Options o,Universe current){
            int version=Version,mode=o.Mode,policy=o.EvolutionMode,number=current.Civilization;
            double years=current.Years;
            Take(ref version);Take(ref years);Take(ref number);
            Require(version>=1&&version<=Version);
            OldClimate=version<3;HasActivity=version>=4;HasExchangeLaunch=version>=5;
            // 3.0.6 had no system counter. Seeds can repeat, so start at one for those saves.
            int system=Loading?1:current.Counts.SystemNumber;
            if(version>=2)Take(ref system);
            Take(ref mode);Take(ref policy);
            Require(system>0&&mode==o.Mode&&policy==o.EvolutionMode);
            Take(ref o.MassModel);Take(ref o.Custom);Take(ref o.Elements);
            Take(ref o.LightA);Take(ref o.LightB);Take(ref o.LightC);
            Take(ref o.EscapeAU);Take(ref o.Cage);
            Require(o.MassModel>=0&&o.MassModel<3&&o.EscapeAU>=1&&o.EscapeAU<=2000
                &&o.LightA>=0&&o.LightA<=20&&o.LightB>=0&&o.LightB<=20&&o.LightC>=0&&o.LightC<=20
                &&(!o.Custom||Elements.Read(o.Elements,new Flight())));
            return system;
        }
        internal static void Save(Scene scene,string path){
            if(!scene.O.ResumeEvolution)return;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp=path+".new";
            try{
                using(var data=new MemoryStream())
                using(var w=new BinaryWriter(data))
                using(var hash=SHA256.Create()){
                    var stream=new Checkpoint(w);
                    stream.Header(scene.O,scene.Live);
                    scene.Transfer(stream,scene.O);
                    w.Flush();
                    int n=(int)data.Length;Require(n+32<=Limit);
                    byte[] digest=hash.ComputeHash(data.GetBuffer(),0,n);
                    using(var file=File.Create(temp)){
                        file.Write(data.GetBuffer(),0,n);file.Write(digest,0,digest.Length);file.Flush(true);
                    }
                }
                if(File.Exists(path))File.Replace(temp,path,null);
                else File.Move(temp,path);
            }finally{File.Delete(temp);}
        }
        internal static bool Load(Scene scene,string path,int mode=-1,int policy=-1){
            if(!scene.O.ResumeEvolution||!File.Exists(path))return false;
            using(var file=File.OpenRead(path))
            using(var hash=SHA256.Create()){
                Require(file.Length>32&&file.Length<=Limit);
                int n=(int)file.Length-32;
                var data=new BinaryReader(file).ReadBytes(n);Require(data.Length==n);
                foreach(byte b in hash.ComputeHash(data))Require(file.ReadByte()==b);
                using(var r=new BinaryReader(new MemoryStream(data,false))){
                    var stream=new Checkpoint(r);
                    var o=new Options{Mode=mode<0?scene.O.Mode:mode,EvolutionMode=policy<0?scene.O.EvolutionMode:policy};
                    int system=stream.Header(o,scene.Live);
                    scene.Transfer(stream,o,system);
                }
            }
            return true;
        }
        internal static void Switch(Scene scene,string folder,int mode,int policy,bool resume){
            var o=scene.O;
            string old=Slot(folder,o.Mode,o.EvolutionMode),target=Slot(folder,mode,policy);
            Require(o.ResumeEvolution&&old!=target);
            Save(scene,old);
            if(resume){Require(Load(scene,target,mode,policy));return;}
            // A fresh slot has its own counters, log and trail. Other combinations are untouched.
            if(File.Exists(target))File.Delete(target);
            o.Mode=mode;o.EvolutionMode=policy;o.Seed=mode==3?Scene.NextEventSeed(0):1;
            o.Cage=false;o.Custom=false;o.Elements="";
            scene.NewSystem();
        }
        internal void End(){if(Loading)Require(reader.BaseStream.Position==reader.BaseStream.Length);}
    }
    sealed partial class Scene {
        internal void Transfer(Checkpoint s,Options target,int system=1){
            // A demonstration must never replace the suspended live system.
            var u=s.Loading?new Universe(target.Mode==3?2:target.Mode,1,0,1,target):Live;
            double orbit=Example<0?angle:savedAngle,span=Example<0?extent:savedExtent;
            double opacity=Example<0?fade:savedFade,wait=waiting,seconds=SkyLayer.seconds,phase=SkyLayer.phase;
            var log=s.Loading?new Queue<string>():History;
            s.Take(ref orbit);s.Take(ref span);s.Take(ref opacity);s.Take(ref wait);
            s.Take(ref seconds);s.Take(ref phase);s.Take(log);
            u.Transfer(s);s.End();
            if(!s.Loading)return;
            Checkpoint.Require(span>0&&wait>=0&&u.Mode==(target.Mode==3?2:target.Mode)
                &&u.F.Path.Policy==target.EvolutionMode&&u.Custom==target.Custom);
            u.Counts.SystemNumber=system;
            EndSample();QuickPage=0;
            O.Mode=target.Mode;O.EvolutionMode=target.EvolutionMode;
            O.MassModel=target.MassModel;O.Custom=target.Custom;O.Elements=target.Elements;
            O.LightA=target.LightA;O.LightB=target.LightB;O.LightC=target.LightC;
            O.EscapeAU=target.EscapeAU;O.Cage=target.Cage;
            bool wasEnded=u.Escape||u.ExchangeDone||u.Dead&&!O.ContinueAfterDeath;
            u.ConfigureEvolution(O);
            if((wasEnded||wait>0)&&!u.Ended(O)){wait=0;opacity=1;}
            U=u;O.Seed=u.Seed;Split=u.F.Cloud==null?null:new Breakup(u);
            angle=orbit;azimuth=O.Azimuth+angle;extent=span;fade=(float)opacity;waiting=wait;
            SkyLayer.seconds=seconds;SkyLayer.phase=phase;
            History.Clear();foreach(string line in log)History.Enqueue(line);
            hud.NewOrbit();
        }
    }
    sealed partial class Universe {
        internal void Transfer(Checkpoint s){
            s.Take(ref Seed); s.Take(ref Mode); s.Take(ref Civilization); s.Take(ref steps);
            if(Mode==4){
                bool random=s.HasExchangeLaunch&&Seed>=FirstRandom&&Seed<int.MaxValue;
                Checkpoint.Require(random||Seed>=1&&Seed<=ExchangeCount);
                if(s.HasExchangeLaunch){
                    s.Take(ref runaway.since);s.Take(ref runaway.start);s.Take(ref runaway.confirmed);
                    if(random){
                        if(s.Loading)LaunchState=new double[24];
                        for(int i=0;i<24;i++)s.Take(ref LaunchState[i]);
                    }
                }
                s.Take(ref lastChange);s.Take(ref freeSteps);s.Take(ref ExchangeDone);
            }
            s.Take(ref Head); s.Take(ref Count); s.Take(ref left); s.Take(ref passLeft);
            s.Take(ref born); s.Take(ref died); s.Take(ref Temperature); s.Take(ref Dead); s.Take(ref Escape);
            s.Take(ref BioLost); s.Take(ref Custom); s.Take(ref EndSeconds);
            s.Take(ref LastRecord); s.Take(ref LastSky); s.Take(ref LastRecordTime); s.Take(ref LastSkyTime);
            s.Take(Range); s.Take(Altitude); s.Take(Azimuth); s.Take(Solar); s.Take(Apparent);
            s.Take(Angular); s.Take(Radial); s.Take(Binding); s.Take(Perturb);
            s.Take(Distant); s.Take(Visible); s.Take(Approach); s.Take(rad); s.Take(slow);
            s.Take(ref Host); s.Take(ref LastHost); s.Take(ref Captures); s.Take(ref Transfers);
            s.Take(ref StableCount); s.Take(ref SunCount); s.Take(ref FlyCount); s.Take(ref FlyMask); s.Take(ref StillMask);
            s.Take(ref Warnings); s.Take(ref Alignments); s.Take(ref Triples); s.Take(ref Stable); s.Take(ref Triple);
            s.Take(ref Aligned); s.Take(ref Shattered); s.Take(ref Tide); s.Take(ref Spread);
            s.Take(ref SolarFlux); s.Take(ref LocalFlux); s.Take(ref Travel); s.Take(ref BoundTime); s.Take(ref Stretch);
            s.Take(ref pending); s.Take(ref prevFly); s.Take(ref lost); s.Take(ref dwell); s.Take(ref sweep);
            s.Take(ref skyTime); s.Take(ref alignmentTime); s.Take(ref flyTime); s.Take(ref tidalWarning);
            s.Take(ref LocalTemperature); s.Take(ref Air); s.Take(ref Water); s.Take(ref Damage); s.Take(ref Progress);
            s.Take(ref Dehydrations); s.Take(ref Rehydrations); s.Take(ref Extinctions);
            s.Take(ref DeathCause); s.Take(ref State); s.Take(ref relief); s.Take(ref stress); s.Take(ref sterile);
            double reserved=0; // Keep the retired 3.0.9 cumulative seasons slot for save compatibility.
            s.Take(ref safe); s.Take(ref reserved); s.Take(ref ground); s.Take(ref bulk); s.Take(ref shelter); s.Take(ref thin);
            // Legacy exposure damage and timers had different meanings. Never revive a recorded death.
            if(s.OldClimate){
                safe=relief=stress=sterile=0;
                if(!Dead){Damage=0;if(!shelter&&Water>=1)State="维持生存";}
            }
            s.Take(Log);
            Checkpoint.Require(Count>0&&Count<=Capacity&&Head>=0&&Head<Capacity&&Civilization>0
                &&Host>=-1&&Host<3&&LastHost>=-1&&LastHost<3&&pending>=-1&&pending<3);
            for(int i=0;i<3;i++){s.Take(ref direction[i]);s.Take(ref gravity[i]);}
            for(int i=0;i<Count;i++)
                for(int j=0;j<4;j++)s.Take(ref Track[j,(Head+Capacity-Count+i)%Capacity]);
            F.Transfer(s);Grid.Transfer(s);Trace.Transfer(s);Counts.Transfer(s);Book.Transfer(s);
            if(s.Loading)Sync();
            if(s.HasActivity){
                s.Take(ref ActiveTime);s.Take(ref PartialActivity);
                s.Take(Book.ActiveDays);s.Take(Book.Partial);
                Checkpoint.Require(ActiveTime>=0&&ActiveTime<=Math.Max(0,Days)*Flight.DAY+1e-6*Math.Max(1,Time));
                for(int i=0;i<Book.Used;i++)
                    Checkpoint.Require(Book.ActiveDays[i]==-1||(Book.ActiveDays[i]>=0&&Book.ActiveDays[i]<=Book.Days[i]+.001));
            }else{
                // Older versions counted survival and progress, but never tracked awake intervals.
                PartialActivity=Days>0;
                for(int i=0;i<Book.Used;i++)Book.ActiveDays[i]=-1;
            }
        }
    }
    sealed partial class Flight {
        internal void Transfer(Checkpoint s){
            s.Take(P); s.Take(V); s.Take(M); s.Take(Lum); s.Take(Radius);
            s.Take(ref Range); s.Take(ref Initial); s.Take(ref Error); s.Take(ref Clock); s.Take(ref Core); s.Take(ref Lost); s.Take(ref Crust);
            s.Take(ref Spin); s.Take(ref LastFraction); s.Take(ref Star); s.Take(ref Substeps);
            s.Take(ref Cage); s.Take(ref Collision); s.Take(ref Escaped); s.Take(ref Consumed); s.Take(ref Dispersed);
            s.Take(ref Recaptured); s.Take(ref Inside); s.Take(ref Active); s.Take(ref Pipeline);
            Path.Transfer(s);
            Checkpoint.Require(Clock>=0&&Star>=-1&&Star<3);
            bool particles=Cloud!=null,queued=next!=null;
            s.Take(ref particles);s.Take(ref queued);
            Checkpoint.Require((!Active||particles)&&(!queued||Active)&&(!particles||Star>=0));
            if(!particles)return;
            // The worker owns the next substep. Preserve it separately from the published frame.
            if(!s.Loading&&queued&&!SpinWait.SpinUntil(()=>ready,1500))throw new TimeoutException();
            if(s.Loading)Cloud=new Particles();
            Cloud.Transfer(s);
            if(queued){
                if(s.Loading)next=new Particles();
                next.Transfer(s);
                if(s.Loading)ready=true;
            }
        }
    }
    sealed partial class Particles {
        internal Particles(){}
        internal void Transfer(Checkpoint s){
            s.Take(P); s.Take(V); s.Take(Mass); s.Take(Accel); s.Take(Centre); s.Take(Velocity); s.Take(Body); s.Take(Motion);
            s.Take(radius); s.Take(weight); s.Take(fraction); s.Take(layer); s.Take(left);
            s.Take(ref Seconds); s.Take(ref Span); s.Take(ref Time); s.Take(ref R); s.Take(ref StepSize); s.Take(ref Original);
            s.Take(ref Bound); s.Take(ref Core); s.Take(ref Crust); s.Take(ref Volume); s.Take(ref Closest);
            s.Take(ref Done); s.Take(ref Swallowed); s.Take(ref Rejoined); s.Take(ref residual);
            s.Take(ref contact); s.Take(ref soft); s.Take(ref stiff); s.Take(ref drag); s.Take(ref td); s.Take(ref limit);
            s.Take(ref steps); s.Take(ref remaining); s.Take(ref substep); s.Take(ref stepEnd);
            Checkpoint.Require(remaining>=0&&remaining<=128&&StepSize>0);
        }
    }
    sealed partial class Evolution {
        internal void Transfer(Checkpoint s){
            s.Take(ref Policy); s.Take(ref Outside); s.Take(ref Departures); s.Take(ref Returns);
            s.Take(ref Ejected); s.Take(ref NewlyEjected); s.Take(ref candidate);
            s.Take(ref since); s.Take(ref startDistance); s.Take(ref Crossings); s.Take(ref Reentries);
            s.Take(Centre);
            Checkpoint.Require(Ejected>=-1&&Ejected<3&&candidate>=-1&&candidate<3);
        }
    }
    sealed partial class VelocityTrace {
        internal void Transfer(Checkpoint s){
            s.Take(time); s.Take(height); s.Take(ref head); s.Take(ref count);
            Checkpoint.Require(head>=0&&head<Capacity&&count>=0&&count<=Capacity);
        }
    }
    sealed partial class ClimateGrid {
        internal void Transfer(Checkpoint s){
            s.Take(Temp); s.Take(Light); s.Take(ref Min); s.Take(ref Max); s.Take(ref Spin);
            s.Take(ref Habitable); s.Take(ref south); s.Take(ref north);
        }
    }
    sealed partial class EventCounts {
        internal void Transfer(Checkpoint s){
            s.Take(Current); s.Take(Total); s.Take(ref previousSun); s.Take(ref previousFly);
        }
    }
    sealed partial class Chronicle {
        internal void Transfer(Checkpoint s){
            s.Take(Days); s.Take(Number); s.Take(Seed); s.Take(ref Used); s.Take(ref Events); s.Take(ref last); s.Take(ref repeats);
            Checkpoint.Require(Used>=0&&Used<=Days.Length);
            for(int i=0;i<End.Length;i++){s.Take(ref End[i]);s.Take(ref Notes[i]);}
        }
    }
    sealed partial class Wallpaper {
        string progressFolder;
        string CurrentFile {get{return Checkpoint.Slot(progressFolder,o.Mode,o.EvolutionMode);}}
        void RestoreLive(Scene scene){
            if(progressFolder==null||!o.ResumeEvolution)return;
            try{Checkpoint.Load(scene,CurrentFile);}
            catch(Exception e){Warn("进度无法读取，已从第 0 年开始",e.Message);}
        }
        void DeleteModeSaves(){
            if(progressFolder==null||!Directory.Exists(progressFolder))return;
            for(int i=0;i<5;i++)for(int j=0;j<3;j++){
                string path=Checkpoint.Slot(progressFolder,i,j);
                File.Delete(path+".new");
                File.Delete(path);
            }
        }
        void SetResume(bool enabled){
            if(enabled==o.ResumeEvolution)return;
            if(!enabled&&MessageBox.Show(desk,o.English?"Turning off saves deletes all saved combinations. The current orbit stays live. Continue?":"关闭后会删除所有模式存档，当前实况仍会继续。确定关闭？",
                o.English?"Mode saves":"模式存档",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            o.ResumeEvolution=enabled;
            SaveSettings();
            if(!enabled)try{DeleteModeSaves();}
            catch(Exception e){Warn("已停止续演，无法删除旧进度",e.Message);}
        }
        void SaveLive(){
            FlushSettings();
            var scene=surface==null?reconnect:surface.World;
            if(!o.ResumeEvolution||scene==null)return;
            try{Checkpoint.Save(scene,CurrentFile);}
            catch(Exception e){Warn("本次演算进度未保存",e.Message);}
        }
        void OnShutdown(object sender,SessionEndingEventArgs e){SaveLive();}
    }
}
