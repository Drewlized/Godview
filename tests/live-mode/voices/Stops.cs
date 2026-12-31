using System.Diagnostics;
using DrewOrbit;
using SherpaOnnx;

/// <summary>Is "stop" ever missed? Many voices, loud and quiet, with music. And how often does other talk pause it?</summary>
static class Stops
{
    internal static readonly string[] Halt=["stop","stop it","please stop","okay stop","wait","hold on","enough","that's good"],Else=["faster","slower","a bit more","go back a little","keep going","zoom out"];
    static readonly int[] Voices=Enumerable.Range(0,28).Concat([28,30,31,33,34,35,36,37,38,42,43,44,45,47,49,50,52]).ToArray();
    static string Name(string words,int voice)=>$"{voice}_{words.Replace(' ','-').Replace("'","")}.f32";
    /// <summary>Speaks everything once and keeps it, one of several helpers beside each other.</summary>
    internal static void Make(OfflineTts tts,string folder,int part,int parts){
        int n=0;
        foreach(int voice in Voices)foreach(string words in Halt.Concat(Else)){
            if(n++%parts!=part)continue;
            string file=Path.Combine(folder,Name(words,voice));if(File.Exists(file))continue;
            var made=tts.Generate(words+".",1f,voice);var x=Resample(made.Samples,made.SampleRate);
            var b=new byte[x.Length*4];Buffer.BlockCopy(x,0,b,0,b.Length);File.WriteAllBytes(file,b);
        }
    }
    internal static float[] Resample(float[] x,int rate){
        var y=new float[(int)((long)x.Length*16000/rate)];
        for(int i=0;i<y.Length;i++){double p=(double)i*rate/16000;int k=(int)p;y[i]=k+1<x.Length?(float)(x[k]+(x[k+1]-x[k])*(p-k)):x[^1];}
        return y;
    }
    static float[] Read(string file){var b=File.ReadAllBytes(file);var x=new float[b.Length/4];Buffer.BlockCopy(b,0,x,0,b.Length);return x;}
    static float[] Wav(string file){
        var b=File.ReadAllBytes(file);int at=12,rate=16000,channels=1;
        while(at+8<b.Length){
            int size=BitConverter.ToInt32(b,at+4);string id=System.Text.Encoding.ASCII.GetString(b,at,4);
            if(id=="fmt "){channels=BitConverter.ToInt16(b,at+10);rate=BitConverter.ToInt32(b,at+12);}
            if(id=="data"){size=Math.Min(size,b.Length-at-8);var x=new float[size/2/channels];for(int i=0;i<x.Length;i++)x[i]=BitConverter.ToInt16(b,at+8+i*2*channels)/32768f;return Resample(x,rate);}
            at+=8+size+(size&1);
        }
        throw new Exception("No sound in "+file);
    }
    static double Loud(float[] x){
        // The loudness of the loud half, so that pauses don't count.
        var p=x.Chunk(320).Select(c=>c.Sum(v=>(double)v*v)/c.Length).Order().ToArray();return Math.Sqrt(p.Skip(p.Length/2).DefaultIfEmpty(0).Average());
    }
    /// <summary>Made-up music: chords, a bass, a melody and drums. Three kinds.</summary>
    static float[] Music(int length,int seed){
        var r=new Random(seed);int kind=seed%3;double beat=60.0/(kind==0?76:kind==1?120:98);double root=110*Math.Pow(2,r.Next(12)/12.0);
        var y=new double[length];int[][] chords=[[0,4,7],[9,12,16],[5,9,12],[7,11,14]];int[] scale=[0,2,4,7,9,12,14,16];
        void Tone(double at,double hz,double time,double loud,int parts,double soft){
            int a=(int)(at*16000),n=(int)(time*16000);
            for(int i=0;i<n && a+i<length;i++){if(a+i<0)continue;double t=i/16000.0,e=Math.Min(1,t/.01)*Math.Exp(-t*soft),v=0;for(int h=1;h<=parts;h++)v+=Math.Sin(2*Math.PI*hz*h*t)/h;y[a+i]+=v*e*loud;}
        }
        double start=-r.NextDouble()*4;
        for(int b=0;start+b*beat<length/16000.0;b++){
            double at=start+b*beat;var c=chords[b/4%4];
            if(b%4==0)foreach(int k in c)Tone(at,root*Math.Pow(2,k/12.0),beat*4,.12,kind==1?9:4,.25);
            Tone(at,root/2*Math.Pow(2,c[0]/12.0),beat,.25,5,2);
            for(int q=0;q<2;q++)if(r.NextDouble()<.7)Tone(at+q*beat/2,root*2*Math.Pow(2,scale[r.Next(8)]/12.0),beat*.7,.16,kind==2?8:3,3);
            if(kind!=0)for(int q=0;q<2;q++){
                int a=(int)((at+q*beat/2)*16000);bool snare=q==0 && b%2==1;
                for(int i=0;i<2400;i++)if(a+i>=0 && a+i<length)y[a+i]+=(r.NextDouble()*2-1)*Math.Exp(-i/(snare?500.0:120))*(snare?.35:.12);
                if(q==0 && b%2==0)for(int i=0;i<2400;i++)if(a+i>=0 && a+i<length)y[a+i]+=Math.Sin(2*Math.PI*(50*i/16000.0+3*(1-Math.Exp(-i/300.0))))*Math.Exp(-i/900.0)*.6;
            }
        }
        return y.Select(v=>(float)v).ToArray();
    }
    static readonly (string Name,double Level,double Over)[] Rooms=[("normal",.09,0),("quiet",.012,0),("very quiet",.006,0),("music 10 dB under",.09,10),("music 5 dB under",.09,5),("music as loud",.09,0.001)];
    internal static void Run(string stream,string folder,string which,int part,int parts,string? real){
        string One(string p)=>Directory.GetFiles(stream,p+"*.onnx").OrderByDescending(f=>f.Contains("int8")).First();
        var c=new OnlineRecognizerConfig();
        c.ModelConfig.Transducer.Encoder=One("encoder");c.ModelConfig.Transducer.Decoder=One("decoder");c.ModelConfig.Transducer.Joiner=One("joiner");c.ModelConfig.Tokens=Path.Combine(stream,"tokens.txt");
        c.ModelConfig.NumThreads=1;c.EnableEndpoint=1;c.Rule1MinTrailingSilence=2.2f;c.Rule2MinTrailingSilence=.43f;c.Rule3MinUtteranceLength=24;
        using var hear=new OnlineRecognizer(c);
        int n=0;
        if(which=="flow"){foreach(string file in Directory.GetFiles(folder,"*.wav").Order())if(n++%parts==part)Flow(hear,Wav(file),Path.GetFileNameWithoutExtension(file));return;}
        if(which is "words-learn" or "words-test"){Words(hear,folder,which[6..],part,parts,real);return;}
        if(real!=null){
            foreach(string file in Directory.GetFiles(real,"*.wav").Order()){
                if(n++%parts!=part)continue;var clip=Wav(file);double k=.09/Math.Max(1e-6,Loud(clip));
                var sound=Noise(clip.Length+24000,n);for(int i=0;i<clip.Length;i++)sound[i+8000]+=(float)(clip[i]*k);
                Console.WriteLine("TALK\t"+Path.GetFileNameWithoutExtension(file)+"\t"+Play(hear,sound,"scroll",0,clip.Length+8000));
            }
            for(int m=0;m<24;m++){if(n++%parts!=part)continue;var y=Music(16000*20,900+m);double k=.05/Loud(y);var sound=Noise(y.Length,m);for(int i=0;i<y.Length;i++)sound[i]+=(float)(y[i]*k);Console.WriteLine("MUSIC\t"+m+"\t"+Play(hear,sound,"scroll",0,y.Length));}
            return;
        }
        foreach(int voice in Voices.Where((_,i)=>which=="all" || i%2==(which=="learn"?0:1)))foreach(string words in Halt.Concat(Else).Where(w=>Environment.GetEnvironmentVariable("ONLY") is not {} only || only.Split(',').Contains(w)))foreach(var room in Rooms){
            if(n++%parts!=part)continue;
            var clip=Read(Path.Combine(folder,Name(words,voice)));double k=room.Level/Loud(clip);
            float top=clip.Max(Math.Abs)*.04f;int a=Array.FindIndex(clip,v=>Math.Abs(v)>top),b=Array.FindLastIndex(clip,v=>Math.Abs(v)>top);
            const int before=48000;var sound=Noise(before+clip.Length+32000,n);for(int i=0;i<clip.Length;i++)sound[before+i]+=(float)(clip[i]*k);
            if(room.Over!=0){var y=Music(sound.Length,n);double m=room.Level*Math.Pow(10,-room.Over/20)/Loud(y);for(int i=0;i<y.Length;i++)sound[i]+=(float)(y[i]*m);}
            Console.WriteLine($"SAID\t{room.Name}\t{words}\t{voice}\t"+Play(hear,sound,words=="zoom out"?"zoom":"scroll",before+a,before+b));
        }
    }
    /// <summary>
    /// Long recordings in which nobody says stop: talk, a video, music. Counts what the movement did by mistake. A pause that is still
    /// there after two seconds counts as one that needs "keep going", which is then given.
    /// </summary>
    static void Flow(OnlineRecognizer hear,float[] sound,string name){
        using var s=hear.CreateStream();using var second=new Second();var quick=new QuickWord(hear,Careful,second.Filter);var join=new GlideWords("scroll");string last="";
        bool moves=true,before=true;int since=0;var doubt=new DoubtfulPause();int alone=0;int lasting=0,blips=0,ends=0,changes=0;double speed=1,stood=0;string why="";var log=new List<string>();
        void Told(string? told,int now,string way,string heard){
            if(told==null)return;var g=GlideSteer.Read(told,true,"scroll");bool old=moves;
            if(g is {Maybe:true}){if(moves){moves=false;doubt.Starts(now/16);}}
            else doubt.Ends();
            if(g is {Maybe:true}){}
            else if(g==null){moves=before;if(speed!=1){speed=1;}}
            else if(g.Stop){ends++;log.Add($"{now/16000.0:0.0}{way} ENDS {heard.ToLowerInvariant()}");moves=before=true;join=new("scroll");hear.Reset(s);last="";return;}
            else{moves=g.Moves??before;if(g.Speed!=1 || g.Way!=0 || g.Nudge!=0){if(speed==1){changes++;log.Add($"{now/16000.0:0.0}{way} CHANGES {heard.ToLowerInvariant()}");}speed=2;}}
            if(old && !moves){since=now;why=way+" "+heard.ToLowerInvariant();}
            if(!old && moves){blips++;log.Add($"{since/16000.0:0.0} blip {(now-since)/16} ms {why}");}
        }
        for(int i=0;i+512<=sound.Length;i+=512){
            var x=sound[i..(i+512)];int now=i+512;
            s.AcceptWaveform(16000,x);while(hear.IsReady(s))hear.Decode(s);
            string text=hear.GetResult(s).Text.Trim();
            foreach(string soon in quick.Push(x))Told(join.Take(soon,false,true),now,"q",soon);
            if(second.Push(x))Told(join.Take(GlideWords.Unknown,false,true),now,"r","second");
            if(text!="" && text!=last){last=text;Told(join.Take(text,false,false),now,"p",text);}
            if(hear.IsEndpoint(s)){if(last!=""){quick.Ended(last);Told(join.Take(last,true,false),now,"f",last);before=moves;speed=1;}last="";hear.Reset(s);}
            if(doubt.Over(now/16)){moves=before=true;alone++;log.Add($"{since/16000.0:0.0} ALONE {why}");}
            if(!moves){stood+=.032;if(now-since>32000){lasting++;log.Add($"{since/16000.0:0.0} LASTS {why}");moves=before=true;join=new("scroll");}}
        }
        Console.WriteLine($"FLOW\t{name}\t{sound.Length/960000.0:0.00}\t{lasting}\t{ends}\t{blips}\t{changes}\t{stood:0.0}\t{alone} · {string.Join(" | ",log)}\t{Heard()}");
    }
    /// <summary>One-second recordings of real people who each say one word.</summary>
    static void Words(OnlineRecognizer hear,string folder,string which,int part,int parts,string? musicFolder){
        int n=0;var songs=musicFolder==null?[]:Directory.GetFiles(musicFolder,"music-*.wav").Order().Select(Wav).ToArray();
        foreach(string word in new[]{"stop","go","no","up","down","left","right","yes","on","off","_unknown_"}){
            int k=0;
            foreach(string file in Directory.GetFiles(Path.Combine(folder,word),"*.wav").Order()){
                k++;if(k%2!=(which=="learn"?0:1) || k/2>=(word=="stop"?200:20))continue;
                if(Environment.GetEnvironmentVariable("ONLY") is {} just && !just.Split(',').Contains(word))continue;
                foreach(string room in Environment.GetEnvironmentVariable("ROOMS") is {} rooms?rooms.Split(','):word=="stop"?new[]{"normal","quiet","music 5 dB under"}:new[]{"normal"}){
                    if(n++%parts!=part)continue;
                    var clip=Wav(file);double g=(room=="quiet"?.018:.09)/Math.Max(1e-5,Loud(clip));var sound=Noise(48000+clip.Length+32000,n);
                    for(int i=0;i<clip.Length;i++)sound[48000+i]+=(float)(clip[i]*g);
                    if(room.StartsWith("music")){var y=songs[n%songs.Length];int o=n*7919%(y.Length-sound.Length);double q=.0506/Math.Max(1e-5,Loud(y[o..(o+sound.Length)]));for(int i=0;i<sound.Length;i++)sound[i]+=(float)(y[o+i]*q);}
                    Console.WriteLine($"WORD\t{room}\t{word}\t{Path.GetFileNameWithoutExtension(file)}\t"+Play(hear,sound,"scroll",48000,48000+clip.Length));
                }
            }
        }
    }
    // The app's careful reader. Here it answers at once, so its own time has to be added.
    static readonly List<string> careful=new();static OfflineRecognizer? reader;static double took;static int reads;
    static Task<string> Careful(float[] sound){
        if(reader==null){
            var c=new OfflineRecognizerConfig();string at=Environment.GetEnvironmentVariable("CAREFUL")!;
            c.ModelConfig.Transducer.Encoder=at+"/encoder.int8.onnx";c.ModelConfig.Transducer.Decoder=at+"/decoder.int8.onnx";c.ModelConfig.Transducer.Joiner=at+"/joiner.int8.onnx";
            c.ModelConfig.Tokens=at+"/tokens.txt";c.ModelConfig.ModelType="nemo_transducer";c.ModelConfig.NumThreads=1;reader=new(c);
        }
        long t=Stopwatch.GetTimestamp();using var s=reader.CreateStream();s.AcceptWaveform(16000,sound);reader.Decode(s);
        took+=Stopwatch.GetElapsedTime(t).TotalMilliseconds;reads++;string text=s.Result.Text.Trim();careful.Add(text.ToLowerInvariant());return Task.FromResult(text);
    }
    /// <summary>The app's second listener for "stop", beside the quick one. Only with ROOM=1 and the Hush model in HUSH.</summary>
    sealed class Second:IDisposable
    {
        internal readonly Func<float[],float[]?>? Filter;
#if ROOM
        readonly NearVoice near=new(){Usual=()=>.09f};readonly RoomStop? room;int before;static MainVoice? voice;
        internal Second(){
            string? how=Environment.GetEnvironmentVariable("ROOM");
            if(how=="2"){voice??=new MainVoice(Environment.GetEnvironmentVariable("HUSH")!);voice.Reset();Filter=voice.Clean;return;}
            if(how!="1")return;
            bool there=false;RoomStop.Wanted=()=>true;
            room=new(()=>{var v=new MainVoice(Environment.GetEnvironmentVariable("HUSH")!);there=true;return v;},(x,_)=>Careful(x).Result);
            // The app loads it long before. Here the sound runs faster than the clock.
            room.Push(new float[512],0,true,.09);while(!Volatile.Read(ref there))Thread.Sleep(2);Thread.Sleep(20);room.Push(new float[512],0,true,.09);room.Forget();
        }
        internal bool Push(float[] x){
            if(room==null)return false;
            double rms=Math.Sqrt(x.Sum(v=>(double)v*v)/x.Length);near.Hear(x,rms);
            room.Push(x,rms,near.Behind,near.Voice);room.Reading.Wait();
            bool said=room.Heard!=before;before=room.Heard;return said;
        }
        public void Dispose()=>room?.Dispose();
#else
        internal bool Push(float[] x)=>false;
        public void Dispose(){}
#endif
    }
    static string Heard(){string all=string.Join(" / ",careful);careful.Clear();return all;}
    internal static void Cost(){if(reads>0)Console.WriteLine($"COST\t{reads}\t{took/reads:0}");}
    static float[] Noise(int n,int seed){var r=new Random(seed);var x=new float[n];double low=0;for(int i=0;i<n;i++){low+=((r.NextDouble()-.5)*.012-low)*.3;x[i]=(float)low;}return x;}
    /// <summary>One recording in pieces of 32 ms, as the app hears it. Gives what the movement did and when.</summary>
    static string Play(OnlineRecognizer hear,float[] sound,string kind,int from,int to){
        using var s=hear.CreateStream();using var second=new Second();var quick=new QuickWord(hear,Careful,second.Filter);var join=new GlideWords(kind);string last="";
        bool moves=true,before=true,ended=false,did=false;double speed=1,at=-1;var log=new List<string>();var raw=new List<string>();double stood=0;var doubt=new DoubtfulPause();bool went=false;
        void Told(string? told,int now,string way){
            if(told==null || ended)return;
            var g=GlideSteer.Read(told,true,kind);bool old=moves;
            if(g is {Maybe:true}){if(moves){moves=false;doubt.Starts(now/16);}}
            else doubt.Ends();
            if(g is {Maybe:true}){}
            else if(g==null){moves=before;speed=1;}
            else if(g.Stop){ended=true;moves=false;}
            else{moves=g.Moves??before;if(g!=GlideSteer.Nothing && g.Moves!=false)did=true;speed=g.Speed;}
            log.Add($"{(now-to)/16}{way}:{told.ToLowerInvariant()}{(moves?"":"#")}");if(!moves)went=false;
            if(old && !moves)at=(now-to)/16.0;
        }
        const int Piece=512;int quiet=0;
        for(int i=0;i+Piece<=sound.Length;i+=Piece){
            var x=sound[i..(i+Piece)];int now=i+Piece;
            s.AcceptWaveform(16000,x);while(hear.IsReady(s))hear.Decode(s);
            string text=hear.GetResult(s).Text.Trim();
            foreach(string soon in quick.Push(x)){raw.Add(soon.ToLowerInvariant());Told(join.Take(soon,false,true),now,"q");}
            if(second.Push(x)){raw.Add("(second)");Told(join.Take(GlideWords.Unknown,false,true),now,"r");}
            if(text!="" && text!=last){last=text;Told(join.Take(text,false,false),now,"p");}
            if(hear.IsEndpoint(s)){if(last!=""){quick.Ended(last);raw.Add("="+last.ToLowerInvariant());Told(join.Take(last,true,false),now,"f");before=moves;}last="";hear.Reset(s);}
            if(!ended && doubt.Over(now/16)){moves=before=true;went=true;log.Add($"{(now-to)/16} goes on");}
            if(!moves)stood+=.032;
            // What the music did before the word says nothing about the word.
            if(from>0 && now>=from && now<from+Piece && (ended || !moves)){moves=before=true;ended=false;join=new(kind);doubt=new();log.Add("(on again)");}
        }
        return $"{(ended?"stop":!moves?"pause":went?"went":did?"other":"none")}\t{at:0}\t{stood:0.0}\t{string.Join(" | ",log.TakeLast(9))}\t{string.Join(" / ",raw)}\t{Heard()}";
    }
}
