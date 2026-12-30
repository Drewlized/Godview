using System;
using System.Numerics;

namespace DrewOrbit;

// Search consecutive offsets in SIMD lanes. Ambiguous results use the exact scan.
internal static class WideCorrelation{
    internal static int? Find(float[] mic,float[] reference,float[] energy,float power,int begin,int end,float threshold){
        int lanes=Vector<float>.Count;
        if(!Vector.IsHardwareAccelerated || !float.IsFinite(power) || power<=0 || !float.IsFinite(threshold) ||
           end-begin<4096 || mic.Length<160 || mic.Length>1024 ||
           begin<0 || end>reference.Length-mic.Length || energy.Length<=reference.Length)return null;
        double floor=power*threshold*threshold, best=0, second=0;
        int selected=-1,j=begin;
        Span<float> scores=stackalloc float[lanes];
        void Consider(int offset,float corr){
            float norm=energy[offset+mic.Length]-energy[offset];
            if(norm<.000005f*mic.Length)return;
            double score=(double)corr*corr/norm;
            if(score>best){second=best;best=score;selected=offset;}
            else if(score>second)second=score;
        }
        for(;j<=end-lanes+1;j+=lanes){
            var a=Vector<float>.Zero;var b=a;var c=a;var d=a;
            int i=0;
            for(;i<=mic.Length-4;i+=4){
                a+=new Vector<float>(reference,j+i)*new Vector<float>(mic[i]);
                b+=new Vector<float>(reference,j+i+1)*new Vector<float>(mic[i+1]);
                c+=new Vector<float>(reference,j+i+2)*new Vector<float>(mic[i+2]);
                d+=new Vector<float>(reference,j+i+3)*new Vector<float>(mic[i+3]);
            }
            for(;i<mic.Length;i++)a+=new Vector<float>(reference,j+i)*new Vector<float>(mic[i]);
            (a+b+c+d).CopyTo(scores);
            for(int lane=0;lane<lanes;lane++)Consider(j+lane,scores[lane]);
        }
        for(;j<=end;j++){
            float corr=0;
            for(int i=0;i<mic.Length;i++)corr+=mic[i]*reference[j+i];
            Consider(j,corr);
        }
        // Accumulation order differs from the exact scan. Leave close decisions
        // to that scan, including candidates near the acceptance threshold.
        double margin=Math.Max(1e-12,power*.001);
        if(!double.IsFinite(best) || Math.Abs(best-floor)<=margin)return null;
        if(best<floor)return -1;
        return best-second<=margin?null:selected;
    }
}
