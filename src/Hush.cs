using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// Hears "shhh" in the microphone while GODVIEW talks. It isn't a word, so no speech
// model finds it. It is a steady rush of air between about 2 and 6 kHz with next to
// nothing below, it starts from quiet, lasts about a third of a second or longer, and
// then it is over. The last part matters: a hiss from a TV, a fan or a shower can sound
// just the same, but it goes on. So the answer is known when the "shhh" ends.
// Hiss, breath, claps and the "s" and "sh" inside words each miss at least one of these.
internal sealed class HushEar{
    const int Size=512,Hop=256;                 // 32 ms of sound, every 16 ms.
    internal const int Shortest=19,Longest=156; // Steps of 16 ms: 0.3 to 2.5 seconds.
    const int Over=6;                           // About 0.1 second without it: it has ended.
    readonly float[] recent=new float[Size];
    readonly double[] re=new double[Size],im=new double[Size];
    static readonly double[] window=Make(i=>.5-.5*Math.Cos(2*Math.PI*i/(Size-1)),Size),
        cos=Make(i=>Math.Cos(2*Math.PI*i/Size),Size/2),sin=Make(i=>-Math.Sin(2*Math.PI*i/Size),Size/2);
    static double[] Make(Func<int,double> f,int n){var a=new double[n];for(int i=0;i<n;i++)a[i]=f(i);return a;}
    int filled;
    // How much of the rush there is when nobody makes one, and how loud the voices in the room were lately.
    double quietRush=-1,voices;
    int run,missed,bare;                        // Steps with the rush so far, since it was last there, and with little else.
    double sum,squares,mean,above;              // Its loudness in decibels, and how far it is above the highest sound.
    double lowBefore,lowDuring,lowAfter;
    bool wanted;

    static double Db(double power)=>10*Math.Log10(power+1e-14);
    // talking: something is being said aloud right now. Only a "shhh" that starts then counts.
    internal bool Push(ReadOnlySpan<float> sound,bool talking){
        bool heard=false;
        foreach(float v in sound){
            recent[filled++]=v;
            if(filled<Size)continue;
            heard|=Step(talking);
            Array.Copy(recent,Hop,recent,0,Size-Hop);filled=Size-Hop;
        }
        return heard;
    }
    bool Step(bool talking){
        for(int i=0;i<Size;i++){re[i]=recent[i]*window[i];im[i]=0;}
        Transform();
        // Loudness per step of 31 Hz, so that a wide band is not louder only because it is wide.
        double low=Band(5,34),rush=Band(64,176),top=Band(198,253);
        if(quietRush<0){quietRush=rush;voices=low;}
        // A TV or the leftover of GODVIEW's own voice may go on below it.
        bool shape=rush>=Loud && rush>=10*(low-voices) && rush>=2*low && rush>=.7*top;
        if(run==0){
            if(shape && rush>=10*quietRush){
                run=1;missed=0;sum=squares=above=bare=0;wanted=talking;lowBefore=voices;lowDuring=0;Count(rush,top,low);
            }else{
                quietRush+=(rush-quietRush)*(rush<quietRush?.3:.06);
                voices=Math.Max(low,voices*.96);
            }
            return false;
        }
        mean=sum/run;
        if(Db(rush)>=mean-9 && rush>=.7*top){
            above+=above/run*missed;run+=missed+1;sum+=mean*missed;squares+=mean*mean*missed;missed=0;Count(rush,top,low);lowDuring=Math.Max(lowDuring,low);
            if(run>Longest)Forget(rush,low); // It goes on, so it is the room.
            return false;
        }
        if(missed++==0)lowAfter=0;
        lowAfter=Math.Max(lowAfter,low);
        if(missed<Over)return false;
        double wave=Math.Sqrt(Math.Max(0,squares/run-mean*mean));
        // After it comes quiet, or the voice that was there before. A word goes on with its own vowel.
        bool over=Db(rush)<mean-9 && Db(lowAfter)<Math.Max(mean-3,Db(Math.Max(lowBefore,lowDuring))+6);
        bool heard=wanted && run>=Shortest && wave<=Uneven && above/run>=.8 && bare>=run*Often && over;
        if(over){run=missed=0;}else Forget(rush,low);
        return heard;
    }
    // Measured on recorded speech, rain, breath, claps and other household sounds.
    const double Loud=2e-9;    // Anything softer isn't meant for GODVIEW.
    const double Bare=10;      // The rush is this many times stronger than the lower sound,
    const double Often=.5;     // for at least half of the time. Its own voice can shine through in between.
    const double Uneven=5.5;   // Decibels. Claps and brushing go up and down more than this.
    void Count(double rush,double top,double low){if(rush>=Bare*low)bare++;double d=Db(rush);sum+=d;squares+=d*d;above+=d-Db(top);}
    void Forget(double rush,double low){run=missed=0;quietRush=rush;voices=low;}
    double Band(int from,int to){
        double all=0;for(int i=from;i<to;i++)all+=re[i]*re[i]+im[i]*im[i];
        return all/(to-from)/(Size*Size/8.0);
    }
    void Transform(){
        for(int i=1,j=0;i<Size;i++){
            int bit=Size>>1;for(;(j&bit)!=0;bit>>=1)j^=bit;j^=bit;
            if(i<j)(re[i],re[j])=(re[j],re[i]);
        }
        for(int n=2;n<=Size;n<<=1){
            int half=n/2,step=Size/n;
            for(int a=0;a<Size;a+=n)for(int k=0;k<half;k++){
                int p=a+k,q=p+half;double c=cos[k*step],s=sin[k*step];
                double x=re[q]*c-im[q]*s,y=re[q]*s+im[q]*c;
                re[q]=re[p]-x;im[q]=im[p]-y;re[p]+=x;im[p]+=y;
            }
        }
    }

    static readonly Regex loose=new(@"^(?:s*h+|s+|s+h+h*|sch+|ch+|hush|shush|she|c)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant),
        clear=new(@"^(?:s*sh+|shush|hush)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    // The speech models can write a "shhh" down as "sh" or "she". That is no request. Written
    // clearly while GODVIEW talks, such as "hush", it counts as one more way to ask for quiet.
    internal static bool Hushes(string words,bool justHushed){
        var said=Regex.Split(words,@"[^\p{L}\p{N}']+").Where(w=>w.Length>0).ToArray();
        return said.Length<=4 && (said.Length>0?said.All((justHushed?loose:clear).IsMatch):justHushed);
    }
}
