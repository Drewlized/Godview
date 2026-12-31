using System;
using System.Collections.Generic;
using System.Numerics;

namespace DrewOrbit;

/// <summary>The sounds of the openings and the menu styles, made from scratch. Pure code, no files.</summary>
internal static class OpeningScore
{
    internal const int Rate=48000;
    /// <summary>16-bit stereo, left and right in turn.</summary>
    /// <summary>Only the end of the sound, from this second on, for the short version.</summary>
    internal static short[] Tail(short[] all,double from){
        int start=Math.Clamp((int)(from*Rate)*2,0,all.Length),soft=Rate/8;var end=all[start..];
        for(int i=0;i<soft*2 && i<end.Length;i++)end[i]=(short)(end[i]*(i/2)/soft);
        return end;
    }
    internal static short[] Render(Opening o){
        var s=new Synth(o.Over+1.1,o.Id.Length*7919+o.Mode);
        double h=o.Hit,L=o.Land,E=o.End,root=o.Root,there=o.Jumps?L+Opening.Strikes+.04:E;
        // A low hum that grows and drops out just before the hit.
        var hum=s.Env([(.5,.10),(h-.35,.26),(h-.05,.004),(h+.02,.2),(L,.10),(E+.4,0)]);
        foreach(int d in new[]{-9,7})s.Tone(Wave.Saw,[(0,root)],hum,0,E+.5,d,.6,new(Filter.Low,[(0,90),(h-.3,1100),(h-.04,120)],0));
        s.Tone(Wave.Sine,[(0,root)],hum,0,E+.5);
        s.Noise(Filter.Band,[(0,220),(h-.32,5200),(h-.05,900)],1.6,s.Env([(.3,.004),(h-.32,.16),(h-.04,.002),(h,0)]),0,h);
        Own(s,o,h,root);
        if(o.Back<o.Land){
            double b=o.Back;
            s.Noise(Filter.Band,[(0,900),(b,900),(b+.6,4800),(b+1.4,1500)],1.3,s.Env([(b-.05,0),(b+.6,.12),(b+1.45,0)]),b-.06,b+1.5,1);
            double[] fall=[1,1.125,1.333,1.5,1.6875];
            for(int k=0;k<11;k++){double a=b+.05+k*.11;s.Tone(Wave.Sine,[(0,root*16/fall[k%5]/(k>5?1:.5))],s.Env([(a,0),(a+.01,.03),(a+.3,0)]),a,a+.33,0,1.4);}
        }
        // The hit.
        s.Tone(Wave.Sine,[(0,150),(h,150),(h+.35,36),(h+1.4,28)],s.Env([(h-.005,0),(h+.006,1),(h+.4,.4),(h+1.5,0)]),h-.01,h+1.6,0,.25);
        s.Noise(Filter.Low,[(0,7000),(h,7000),(h+.5,300)],.7,s.Env([(h-.004,0),(h+.003,.5),(h+.09,.14),(h+.7,0)]),h-.01,h+.8,.8);
        foreach(var (f,v) in new[]{(2217d,.10),(3322,.07),(5274,.045),(7040,.02)})s.Tone(Wave.Sine,[(0,f)],s.Env([(h-.003,0),(h+.003,v),(h+.9,0)]),h-.01,h+1,0,1.2);
        // An open chord behind the name.
        double[] chord=[2,3,4,4.5,6,8];
        for(int k=0;k<6;k++)s.Tone(k<3?Wave.Triangle:Wave.Sine,[(0,root*chord[k])],s.Env([(h,0),(h+.25+k*.05,.075/(1+k*.25)),(L,.05/(1+k*.3)),(E+.6,0)]),h,E+.7,k%2!=0?4:-4,1);
        s.Noise(Filter.Band,[(0,500),(L,500),(there-.25,2600),(there,700)],1.1,s.Env([(L-.05,0),(there-.3,.09),(there+.05,0)]),L-.1,there+.1);
        foreach(var (f,a) in new[]{(root*16,there-.04),(root*24,there+.06)})s.Tone(Wave.Sine,[(0,f)],s.Env([(a,0),(a+.008,.09),(a+.6,0)]),a,a+.7,0,1);
        return s.Mix(.56,.5);
    }
    static void Own(Synth s,Opening o,double h,double root){
        double[] scale=[1,1.125,1.333,1.5,1.6875,2,2.25,2.667];
        double Part(double x)=>Math.Abs(Math.Sin(x));
        void Crack(double a,double v){
            s.Noise(Filter.High,[(0,1800)],.8,s.Env([(a-.002,0),(a+.002,v),(a+.03,v*.3),(a+.16,0)]),a-.01,a+.2,.9);
            for(int k=0;k<7;k++){double b=a+.012+k*k*.006;s.Noise(Filter.Band,[(0,3200+k*700)],6,s.Env([(b-.001,0),(b+.001,v*.7),(b+.02,0)]),b-.005,b+.03,.8);}
            s.Tone(Wave.Sine,[(0,190),(a,190),(a+.1,70)],s.Env([(a-.002,0),(a+.003,v*.9),(a+.15,0)]),a-.01,a+.18,0,.3);
        }
        void Ping(double a,double f,double v,double l){
            s.Tone(Wave.Sine,[(0,f)],s.Env([(a-.002,0),(a+.002,v),(a+l,0)]),a-.004,a+l+.02,0,1.2);
            s.Tone(Wave.Sine,[(0,f*2.71)],s.Env([(a-.002,0),(a+.002,v*.4),(a+l*.5,0)]),a-.004,a+l*.5+.02,0,1);
        }
        void Thunder(double a,double v,double l){
            s.Noise(Filter.High,[(0,1500)],.6,s.Env([(a-.002,0),(a+.002,v),(a+.05,v*.25),(a+.13,v*.4),(a+.3,0)]),a-.01,a+.32,.8);
            s.Noise(Filter.Low,[(0,900),(a,900),(a+l,70)],.8,s.Env([(a,0),(a+.05,v*1.5),(a+l*.4,v*.7),(a+l,0)]),a-.005,a+l+.02,.9);
        }
        switch(o.Id){
            case "glass":
                Crack(.45,.35);Crack(1,.6);Crack(h,.7);
                for(int k=0;k<34;k++){double r=Part(k*91.7),q=Part(k*37.3);Ping(h+.02+r*r*1.1,2300+q*5200,.045*(1-r*.6),.12+q*.35);}
                // The pieces click back into place.
                for(int k=0;k<30;k++){double r=Part(k*53.1),q=Part(k*17.9);Ping(o.Whole-.05-r*r*.95,2100+q*4600,.012+.035*(1-r),.08+q*.12);}
                Crack(o.Whole-.04,.22);
                break;
            case "deep":
                s.Noise(Filter.Low,[(0,260),(h-.3,700),(h,200)],.7,s.Env([(.05,0),(.8,.10),(h-.2,.14),(h,0)]),0,h,.4);
                for(int k=0;k<4;k++){double a=.10+k*.87*.86;s.Tone(Wave.Sine,[(0,74),(a,74),(a+.22,118),(a+.6,62)],s.Env([(a-.02,0),(a+.14,.24),(a+.62,0)]),a-.03,a+.66,0,.9);}
                foreach(var (a,f,to,l) in new[]{(.35,330d,520d,1d),(1.5,495,392,.9),(2.15,587,1174,.72)})s.Tone(Wave.Sine,[(0,f),(a,f),(a+l,to)],s.Env([(a-.02,0),(a+l*.35,.075),(a+l,0)]),a-.03,a+l+.05,0,2);
                for(int k=0;k<22;k++){double a=.2+Part(k*51.3)*2.4,f=500+Part(k*23.9)*900;s.Tone(Wave.Sine,[(0,f),(a,f),(a+.07,f*1.7)],s.Env([(a-.002,0),(a+.01,.028),(a+.08,0)]),a-.004,a+.09,0,1);}
                break;
            case "threads":
                double[] notes=[1,1.125,1.5,1.6875,2,2.25];
                for(int k=0;k<26;k++){double a=.3+k*.088;s.Tone(Wave.Sine,[(0,root*8*notes[k*7%6])],s.Env([(a,0),(a+.012,.028),(a+.32,0)]),a,a+.35,0,1.3);}
                break;
            case "eclipse":
                foreach(var (f,a) in new[]{(root*4,.4),(root*6,.8),(root*9,1.2)})s.Tone(Wave.Sine,[(0,f)],s.Env([(a,0),(a+.7,.05),(h-.2,.05),(h,0)]),a,h+.1,0,1.4);
                break;
            case "streams":
                for(int k=0;k<22;k++){double a=.25+2.35*Math.Pow(k/22d,.75);bool odd=(k&1)!=0;s.Tone(odd?Wave.Sine:Wave.Triangle,[(0,root*(odd?8:12)*Math.Pow(2,k/6*.25))],s.Env([(a,0),(a+.01,.035),(a+.24,0)]),a,a+.28,0,1.2);}
                break;
            case "voice":
                foreach(var (c,w,v) in new[]{(.55,.2,.7),(.92,.17,1),(1.3,.24,1.1),(1.72,.2,.85)}){
                    foreach(var (f,q) in new[]{(430d,9d),(1150,11),(2500,12)})s.Noise(Filter.Band,[(0,f),(c-.12,f*.9),(c+.12,f*1.15)],q,s.Env([(c-w,0),(c,.20*v),(c+w,0)]),c-w-.02,c+w+.05,1);
                    s.Tone(Wave.Saw,[(0,root*2),(c,root*2.2)],s.Env([(c-w,0),(c,.05*v),(c+w,0)]),c-w-.02,c+w+.05,0,1);
                }
                break;
            case "galaxies":
                foreach(int d in new[]{-1,1}){
                    var from=s.Env([(.05,0),(.8,.11),(1.8,.22),(2.4,0)]);
                    (double,double)[] side=[(.75,d),(1.5,-d*.6),(2.1,0)];
                    s.Noise(Filter.Band,[(0,d<0?500:820),(.8,d<0?620:980),(1.9,d<0?2600:3300),(2.4,700)],2.4,from,0,2.45,0,side);
                    s.Tone(Wave.Sine,[(0,root*(d<0?6:9)),(2.2,root*8)],from,.05,2.45,0,0,null,side);
                }
                break;
            case "rings":
                for(int j=0;j<8;j++){
                    double a=.95+j*.155;
                    s.Noise(Filter.Band,[(0,2600+j*260)],3,s.Env([(a-.004,0),(a+.002,.34),(a+.05,0)]),a-.01,a+.08,.8);
                    s.Tone(Wave.Triangle,[(0,120),(a,120),(a+.09,52)],s.Env([(a-.003,0),(a+.004,.3),(a+.16,0)]),a-.01,a+.2,0,.4);
                    s.Tone(Wave.Sine,[(0,root*8*scale[j])],s.Env([(a,0),(a+.006,.07),(a+.5,0)]),a,a+.52,0,1.4);
                }
                break;
            case "eye":
                s.Noise(Filter.High,[(0,3000)],1,s.Env([(.7,0),(.95,.10),(1.5,0)]),.6,1.6);
                for(int k=0;k<16;k++){double a=1.2+1.05*Math.Pow(k/16d,.6);s.Tone(Wave.Square,[(0,1900+k*60)],s.Env([(a,0),(a+.004,.035),(a+.03,0)]),a-.01,a+.05,0,.4);}
                // The spark jumps.
                Thunder(o.Land+.52,.26,.9);
                break;
        }
    }

    internal enum MenuMoment{Open,Close,Show,Hide}
    /// <summary>A short sound for a menu style. Null when that moment is silent.</summary>
    internal static short[]? Render(MenuStyle style,MenuMoment moment){
        var s=new Synth(.62,style.Id.Length*31+(int)moment);
        void Note(double f0,double f1,double at,double len,double v,Wave w=Wave.Sine)=>s.Tone(w,[(at,f0),(at+len,f1)],s.Env([(at,0),(at+.006,v),(at+len,0)]),at,at+len+.02,0,0);
        void Air(double f0,double f1,double at,double len,double v,double q=1.2)=>s.Noise(Filter.Band,[(at,f0),(at+len,f1)],q,s.Env([(at,0),(at+len*.55,v),(at+len,0)]),at,at+len+.02,0);
        switch((style.Id,moment)){
            case("line",MenuMoment.Open):Air(700,6500,0,.21,.30);Note(1760,1760,.15,.28,.07);Note(2637,2637,.17,.3,.04);Note(90,60,0,.14,.25);break;
            case("line",MenuMoment.Close):Air(5200,600,0,.15,.22);Note(1318,1318,.09,.14,.05);break;
            case("line",MenuMoment.Show):Air(900,4200,0,.13,.16);Note(1318,1318,.09,.22,.06);break;
            case("circle",MenuMoment.Open):Air(1800,900,0,.09,.16);Note(300,860,0,.09,.16);Note(210,70,.08,.2,.38);Note(1046,1046,.10,.26,.07);Note(1568,1568,.12,.28,.04);break;
            case("circle",MenuMoment.Close):Note(620,240,0,.12,.14);Note(520,980,.12,.08,.12);break;
            case("circle",MenuMoment.Show):Note(260,640,0,.08,.2);Note(980,980,.07,.18,.07);break;
            case("weave",MenuMoment.Open):for(int i=0;i<5;i++){double f=new double[]{784,988,1175,1568,1976}[i];Note(f,f,i*.032,.24-i*.01,.075,Wave.Triangle);}Air(3000,8000,0,.2,.10);Note(98,98,.1,.24,.16);break;
            case("weave",MenuMoment.Close):for(int i=0;i<3;i++){double f=new double[]{1568,1175,784}[i];Note(f,f,i*.034,.14,.06,Wave.Triangle);}break;
            case("weave",MenuMoment.Show):for(int i=0;i<2;i++){double f=new double[]{988,1568}[i];Note(f,f,i*.05,.2,.07,Wave.Triangle);}Air(2500,6000,0,.12,.07);break;
            case("glitch",MenuMoment.Open):for(int i=0;i<8;i++){double f=new double[]{320,1900,740,2600,180,1240,3100,520}[i];Note(f,f*(i%2==1?.7:1.3),i*.023,.02,.055,Wave.Square);if(i%2==1)Air(5200,2600,i*.023,.018,.2,.8);}Note(130,55,.18,.16,.36);Note(1480,1480,.19,.18,.05,Wave.Square);break;
            case("glitch",MenuMoment.Close):for(int i=0;i<5;i++){double f=new double[]{2400,900,1700,420,210}[i];Note(f,f*.6,i*.024,.02,.055,Wave.Square);}Air(4200,800,0,.12,.14);break;
            case("glitch",MenuMoment.Show):for(int i=0;i<4;i++){double f=new double[]{600,2200,1100,1480}[i];Note(f,f,i*.035,.025,.05,Wave.Square);}Air(5000,2000,.02,.05,.14);break;
            case("liquid",MenuMoment.Open):Note(900,320,0,.075,.16);Note(180,520,.075,.07,.3);Note(300,760,.12,.06,.16);Note(420,980,.17,.05,.1);Air(700,1900,.075,.18,.24,.9);Note(80,52,.075,.2,.3);break;
            case("liquid",MenuMoment.Close):Note(520,170,0,.11,.2);Air(1500,600,0,.11,.12,.9);Note(420,1150,.19,.06,.2);break;
            case("liquid",MenuMoment.Show):Note(420,300,0,.05,.09);Note(1100,380,.05,.045,.13);Air(700,2200,.09,.13,.15,.9);Note(240,800,.09,.07,.24);foreach(var (f,a) in new[]{(700d,.17),(560,.22),(840,.26)})Note(f,f*1.8,a,.035,.06);break;
            case("star",MenuMoment.Open):Air(1200,9000,0,.19,.16);Note(196,392,0,.2,.2,Wave.Triangle);for(int i=0;i<4;i++){double f=new double[]{1568,2093,2637,3136}[i];Note(f,f,.045+i*.03,.42-i*.05,.05);}Note(98,98,.17,.3,.2);break;
            case("star",MenuMoment.Close):for(int i=0;i<3;i++){double f=new double[]{3136,2093,1568}[i];Note(f,f,i*.035,.16,.045);}Air(7000,1200,0,.13,.13);break;
            case("star",MenuMoment.Show):for(int i=0;i<2;i++){double f=new double[]{2093,3136}[i];Note(f,f,i*.05,.32,.055);}Note(196,330,0,.12,.12,Wave.Triangle);break;
            case("tiles",MenuMoment.Open):for(int i=0;i<13;i++){Air(3200+i*220,2400+i*200,i*.0145,.012,.26,3);Note(700+i*62,700+i*62,i*.0145,.022,.045,Wave.Triangle);}Note(1568,1568,.2,.22,.06);Note(110,80,.17,.12,.22);break;
            case("tiles",MenuMoment.Close):for(int i=0;i<8;i++){Air(5200-i*330,3000,i*.0145,.012,.22,3);Note(1400-i*90,1400-i*90,i*.0145,.02,.04,Wave.Triangle);}break;
            case("tiles",MenuMoment.Show):for(int i=0;i<8;i++){Air(3400+i*300,3000,i*.02,.012,.22,3);Note(800+i*80,800+i*80,i*.02,.02,.045,Wave.Triangle);}break;
            case("bolt",MenuMoment.Open):Air(7000,1500,0,.05,.5,.6);Air(2600,5200,.045,.11,.26,.7);Note(60,60,.04,.16,.13,Wave.Saw);Note(122,118,.04,.13,.07,Wave.Saw);Note(140,42,.14,.24,.5);foreach(double a in new[]{0,.05,.09})Air(6200,3800,.15+a,.018,.2,1);Note(1976,1976,.16,.2,.04);break;
            case("bolt",MenuMoment.Close):Note(120,48,0,.1,.12,Wave.Saw);Air(4200,900,0,.1,.18,.7);Air(1500,7000,.12,.05,.34,.6);break;
            case("bolt",MenuMoment.Show):Air(7000,1800,0,.05,.4,.6);Note(120,120,.05,.1,.1,Wave.Saw);Note(110,48,.05,.13,.34);break;
            default:return null;
        }
        return s.Mix(.8,0);
    }

    internal enum Wave{Sine,Triangle,Saw,Square}
    internal enum Filter{Low,High,Band}
    internal sealed record Sweep(Filter Kind,(double At,double Value)[] Hertz,double Q);

    /// <summary>Tones and filtered noise with curves over time, one echo for all and a limiter.</summary>
    internal sealed class Synth(double seconds,int seed)
    {
        const double Quiet=.0001;
        readonly int count=(int)(seconds*Rate);
        readonly float[] left=new float[(int)(seconds*Rate)],right=new float[(int)(seconds*Rate)],wet=new float[(int)(seconds*Rate)];
        readonly Random random=new(seed);

        /// <summary>Grows and falls by equal steps for the ear.</summary>
        internal Func<double,double> Env((double At,double Value)[] points)=>Curve(points,Quiet);
        static Func<double,double> Curve((double At,double Value)[] points,double from){
            int i=0;double t0=0,v0=from,t1=0,ratio=0;bool set=false;
            // Called with a time that only grows.
            return t=>{
                while(i<points.Length && t>=points[i].At){t0=points[i].At;v0=Math.Max(points[i].Value,Quiet);i++;set=false;}
                if(i==points.Length)return v0;
                if(!set){t1=points[i].At;ratio=Math.Log(Math.Max(points[i].Value,Quiet)/v0)/Math.Max(1e-6,t1-t0);set=true;}
                return v0*Math.Exp(ratio*(t-t0));
            };
        }
        static Func<double,double> Pitch((double At,double Value)[] points)=>points.Length==1?_=>points[0].Value:Curve(points,points[0].Value);
        static double Line((double At,double Value)[] points,double t){
            if(t<=points[0].At)return points[0].Value;
            for(int i=1;i<points.Length;i++)if(t<points[i].At)return points[i-1].Value+(points[i].Value-points[i-1].Value)*(t-points[i-1].At)/(points[i].At-points[i-1].At);
            return points[^1].Value;
        }
        internal void Tone(Wave wave,(double,double)[] hertz,Func<double,double> level,double from,double to,double cents=0,double echo=.6,Sweep? through=null,(double,double)[]? side=null){
            var pitch=Pitch(hertz);double bend=Math.Pow(2,cents/1200),phase=0;
            // A curve can serve several tones, so each reads its own copy of the values.
            var gain=Sampled(level);var filter=through==null?null:new Biquad(through);
            double step=0;
            for(int i=Math.Max(0,(int)(from*Rate)),n=Math.Min(count,(int)(to*Rate)),k=0;i<n;i++,k++){
                if((k&15)==0)step=pitch(i/(double)Rate)*bend/Rate;
                double v=wave switch{
                    Wave.Sine=>Math.Sin(phase*Math.Tau),
                    Wave.Triangle=>1-4*Math.Abs((phase+.25)%1-.5),
                    Wave.Saw=>2*((phase+.5)%1)-1-Smooth((phase+.5)%1,step),
                    _=>(phase<.5?1:-1)+Smooth(phase,step)-Smooth((phase+.5)%1,step)};
                phase+=step;if(phase>=1)phase-=1;
                if(filter!=null)v=filter.Next(v,i/(double)Rate);
                Put(i,v*gain[i],echo,side);
            }
        }
        // Rounds the corner of a jump, which would sound harsh.
        static double Smooth(double p,double step)=>p<step?2*(p/step)-(p/step)*(p/step)-1:p>1-step?((p-1)/step)*((p-1)/step)+2*((p-1)/step)+1:0;
        internal void Noise(Filter kind,(double,double)[] hertz,double q,Func<double,double> level,double from,double to,double echo=.6,(double,double)[]? side=null){
            var gain=Sampled(level);var filter=new Biquad(new(kind,hertz,q));
            for(int i=Math.Max(0,(int)(from*Rate)),n=Math.Min(count,(int)(to*Rate));i<n;i++)Put(i,filter.Next(random.NextDouble()*2-1,i/(double)Rate)*gain[i],echo,side);
        }
        readonly Dictionary<Func<double,double>,float[]> curves=new();
        float[] Sampled(Func<double,double> level){
            if(curves.TryGetValue(level,out var done))return done;
            var values=new float[count];
            // Worked out every 8th sample and joined with straight lines.
            double a=level(0);
            for(int i=0;i<count;i+=8){double b=level((i+8)/(double)Rate);for(int k=0;k<8 && i+k<count;k++)values[i+k]=(float)(a+(b-a)*k/8);a=b;}
            return curves[level]=values;
        }
        void Put(int i,double v,double echo,(double,double)[]? side){
            double l=v,r=v;
            if(side!=null){double p=(Line(side,i/(double)Rate)+1)*Math.PI/4;l*=Math.Cos(p)*1.414;r*=Math.Sin(p)*1.414;}
            left[i]+=(float)l;right[i]+=(float)r;wet[i]+=(float)(v*echo);
        }
        /// <param name="echo">How loud the room is. 0 leaves it out.</param>
        internal short[] Mix(double volume,double echo){
            if(echo>0)Room(echo);
            var pcm=new short[count*2];double held=0,down=Math.Exp(-1/(.25*Rate)),up=Math.Exp(-1/(.012*Rate));
            for(int i=0;i<count;i++){
                double l=left[i]*volume,r=right[i]*volume,peak=Math.Max(Math.Abs(l),Math.Abs(r));
                held=peak>held?peak+(held-peak)*up:peak+(held-peak)*down;
                // Above a third of full, loud parts are pressed together.
                double g=held>.33?Math.Pow(held/.33,-.6):1;
                pcm[2*i]=Whole(l*g);pcm[2*i+1]=Whole(r*g);
            }
            int fade=Math.Min(count,Rate/50);
            for(int i=0;i<fade;i++){double g=i/(double)fade;pcm[2*(count-1-i)]=(short)(pcm[2*(count-1-i)]*g);pcm[2*(count-1-i)+1]=(short)(pcm[2*(count-1-i)+1]*g);}
            return pcm;
        }
        static short Whole(double v)=>(short)(Math.Tanh(v*1.1)*.9*32000);
        // A long bright room: noise that dies away, laid over the sound in one step.
        void Room(double echo){
            int tail=(int)(3.2*Rate),size=1;while(size<count+tail)size<<=1;
            var room=new Complex[size];var sound=new Complex[size];double y0=0,y1=0,power=0;
            for(int i=0;i<tail;i++){
                double u=i/(double)tail,k=.75-.6*u,f=Math.Pow(1-u,3.2);
                y0+=(random.NextDouble()*2-1-y0)*k;y1+=(random.NextDouble()*2-1-y1)*k;
                room[i]=new(y0*f,y1*f);power+=(y0*y0+y1*y1)*f*f/2;
            }
            // The usual loudness for a room of any length.
            double level=echo*.00125/Math.Sqrt(power/tail)*44100/Rate;
            for(int i=0;i<count;i++)sound[i]=wet[i];
            Fourier(room,false);Fourier(sound,false);
            for(int i=0;i<size;i++)sound[i]*=room[i];
            Fourier(sound,true);
            for(int i=0;i<count;i++){left[i]+=(float)(sound[i].Real*level);right[i]+=(float)(sound[i].Imaginary*level);}
        }
        static void Fourier(Complex[] a,bool back){
            int n=a.Length;
            for(int i=1,j=0;i<n;i++){int bit=n>>1;for(;(j&bit)!=0;bit>>=1)j^=bit;j^=bit;if(i<j)(a[i],a[j])=(a[j],a[i]);}
            for(int len=2;len<=n;len<<=1){
                int half=len/2;var turns=new Complex[half];
                for(int k=0;k<half;k++){var (s,c)=Math.SinCos((back?1:-1)*Math.Tau*k/len);turns[k]=new(c,s);}
                for(int i=0;i<n;i+=len)for(int k=0;k<half;k++){var u=a[i+k];var v=a[i+k+half]*turns[k];a[i+k]=u+v;a[i+k+half]=u-v;}
            }
            if(back)for(int i=0;i<n;i++)a[i]/=n;
        }
        sealed class Biquad(Sweep sweep)
        {
            readonly Func<double,double> hertz=Pitch(sweep.Hertz);
            double b0,b1,b2,a1,a2,x1,x2,y1,y2;int n;
            internal double Next(double x,double t){
                if((n++&31)==0)Set(Math.Clamp(hertz(t),10,Rate*.45));
                double y=b0*x+b1*x1+b2*x2-a1*y1-a2*y2;
                x2=x1;x1=x;y2=y1;y1=y;return y;
            }
            void Set(double f){
                var (s,c)=Math.SinCos(Math.Tau*f/Rate);
                // For the low and high ones Q counts in decibels, for the band it is a plain number.
                double q=sweep.Kind==Filter.Band?sweep.Q:Math.Pow(10,sweep.Q/20),alpha=s/(2*q),a0=1+alpha;
                (b0,b1,b2)=sweep.Kind switch{Filter.Low=>((1-c)/2,1-c,(1-c)/2),Filter.High=>((1+c)/2,-(1+c),(1+c)/2),_=>(alpha,0,-alpha)};
                b0/=a0;b1/=a0;b2/=a0;a1=-2*c/a0;a2=(1-alpha)/a0;
            }
        }
    }
}
