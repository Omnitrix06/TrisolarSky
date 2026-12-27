using System;
using System.Drawing;
using Trisolar;

namespace Trisolar {
    sealed partial class Composition {
        internal Tile GuideTile {get{return stack[0];}}
    }
}
class LayerCheck {
    static void GuideZoom(Composition comp){
        // Exercise non-integral texture sizes, zoom reversal and a fractional pivot.
        foreach(float scale in new[]{1f,720/1080f,1440/1080f}){
            using(var hud=new Hud(1920,1080,scale)){
                long initial=comp.UploadedPixels;
                for(int i=0;i<500;i++){
                    float x=960.3f+(i<250?0:i*.051f),y=540.15f;
                    double r=(.1+.96*Math.Abs(i-250)/250)*354*scale;
                    comp.Start();hud.Grid(x,y,1,r*Flight.AU/3.5);comp.Finish();
                    var tile=comp.GuideTile;var m=tile.matrix;
                    double pivot=r*380/354;
                    Require(Math.Abs(m.X+pivot-x)<.001&&Math.Abs(m.Y+pivot-y)<.001,"guide centre drift");
                    Require(Math.Abs(m.A*tile.width/2-pivot)<.8,"reference scale lost");
                }
                Require(comp.UploadedPixels-initial<4*760*760*scale*scale,"excessive guide uploads");
            }
        }
        Console.WriteLine("PASS guide pivot, radius and bounded uploads over 1500 frames");
    }
    static void Require(bool ok,string why){if(!ok)throw new Exception(why);}
    [STAThread]static void Main(){
        Surface.SetProcessDPIAware();
        var o=new Options{Minimal=false,Mode=2,Halos=true,StarNames=true};
        o.InitTails();o.SetAllLengths(0);
        var now=new DateTime(2026,12,27,15,0,0);
        using(var s=new Surface(new Rectangle(0,0,960,540),o,false)){
            s.AllowLayers=true;
            var world=s.World;
            var u=world.U;
            s.Frame(now);
            if(!s.Composed){
                Require(s.LayerError!=null&&GL.glGetError()==0,"invalid fallback");
                Console.WriteLine("Layer support unavailable. Tested GL fallback only. "+s.LayerError);return;
            }
            for(int k=0;k<65;k++){
                world.Advance(1.0/60,false);
                if(k==10)o.Twinkle=false;
                if(k==20)o.BodyColors[2]=0x22ace0;
                if(k==30)o.StarField=false;
                if(k==40){o.StarField=true;o.Twinkle=true;}
                if(k==50)o.SkyLight=77;
                s.Frame(now);
                Require(s.Composed&&s.LayerError==null,"lost composition");
            }
            int start=world.SkyLayer.BackgroundUpdates;
            for(int i=0;i<180;i++){
                world.Advance(1.0/60,false);
                s.Frame(now.AddMilliseconds((i+1)*1000.0/60));
            }
            int updates=world.SkyLayer.BackgroundUpdates-start;
            Require(updates>=7&&updates<=8&&s.Composed&&world.U==u,"background cadence changed");
            Require(Layer.Damage(new RectangleF(5.5f,3.5f,30,20),1.25f,40,30)==Rectangle.FromLTRB(5,3,40,30),"fractional clip");
            Require(s.retained.PartialUploads>0,"partial HUD uploads missing");
            Console.WriteLine("Partial HUD uploads {0}",s.retained.PartialUploads);
            // At 960x540 maximum drift advances about .047 px/frame. The
            // .25 px threshold must fire within six frames, even without twinkle.
            o.Drift=100;o.Twinkle=false;start=world.SkyLayer.BackgroundUpdates;
            int lastDriftFrame=-1;
            for(int i=0;i<60;i++){
                int before=world.SkyLayer.BackgroundUpdates;
                world.Advance(1.0/60,false);
                s.Frame(now.AddMilliseconds(3000+i*1000.0/60));
                if(world.SkyLayer.BackgroundUpdates!=before)lastDriftFrame=i;
                Require(lastDriftFrame>=0&&i-lastDriftFrame<6,"fast drift stalled");
            }
            Require(world.SkyLayer.BackgroundUpdates-start==10,"unexpected fast drift cadence");
            o.Drift=0;o.Twinkle=false;s.Frame(now.AddSeconds(4));
            start=world.SkyLayer.BackgroundUpdates;
            for(int i=0;i<60;i++){
                world.Advance(1.0/60,false);
                s.Frame(now.AddMilliseconds(4000+i*1000.0/60));
            }
            Require(world.SkyLayer.BackgroundUpdates==start,"stationary plate moved");
            o.Drift=1;s.Frame(now.AddSeconds(5));
            start=world.SkyLayer.BackgroundUpdates;
            for(int i=1;i<=60;i++){
                world.Advance(1.0/60,false);
                s.Frame(now.AddMilliseconds(5000+i*1000.0/60));
            }
            Require(world.SkyLayer.BackgroundUpdates==start,"subpixel drift repainted without twinkling");
            o.Drift=22;o.Twinkle=true;s.Frame(now.AddSeconds(6));
            Require(world.SkyLayer.BackgroundUpdates==start+1,"background controls stale");
            Console.WriteLine("Background updates {0}/180 with foreground running. Fast, static and re-enable OK",updates);
            var time=u.Time;
            var position=u.P[3];
            int head=u.Head;
            double phase=world.SkyLayer.phase;
            s.Sleep();s.Sleep();
            Require(s.Sleeping&&!s.HasGL&&s.retained==null,"sleep retained graphics");
            using(var b=s.PreviewFrame(now)){
                Require(b.Width==864&&b.Height==486&&s.Composed&&!s.HasGL,"thumbnail opened GL");
                int bright=0;
                for(int y=0;y<b.Height;y+=3)for(int x=0;x<b.Width;x+=3)
                    if(b.GetPixel(x,y).R>100)bright++;
                Require(bright>5,"empty layered preview");
            }
            Require(s.World==world&&world.U==u&&u.Time==time&&u.Head==head&&
                    (u.P[3]-position).Sq==0&&world.SkyLayer.phase==phase,"wake advanced scene");
            using(var b=s.Capture(now))Require(b.Width==960&&s.Composed,"capture detached layers");
            o.FullRedraw=true;s.Frame(now);Require(!s.Composed&&s.retained==null,"manual switch");
            o.FullRedraw=false;s.Frame(now);Require(s.Composed,"re-enable");
            o.SetAllLengths(1);s.Frame(now);Require(!s.Composed,"trails");
            o.SetAllLengths(0);s.Frame(now);Require(s.Composed,"back from tails");
            s.SetResolution(800);s.Frame(now);Require(!s.Composed,"scaled frame");
            for(int i=0;i<3;i++){
                s.Sleep();
                Require(!s.HasGL&&s.Sleeping,"GL context still active");
                using(var b=s.Capture(now))Require(b.Width==800&&b.Height==450&&s.HasGL&&!s.Sleeping,"lost GL target");
                Require(GL.glGetError()==0&&u.Time==time,"GL resume changed state");
            }
            s.SetResolution(0);s.Frame(now);Require(s.Composed,"native frame");
            Require(world.U==u&&u.Time==time&&s.LayerError==null&&GL.glGetError()==0,"switching altered simulation or failed");
            using(var test=new Surface(new Rectangle(0,0,140,90),o,false))
            using(var comp=new Composition(test.Handle))
            using(var bitmap=new Bitmap(120,64)){
                var dirty=new Rectangle(11,8,23,10);
                object token=new object();
                foreach(int version in new[]{1,2,2,4,5}){
                    comp.Start();
                    comp.Image(version==5?bitmap:token,version,bitmap,0,0,1,1,dirty);
                    comp.Finish();
                }
                Require(comp.PartialUploads==1&&comp.UploadedPixels==120*64*3+230,"stale slot or duplicate upload");
                var cover=new Rectangle(-20,-20,180,120);
                comp.Start(cover);comp.Image(bitmap,5,bitmap,8,6,1,1,dirty);comp.Finish();
                Require(!comp.Submitted,"occluded motion reached DWM");
                comp.Start();comp.Image(bitmap,5,bitmap,8,6,1,1,dirty);comp.Finish();
                Require(comp.Submitted,"uncovered motion missing");
                comp.Start(cover);comp.Image(bitmap,5,bitmap,55,6,1,1,dirty);comp.Finish();
                Require(comp.Submitted,"partially visible edge lost");
                comp.Start(cover);comp.Image(bitmap,5,bitmap,8,6,1,1,dirty);comp.Finish();
                Require(comp.Submitted,"visible previous position left behind");
                comp.Start();comp.Image(bitmap,5,bitmap,8,6,1,1,dirty);comp.Finish();
                Require(!comp.Submitted,"duplicate commit");
                long pixels=comp.UploadedPixels;
                for(int v=6;v<=8;v++){
                    comp.Start(cover);comp.Image(bitmap,v,bitmap,8,6,1,1,dirty);comp.Finish();
                    Require(!comp.Submitted&&comp.UploadedPixels==pixels,"covered HUD transfer");
                }
                comp.Start();comp.Image(bitmap,8,bitmap,8,6,1,1,dirty);comp.Finish();
                Require(comp.UploadedPixels==pixels+120*64,"uncover lost earlier HUD changes");
                Console.WriteLine("Obscured, stationary and re-exposed transforms OK");
                GuideZoom(comp);
            }
            Console.WriteLine("Layered desktop, capture, preview, orbit preservation and fallback transitions OK");
        }
    }
}
