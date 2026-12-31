using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// Everything here is pure: the edit list, the words for it, and the numbers it turns into. VideoEditor.cs runs it.

/// <summary>A title on the finished video. At is seconds from its start, or -1 for its end.</summary>
internal sealed record EditTitle(string Text,double At=0,double For=2.5);

/// <summary>
/// The whole edit as a short list. The video is always made again from the original with it, so nothing gets worse from one
/// version to the next, and one line can change without the others.
/// </summary>
internal sealed record VideoEdit(string Source)
{
    internal string Look{get;init;}="plain";
    internal bool Cut{get;init;}
    internal double Quiet{get;init;}=.7;
    internal double Keep{get;init;}=.15;
    internal double Speed{get;init;}=1;
    internal EditTitle[] Titles{get;init;}=[];
    /// <summary>The look wants a title and nobody gave one yet. It is made from what is said.</summary>
    internal bool FindTitle{get;init;}
    internal bool Captions{get;init;}
    internal bool Zooms{get;init;}
    internal string Music{get;init;}="";
    /// <summary>How many decibels the music is under the voice.</summary>
    internal double Under{get;init;}=18;
}

/// <summary>What a look means for picture and music. Pace comes from CutStyles. Shot: the longest time without a change. Zoom: the closer shot.</summary>
internal sealed record EditLook(double Shot,double Zoom,double Glide,double Title,double TitleSize,double Under,double Fade)
{
    internal static EditLook Of(string id)=>id switch{
        "punchy"=>new(4,1.10,0,2.5,1,18,.6),
        "hype"=>new(2,1.20,0,2,1.25,14,.3),
        "calm"=>new(10,1,.05,4,.7,22,2),
        "lesson"=>new(8,1.12,0,4,.8,26,1),
        _=>new(4,1.10,0,3,1,18,1)};
}

internal enum EditDo{Cut,Shorter,Look,Title,Captions,Music,MusicLevel,Zooms}
/// <summary>One change. Loose: the words alone don't say that a video is meant.</summary>
internal sealed record EditWish(EditDo Do,bool On=true,string Text="",double Amount=0,double For=0,bool Loose=false);

internal static class EditList
{
    internal const double FastestSpeed=1.25;
    /// <summary>The next version of the list. Null when a wish changes nothing.</summary>
    internal static VideoEdit? With(VideoEdit now,IReadOnlyList<EditWish> wishes,string music="")
    {
        var e=now;
        foreach(var w in wishes)e=w.Do switch{
            EditDo.Cut=>w.On?e with{Cut=true}:e with{Cut=false},
            EditDo.Shorter=>e.Cut?e with{Quiet=Math.Max(.2,e.Quiet*.6),Keep=Math.Max(.04,e.Keep*.6)}:e with{Cut=true},
            EditDo.Look=>Dressed(e,w.Text),
            EditDo.Title when !w.On=>e with{Titles=[],FindTitle=false},
            EditDo.Title=>e with{FindTitle=false,Titles=[..e.Titles.Where(t=>t.At!=w.Amount),new(w.Text,w.Amount,w.For>0?w.For:EditLook.Of(e.Look).Title)]},
            EditDo.Captions=>e with{Captions=w.On},
            EditDo.Music=>e with{Music=w.On?music:""},
            EditDo.MusicLevel=>e with{Under=Math.Clamp(e.Under+w.Amount,0,40)},
            _=>e with{Zooms=w.On}};
        // Shorter can still be done by a little more speed, which only the finished length shows.
        return Same(e,now) && !wishes.Any(w=>w.Do==EditDo.Shorter)?null:e;
    }
    static VideoEdit Dressed(VideoEdit e,string id)
    {
        var pace=CutStyles.Find(id);var look=EditLook.Of(id);
        return e with{Look=id,Cut=true,Quiet=pace.Quiet,Keep=pace.Keep,Speed=1,Zooms=id!="lesson",Under=look.Under,FindTitle=e.Titles.Length==0 && id is "punchy" or "hype" or "calm"};
    }
    static bool Same(VideoEdit a,VideoEdit b)=>a.Titles.SequenceEqual(b.Titles) && (a with{Titles=b.Titles})==b;

    /// <summary>What is in it, for one line to the person.</summary>
    internal static string Says(VideoEdit e)
    {
        var all=new List<string>();
        if(e.Cut)all.Add("pauses cut");
        if(e.Speed>1)all.Add($"{Math.Round((e.Speed-1)*100)}% faster");
        if(e.Titles.Length>0)all.Add(e.Titles.Length==1?"a title":$"{e.Titles.Length} titles");
        if(e.Captions)all.Add("captions");
        if(e.Zooms)all.Add(e.Look=="calm"?"slow zooms":"zooms");
        if(e.Music!="")all.Add("music");
        return all.Count==0?"nothing changed":all.Count==1?all[0]:string.Join(", ",all.SkipLast(1))+" and "+all[^1];
    }
}

/// <summary>Reads wishes for a video edit, also several in one sentence. Null when any part of it is something else.</summary>
internal static class EditWords
{
    const RegexOptions Opt=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    const string Clip="(?:video|clip|edit|cut|footage|recording|movie|film)",This=$"(?:(?:the|this|that|my) (?:whole |entire )?{Clip})",It=$"(?:it|this|that|{This})";
    const string More="(?:(?:a (?:little bit|little|bit|lot)|much|way|even|some|more) )*";
    static readonly Regex Lead=new(@"^(?:(?:hey|ok|okay|so|um+|uh+|please|just|now|then|and|also|godview|orbit|can you|could you|would you|will you|i want you to|i need you to|i want to|i'd like you to|let's|go ahead and)[,\s]+)+",Opt);
    static readonly Regex Tail=new(@"(?:[,\s]+(?:please|for me|thanks|thank you|now|right now|automatically|too|as well|again))+$",Opt);
    static readonly Regex Title=new($"^(?:(?:add|put|make|give (?:it|{This})|insert) )(?:in )?(?:an? |the |another )?(?:(?:big|small|short|nice|bold|opening|intro|end|closing) )?(?:title|headline|heading)(?: card)?(?: (?:on|to|in|over) {It})?,? ?(?:that says|which says|that reads|saying|reading|with the words?|called|with the text|:) ?(?<t>.+?)(?:,? (?:for|in|during) the (?<first>first) (?<s>[a-z0-9.]+(?: [a-z]+){{0,3}}? ?(?:seconds?|secs?))|,? for (?<s>[a-z0-9.]+(?: [a-z]+)?? ?(?:seconds?|secs?)))?(?:,? at (?<at>the (?:end|start|beginning)|\\d{{1,2}}(?::[0-5]\\d){{1,2}}|[a-z0-9.]+(?: [a-z]+)?? ?(?:seconds?|secs?|minutes?)))?(?: (?:of|on|to|in|over) (?<v>{This}))?$",Opt);
    static readonly (Regex Say,Func<Match,EditWish> Make)[] all=new (string,Func<Match,EditWish>)[]{
        ($"(?:make|cut|get|trim|edit) {It} {More}(?:shorter|tighter)|(?:{More})?shorter|(?:make|cut|get) {It} down (?:a (?:bit|little)|some more|more)|cut (?:out )?(?:some )?more(?: (?:of|from) {It})?|tighten {It}(?: up)?|tighten up {It}",m=>new(EditDo.Shorter,Loose:!Named(m.Value))),
        ($"(?:add|put|make|create|give (?:it|{This})|burn|burn in)(?: in)? (?:some |the )?(?:captions?|subtitles?|subs)(?: (?:on|to|in|for|under|onto|into|over) {It})?|(?:caption|subtitle) {It}",_=>new(EditDo.Captions)),
        ($"(?:remove|delete|take (?:off|out|away)|get rid of|lose|drop) (?:the |all |all the )?(?:captions?|subtitles?|subs)(?: (?:from|of|on|in|off) {It})?",_=>new(EditDo.Captions,false,Loose:true)),
        ($"(?:remove|delete|take (?:off|out|away)|get rid of|lose|drop) (?:the |all |all the )?titles?(?: (?:from|of|on|in|off) {It})?",_=>new(EditDo.Title,false,Loose:true)),
        ($"(?:put|add|play|lay|use|set) (?:this |that |the |some |my )?(?:background )?(?:music|song|track|beat|tune|audio|mp3)(?: file)? (?:(?:under|underneath|below|beneath|behind|to|over|in|on|for|with) {It}|under|underneath|in the background(?: of {It})?|as (?:the )?background(?: music)?(?: (?:for|of|in) {It})?)|(?:add|put) (?:this |that |the |some |my )?background music",
            // "Play my song in the background" is usually a wish to hear it.
            m=>new(EditDo.Music,Loose:!Named(m.Value) && Regex.IsMatch(m.Value,"^play|^(?:put|lay|use|set) .*background",Opt))),
        ($"(?:remove|delete|take (?:off|out|away)|get rid of|lose|drop) (?:the )?(?:background )?(?:music|song|track|beat)(?: (?:from|of|under|in|off) {It})?",_=>new(EditDo.Music,false,Loose:true)),
        ($"(?:make|turn) (?:the )?(?:background )?(?:music|song|track|beat)(?: (?:in|under|of) {It})? {More}(?<w>quieter|louder|softer|down|up)|turn (?<w>down|up) the (?:background )?(?:music|song|track|beat) (?:in|under|of) {It}",m=>new(EditDo.MusicLevel,Amount:m.Groups["w"].Value.ToLowerInvariant() is "louder" or "up"?-5:5,Loose:true)),
        ($"(?:add|put|use|make)(?: in)? (?:some |a few )?(?:punch[- ]?ins?|zooms?|zoom cuts?|zoom[- ]ins?)(?: (?:on|to|in|into) {It})?",m=>new(EditDo.Zooms,Loose:!Named(m.Value))),
        ($"(?:remove|delete|take (?:off|out|away)|get rid of|lose|drop|stop) (?:the |all |all the )?(?:zooms?|zooming|zoom[- ]ins?|punch[- ]?ins?)(?: (?:from|of|on|in) {It})?",_=>new(EditDo.Zooms,false,Loose:true)),
        ($"(?:put|bring) (?:the |all the )?(?:pauses|silences) back(?: in)?",_=>new(EditDo.Cut,false,Loose:true)),
    }.Select(p=>(new Regex($"^(?:{p.Item1})$",Opt),p.Item2)).ToArray();
    static bool Named(string q)=>Regex.IsMatch(q,$@"\b{This}\b",Opt);

    internal static EditWish[]? Read(string request)
    {
        if(string.IsNullOrWhiteSpace(request) || request.Length>300 || request.Any(char.IsControl))return null;
        string q=Regex.Replace(request.Normalize().Replace('’','\'').Trim(),@"\s+"," ");
        if(q.EndsWith('?') && !Regex.IsMatch(q,@"^(?:\W*(?:hey|ok|okay|please|godview)\W+)*(?:can|could|would|will) you\b",Opt))return null;
        return Several(Lead.Replace(q.TrimEnd('.','!','?',' '),""),6) is {} found && found.Select(w=>w.Do).Distinct().Count()==found.Length?found:null;
    }
    static EditWish[]? Several(string q,int left)
    {
        if(One(q) is {} whole)return [whole];
        if(left==0)return null;
        // The first cut where both sides mean something. A half that means nothing makes the whole sentence somebody else's.
        foreach(Match m in Regex.Matches(q,@"(?:,|\.|;)? (?:and then|and also|and|then|with) |[,;.] ",Opt)){
            if(One(q[..m.Index]) is not {} first)continue;
            string rest=Lead.Replace(q[(m.Index+m.Length)..],"");
            if((Several(rest,left-1)??Several("add "+rest,left-1)) is {} more)return [first,..more];
        }
        return null;
    }
    static EditWish? One(string part)
    {
        string q=part.Trim(' ',',');
        if(Title.Match(q) is {Success:true} t && VideoWords.Words(t.Groups["t"].Value) is {} said && VideoJobs.PlainText(said)){
            double at=0,stay=0;
            if(t.Groups["s"].Success){if(VideoWords.Seconds(t.Groups["s"].Value.ToLowerInvariant()) is not double s || s is <.5 or >60)return null;stay=s;}
            if(t.Groups["at"].Success){
                string place=t.Groups["at"].Value.ToLowerInvariant();
                if(place=="the end")at=-1;else if(!place.StartsWith("the ",StringComparison.Ordinal)){if(VideoWords.Seconds(place) is not double a)return null;at=a;}
            }
            return new(EditDo.Title,Text:said,Amount:at,For:stay,Loose:!t.Groups["v"].Success && !Named(q[..t.Groups["t"].Index]));
        }
        q=Tail.Replace(q,"");
        if(CutWords.Read(q) is {} style && !Regex.IsMatch(q,"tight",Opt))return style.Id=="plain"?new(EditDo.Cut):new(EditDo.Look,Text:style.Id,Loose:!Named(q));
        foreach(var (say,make) in all)if(say.Match(q) is {Success:true} m)return make(m);
        return null;
    }
}

/// <summary>A piece of the original that stays, in frames, and how close it is shown. Glide: it moves slowly closer.</summary>
internal readonly record struct EditShot(int From,int To,double Zoom,double Glide){internal int Frames=>To-From;}
internal readonly record struct EditLine(double From,double To,string Text);

internal static class FilmPlan
{
    internal const int MostShots=1600;
    static string N(double v)=>v.ToString("0.######",CultureInfo.InvariantCulture);

    /// <summary>The parts that stay. Very many pauses: only the longest ones go, so the job stays possible.</summary>
    internal static List<(int From,int To)> Keeps(IReadOnlyList<(double From,double To)>? pauses,VideoEdit e,double seconds,double fps)
    {
        int end=Math.Max(1,(int)Math.Round(seconds*fps));
        if(!e.Cut || pauses==null)return [(0,end)];
        var cuts=CutPlan.Cuts([new(e.Source,0,seconds,0,seconds,true)],_=>pauses,CutStyles.Find("plain") with{Quiet=e.Quiet,Keep=e.Keep},fps);
        if(cuts.Count>MostShots/2)cuts=[..cuts.OrderByDescending(c=>c.Length).Take(MostShots/2).OrderBy(c=>c.From)];
        var keeps=new List<(int,int)>();int at=0;
        foreach(var c in cuts){if(c.From>at)keeps.Add((at,Math.Min(c.From,end)));at=Math.Max(at,c.To);}
        if(at<end)keeps.Add((at,end));
        return keeps;
    }
    /// <summary>
    /// Shots with a change of closeness at each cut. A long one is split where there is a short breath, or else after the
    /// look's longest time.
    /// </summary>
    internal static List<EditShot> Shots(IReadOnlyList<(int From,int To)> keeps,IReadOnlyList<(double From,double To)>? breaths,VideoEdit e,double fps)
    {
        if(!e.Zooms)return [..keeps.Select(k=>new EditShot(k.From,k.To,1,0))];
        var look=EditLook.Of(e.Look);var parts=new List<(int From,int To)>();
        double shot=Math.Max(look.Shot,keeps.Sum(k=>k.To-k.From)/fps/(MostShots/2));
        foreach(var (from,to) in keeps){
            int at=from;
            while((to-at)/fps>shot*1.5){
                double best=at/fps+shot;
                if(breaths!=null){
                    var near=breaths.Select(b=>(b.From+b.To)/2).Where(m=>m>at/fps+shot*.5 && m<at/fps+shot*1.4).ToArray();
                    if(near.Length>0)best=near.MinBy(m=>Math.Abs(m-best));
                }
                int cut=Math.Clamp((int)Math.Round(best*fps),at+1,to-1);
                parts.Add((at,cut));at=cut;
            }
            parts.Add((at,to));
        }
        // Two changes within half a second only flicker, so a very short shot keeps the closeness of the one before.
        var shots=new List<EditShot>();bool close=false;
        for(int i=0;i<parts.Count;i++){
            var (f,t)=parts[i];
            if(i>0 && (t-f)/fps>=.5)close=!close;
            shots.Add(new(f,t,look.Glide>0?1:close?look.Zoom:1,look.Glide>0 && (t-f)/fps>=2?look.Glide:0));
        }
        return shots;
    }
    internal static double Length(IEnumerable<(int From,int To)> keeps,double fps,double speed)=>keeps.Sum(k=>k.To-k.From)/fps/speed;

    /// <summary>Where a moment of the original is in the finished video. A moment that was cut lands on the cut.</summary>
    internal static double Moved(double at,IReadOnlyList<(int From,int To)> keeps,double fps,double speed)
    {
        double sum=0;
        foreach(var (f,t) in keeps){
            if(at<f/fps)break;
            sum+=Math.Min(at,t/fps)-f/fps;
            if(at<=t/fps)break;
        }
        return sum/speed;
    }

    static readonly HashSet<string> um=new(StringComparer.Ordinal){"um","umm","uh","uhh","uhm","er","erm","hmm","mm"};
    /// <summary>Short lines of what is said, at the times of the finished video. No line stays while the next one is there.</summary>
    internal static List<EditLine> Lines(IReadOnlyList<SpokenWord> words,IReadOnlyList<(int From,int To)> keeps,VideoEdit e,double fps,bool upright)
    {
        int most=upright?20:e.Look is "punchy" or "hype"?28:42;double all=Length(keeps,fps,e.Speed);
        var lines=new List<EditLine>();var now=new StringBuilder();double from=0,last=0;
        void Close(double next){
            if(now.Length==0)return;
            string text=now.ToString().TrimEnd(',',' ');
            double to=Math.Min(all,Math.Max(from+.3,Math.Min(next-.02,last+.9)));
            if(to>from+.05)lines.Add(new(from,to,text));
            now.Clear();
        }
        foreach(var w in words){
            if(um.Contains(w.Bare) || w.Text.Trim()=="")continue;
            double at=Moved(w.At,keeps,fps,e.Speed);
            if(now.Length>0 && (now.Length+1+w.Text.Length>most || at-last>.8 || ".?!".Contains(now[^1])))Close(at);
            if(now.Length==0)from=lines.Count>0?Math.Max(at,lines[^1].To):at;else now.Append(' ');
            now.Append(w.Text);last=at;
        }
        Close(double.MaxValue);
        return lines;
    }

    /// <summary>Titles and captions as one subtitle file that ffmpeg draws.</summary>
    internal static string Drawn(VideoEdit e,IEnumerable<EditLine> lines,int width,int height,double seconds,string font)
    {
        // Sizes follow the shorter side, so an upright video gets readable words too.
        double small=Math.Min(width,height*1.2);var look=EditLook.Of(e.Look);bool upright=height>width;
        int caption=(int)Math.Round(small/(upright?15:19)),side=width*6/100;
        var o=new StringBuilder();
        o.Append($"[Script Info]\nScriptType: v4.00+\nPlayResX: {width}\nPlayResY: {height}\nWrapStyle: 0\nScaledBorderAndShadow: yes\n\n[V4+ Styles]\nFormat: Name,Fontname,Fontsize,PrimaryColour,OutlineColour,BackColour,Bold,BorderStyle,Outline,Shadow,Alignment,MarginL,MarginR,MarginV,Encoding\n");
        o.Append($"Style: Caption,{font},{caption},&H00FFFFFF,&H00101010,&H80000000,-1,1,{N(Math.Max(1,caption/14d))},{N(caption/24d)},2,{side},{side},{height*(upright?20:7)/100},1\n");
        int most=(int)Math.Round(small/9.5*look.TitleSize);
        o.Append($"Style: Title,{font},{most},&H00FFFFFF,&H00101010,&H80000000,-1,1,{N(Math.Max(1,most/16d))},{N(most/28d)},8,{side},{side},{height*(upright?14:9)/100},1\n\n[Events]\nFormat: Layer,Start,End,Style,Text\n");
        foreach(var t in e.Titles){
            double stay=Math.Min(t.For,seconds),from=t.At<0?Math.Max(0,seconds-stay):Math.Min(t.At,Math.Max(0,seconds-stay));
            // A long word must still fit on one line.
            double fits=(width-2*side)/(Math.Max(1,t.Text.Split(' ').Max(w=>w.Length))*.62);
            string size=fits<most?$"\\fs{(int)Math.Max(12,fits)}":"";
            string move=e.Look switch{"calm"=>"\\fad(600,600)","punchy" or "hype"=>"\\fad(60,120)\\fscx80\\fscy80\\t(0,140,\\fscx100\\fscy100)",_=>"\\fad(200,200)"};
            o.Append($"Dialogue: 1,{Clock(from)},{Clock(from+stay)},Title,{{{move}{size}}}{Plain(t.Text)}\n");
        }
        foreach(var l in lines)o.Append($"Dialogue: 0,{Clock(l.From)},{Clock(l.To)},Caption,{Plain(l.Text)}\n");
        return o.ToString();
    }
    static string Clock(double s){long c=(long)Math.Round(s*100);return $"{c/360000}:{c/6000%60:00}:{c/100%60:00}.{c%100:00}";}
    // Braces and backslashes are orders in this format, so words never bring any.
    static string Plain(string s)=>s.Replace('{','(').Replace('}',')').Replace('\\','/').Replace('\n',' ').Replace('\r',' ').Trim();

    /// <summary>The recipe for ffmpeg. Input 0 is the video, input 1 the music. It goes into a file, so its length doesn't matter.</summary>
    internal static string Graph(VideoEdit e,IReadOnlyList<(int From,int To)> keeps,IReadOnlyList<EditShot> shots,int video,(int W,int H) from,(int W,int H) to,string rate,double fps,bool sound,bool hdr,bool drawn,double musicGain,double seconds)
    {
        var g=new StringBuilder();
        string start=$"[0:{video}]fps={rate}:start_time=0";
        if(hdr)start+=",zscale=t=linear:npl=100,format=gbrpf32le,zscale=p=bt709,tonemap=hable:desat=0,zscale=t=bt709:m=bt709:r=tv";
        start+=$",scale={to.W}:{to.H}:flags=bicubic,setsar=1,format=yuv420p";
        g.Append(start);
        if(shots.Count>1)g.Append($",split={shots.Count}"+string.Concat(shots.Select((_,i)=>$"[s{i}]"))+";\n");else g.Append("[s0];\n");
        for(int i=0;i<shots.Count;i++){
            var s=shots[i];
            g.Append($"[s{i}]trim=start_frame={s.From}:end_frame={s.To},setpts=PTS-STARTPTS");
            if(s.Zoom>1){
                int w=(int)Math.Round(to.W/s.Zoom/2)*2,h=(int)Math.Round(to.H/s.Zoom/2)*2;
                // A little above the middle, because that is where a face is.
                g.Append($",crop={w}:{h}:{(to.W-w)/2/2*2}:{(int)((to.H-h)*.42)/2*2},scale={to.W}:{to.H}:flags=bicubic,setsar=1");
            }else if(s.Glide>0){
                // This filter moves in whole pixels, so a bigger picture in between keeps the slow move from trembling.
                int bigger=Math.Max(to.W,to.H)>2600?1:Math.Max(to.W,to.H)>1300?2:3;
                g.Append($",scale={to.W*bigger}:{to.H*bigger}:flags=bilinear,zoompan=z='1+{N(s.Glide)}*on/{s.Frames}':d=1:x='(iw-iw/zoom)/2':y='(ih-ih/zoom)*0.42':s={to.W}x{to.H}:fps={rate},setsar=1");
            }
            g.Append($"[v{i}];\n");
        }
        g.Append(string.Concat(shots.Select((_,i)=>$"[v{i}]"))+$"concat=n={shots.Count}:v=1:a=0");
        if(e.Speed!=1)g.Append($",setpts=PTS/{N(e.Speed)},fps={rate}");
        if(drawn)g.Append(",ass=words.ass");
        g.Append(",format=yuv420p[v]");
        if(sound){
            // Exactly as long as its own pictures at every cut, with a fade too short to hear that keeps cuts from clicking.
            g.Append(";\n[0:a:0]aresample=48000:async=1:first_pts=0,aformat=sample_fmts=fltp:channel_layouts=stereo,apad"+$",atrim=0:{N(keeps[^1].To/fps+1)}");
            if(keeps.Count>1)g.Append($",asplit={keeps.Count}"+string.Concat(keeps.Select((_,i)=>$"[b{i}]"))+";\n");else g.Append("[b0];\n");
            for(int i=0;i<keeps.Count;i++){
                long a=(long)Math.Round(keeps[i].From/fps*48000),b=(long)Math.Round(keeps[i].To/fps*48000);double stay=(b-a)/48000d;
                g.Append($"[b{i}]atrim=start_sample={a}:end_sample={b},asetpts=PTS-STARTPTS");
                if(keeps.Count>1)g.Append($",afade=t=in:d=0.008,afade=t=out:st={N(Math.Max(0,stay-.008))}:d=0.008");
                g.Append($"[a{i}];\n");
            }
            g.Append(string.Concat(keeps.Select((_,i)=>$"[a{i}]"))+$"concat=n={keeps.Count}:v=0:a=1"+(e.Speed!=1?$",atempo={N(e.Speed)}":"")+$",apad,atrim=0:{N(seconds)}[voice]");
        }
        if(e.Music!=""){
            double fade=Math.Min(EditLook.Of(e.Look).Fade,seconds/3);
            g.Append($";\n[1:a:0]aresample=48000,aformat=sample_fmts=fltp:channel_layouts=stereo,atrim=0:{N(seconds)},asetpts=PTS-STARTPTS,volume={N(musicGain)}dB,afade=t=in:d={N(fade)},afade=t=out:st={N(seconds-fade)}:d={N(fade)},apad,atrim=0:{N(seconds)}[music]");
            g.Append(sound?";\n[voice][music]amix=inputs=2:normalize=0:duration=first,alimiter=limit=0.95:level=disabled[a]":";\n[music]alimiter=limit=0.95:level=disabled[a]");
        }else if(sound)g.Append(";\n[voice]anull[a]");
        return g.ToString();
    }

    /// <summary>How loud the loud half of a sound is, in decibels. -100 for silence.</summary>
    internal static double Loud(ReadOnlySpan<float> sound)
    {
        int step=CutPauses.Rate/10,n=sound.Length/step;
        if(n==0)return -100;
        var part=new double[n];
        for(int i=0;i<n;i++)foreach(float s in sound.Slice(i*step,step))part[i]+=s*s/(double)step;
        Array.Sort(part);
        return Math.Max(-100,10*Math.Log10(part[(n/2)..].Average()+1e-12));
    }
    internal static double Gain(double voice,double music,double under)=>Math.Clamp((voice<-55?-18:voice-under)-music,-50,20);

    /// <summary>Pieces for the speech model, cut in pauses where that is possible.</summary>
    internal static List<(int From,int To)> Chunks(int samples,IReadOnlyList<(double From,double To)>? breaths,double most)
    {
        var o=new List<(int,int)>();double all=samples/(double)CutPauses.Rate,at=0;
        while(all-at>most){
            double cut=breaths?.Select(b=>(b.From+b.To)/2).Where(m=>m>at+1 && m<=at+most).DefaultIfEmpty(0).Max()??0;
            if(cut==0)cut=at+most;
            o.Add(((int)(at*CutPauses.Rate),(int)(cut*CutPauses.Rate)));at=cut;
        }
        if(all-at>.2)o.Add(((int)(at*CutPauses.Rate),samples));
        return o;
    }
    /// <summary>The words with their times in the whole video. A reader that gives no times: spread over the piece by their length.</summary>
    internal static IEnumerable<SpokenWord> Placed(IReadOnlyList<SpokenWord> words,double from,double to)
    {
        if(words.Count==0)yield break;
        bool timed=words.Any(w=>w.At>0);double letters=words.Sum(w=>w.Text.Length+1),past=0;
        foreach(var w in words){
            yield return w with{At=from+(timed?w.At:(to-from)*past/letters)};
            past+=w.Text.Length+1;
        }
    }

    internal const string TitleRules="You write the title that opens a video. You get what is said in it. Answer with 2 to 5 words that say what the video is about, using the speaker's own words. No quotes, no emoji, no full stop.";
    internal const string TitleGrammar="root ::= word (\" \" word)? (\" \" word)? (\" \" word)? (\" \" word)?\nword ::= [A-Za-z0-9'-]+\n";
    /// <summary>A made title counts only when its longer words were really said. Otherwise the video gets none.</summary>
    internal static string? Checked(string? made,IReadOnlyList<SpokenWord> said)
    {
        string t=Regex.Replace(made??"",@"\s+"," ").Trim(' ','.','"','\'');
        var words=t.Split(' ',StringSplitOptions.RemoveEmptyEntries);
        if(words.Length is <2 or >5 || t.Length>40 || !VideoJobs.PlainText(t))return null;
        static string Stem(string w)=>w.Trim(DictationText.Marks).ToLowerInvariant() is var b && b.Length>4?b[..4]:b;
        var heard=said.Select(w=>Stem(w.Text)).ToHashSet();
        var main=words.Where(w=>w.Length>3).ToArray();
        return main.Length>0 && main.All(w=>heard.Contains(Stem(w)))?char.ToUpperInvariant(t[0])+t[1..]:null;
    }
}
