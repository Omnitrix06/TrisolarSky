using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

class IconBuilder
{
    static byte[] Png(int n)
    {
        using(Bitmap bm=new Bitmap(n,n))
        using(Graphics g=Graphics.FromImage(bm))
        using(MemoryStream stream=new MemoryStream()){
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.ScaleTransform(n/128f,n/128f);
            using(var bg=new LinearGradientBrush(new Point(30,0),new Point(88,128),Color.FromArgb(34,53,80),Color.FromArgb(7,11,21)))
                g.FillEllipse(bg,1,1,126,126);
            g.TranslateTransform(64,64);
            Color[] hues={Color.FromArgb(125,213,255),Color.FromArgb(255,240,205),Color.FromArgb(255,147,100)};
            for(int i=0;i<3;i++){
                g.RotateTransform(i==0?-36:120);
                using(Pen pen=new Pen(hues[i],n<=32?4.6f:3.1f)){
                    pen.StartCap=LineCap.Round;
                    g.DrawBezier(pen,-27,2,-4,-12,-1,-55,37,-20);
                }
                using(SolidBrush dot=new SolidBrush(hues[i]))g.FillEllipse(dot,24,-33,26,26);
            }
            bm.Save(stream,ImageFormat.Png);return stream.ToArray();
        }
    }
    static void Main(string[] args)
    {
        int[] sizes={16,20,24,32,40,48,64,96,128,256};
        byte[][] images=Array.ConvertAll(sizes,Png);
        using(var b=new BinaryWriter(File.Create(args[0]))) {
            b.Write((ushort)0);b.Write((ushort)1);b.Write((ushort)images.Length);
            int offset=6+16*images.Length;
            for(int i=0;i<images.Length;i++){
                b.Write((byte)sizes[i]);b.Write((byte)sizes[i]);
                b.Write((ushort)0);b.Write((ushort)1);b.Write((ushort)32);
                b.Write(images[i].Length);b.Write(offset);offset+=images[i].Length;
            }
            foreach(var img in images)b.Write(img);
        }
    }
}
