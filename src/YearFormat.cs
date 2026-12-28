using System;
using System.Globalization;
using System.Text;

namespace Trisolar {
    static class YearFormat {
        internal static string Years(double value,bool en,bool grouped){
            return Format((long)Math.Round(value*100,MidpointRounding.AwayFromZero),en,grouped);
        }
        // Format hundredths only after rounding. The low group keeps the full remainder.
        internal static string Format(long ticks,bool en,bool grouped){
            long years=ticks/100;
            string fraction="."+(ticks%100).ToString("D2",CultureInfo.InvariantCulture);
            if(!grouped||years<1000||en)
                return years.ToString(en&&grouped?"N0":"D",CultureInfo.InvariantCulture)+fraction+(en?" yr":" 年");
            var text=new StringBuilder();
            const string units=" 万亿兆京";
            long divisor=10000000000000000L;
            for(int i=units.Length-1;i>=0;i--,divisor/=10000){
                int group=(int)(years/divisor%10000);
                if(group==0&&i!=0)continue;
                if(group>=1000)text.Append(group/1000).Append('千');
                if(group%1000!=0||i==0)text.Append(group%1000);
                if(i!=0)text.Append(units[i]);
            }
            return text.Append(fraction).Append(" 年").ToString();
        }
    }
}
