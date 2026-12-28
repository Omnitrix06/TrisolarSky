namespace Trisolar
{
    // Each simulation has its own counters. Only the live timeline inherits totals.
    sealed partial class EventCounts
    {
        public const int TRIPLE=0,ALIGN=1,STILL=2,FLY1=3,FLY2=4,FLY3=5,SINGLE=6,DOUBLE=7,GLOW=8,NIGHT=9,
            CAPTURE=10,TRANSFER=11,RELEASE=12,STABLE=13,CHAOS=14,TIDE=15,THIN=16,AIR=17,BREAK=18,EXIT=19,
            DRY=20,SLEEP=21,SOAK=22,AWAKE=23,DEATH=24,REBIRTH=25,COLD=26,HOT=27,VACUUM=28,TORN=29,
            PASS=30,PART=31,REMNANT=32,JOIN=33,EAT=34,BURN=35,CRASH=36,SAFE=37,ECO=38,GREEN=39;
        public static readonly string[] Groups={"地表天象","轨道与环境","文明兴衰","近掠与生态"};
        public static readonly string[] Names={
            "三日凌空","三日连珠","飞星不动","一颗飞星","两颗飞星","三颗飞星","单日当空","双日同天","微光","夜面",
            "主星捕获","主星更替","脱离束缚","进入恒纪元","转入乱纪元","强潮汐预警","大气流失","大气恢复","完全解体","离开观测范围",
            "开始脱水","脱水休眠","开始浸泡","浸泡完成","文明毁灭","文明重生","毁于极寒","毁于高温","毁于缺气","毁于撕裂",
            "近距掠过","部分剥离","残余核心","碎片重聚","恒星吞噬","毁于吞噬","恒星相撞","完整幸存","生态崩溃","生态恢复"
        };
        public readonly long[] Current=new long[Names.Length],Total=new long[Names.Length];
        int previousSun=-1,previousFly;
        public void Hit(int id){Current[id]++;Total[id]++;}
        public void Sky(int suns,double light,int fly){
            int sun=suns==0?(light>0?GLOW:NIGHT):suns==1?SINGLE:suns==2?DOUBLE:-1;
            if(sun!=previousSun&&sun>=0)Hit(sun);
            if(fly!=previousFly&&fly>0)Hit(FLY1+fly-1);
            previousSun=sun;previousFly=fly;
        }
        // Counts systems on this timeline, independently of the seed and any civilization rebirths.
        public int SystemNumber=1;
        public string SystemLabel(bool en){
            return (en?"System ":"第 ")+SystemNumber.ToString("D2")+(en?"":" 号星系");
        }
        public void Inherit(EventCounts old,bool successor){
            SystemNumber=successor?old.SystemNumber+1:1;
            for(int i=0;i<Total.Length;i++)Total[i]+=old.Total[i];
        }
        public void Clear(){
            // Keep transition state so an ongoing event stays cleared.
            for(int i=0;i<Total.Length;i++)Current[i]=Total[i]=0;
        }
    }
}
