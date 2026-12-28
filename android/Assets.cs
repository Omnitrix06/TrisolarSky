using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Globalization;
using Trisolar;

// Share the desktop initial conditions and demo catalogue without shipping a CLR.
static class Assets {
    static void Main(string[] args){
        var root=args[0];
        var art=Path.Combine(root,"assets");
        Directory.CreateDirectory(art);
        foreach(var mode in new[]{0,1,2,3}){
            if(mode<2)using(var small=Sky.Galaxy(320,320,mode))
                small.Save(Path.Combine(art,"dim"+mode+".png"),ImageFormat.Png);
            using(var b=mode<2?Sky.Galaxy(960,960,mode):Backdrop.Artwork(mode,null))
            using(var thumb=new Bitmap(b,960,mode<2?960:540))
                thumb.Save(Path.Combine(art,"sky"+mode+".jpg"),ImageFormat.Jpeg);
        }
        using(var b=new Bitmap(args[1]))
        using(var thumb=new Bitmap(b,512,288))thumb.Save(Path.Combine(root,"res/drawable-nodpi/thumbnail.jpg"),ImageFormat.Jpeg);
        var orbit=ExampleOrbit.All;
        var seeds=Enumerable.Range(1,32).Concat(orbit.Select(x=>x.Seed)).Concat(new[]{9001,9002,9003,9004,9005,1036,158,4,740}).Distinct().ToArray();
        using(var stream=new BinaryWriter(File.Create(Path.Combine(art,"orbits"))))
            for(int bank=0;bank<8;bank++)foreach(int seed in seeds){
                if(bank==7&&seed>Universe.ExchangeSteps.Length)break;
                int m=bank==7?4:bank<3?bank:(bank-3)%2*2;
                var settings=bank<3||bank==7?null:new Options{Mode=m,MassModel=1+(bank-3)/2};
                var u=seed==ExampleOrbit.RecoverySeed?ExampleOrbit.Recovery(0):new Universe(m,seed,0,1,settings);
                foreach(V p in u.P.Concat(u.Speed)){stream.Write(p.X);stream.Write(p.Y);stream.Write(p.Z);}
                foreach(var mass in u.Mass)stream.Write(mass);
            }
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        var curated=new int[7];for(int i=0;i<7;i++)curated[i]=Scene.NextEventSeed(i==0?0:curated[i-1]);
        var guides=Enumerable.Range(0,6).Select(i=>string.Join("\\n\\n",ModeGuide.Lines(i%3,i>=3,true)
            .Select(row=>row.Replace("|","\\n"))));
        File.WriteAllText(Path.Combine(root,"gen/Seeds.java"),"package app.trisolar.sky; final class Seeds {"+
          "static String guide(int page){return new String[]{"+string.Join(",",guides.Select(x=>"\""+x+"\""))+"}[page];}"+
          "static final int[] EXCHANGE={"+string.Join(",",Universe.ExchangeSteps)+"};"+
          "static final int RECOVERY="+ExampleOrbit.RecoverySeed+";static final int[] ALL={"+string.Join(",",seeds)+"}, SERIES={"+string.Join(",",curated)+"}, ID={"+string.Join(",",orbit.Select(x=>x.Seed))+"};"+
          "static final double[] START={"+string.Join(",",orbit.Select(x=>x.Start))+"}, SPEED={"+string.Join(",",orbit.Select(x=>x.Speed))+"};"+
          "static final String[] TITLE={"+string.Join(",",orbit.Select(x=>"\""+x.Title+"\""))+"};}");
    }
}
