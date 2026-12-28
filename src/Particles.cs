using System;
namespace Trisolar {
// Layered self-gravitating aggregate. Linear compression with normal damping,
// no artificial outward velocity. All acceleration pairs conserve momentum.
sealed partial class Particles {
    public const int Count=381,N=Count+3,Lattice=32;
    public readonly double[] P=new double[3*N],V=new double[3*N],Mass=new double[N],Accel=new double[3*N];
    public readonly double[] Centre=new double[3],Velocity=new double[3],Body=new double[3],Motion=new double[3];
    readonly double[] radius=new double[3],potential=new double[N],weight=new double[3],fraction=new double[3];
    readonly int[] layer=new int[N],group=new int[N],size=new int[N];
    readonly bool[] kept=new bool[N],left=new bool[N];
    public double Seconds,Span,Time,R,StepSize,Original,Bound=1,Core,Crust,Volume=1,Closest=1e9;
    public bool Done,Swallowed,Rejoined;
    double residual,contact,soft,stiff,drag,td,limit;
    int steps;
    // Rendering reads only completed snapshots. The worker owns the integrator state.
    internal Particles(Particles source){
        R=source.R;Original=source.Original;StepSize=source.StepSize;
        Array.Copy(source.Mass,Mass,Mass.Length);
        Publish(source);
    }
    internal void Publish(Particles source){
        Array.Copy(source.P,P,P.Length);Array.Copy(source.V,V,V.Length);
        Array.Copy(source.Centre,Centre,3);Array.Copy(source.Velocity,Velocity,3);
        Array.Copy(source.Body,Body,3);Array.Copy(source.Motion,Motion,3);
        Seconds=source.Seconds;Time=source.Time;Span=source.Span;Closest=source.Closest;
        Bound=source.Bound;Core=source.Core;Crust=source.Crust;Volume=source.Volume;
        Swallowed=source.Swallowed;Rejoined=source.Rejoined;Done=source.Done;
    }
    public Particles(Flight u){
        R=u.Radius[3];Original=u.M[3];td=Math.Sqrt(R*R*R/Original);StepSize=.035*td;
        double spacing=R/(Math.Sqrt(Lattice)+Math.Sqrt(.5));
        contact=spacing*Math.Sqrt(2);soft=contact*contact*.055;
        stiff=85/(td*td);drag=4.0/td;limit=2.1*u.Roche(u.Star);
        for(int i=0;i<3;i++){Mass[i]=u.M[i];radius[i]=u.Radius[i];}
        for(int i=0;i<9;i++){P[i]=u.P[i];V[i]=u.V[i];}
        double phase=2*Math.PI*u.Clock/Flight.DAY+.42,co=Math.Cos(phase),si=Math.Sin(phase);
        double c=Math.Cos(.38),s=Math.Sin(.38),w=2*Math.PI*u.Spin/Flight.DAY;
        fraction[0]=u.Core;fraction[1]=1-u.Core-u.Crust;fraction[2]=u.Crust;
        int n=3;
        for(int i=-6;i<=6;i++)for(int j=-6;j<=6;j++)for(int k=-6;k<=6;k++){
            int q=i*i+j*j+k*k;
            if(((i+j+k)&1)!=0||q>Lattice)continue;
            double x=(co*i-si*j)*spacing,y=(si*i+co*j)*spacing,z=k*spacing;
            int a=3*n;
            layer[n]=q<=.31*Lattice&&u.Core>1e-5?0:q>=.97*Lattice&&u.Crust>1e-5?2:1;
            weight[layer[n]]++;
            P[a]=u.P[9]+x;P[a+1]=u.P[10]+c*y-s*z;P[a+2]=u.P[11]+s*y+c*z;
            V[a]=u.V[9]-w*y;V[a+1]=u.V[10]+w*x*c;V[a+2]=u.V[11]+w*x*s;n++;
        }
        double sum=0;for(int i=0;i<3;i++)if(weight[i]>0)sum+=fraction[i];
        for(int i=3;i<N;i++)Mass[i]=Original*(.999999*fraction[layer[i]]/weight[layer[i]]/sum+.000001/Count);
        Forces();Measure();
    }
    // Accumulate each row locally, keeping the pair order and equal opposite impulses.
    unsafe void Forces(){
        Array.Clear(Accel,0,Accel.Length);
        double contact2=contact*contact;
        fixed(double* p=P,v=V,m=Mass,acc=Accel){
            for(int i=0,a=0;i<N;i++,a+=3){
                double px=p[a],py=p[a+1],pz=p[a+2],mi=m[i];
                double ax=acc[a],ay=acc[a+1],az=acc[a+2];
                double min2=i<3?radius[i]*radius[i]:0;
                for(int j=i+1,b=a+3;j<N;j++,b+=3){
                    double x=p[b]-px,y=p[b+1]-py,z=p[b+2]-pz,d2=x*x+y*y+z*z;
                    double q=i<3?Math.Max(d2,min2):d2+soft;
                    double f=1/(q*Math.Sqrt(q));
                    if(i>=3&&d2<contact2){
                        double r=Math.Sqrt(Math.Max(d2,1e-30));
                        double dv=x*(v[b]-v[a])+y*(v[b+1]-v[a+1])+z*(v[b+2]-v[a+2]);
                        double push=stiff*(contact/r-1)-drag*dv/(r*r);
                        if(push>0)f-=push*2/(mi+m[j]);
                    }
                    double fi=m[j]*f,fj=mi*f;
                    ax+=x*fi;ay+=y*fi;az+=z*fi;
                    acc[b]-=x*fj;acc[b+1]-=y*fj;acc[b+2]-=z*fj;
                }
                acc[a]=ax;acc[a+1]=ay;acc[a+2]=az;
            }
        }
    }
    void Measure(){
        for(int k=0;k<3;k++){
            double sum=0,vel=0;
            for(int j=9+k;j<P.Length;j+=3){sum+=P[j]*Mass[j/3];vel+=V[j]*Mass[j/3];}
            Centre[k]=sum/Original;Velocity[k]=vel/Original;
        }
        double d=0;
        for(int j=9;j<P.Length;j+=3){
            double x=P[j]-Centre[0],y=P[j+1]-Centre[1],z=P[j+2]-Centre[2];
            d=Math.Max(d,x*x+y*y+z*z);
        }
        Span=Math.Sqrt(d)/R;
    }
    int Root(int a){while(group[a]!=a){group[a]=group[group[a]];a=group[a];}return a;}
    double Sep(int i,int j){
        int a=3*i,b=3*j;
        double x=P[b]-P[a],y=P[b+1]-P[a+1],z=P[b+2]-P[a+2];
        return x*x+y*y+z*z;
    }
    // Friends-of-friends groups followed by iterative removal of particles
    // with positive specific energy in their candidate group's rest frame.
    void Analyze(){
        for(int i=3;i<N;i++){group[i]=i;size[i]=0;kept[i]=true;}
        for(int i=3;i<N;i++)for(int j=i+1;j<N;j++)
            if(Sep(i,j)<contact*contact*3.24)group[Root(j)]=Root(i);
        for(int i=3;i<N;i++)size[Root(i)]++;
        double best=0;
        for(int id=3;id<N;id++){
            if(size[id]<3)continue;
            for(int pass=0;pass<12;pass++){
                double m=0,x=0,y=0,z=0;
                for(int i=3;i<N;i++)if(group[i]==id&&kept[i]){
                    m+=Mass[i];x+=V[3*i]*Mass[i];y+=V[3*i+1]*Mass[i];z+=V[3*i+2]*Mass[i];potential[i]=0;
                }
                if(m<=best)break;
                x/=m;y/=m;z/=m;
                for(int i=3;i<N;i++)if(group[i]==id&&kept[i])
                    for(int j=i+1;j<N;j++)if(group[j]==id&&kept[j]){
                        double inv=1/Math.Sqrt(Sep(i,j)+soft);
                        potential[i]+=Mass[j]*inv;potential[j]+=Mass[i]*inv;
                    }
                bool changed=false;
                for(int i=3;i<N;i++)if(group[i]==id&&kept[i]){
                    double a=V[i*3]-x,b=V[i*3+1]-y,c=V[i*3+2]-z;
                    if(a*a+b*b+c*c>=2*potential[i]){kept[i]=false;changed=true;}
                }
                if(!changed)break;
            }
            double mass=0;
            for(int i=3;i<N;i++)if(group[i]==id&&kept[i])mass+=Mass[i];
            if(mass>best)best=mass;
        }
        for(int i=3;i<N;i++)potential[i]=0;
        for(int i=3;i<N;i++)if(kept[i]&&size[group[i]]>=3)potential[group[i]]+=Mass[i];
        int lead=3;for(int i=4;i<N;i++)if(potential[i]>potential[lead])lead=i;
        Bound=Math.Min(1,potential[lead]/Original);
        if(Bound<.0001)return;
        Core=Crust=Volume=0;
        for(int k=0;k<3;k++)Body[k]=Motion[k]=0;
        double returned=0;
        for(int i=3;i<N;i++){
            if(!kept[i]||group[i]!=lead){left[i]=true;continue;}
            if(left[i])returned+=Mass[i];
            double w=Mass[i]/potential[lead];
            if(layer[i]==0)Core+=w;
            if(layer[i]==2)Crust+=w;
            Volume+=1.0/Count;
            for(int k=0;k<3;k++){Body[k]+=w*P[3*i+k];Motion[k]+=w*V[3*i+k];}
        }
        if(returned>.01*Original)Rejoined=true;
    }
    // Spread long pericentre refinements across 60 Hz ticks. Never skip a force
    // evaluation. Resume at the same substep, including both halves of the kick.
    int remaining;
    double substep,stepEnd;
    public void Advance(double seconds){
        residual+=seconds*3.3*td;
        int budget=5;
        while(!Done&&residual+1e-14>=StepSize&&budget>0){
            if(remaining==0){
                int n=1;
                for(int a=0;a<3;a++){
                    double d=0,v=0;
                    for(int k=0;k<3;k++){
                        double x=Centre[k]-P[3*a+k],y=Velocity[k]-V[3*a+k];
                        d+=x*x;v+=y*y;
                    }
                    double maxstep=.025*Math.Sqrt(d/(v+Mass[a]/Math.Sqrt(d)));
                    while(n<128&&StepSize>n*maxstep)n*=2;
                }
                remaining=n;substep=StepSize/n;stepEnd=Time+StepSize;
            }
            double h=substep;
            while(remaining>0&&budget>0){
                for(int j=0;j<P.Length;j++){V[j]+=.5*h*Accel[j];P[j]+=h*V[j];}
                Forces();
                for(int j=0;j<P.Length;j++)V[j]+=.5*h*Accel[j];
                remaining--;budget--;
            }
            Measure();
            Time=stepEnd-remaining*h;
            if(remaining>0)break;
            residual-=StepSize;steps++;
            double nearest=1e9;
            for(int a=0;a<3;a++){
                double d2=0;
                for(int k=0;k<3;k++){double dx=P[3*a+k]-Centre[k];d2+=dx*dx;}
                nearest=Math.Min(nearest,Math.Sqrt(d2));Closest=Math.Min(Closest,Math.Sqrt(d2)/radius[a]);
                if(d2<=radius[a]*radius[a]){Swallowed=Done=true;Bound=0;break;}
            }
            if(!Done&&steps%12==0){
                Analyze();
                if((nearest>limit&&Time>=20*td)||Time>=40*td)Done=true;
            }
        }
        Seconds=Time/(3.3*td);
    }
}
}
