using System;
using System.Drawing;
using System.IO;
using System.Xml.Serialization;

namespace Trisolar
{
    public sealed class TailStyle
    {
        public bool Visible=true;
        public int Seconds=16, Width=100, Brightness=100, Fade=100, Rgb=-1;
        public TailStyle Copy(){return (TailStyle)MemberwiseClone();}
        internal void Normalize()
        {
            Seconds=Math.Max(1,Math.Min(90,Seconds));
            Width=Math.Max(25,Math.Min(400,Width));
            Brightness=Math.Max(10,Math.Min(200,Brightness));
            Fade=Math.Max(15,Math.Min(300,Fade));
            if(Rgb<0||Rgb>0xffffff)Rgb=-1;
        }
        internal int Samples { get {return 1+(int)Math.Round(Seconds/Universe.HistorySeconds);} }
        internal double Intensity(double t)
        {
            double a=Fade==100?t:Math.Pow(t,Fade*.01);
            return (.17+.90*a)*Math.Min(a*12,1)*Brightness*.01;
        }
    }
    public sealed partial class Options
    {
        public bool GroupYears=true;
        public bool Clock=true, Stats=true, Chronicle=true, Guide=true, Marker=true, Clean, PauseCovered=true;
        // Keep the old PauseCovered preference readable in both directions.
        // In 2.9 a paused desktop always released the graphics device.
        public bool ReleaseCovered=true;
        internal int CoverMode {get{return !PauseCovered?0:ReleaseCovered?2:1;}}
        public bool SkyEvents=true, EndFocus, FullRedraw, ResumeEvolution, ContinueAfterDeath=true;
        public bool Date=true, Weather=true, People=true, SpeedBars=true, PairInset=true, SpeedGraph=true, EventLines=true;
        public bool Halos=true, Suns=true, Planet=true, StarNames;
        public int InfoOpacity=100;
        public int Mode, View, Background=0, Fps=60, Trails=2;
        internal int Seed=1; // Session-only. XmlSerializer only writes public fields.
        public string LocalSky="";
        public int SkyLight=100, StarCount=85, StarLight=95, Drift=22;
        public bool Twinkle=true, StarField=true, FitPhoto;
        public int LayoutVersion;
        public int[] BodyColors={-1,-1,-1,-1};
        static readonly int[] Original={0xffe3cc,0xff5938,0xffa847,0x298cff};
        internal Color BodyColor(int i){
            return Color.FromArgb(unchecked((int)0xff000000)|(BodyColors[i]<0?Original[i]:BodyColors[i]));
        }
        internal Color LabelColor(int i,Color fallback){
            return BodyColors[i]<0?fallback:BodyColor(i);
        }
        internal bool Top { get {return Clock||Date||Chronicle||SkyEvents;} }
        internal bool Bottom { get {return Stats||People||Weather||SpeedBars||SpeedGraph;} }
        internal void Layout(int preset)
        {
            Clean=preset==2;
            if(Clean)return;
            Clock=Date=true;
            StarNames=false;
            Minimal=false;
            Stats=Chronicle=Guide=Marker=SkyEvents=People=Weather=SpeedBars=SpeedGraph=EventLines=preset==0;
            Suns=Planet=Halos=true;InfoOpacity=100;
        }
        internal void ResetSky()
        {
            Background=0; SkyLight=100; StarCount=85; StarLight=95; Drift=22;
            Twinkle=StarField=true; FitPhoto=false;
        }
        internal void NormalizeDisplay(bool legacy)
        {
            if(legacy){
                Date=Clock; People=Weather=SpeedBars=SpeedGraph=Stats;
                EventLines=SkyEvents; SkyLight=100;
            }
            LayoutVersion=5;
            if(BodyColors==null||BodyColors.Length!=4)BodyColors=new int[]{-1,-1,-1,-1};
            for(int i=0;i<4;i++)if(BodyColors[i]<0||BodyColors[i]>0xffffff)BodyColors[i]=-1;
            if(Place==null)Place=new Placement();Place.Normalize();
            if(MassModel<0||MassModel>2)MassModel=1;
            if(Background<0||Background>5)Background=0;
            InfoOpacity=Math.Max(10,Math.Min(100,InfoOpacity));
            SkyLight=Math.Max(0,Math.Min(100,SkyLight));
            StarLight=Math.Max(0,Math.Min(180,StarLight));
            StarCount=Math.Max(0,Math.Min(200,StarCount));
            Drift=Math.Max(0,Math.Min(100,Drift));
        }
        public TailStyle[] Tails;
        internal static readonly int[] PresetSeconds={16,6,16,31,90};
        internal void InitTails()
        {
            if(Tails==null||Tails.Length!=4)Tails=new TailStyle[4];
            for(int i=0;i<4;i++){
                if(Tails[i]==null)Tails[i]=new TailStyle{Visible=Trails!=0,Seconds=PresetSeconds[Math.Max(0,Math.Min(Trails,3))]};
                Tails[i].Normalize();
            }
        }
        internal void SetAllLengths(int preset)
        {
            Trails=Math.Min(3,preset);
            foreach(TailStyle t in Tails){
                t.Visible=preset!=0;
                if(t.Visible)t.Seconds=PresetSeconds[preset];
            }
        }
        internal int LengthPreset()
        {
            for(int n=0;n<PresetSeconds.Length;n++){
                bool match=true;
                foreach(TailStyle t in Tails)
                    if(n==0?t.Visible:(!t.Visible||t.Seconds!=PresetSeconds[n]))match=false;
                if(match)return n;
            }
            return -1;
        }
        // Zero tracks the primary monitor. Other choices store the longer edge in pixels.
        public int RenderEdge;
        public int EvolutionMode;
        public bool TrackDistant=true,FitBodies=true;
        public bool RandomExchange=true,RestartRunaway=true;
        public bool RestartPlanet=true,RestartBreakup=true,RestartDrift,RestartSameHost;
        public int DriftYears=5,SameHostYears=10;
        public bool Cage,Manual,Minimal=true,English,Custom,Quick,NoAudit,HideLoading=true;
        public double EscapeAU=10.75,LightA=1,LightB=1,LightC=1;
        public string Elements="";
        public int InfoX,InfoY,InfoSize=100,ClockX,ClockY,ClockSize=100,Solid=0;
        public static Size RenderSize(Size monitor,int edge)
        {
            if(edge==0)return monitor;
            if(edge<800||edge>4096)throw new ArgumentOutOfRangeException("edge");
            double ratio=(double)edge/Math.Max(monitor.Width,monitor.Height);
            return new Size(Math.Max(1,(int)Math.Round(monitor.Width*ratio)),
                            Math.Max(1,(int)Math.Round(monitor.Height*ratio)));
        }
        public double Speed=1, Azimuth=-.35, Incline=.87, Roll=-.05, Zoom=1;
        internal static string Folder {get {return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TrisolarSky");}}
        static string SettingsFile {get {return Path.Combine(Folder,"options.xml");}}
        internal bool UpgradeDisplay;
        internal static Options Load()
        {
            try{
                if(File.Exists(SettingsFile))using(var stream=File.OpenRead(SettingsFile)){
                    Options s=(Options)new XmlSerializer(typeof(Options)).Deserialize(stream);
                    s.Seed=s.Mode==3?Scene.NextEventSeed(0):1;
                    s.UpgradeDisplay=s.LayoutVersion<5;
                    s.DriftYears=Math.Max(1,Math.Min(999,s.DriftYears));
                    s.SameHostYears=Math.Max(1,Math.Min(999,s.SameHostYears));
                    if(s.View<0||s.View>AutoFrame.CenteredZoom)s.View=0;
                    if(s.EvolutionMode<0||s.EvolutionMode>2)s.EvolutionMode=Evolution.Novel;
                    if(s.Cage)s.EvolutionMode=Evolution.Loop;
                    if(s.LayoutVersion<3)s.Minimal=!s.Clean&&s.Clock&&s.Chronicle;
                    s.NormalizeDisplay(s.LayoutVersion==0);
                    s.InitTails();
                    if(s.RenderEdge<800||s.RenderEdge>4096)s.RenderEdge=0;
                    if(s.Mode>=0&&s.Mode<=4&&s.Trails>=0&&s.Trails<=3&&s.Fps>=15&&s.Fps<=60&&s.Speed>0&&s.Speed<=8&&s.Zoom>0&&s.Zoom<=2)return s;
                }
            }catch(Exception){}
            var defaults=new Options();defaults.NormalizeDisplay(false);defaults.InitTails();return defaults;
        }
        internal void ClearOldProgress()
        {
            bool migrated=false;
            foreach(string name in new[]{"live.bin","live.bin.bak","live.bin.new"}){
                string path=Path.Combine(Folder,name);
                if(!File.Exists(path))continue;
                File.Delete(path);migrated=true;
            }
            if(migrated||UpgradeDisplay)Save(); // Strip the legacy seed from the settings once.
        }
        internal void Save()
        {
            try{
                LayoutVersion=5;
                Directory.CreateDirectory(Path.GetDirectoryName(SettingsFile));
                using(var stream=File.Create(SettingsFile+".new"))new XmlSerializer(typeof(Options)).Serialize(stream,this);
                if(File.Exists(SettingsFile))File.Replace(SettingsFile+".new",SettingsFile,null);
                else File.Move(SettingsFile+".new",SettingsFile);
            }catch(Exception){}
        }
    }
}
