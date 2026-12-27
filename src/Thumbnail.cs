using System;
using System.Drawing;
using System.Drawing.Imaging;

namespace Trisolar {
    sealed partial class Composition {
        // The controls need only a small preview. Reuse the submitted tile
        // transforms and bitmaps without opening a second graphics device.
        Bitmap smallSky;
        int skyVersion;
        readonly Bitmap[] masks=new Bitmap[8];
        internal void DropThumbnail(){
            if(smallSky!=null){smallSky.Dispose();smallSky=null;}
        }
        internal Bitmap Thumbnail(Options options,Size size){
            var sky=stack[0];
            if(smallSky==null||skyVersion!=sky.version||smallSky.Size!=size){
                DropThumbnail();
                using(var plate=((Backdrop)sky.source).Prepare(options))
                    smallSky=new Bitmap(plate,size);
                skyVersion=sky.version;
            }
            var frame=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppPArgb);
            try{
                using(var g=Graphics.FromImage(frame))
                using(var tint=new ImageAttributes()){
                    g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;
                    float sx=(float)size.Width/sky.width,sy=(float)size.Height/sky.height;
                    var color=new ColorMatrix();
                    DrawTile(g,tint,color,sky,sx,sy,0,0);
                    if(starParent!=null&&starParent.strength>0){
                        var offset=starParent.matrix;
                        foreach(var s in Stars)DrawTile(g,tint,color,s,sx,sy,offset.X,offset.Y);
                    }
                    for(int i=1;i<count;i++)DrawTile(g,tint,color,stack[i],sx,sy,0,0);
                }
                return frame;
            }catch{frame.Dispose();throw;}
        }
        void DrawTile(Graphics g,ImageAttributes tint,ColorMatrix color,Tile tile,float sx,float sy,float dx,float dy){
            if(tile.strength<=0)return;
            var m=tile.matrix;
            int rgb=0xffffff;
            Bitmap image;
            if(tile.source==this){
                int key=tile.version,id=key<0?7:key>>24;
                rgb=key<0?(key==-2?0xff5259:0xffc259):key&0xffffff;
                if(masks[id]==null)masks[id]=Sky.Sprite(tile.width,id,-2);
                image=masks[id];
            }else if(tile.source is Backdrop)image=smallSky;
            else if(tile.source is Layer)image=((Layer)tile.source).Canvas;
            else image=(Bitmap)tile.source;
            float x=(m.X+dx)*sx,y=(m.Y+dy)*sy;
            float w=tile.width*sx,h=tile.height*sy;
            color.Matrix00=(rgb>>16)/255f;color.Matrix11=(rgb>>8&255)/255f;color.Matrix22=(rgb&255)/255f;
            color.Matrix33=Math.Min(1,tile.strength);
            tint.SetColorMatrix(color);
            var corners=new[]{new PointF(x,y),new PointF(x+m.A*w,y+m.B*tile.width*sy),
                new PointF(x+m.C*tile.height*sx,y+m.D*h)};
            g.DrawImage(image,corners,new RectangleF(0,0,image.Width,image.Height),GraphicsUnit.Pixel,tint);
        }
    }
}
