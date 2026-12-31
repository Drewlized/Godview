// One person alone in a quiet room. Nobody talks behind them, so the near-voice rule must change nothing:
// it must never say "somebody else is talking", never count the person's softer words as quiet,
// and never cut the end off their sentence.
//
// Without a folder it uses a made-up sentence with the loudness of ordinary speech: loud and soft parts
// in every word, and the last words softer than the first. With a folder of 16 kHz recordings it uses those.
using DrewOrbit;

static class Program{
    const int Block=512;
    static int failed;
    static void Check(bool ok,string what){Console.WriteLine((ok?"pass  ":"FAIL  ")+what);if(!ok)failed++;}

    // What Streaming.Feed does with each block: the same floor, the same test for sound, the same early end.
    sealed record Heard(bool Behind,int FirstBehindMs,int CutAtMs,int SpeechEndMs,int KeptMs,int LostMs);
    static Heard Listen(float[] sound,float usual){
        var near=new NearVoice{Usual=()=>usual};
        double floor=.00055;int quiet=0,voiced=0,firstBehind=-1,cut=-1,start=-1;
        var rmsAll=new double[sound.Length/Block];
        for(int b=0;b<rmsAll.Length;b++){double s=0;for(int j=b*Block;j<(b+1)*Block;j++)s+=sound[j]*sound[j];rmsAll[b]=Math.Sqrt(s/Block);}
        double loudest=rmsAll.OrderDescending().ElementAt(5);
        int end=Array.FindLastIndex(rmsAll,r=>r>=loudest*.1);
        for(int b=0;b<rmsAll.Length;b++){
            var block=new float[Block];Array.Copy(sound,b*Block,block,0,Block);
            double rms=rmsAll[b];
            floor=Math.Clamp(floor+(rms-floor)*(rms<floor?.12:.0018),.0001,.008);
            bool mine=near.Hear(block,rms);
            if(mine && rms>Math.Max(.0015,floor*2.25)){voiced+=Block;quiet=0;if(start<0)start=b;}else quiet+=Block;
            if(near.Behind && firstBehind<0 && b<=end)firstBehind=b*32;
            // "Behind the person somebody talks on, so the live reader never hears the end."
            if(cut<0 && near.Behind && voiced>0 && quiet>=8000 && b<end-8)cut=b*32;
        }
        // The sentence as the careful reader gets it.
        int from=Math.Max(0,start-10)*Block,to=Math.Min(sound.Length,(end+12)*Block);
        var sentence=sound[from..to];var kept=near.Mine(sentence);
        return new(firstBehind>=0,firstBehind,cut,end*32,kept.Length/16,(sentence.Length-kept.Length)/16);
    }
    static float[] Room(int samples,Random random){var r=new float[samples];for(int i=0;i<r.Length;i++)r[i]=(float)((random.NextDouble()*2-1)*.0006);return r;}
    // Ordinary speech: four syllables a second, each with a soft start and end, a short pause after a few
    // words, and a voice that gets softer towards the end of the sentence.
    static float[] MadeUp(double seconds,double peak,double endLevel,Random random){
        int n=(int)(seconds*16000);var s=new float[n];double phase=0;
        double[] shape={.12,.35,.8,1,.9,.55,.25,.08};
        for(int i=0;i<n;i++){
            double t=i/16000.0,inSyllable=t*4%1;int syllable=(int)(t*4);
            double level=shape[(int)(inSyllable*shape.Length)]*(syllable%9==8?.02:1);
            double fall=1+(endLevel-1)*Math.Pow(t/seconds,2);
            phase+=2*Math.PI*(140+30*Math.Sin(t*3))/16000;
            s[i]=(float)(peak*1.414*fall*level*Math.Sin(phase)+(random.NextDouble()*2-1)*.0006);
        }
        return s;
    }
    static float[] Wave(string file){var raw=File.ReadAllBytes(file);var pcm=new float[(raw.Length-44)/2];for(int i=0;i<pcm.Length;i++)pcm[i]=BitConverter.ToInt16(raw,44+i*2)/32768f;return pcm;}

    static int Main(string[] args){
        var random=new Random(7);
        if(args.Length==0){
            foreach(var (name,seconds,endLevel) in new[]{("a 3 second request",3.0,1.0),("a 7 second request",7.0,1.0),("a 7 second request that gets softer",7.0,.4),("12 seconds of dictation that gets softer",12.0,.4)}){
                var sound=Room(48000,random).Concat(MadeUp(seconds,.05,endLevel,random)).Concat(Room(24000,random)).ToArray();
                foreach(float usual in new[]{0f,.05f}){
                    var h=Listen(sound,usual);string who=usual>0?", loudness known":", first sentence";
                    Check(!h.Behind,$"{name}{who}: nobody is taken to talk behind the person"+(h.Behind?$" (said so after {h.FirstBehindMs-3000} ms of talking)":""));
                    Check(h.CutAtMs<0,$"{name}{who}: the sentence isn't ended while the person talks"+(h.CutAtMs>=0?$" (ended {h.SpeechEndMs-h.CutAtMs} ms before the last word)":""));
                    Check(h.LostMs<=64,$"{name}{who}: the careful reader gets the whole sentence"+(h.LostMs>64?$" ({h.LostMs} ms missing)":""));
                }
            }
        }else{
            int count=0,behind=0,cut=0,lost=0;
            foreach(string file in Directory.GetFiles(args[0],"*.wav").Order()){
                string kind=Path.GetFileName(file);
                if(kind.StartsWith("music-behind") || kind.StartsWith("too-loud"))continue;
                var clip=Wave(file);if(clip.Length<16000)continue;
                var sound=Room(48000,random).Concat(clip).Concat(Room(24000,random)).ToArray();
                var h=Listen(sound,0);count++;
                if(h.Behind)behind++;if(h.CutAtMs>=0)cut++;if(h.LostMs>64)lost++;
                if(args.Length>1 && (h.Behind || h.CutAtMs>=0 || h.LostMs>64))Console.WriteLine($"      {kind}: behind={h.Behind} at {h.FirstBehindMs-3000} ms, cut {(h.CutAtMs<0?"no":(h.SpeechEndMs-h.CutAtMs)+" ms early")}, missing {h.LostMs} ms of {clip.Length/16} ms");
            }
            Console.WriteLine($"{count} recordings of one voice in a quiet room");
            Check(behind==0,$"nobody is taken to talk behind the person ({behind} of {count})");
            Check(cut==0,$"no sentence is ended while the person talks ({cut} of {count})");
            Check(lost==0,$"the careful reader gets every whole sentence ({lost} of {count})");
        }
        Console.WriteLine(failed==0?"All passed.":failed+" failed.");
        return failed==0?0:1;
    }
}
