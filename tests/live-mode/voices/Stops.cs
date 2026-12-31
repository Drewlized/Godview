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
    static float[] Noise(int n,int seed){var r=new Random(seed);var x=new float[n];double low=0;for(int i=0;i<n;i++){low+=((r.NextDouble()-.5)*.012-low)*.3;x[i]=(float)low;}return x;}
    /// <summary>One recording in pieces of 32 ms, as the app hears it. Gives what the movement did and when.</summary>
    static string Play(OnlineRecognizer hear,float[] sound,string kind,int from,int to){
        using var s=hear.CreateStream();var quick=new QuickWord(hear);var join=new GlideWords(kind);string last="";
        bool moves=true,before=true,ended=false,did=false;double speed=1,at=-1;var log=new List<string>();double stood=0;
        void Told(string? told,int now,string way){
            if(told==null || ended)return;
            var g=GlideSteer.Read(told,true,kind);bool old=moves;
            if(g==null){moves=before;speed=1;}
            else if(g.Stop){ended=true;moves=false;}
            else{moves=g.Moves??before;if(g!=GlideSteer.Nothing && g.Moves!=false)did=true;speed=g.Speed;}
            log.Add($"{(now-to)/16}{way}:{told.ToLowerInvariant()}{(moves?"":"#")}");
            if(old && !moves)at=(now-to)/16.0;
        }
        const int Piece=512;int quiet=0;
        for(int i=0;i+Piece<=sound.Length;i+=Piece){
            var x=sound[i..(i+Piece)];int now=i+Piece;
            s.AcceptWaveform(16000,x);while(hear.IsReady(s))hear.Decode(s);
            string text=hear.GetResult(s).Text.Trim();
            foreach(string soon in quick.Push(x))Told(join.Take(soon,false,true),now,"q");
            if(text!="" && text!=last){last=text;Told(join.Take(text,false,false),now,"p");}
            if(hear.IsEndpoint(s)){if(last!=""){Told(join.Take(last,true,false),now,"f");before=moves;}last="";hear.Reset(s);}
            if(!moves)stood+=.032;
        }
        return $"{(ended?"stop":!moves?"pause":did?"other":"none")}\t{at:0}\t{stood:0.0}\t{string.Join(" | ",log.TakeLast(9))}";
    }
}
