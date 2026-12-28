using System;
using System.Globalization;
using System.Text;
namespace Trisolar {
static class Elements {
    // Four rows: mass in solar or Earth masses, barycentric AU and km/s.
    static readonly char[] sep={' ',',',';','\t','\r','\n'};
    internal static double[] Values(string text){
        if(string.IsNullOrEmpty(text))return null;
        string[] fields=text.Split(sep,StringSplitOptions.RemoveEmptyEntries);
        if(fields.Length!=28)return null;
        var values=new double[28];
        for(int i=0;i<28;i++){
            double v;
            if(!double.TryParse(fields[i],NumberStyles.Float,CultureInfo.InvariantCulture,out v)||!(Math.Abs(v)<=500))return null;
            if(i%7==0&&(v<.08||v>10))return null;
            values[i]=v;
        }
        return values;
    }
    public static bool Read(string text,Flight f){
        var values=Values(text);
        if(values==null)return false;
        var tmp=new Flight();
        for(int i=0;i<28;i++){
            double v=values[i];int j=i/7,k=i%7;
            if(k==0){
                tmp.M[j]=v*(j==3?Flight.EARTH:1);
            }else if(k<=3)tmp.P[3*j+k-1]=v/Flight.AU;
            else tmp.V[3*j+k-4]=v*Flight.T/Flight.KM;
        }
        tmp.Init();
        for(int i=0;i<3;i++)for(int j=i+1;j<4;j++)
            if(Math.Sqrt(tmp.Distance2(3*i,3*j))<=tmp.Radius[i]+tmp.Radius[j])return false;
        Array.Copy(tmp.P,f.P,12);Array.Copy(tmp.V,f.V,12);Array.Copy(tmp.M,f.M,4);return true;
    }
    public static string Format(Flight f){
        var s=new StringBuilder();
        for(int i=0;i<4;i++){
            if(i>0)s.AppendLine();
            for(int j=0;j<7;j++){
                if(j!=0)s.Append("  ");
                double v=j==0?f.M[i]/(i==3?Flight.EARTH:1):j<=3?f.P[3*i+j-1]*Flight.AU:f.V[3*i+j-4]*Flight.KM/Flight.T;
                s.Append(v.ToString("G13",CultureInfo.InvariantCulture));
            }
        }
        return s.ToString();
    }
}
}
