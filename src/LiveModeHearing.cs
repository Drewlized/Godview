using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using SherpaOnnx;

namespace DrewOrbit;

/// <summary>Words from the PC's own sound. They are information. They never start, approve or change what GODVIEW may do.</summary>
/// <param name="Began">When the voice began, on the loop's clock.</param>
internal sealed record LiveWords(string Text,bool Final,long Began,long At);

/// <summary>Finds voices in the sound of one program and turns them into words, with the moment each voice began.</summary>
internal sealed class LiveHearing:IDisposable
{
    readonly OnlineRecognizer recognizer;
    readonly OnlineStream stream;
    readonly OnsetClock onset=new();
    string last="";
    internal LiveHearing(string folder){
        string File(string part)=>System.IO.Directory.GetFiles(folder,part+"*.onnx").OrderByDescending(f=>f.Contains("int8")).First();
        var config=new OnlineRecognizerConfig();
        config.ModelConfig.Transducer.Encoder=File("encoder");
        config.ModelConfig.Transducer.Decoder=File("decoder");
        config.ModelConfig.Transducer.Joiner=File("joiner");
        config.ModelConfig.Tokens=System.IO.Path.Combine(folder,"tokens.txt");
        config.ModelConfig.NumThreads=2;
        config.EnableEndpoint=1;
        config.Rule1MinTrailingSilence=1.6f;config.Rule2MinTrailingSilence=.5f;config.Rule3MinUtteranceLength=20;
        recognizer=new(config);stream=recognizer.CreateStream();
    }
    /// <summary>Takes the next sound. <paramref name="at"/> is when its last sample was played.</summary>
    internal IEnumerable<LiveWords> Push(float[] sound,long at){
        onset.Push(sound,at);
        stream.AcceptWaveform(16000,sound);
        var heard=new List<LiveWords>();
        while(recognizer.IsReady(stream)){
            recognizer.Decode(stream);
            string text=recognizer.GetResult(stream).Text.Trim().ToLowerInvariant();
            bool end=recognizer.IsEndpoint(stream);
            if(text!="" && (text!=last || end))heard.Add(new(text,end,onset.Began,at));
            last=text;
            if(end){recognizer.Reset(stream);last="";}
        }
        return heard;
    }
    public void Dispose(){stream.Dispose();recognizer.Dispose();}
}

/// <summary>When the current voice began. The words come a little later than the voice, so the loudness is what counts.</summary>
internal sealed class OnsetClock
{
    const int Slice=160; // 10 ms
    readonly List<(long At,double Loud)> recent=new();
    readonly float[] rest=new float[Slice];int filled;
    double floor=.0004;long lastLoud=long.MinValue/2;
    internal long Began {get;private set;}
    bool open;
    internal void Push(float[] sound,long at){
        for(int i=0;i<sound.Length;i++){
            rest[filled++]=sound[i];
            if(filled<Slice)continue;
            filled=0;double sum=0;foreach(var v in rest)sum+=v*v;
            Slice10(Math.Sqrt(sum/Slice),at-(sound.Length-1-i)/16);
        }
    }
    void Slice10(double loud,long at){
        floor=Math.Clamp(floor+(loud-floor)*(loud<floor?.2:.002),.0001,.02);
        bool voice=loud>Math.Max(.003,floor*3);
        if(voice){
            // A new voice needs a real pause before it, or it is the next word of the same one.
            if(!open && at-lastLoud>=250){Began=at-10;}
            open=true;lastLoud=at;
        }
        else if(at-lastLoud>=250)open=false;
    }
}

/// <summary>
/// Decides from a sentence whether someone gives this order to "me". A quote, a "don't", an order to somebody else and
/// a sentence that only contains the word are not orders. When in doubt it says no.
/// </summary>
internal static class SpokenOrder
{
    static readonly Dictionary<string,string> Kinds=new(){
        ["stop"]=@"stop|halt|cease|quit|pause|freeze|hold (?:it|on|up|off)|wait|enough|that s enough|that is enough|cut it out|cancel",
        ["go"]=@"go|start|begin|continue|carry on|keep going|resume|proceed",
    };
    const string Filler="please|now|okay|ok|hey|hi|alright|right|oh|no|wait|just|and|so|well|quick|quickly|immediately|you|can|could|would|will|must|should|need|to|have|everyone|everybody|all|actually|uh|um|yes|listen|sorry";
    static readonly Regex Refused=new(@"\b(?:don t|do not|dont|never|not|no need to|no reason to|without|won t|can t|cannot|didn t|doesn t|isn t|shouldn t|mustn t|instead of|rather than|before you|until (?:i|we|you|they|he|she)|unless|if|when|whenever|why did|did)\b");
    static readonly Regex Reported=new(@"\b(?:said|says|say|saying|told|tells|tell|telling|asked|asks|asking|called|calls|yell(?:s|ed|ing)?|shout(?:s|ed|ing)?|scream(?:s|ed|ing)?|wrote|writes|written|reads|read|heard|hear|quote|quoted|word|words|sign|song|line|lyrics|title|titled|script|character|means|spells|spelled)\b");
    // What may follow the order without turning it into a remark about something else.
    const string After=@"(?:$|now\b|please\b|it\b|that\b|this\b|there\b|here\b|right\b|immediately\b|at once\b|for\b|everything\b|working\b|and\b|we\b|i\b|you\b|okay\b|ok\b|thanks\b|thank\b|stop\b|wait\b|halt\b|hold\b|enough\b|no\b|a (?:moment|minute|second|sec)\b|what you\b|the (?:job|work|machine|run)\b)";

    internal static string Plain(string words)=>Regex.Replace(Regex.Replace(words.ToLowerInvariant().Replace("’","'"),@"[^\p{L}\p{N}]+"," ").Trim(),@"\s+"," ");

    /// <param name="me">The name I go by, or empty when anyone who gives the order means me.</param>
    /// <param name="work">What I'm doing, such as "print", so that "stop printing" counts.</param>
    internal static bool IsFor(string sentence,string order,string me,string work=""){
        string text=Plain(sentence);
        if(!Kinds.TryGetValue(Plain(order),out var verbs))verbs=Regex.Escape(Plain(order));
        me=Plain(me);
        if(me!="")text=NameIn(text,me,Plain(order)=="stop");
        string stem=Plain(work).Split(' ')[0];stem=stem.Length>4?stem[..^1]:stem;
        foreach(Match hit in Regex.Matches(text,$@"\b(?:{verbs})\b")){
            string before=text[..hit.Index].Trim(),after=text[(hit.Index+hit.Length)..].Trim();
            if(Refused.IsMatch(before) || Reported.IsMatch(before))continue;
            bool named=me!="" && (Regex.IsMatch(before,@"\bmyname\b") || Regex.IsMatch(after,@"\bmyname\b"));
            // Everything before the order has to be my name or a filler. "Sam stop" and "the bus will stop" are not for me.
            string left=Regex.Replace(before,@"\b(?:myname|"+Filler+"|"+verbs+@")\b"," ").Trim();
            if(left!=""){
                // "Nova, the paper is wrong. Stop." My name opened the sentence, and the order stands at its end.
                if(!(named && Regex.IsMatch(before,@"^(?:(?:hey|okay|ok|hi)\s)?myname\b") && after=="" && !Regex.IsMatch(before,@"\b(?:the|a|an|to|will|would|can|could|may|might|must|should|and|or|of|at|every|each|next|last|bus|full|non)$")))continue;
            }
            if(!named && me!="" )continue;
            string tail=Regex.Replace(after,@"\bmyname\b"," ").Trim();
            if(!Regex.IsMatch(tail,"^"+After) && !(stem!="" && Regex.IsMatch(tail,$@"^(?:the )?{Regex.Escape(stem)}")))continue;
            // "Nova, stop? No, keep going." The last word counts.
            if(Regex.IsMatch(tail,@"\b(?:keep|continue|carry on|never mind|don t stop|do not stop|just kidding|not you|i meant|i mean)\b"))continue;
            return true;
        }
        return false;
    }
    // Speech recognition writes unusual names in its own way, such as "no va" or "nover".
    // Stopping once too often does no harm, so for "stop" a name may also begin with another sound, such as "zova".
    static string NameIn(string text,string me,bool loose){
        var words=text.Split(' ').ToList();
        for(int i=0;i<words.Count;i++){
            if(i+1<words.Count && me.Length>3 && words[i]+words[i+1]==me){words[i]="myname";words.RemoveAt(i+1);continue;}
            if(words[i]==me || me.Length>3 && Math.Abs(words[i].Length-me.Length)<=1 && (loose || words[i][0]==me[0]) && Distance(words[i],me)<=1)words[i]="myname";
        }
        return string.Join(' ',words);
    }
    internal static int Distance(string a,string b){
        var row=Enumerable.Range(0,b.Length+1).ToArray();
        for(int i=1;i<=a.Length;i++){
            int corner=row[0];row[0]=i;
            for(int j=1;j<=b.Length;j++){int next=Math.Min(Math.Min(row[j],row[j-1])+1,corner+(a[i-1]==b[j-1]?0:1));corner=row[j];row[j]=next;}
        }
        return row[^1];
    }
}

/// <summary>
/// Which one of several things seen in a row someone means: 0 is the one on screen when they began to speak, -1 the one
/// before it, 2 the second after it. If they change their mind, the last wish counts. Null when they name none.
/// </summary>
internal static class SpokenReference
{
    const string Count="one|two|three|four|five|1|2|3|4|5|a couple(?: of)?";
    const string Thing=@"(?: (?:pictures?|photos?|images?|slides?|ones?|cards?|frames?|steps?|items?|shots?|places?|spots?|more|further))?";
    static int Number(string word)=>word.StartsWith("a couple",StringComparison.Ordinal)?2:word switch{"one" or "1"=>1,"two" or "2"=>2,"three" or "3"=>3,"four" or "4"=>4,_=>5};
    static readonly (Regex Form,Func<Match,int> Offset)[] Forms=[
        (new($@"\b({Count}){Thing} (?:before|back|earlier|ago|previous|prior)(?: (?:that|this|it|the current)(?: one)?)?\b"),m=>-Number(m.Groups[1].Value)),
        (new($@"\b(?:go |going |step |jump |move )?back(?:wards?)?(?: by)? ({Count}){Thing}\b"),m=>-Number(m.Groups[1].Value)),
        (new($@"\b({Count}){Thing} (?:after|ahead|later|forwards?|on|onward|further|next)(?: (?:that|this|it|the current)(?: one)?)?\b"),m=>Number(m.Groups[1].Value)),
        (new($@"\b(?:(?:go |going |step |jump |move |skip )?(?:forwards?|ahead)(?: by)?|skip) ({Count}){Thing}\b"),m=>Number(m.Groups[1].Value)),
        (new(@"\b(?:the )?(?:(?:previous|preceding|prior|last|earlier)(?: (?:one|picture|photo|image|slide|card))?|(?:one |picture |photo |image )?(?:just |right )?before(?: (?:that|this|it))?(?: (?:one|picture|photo|image))?|(?:go |step )?back(?: one)?)\b"),_=>-1),
        (new(@"\b(?:the )?(?:(?:next|following|upcoming)(?: (?:one|picture|photo|image|slide|card))?|(?:one |picture |photo |image )?(?:just |right )?after(?: (?:that|this|it))?(?: (?:one|picture|photo|image))?|(?:one )?coming up)\b"),_=>1),
        (new(@"\b(?:(?:that|this|the current|the same)(?: (?:one|picture|photo|image|slide|card))?|the one (?:showing|on (?:the )?screen|you see)(?: now| right now)?|right (?:here|there|now))\b"),_=>0),
    ];
    internal static int? Find(string sentence){
        // "Back to pictures" is how speech recognition writes "back two pictures".
        string text=Regex.Replace(SpokenOrder.Plain(sentence),@"\b(?:to|too)(?= (?:pictures|photos|images|slides|cards|frames|ones|items|steps|back|ahead|before|after|later|earlier)\b)","two");
        var found=new List<(int At,int End,int Offset)>();
        foreach(var (form,offset) in Forms)
            foreach(Match m in form.Matches(text)){
                // "Two before that one" is one wish. An earlier form already took these words.
                if(found.Any(f=>m.Index<f.End && m.Index+m.Length>f.At))continue;
                string lead=text[..m.Index].TrimEnd();
                if(Regex.IsMatch(lead,@"\b(?:not|isn t|instead of|rather than|forget|never mind)$"))continue;
                found.Add((m.Index,m.Index+m.Length,offset(m)));
            }
        if(found.Count==0)return null;
        // "Go back two, keep that one": the last words only point at what was already named. After "no" or "actually" they
        // are a new wish.
        var last=found.OrderBy(f=>f.At).Aggregate((a,b)=>
            b.Offset!=0 || a.Offset==0 || Regex.IsMatch(text[a.End..b.At],@"\b(?:no|nope|now|wait|actually|sorry|instead|rather|mean|meant|make it|better|changed my mind|scratch that|correction)\b")?b:a);
        return last.Offset;
    }
}
