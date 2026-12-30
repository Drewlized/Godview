using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>Where the mouse rested in the last seconds, and what was under it then. In memory only, while the live mic is on.</summary>
internal sealed class PointTrail
{
    /// <summary>The mouse stayed about here. Spot is the middle of where it stayed, not where it left. In a list of files the next row is only 20 pixels away.</summary>
    internal sealed class Rest{
        internal long From,To;internal Point Spot;internal long X,Y;internal int Looks;internal Desktop.Pointing? Under;
        public override string ToString()=>$"{Spot.X},{Spot.Y} {From}-{To}";
    }
    internal const int Keeps=20_000;
    const int Look=100;    // A rest is this long at least.
    const int Slow=9;      // Pixels in that time. More is a move from one place to the next.
    const int Steady=10;   // Pixels around the middle. Further away is another place.
    readonly List<Rest> rests=[];
    readonly Queue<(long At,Point P)> path=new();
    readonly System.Threading.Lock gate=new();
    Rest? open;long lookedAt;

    static long Far(Point a,Point b)=>Math.Max(Math.Abs((long)a.X-b.X),Math.Abs((long)a.Y-b.Y));
    /// <summary>Called about 30 times a second. Windows is asked what is under the mouse only when it came to rest somewhere else.</summary>
    internal void Add(long now,Point p,Func<Desktop.Pointing?> under)
    {
        lock(gate){
            path.Enqueue((now,p));
            while(path.Count>1 && path.ElementAt(1).At<=now-Look)path.Dequeue();
            var (since,start)=path.Peek();
            if(now-since<Look*3/4)return;
            // A gap, for example after the PC slept, is neither a rest nor a move.
            if(now-since>Look*5){path.Clear();path.Enqueue((now,p));open=null;return;}
            if(Far(start,p)>Slow){open=null;return;}
            bool here=open!=null && Far(open.Spot,p)<=Steady;
            if(here && now-lookedAt<300){Stay(open!);return;}
            var found=under();lookedAt=now;
            if(here && open!.Under?.Window==found?.Window){open.Under=found;Stay(open);return;}
            rests.RemoveAll(r=>now-r.To>Keeps);
            rests.Add(open=new(){From=since,Under=found});Stay(open);
            void Stay(Rest r){r.To=now;r.X+=p.X;r.Y+=p.Y;r.Looks++;r.Spot=new((int)(r.X/r.Looks),(int)(r.Y/r.Looks));}
        }
    }
    internal Rest[] Since(long from){lock(gate)return [..rests.Where(r=>r.To>=from).Select(r=>new Rest{From=r.From,To=r.To,Spot=r.Spot,Under=r.Under})];}
    internal void Clear(){lock(gate){rests.Clear();path.Clear();open=null;}}
}

/// <summary>One spoken word and when it was said, in TickCount64 milliseconds. Loose is how far off that can be.</summary>
internal sealed record WordTime(string Word,long From,long To,int Loose);

/// <summary>Which places were pointed at with "this" and "there". Pure code.</summary>
internal static class PointedWords
{
    internal const int Known=150;     // Word times from the speech model.
    internal const int Guessed=330;   // Word times worked out from the sound.
    const int Late=650;               // The mouse often arrives after the word "there".

    /// <summary>What was asked. This is empty for "it" and for an app by its name.</summary>
    /// <param name="Object">window, file, or "" when the words don't tell</param>
    internal sealed record Move(string This,string There,string Object,string App,bool Copy=false);
    const string Verb="(?:move|put|drag|send|bring|take|throw|shift|place|drop|stick|slide|push|pull|carry|get|toss|copy)";
    const string Thing="(?:window|app|program|browser|page|one|thing|file|folder|picture|photo|image|icon|document|pdf|video|song|screenshot)";
    const string Spot="(?:(?:over|right|up|down|out|back|just|all the way) )*(?<there>there|here)|(?:over )?(?:to|on|onto|into|in|inside|at) (?:the )?(?<there>this|that) (?:screen|monitor|display|side|spot|place|corner|one|window|folder|area|space)|(?:over )?to (?<there>there|here)|over (?<there>there|here)";
    static readonly Regex Said=new("^(?:"+Verb+" (?:(?<this>this|that)(?: (?<kind>"+Thing+"))?|(?<this>the) (?<kind>"+Thing+")|(?<it>it)|(?<app>[a-z0-9][a-z0-9 +.]{1,30}?)) (?:"+Spot+")|(?<this>this|that)(?: (?<kind>"+Thing+"))? (?:goes|belongs|should go|has to go|needs to go) (?:"+Spot+"))$",RegexOptions.CultureInvariant);

    static string Plain(string s)=>Regex.Replace(Regex.Replace(s.ToLowerInvariant().Replace("’","").Replace("'",""),@"[^\p{L}\p{N}+.]+"," "),@"\.(?= |$)","").Trim();
    internal static Move? Read(string words)
    {
        if(words.Length>120 || words.IndexOfAny(['"','“','”'])>=0)return null;
        string s=Plain(words);
        s=Regex.Replace(s,"^(?:(?:okay|ok|so|now|then|and|um+|uh+|please|just|well|alright|hey|can you|could you|would you|will you|go ahead and|i want you to|id like you to|lets|i want to|i want|i need) )+","");
        s=Regex.Replace(s,"(?: (?:please|for me|now|right now|instead|thanks|thank you|okay|too|as well|will you|would you))+$","");
        // "I want this over there" has no verb left.
        if(Regex.IsMatch(s,"^(?:this|that)(?: "+Thing+")? (?:over|right|up|down)? ?(?:there|here)$") && Regex.IsMatch(Plain(words),"\\b(?:i want|i need|lets)\\b"))s="move "+s;
        var m=Said.Match(s);
        if(!m.Success)return null;
        string app=m.Groups["app"].Value,kind=m.Groups["kind"].Value;
        if(Regex.IsMatch(app,@"\b(?:this|that|it|me|us|him|her|them|all|everything|both|these|those|out|cursor|mouse|pointer|text|my|a|an|some|money|link|email|message)\b"))return null;
        if(app.StartsWith("the "))app=app[4..];
        return new(m.Groups["this"].Value,m.Groups["there"].Value,kind is "window" or "app" or "program" or "browser" or "page"?"window":kind is "" or "one" or "thing"?"":"file",
            m.Groups["it"].Success?"it":app,s.StartsWith("copy "));
    }

    /// <summary>The parts of the sound with a voice in them, as milliseconds from its start.</summary>
    internal static (int From,int To)[] Voiced(ReadOnlySpan<float> samples)
    {
        const int step=320; // 20 ms
        int n=samples.Length/step;if(n<5)return [];
        var loud=new double[n];
        for(int i=0;i<n;i++){double sum=0;foreach(float x in samples.Slice(i*step,step))sum+=x*x;loud[i]=Math.Sqrt(sum/step);}
        var sorted=loud.Order().ToArray();
        double quiet=sorted[n/10],top=sorted[(int)(n*.92)],line=Math.Max(quiet*2.5,top*.09);
        if(top<quiet*3)return [(0,n*20)];
        var parts=new List<(int From,int To)>();
        for(int i=0;i<n;i++){
            if(loud[i]<line)continue;
            // Closed lips inside a word are not a pause.
            if(parts.Count>0 && i*20-parts[^1].To<=130)parts[^1]=(parts[^1].From,i*20+20);
            else parts.Add((i*20,i*20+20));
        }
        // A click or a breath.
        if(parts.Count>1)parts.RemoveAll(p=>p.To-p.From<=60);
        return [..parts];
    }
    static double Length(string word)
    {
        int vowels=Regex.Matches(word,"[aeiouy]+",RegexOptions.IgnoreCase).Count;
        if(word.Length>3 && word.EndsWith('e') && vowels>1)vowels--;
        return 1+Math.Max(1,vowels)*1.6+word.Length*.25;
    }
    /// <summary>Spreads the words over the voiced parts by how long they take to say. With clear sound the middle error is about 0.1 s.</summary>
    internal static WordTime[] Guess(string text,(int From,int To)[] voiced,long start)
    {
        string[] words=[..Plain(text).Split(' ',StringSplitOptions.RemoveEmptyEntries)];
        if(words.Length==0 || voiced.Length==0)return [];
        var weight=words.Select(Length).ToArray();
        // The last word before a pause is drawn out.
        weight[^1]*=1.35;
        // A real pause lies between two words, never inside one.
        var parts=new List<(int From,int To,int Voice)>();
        foreach(var (from,to) in voiced)
            if(parts.Count>0 && from-parts[^1].To<190)parts[^1]=(parts[^1].From,to,parts[^1].Voice+to-from);else parts.Add((from,to,to-from));
        while(parts.Count>words.Length){int least=parts.IndexOf(parts.MinBy(p=>p.Voice));parts.RemoveAt(least);}
        int n=words.Length,m=parts.Count;double rate=weight.Sum()/parts.Sum(p=>p.Voice);
        // Which words belong to which part: the way that keeps the pace most even.
        var cost=new double[m+1,n+1];var cut=new int[m+1,n+1];
        for(int k=0;k<=m;k++)for(int i=0;i<=n;i++)cost[k,i]=k+i==0?0:double.MaxValue;
        for(int k=1;k<=m;k++)for(int i=k;i<=n-(m-k);i++)for(int j=k-1;j<i;j++){
            if(cost[k-1,j]==double.MaxValue)continue;
            double pace=Math.Log(weight[j..i].Sum()/(parts[k-1].Voice*rate)),c=cost[k-1,j]+pace*pace*(weight[j..i].Sum()+parts[k-1].Voice*rate);
            if(c<cost[k,i]){cost[k,i]=c;cut[k,i]=j;}
        }
        var times=new WordTime[n];
        for(int k=m,end=n;k>0;k--){
            int first=cut[k,end];double all=weight[first..end].Sum(),done=0;var part=parts[k-1];
            for(int i=first;i<end;i++){
                long from=start+part.From+(long)((part.To-part.From)*done/all);done+=weight[i];
                times[i]=new(words[i],from,start+part.From+(long)((part.To-part.From)*done/all),Guessed);
            }
            end=first;
        }
        return times;
    }

    /// <summary>The last "there" of the sentence and the last "this" before it, so "move that, no, this over there" is right.</summary>
    internal static (WordTime? This,WordTime There)? Find(IReadOnlyList<WordTime> words,Move move)
    {
        static string W(WordTime w)=>Plain(w.Word);
        int b=-1;for(int i=words.Count-1;i>=0;i--)if(W(words[i])==move.There){b=i;break;}
        if(b<0)return null;
        if(move.This=="")return (null,words[b]);
        for(int i=b-1;i>=0;i--)if(W(words[i])==move.This)return (words[i],words[b]);
        return null;
    }

    /// <param name="Sure">False when another place fits nearly as well, so the person is asked.</param>
    /// <param name="Exact">Also true for something small, such as one row in a list of files.</param>
    internal sealed record Places(PointTrail.Rest? This,PointTrail.Rest? There,bool Sure,bool Exact=false);
    internal const int NextRow=15;    // A row in a list of files is about 20 pixels high.
    internal const int Near=40;       // Closer than this is no new place for a window, and worth a question for a file.
    internal static bool Apart(PointTrail.Rest a,PointTrail.Rest b,int pixels)=>Math.Max(Math.Abs(a.Spot.X-b.Spot.X),Math.Abs(a.Spot.Y-b.Spot.Y))>pixels;
    static double Fit(PointTrail.Rest r,long from,long to,int before,int after)
    {
        double core=Math.Min(r.To,to)-Math.Max(r.From,from);
        double wide=Math.Min(r.To,to+after)-Math.Max(r.From,from-before);
        if(wide<=0)return 0;
        double away=core>0?0:Math.Max(r.From-to,from-r.To);
        // Being there while the word was said counts most, being near it in time a little.
        return Math.Max(0,core)/Math.Max(1,to-from)+.55*Math.Max(0,1-away/(away>0 && r.From>to?after:before))+.15*Math.Min(1,wide/400);
    }
    /// <param name="now">When the places are looked up. A rest that goes on until then is still open.</param>
    internal static Places Match(PointTrail.Rest[] rests,WordTime? @this,WordTime there,long phrase,long now)
    {
        // The mouse often leaves the first place while "this" is said, and gets to the second just after "there".
        var seen=rests.Where(r=>r.To>=phrase-400 && r.From<=now).ToList();
        for(int i=seen.Count-1;i>0;i--)if(!Apart(seen[i],seen[i-1],NextRow) && seen[i].Under?.Window==seen[i-1].Under?.Window){
            var stay=seen[i].To-seen[i].From>seen[i-1].To-seen[i-1].From?seen[i]:seen[i-1];
            seen[i-1]=new(){From=seen[i-1].From,To=seen[i].To,Spot=stay.Spot,Under=stay.Under};seen.RemoveAt(i);
        }
        if(seen.Count==0)return new(null,null,false);
        double[] a=@this==null?[]:[..seen.Select(r=>Fit(r,@this.From,@this.To,@this.Loose+150,@this.Loose))];
        double[] b=[..seen.Select(r=>Fit(r,there.From,there.To,there.Loose,there.Loose+Late))];
        if(@this==null){
            int at=Array.IndexOf(b,b.Max());
            if(b[at]<=0)return new(null,null,false);
            return new(null,seen[at],!b.Where((x,i)=>i!=at && x>b[at]*.7 && Apart(seen[i],seen[at],250)).Any());
        }
        // Both together: the second place comes after the first.
        double best=0,next=0,near=0;int one=-1,two=-1;
        for(int i=0;i<seen.Count;i++)for(int k=i+1;k<seen.Count;k++){
            if(a[i]<=0 || b[k]<=0 || !Apart(seen[i],seen[k],NextRow))continue;
            if(a[i]+b[k]>best){best=a[i]+b[k];one=i;two=k;}
        }
        if(one<0){
            int only=Array.IndexOf(a,a.Max());
            return new(a[only]>0?seen[only]:null,null,false);
        }
        for(int i=0;i<seen.Count;i++)for(int k=i+1;k<seen.Count;k++){
            if((i,k)==(one,two) || a[i]<=0 || b[k]<=0 || !Apart(seen[i],seen[k],NextRow))continue;
            if(Apart(seen[i],seen[one],12) || Apart(seen[k],seen[two],12))near=Math.Max(near,a[i]+b[k]);
            // The same window and nearly the same goal is no other answer.
            if((i==one || seen[i].Under?.Window==seen[one].Under?.Window && seen[i].Under!=null) && !Apart(seen[k],seen[two],250))continue;
            next=Math.Max(next,a[i]+b[k]);
        }
        // Another stop close to "there": the person was still on the way, or already moved on.
        bool stops=b.Where((x,k)=>k>one && k!=two && Apart(seen[k],seen[two],250) && x>.2).Any();
        // It got there long after the word, so it may belong to something else.
        bool late=seen[two].From>there.To+there.Loose/2+440;
        bool sure=next<best*.78 && best>.9 && !stops && !late;
        return new(seen[one],seen[two],sure,sure && near<best*.78);
    }
}
