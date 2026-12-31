using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

internal enum VideoKind{CutStart,CutEnd,Keep,Square,Upright,Mute,Volume,Speed,Title,Brightness,Mp4,Picture,Join,BlendPicture,BlendExport,BlendTurntable,BlendTitle}

/// <summary>One job on a video or a Blender file. Amount is seconds, or a factor where 1 changes nothing. Format "mlt" asks for a Shotcut project instead of a video.</summary>
internal sealed record VideoRequest(VideoKind Kind,double Amount=0,double From=0,double To=0,string Text="",string Format="",int Width=0,int Height=0)
{
    internal bool Blender=>Kind>=VideoKind.BlendPicture;
}

/// <summary>Reads one plain video job. Anything with a second step, a "not", a question or another target is null.</summary>
internal static class VideoWords
{
    const string Video="(?:video|clip|movie|film|recording)(?: file| clip)?",This="(?:this|the|that|my) "+Video,Of="(?: (?:of|from|off|in|on|to) "+This+")?";
    const string Time=@"(?<{0}>\d{{1,2}}(?::[0-5]\d){{1,2}}|(?:[a-z]+|\d+(?:\.\d+)?)(?:[ -][a-z0-9.]+){{0,5}}?)";
    const string Model="(?:(?:this|the|that|my) )?(?:blend|blender)(?: file| scene| model| project)?";
    static string T(string name="a")=>string.Format(CultureInfo.InvariantCulture,Time,name);

    internal static VideoRequest? Read(string request)
    {
        if(request.Length>200 || request.Any(char.IsControl))return null;
        string text=Regex.Replace(request.Trim().Normalize(),@"\s+"," ");
        text=Regex.Replace(text,@"[.!?]+$","");
        text=Regex.Replace(text,"^(?:(?:hey |ok |okay )?(?:godview|orbit),? )?(?:please |(?:can|could|would|will) you (?:please |just )?|go ahead and |i want (?:you )?to )?","",RegexOptions.IgnoreCase);
        text=Regex.Replace(text,",? (?:please|for me|now)$","",RegexOptions.IgnoreCase);
        if(Title(text) is {} title)return title;
        string q=text.ToLowerInvariant(),format="";
        if(q.IndexOfAny(['"','“','”'])>=0)return null;
        var project=Regex.Match(q,"^(?<job>.+?) (?:as|in|and make|and save it as) an? shotcut project$");
        if(project.Success){q=project.Groups["job"].Value;format="mlt";}
        return Blend(q,format) ?? One(q) switch{null=>null,{Kind:VideoKind.Mp4 or VideoKind.Picture or VideoKind.Speed} when format!=""=>null,{} job=>job with{Format=format}};
    }

    static VideoRequest? One(string q)
    {
        Match m;
        bool Is(string pattern)=>(m=Regex.Match(q,"^(?:"+pattern+")$",RegexOptions.CultureInvariant)).Success;
        VideoRequest? Timed(VideoKind kind)=>Seconds(m.Groups["a"].Value) is double s and >0?new(kind,s):null;
        if(Is($"(?:cut|cut off|cut out|trim|trim off|remove|delete|chop off|take off) the first {T()}{Of}")||Is($"(?:cut|trim|remove) {T()} (?:off|from) the (?:start|beginning|front) of {This}"))return Timed(VideoKind.CutStart);
        if(Is($"(?:cut|cut off|cut out|trim|trim off|remove|delete|chop off|take off) the last {T()}{Of}")||Is($"(?:cut|trim|remove) {T()} (?:off|from) the end of {This}"))return Timed(VideoKind.CutEnd);
        if(Is($"(?:keep|keep only|only keep) the first {T()}{Of}"))return Seconds(m.Groups["a"].Value) is double first and >0?new(VideoKind.Keep,0,0,first):null;
        if(Is($"(?:keep|keep only|only keep|trim|cut) (?:only |just )?(?:the part )?(?:(?:{This}|it) )?(?:from|between) {T()} (?:to|until|till|and) {T("b")}{Of}")||Is($"(?:trim|cut) {This} to {T()} (?:to|until|till) {T("b")}")){
            // "Cut from 5 to 10" can also mean throwing that part away.
            if(!q.StartsWith("keep",StringComparison.Ordinal)&&!q.StartsWith("only",StringComparison.Ordinal)&&!q.StartsWith("trim",StringComparison.Ordinal))return null;
            string a=m.Groups["a"].Value,b=m.Groups["b"].Value;
            // "From 5 to 10 seconds": the unit is said once.
            if(Seconds(a)==null && Number(a)!=null && Regex.Match(b,"(?: seconds?| minutes?)$") is {Success:true} unit)a+=unit.Value;
            return Seconds(a) is double from && Seconds(b) is double to && to>from?new(VideoKind.Keep,0,from,to):null;
        }
        if(Is($"(?:make|crop|turn|cut) {This} (?:into |to )?(?:an? )?square(?: (?:video|version|one))?|make an? square (?:version|copy) of {This}"))return new(VideoKind.Square);
        if(Is($"(?:make|crop|turn|cut) {This} (?:into |to )?(?:an? )?(?:upright|vertical|portrait|9:16|9 by 16)(?: (?:video|version|one))?|make an? (?:upright|vertical|portrait) (?:version|copy) of {This}"))return new(VideoKind.Upright);
        // Plain "mute this video" is about what is playing now, so a changed file has to be asked for in words that can only mean that.
        const string sound="(?:the )?(?:sound|audio|volume)";
        if(Is($"(?:remove|delete|take out|strip) {sound} (?:from|of|off|out of) {This}|make an? (?:muted|silent) (?:version|copy) of {This}|make {This} silent|save {This} without (?:sound|audio)"))return new(VideoKind.Mute);
        if(Is($"make an? (?<way>louder|quieter) (?:version|copy) of {This}|make (?:the (?:sound|audio) (?:in|of) )?{This} (?<way>louder|quieter)"))return new(VideoKind.Volume,m.Groups["way"].Value=="louder"?1.6:.6);
        if(Is($"make (?:the (?:sound|audio) (?:in|of) )?{This} (?<n>[a-z0-9.]+(?: times)?) (?:as loud|louder)")&&Times(m.Groups["n"].Value) is double loud and >=.1 and <=4)return new(VideoKind.Volume,loud);
        if(Is($"make an? (?<way>faster|slower) (?:version|copy) of {This}|speed (?<way>up) {This}|speed {This} (?<way>up)|slow (?<way>down) {This}|slow {This} (?<way>down)"))return new(VideoKind.Speed,m.Groups["way"].Value is "faster" or "up"?1.5:.5);
        if(Is($"(?:make|speed up|speed) {This} (?:up )?(?:to |by )?(?<n>[a-z0-9.]+(?: times)?|half(?: the)?) ?(?:as fast|faster|the speed|speed)")&&Times(m.Groups["n"].Value) is double fast and >=.25 and <=4)return new(VideoKind.Speed,fast);
        if(Is($"make {This} (?:(?:a (?:bit|little) )|(?<much>much |a lot ))?(?<way>brighter|darker)|(?<way>brighten|darken) {This}(?: up)?"))return new(VideoKind.Brightness,(m.Groups["way"].Value[0]=='b',m.Groups["much"].Success) switch{(true,false)=>1.3,(true,true)=>1.7,(false,false)=>.77,_=>.6});
        if(Is($"(?:save|convert|export|turn|change|make) {This} (?:as|to|into) (?:an? )?mp ?4(?: file| video)?"))return new(VideoKind.Mp4);
        if(Is($"(?:take|grab|save|get|make) an? (?:picture|image|still|screenshot|frame|photo) (?:out of|from|of) {This} at {T()}|(?:take|grab|save|get) the (?:frame|picture|image) at {T()} (?:of|from|in) {This}"))return Seconds(m.Groups["a"].Value) is double at?new(VideoKind.Picture,at):null;
        if(Is("(?:join|combine|merge|put together|stick together) (?:these|the|those|my)(?: two)? (?:videos|clips|movies|recordings)(?: together)?|(?:join|combine|merge) (?:these|the|those|my) two (?:video )?files(?: together)?"))return new(VideoKind.Join);
        return null;
    }

    static VideoRequest? Blend(string q,string format)
    {
        if(format!="")return null;
        int width=0,height=0;
        var size=Regex.Match(q,@"^(?<job>.+?) (?:at|in|with) (?:a size of )?(?:(?<w>\d{2,5}) ?(?:by|x|×) ?(?<h>\d{2,5})(?: pixels)?|(?<name>4k|full hd|1080p|720p))$");
        if(size.Success){
            q=size.Groups["job"].Value;
            (width,height)=size.Groups["name"].Value switch{"4k"=>(3840,2160),"full hd" or "1080p"=>(1920,1080),"720p"=>(1280,720),_=>(int.Parse(size.Groups["w"].Value,CultureInfo.InvariantCulture),int.Parse(size.Groups["h"].Value,CultureInfo.InvariantCulture))};
            if(width is <16 or >8192||height is <16 or >8192)return null;
        }
        if(Regex.IsMatch(q,$"^(?:render|make|save) (?:(?:a|the) (?:picture|image|still) (?:of|from) )?{Model}(?: (?:to|as) (?:an? )?(?:picture|image|png))?$")&&!Regex.IsMatch(q,$"^(?:make|save) {Model}$"))return new(VideoKind.BlendPicture,Width:width,Height:height);
        if(Regex.IsMatch(q,$"^(?:make|render) an? (?:turntable|spinning|turning)(?: video)? (?:of|from) {Model}$"))return new(VideoKind.BlendTurntable,4,Width:width,Height:height);
        var export=Regex.Match(q,$"^(?:export|save|convert|turn) {Model} (?:as|to|into) (?:an? )?(?<f>glb|stl|obj)(?: file)?$");
        return export.Success&&width==0?new(VideoKind.BlendExport,Format:export.Groups["f"].Value):null;
    }

    static VideoRequest? Title(string text)
    {
        const RegexOptions any=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
        var three=Regex.Match(text,"^(?:(?<b>(?:in|with|using) blender),? )?(?:make|create|render) an? (?<b>blender )?3-?d (?:title|text)(?<b> (?:in|with|using) blender)?(?: (?:saying|that says|with the words?))? (?<t>.+?)(?<b> (?:in|with|using) blender)?$",any);
        // Format tells that the person named Blender themselves.
        if(three.Success)return Words(three.Groups["t"].Value) is string words?new(VideoKind.BlendTitle,Text:words,Format:three.Groups["b"].Success?"blender":""):null;
        var m=Regex.Match(text,$"^(?:add|put) (?:an? |the )?title(?: (?:saying|that says|with the words?|called))? (?<t>.+?)(?: (?:for|in|during|on|over) the first (?<a>[a-z0-9.]+(?: [a-z]+){{1,3}}?))?(?: (?:of|to|on|in) {This})?$",any);
        if(!m.Success||Words(m.Groups["t"].Value) is not string say)return null;
        double? time=m.Groups["a"].Success?Seconds(m.Groups["a"].Value.ToLowerInvariant()):4;
        // Without a video named or a time given it could be a title in any other program.
        return time is double s and >0&&(m.Groups["a"].Success||Regex.IsMatch(text,$" {This}$",any))?new(VideoKind.Title,s,Text:say):null;
    }
    internal static string? Words(string said)
    {
        said=said.Trim();
        var quoted=Regex.Match(said,"^[\"“'‘](?<t>[^\"“”]+)[\"”'’]$");
        if(quoted.Success)said=quoted.Groups["t"].Value.Trim();
        // Unquoted words with another instruction in them are not a title.
        else if(said.IndexOfAny(['"','“','”'])>=0||Regex.IsMatch(said,"(?:^| )(?:then|and (?:then|also|cut|make|add|save|send|export|put|turn|mute|remove|delete|upload|post|share|email|play|open|close))(?: |$)",RegexOptions.IgnoreCase))return null;
        return said.Length is >0 and <=80?said:null;
    }

    static double? Times(string words)
    {
        words=Regex.Replace(words," (?:times|the)$","");
        return words switch{"twice" or "double"=>2,"half"=>.5,_=>Number(Regex.Replace(words,"x$",""))};
    }
    /// <summary>"ten seconds", "1:30", "2.5 minutes", "a minute and a half", "one minute and five seconds".</summary>
    internal static double? Seconds(string words)
    {
        words=words.Replace('-',' ').Trim();
        if(Regex.IsMatch(words,@"^\d{1,2}(?::[0-5]\d){1,2}$"))return words.Split(':').Aggregate(0d,(sum,part)=>sum*60+int.Parse(part,CultureInfo.InvariantCulture));
        if(words is "second"||words=="minute")return words=="second"?1:60;
        var m=Regex.Match(words,@"^(?<n>.+?) ?(?<u>seconds?|secs?|minutes?|mins?|hours?)(?<half> and a half)?(?: (?:and )?(?<n2>.+?) (?:seconds?|secs?))?$");
        if(!m.Success||Number(m.Groups["n"].Value) is not double n)return null;
        double unit=m.Groups["u"].Value[0] switch{'s'=>1,'m'=>60,_=>3600},total=(n+(m.Groups["half"].Success?.5:0))*unit;
        if(m.Groups["n2"].Success){if(unit==1||m.Groups["half"].Success||Number(m.Groups["n2"].Value) is not double more||more>=60)return null;total+=more;}
        return total<=86400?total:null;
    }
    static readonly string[] Small=["zero","one","two","three","four","five","six","seven","eight","nine","ten","eleven","twelve","thirteen","fourteen","fifteen","sixteen","seventeen","eighteen","nineteen"],
        Tens=["twenty","thirty","forty","fifty","sixty","seventy","eighty","ninety"];
    static double? Number(string words)
    {
        if(Regex.IsMatch(words,@"^\d{1,5}(?:\.\d{1,3})?$"))return double.Parse(words,CultureInfo.InvariantCulture);
        if(words is "a" or "an")return 1;
        if(words is "half a" or "half an")return .5;
        if(words.EndsWith(" and a half",StringComparison.Ordinal))return Number(words[..^11])+.5;
        int small=Array.IndexOf(Small,words);
        if(small>=0)return small;
        var parts=words.Split(' ');
        int tens=Array.IndexOf(Tens,parts[0]),one=parts.Length==2?Array.IndexOf(Small,parts[1]):0;
        return tens>=0&&parts.Length<=2&&one is >=0 and <10&&(parts.Length==1||one>0)?(tens+2)*10+one:null;
    }
}
