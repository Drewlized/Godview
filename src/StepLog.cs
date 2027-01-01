using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
namespace DrewOrbit;

// What GODVIEW did with each thing it heard, kept on this PC so a bad session can be
// explained afterwards. Times, states, reasons and a blocking program's name: never sound, words or titles.
internal sealed class StepLog
{
    internal const int Limit=400_000;
    readonly string file;
    readonly Channel<string> lines=Channel.CreateBounded<string>(new BoundedChannelOptions(2000){SingleReader=true,FullMode=BoundedChannelFullMode.DropWrite});
    readonly Task writer;
    internal StepLog(string file){this.file=file;writer=Task.Run(Write);}
    // Only steps that start with a known word are kept, so a new one that carries a title or a site stays out.
    static readonly System.Collections.Generic.HashSet<string> known=[..("Back Godview app appearance asked browser cancelled can click collapsed copy correction dictated disabled "+
        "dispatch earlier early echo end endpoint error feed floating focus follow-up fresh full heard ignored: independent installed intent interim interruption "+
        "language launch link live local matched microphone negation negative noise observation offline overlay page paint pointer question queued refined repeat "+
        "request response revised route screen self-repair settings speaker speech stopped streaming tab target task thumbnail toolbar uncertain unconfirmed "+
        "uncorroborated unresolved verified voice waiting window windows").Split(' ')];
    // Exact labels only. Never allow all strings starting with e.g. "read" or "not".
    static readonly System.Collections.Generic.HashSet<string> events=[
        "thumbnail timed out","thumbnail matched","thumbnail not matched","request timed out",
        "classifying request","page choice required",
        "site observed Browser","site observed Address","site observed Destination","site observed FocusLost",
        "site timeout Waiting","site timeout Browser","site timeout Address","site timeout Destination","site timeout FocusLost",
        "control requested","control checking input","control observing","control observed","control planned",
        "control planning timed out","control queue cleared",
        "focus verified","focus unavailable","focus choice required","focus launch requested","focus cancelled","focus deferred",
        "scroll verified","scroll unconfirmed","scroll unavailable","scroll cancelled","scroll deferred",
        "read once","not meant for me","third reader agrees","third reader differs","half heard, not shown",
        "stale review delivery","stale multilingual confirmation","stale queued confirmation","stale queued review",
        "stale decoded confirmation","confirmation discarded provisional decode","confirmation disagreement",
        "part of a sentence held","half-heard correction","half a sentence after a gap left out",
        "late words about the screen skipped","stop kept across a task change","refusal heard in one reading",
        "several requests","everyday words","what is new","reply goes on","text edit","setting put back",
        "opening or menu style","own setting","before and after","undo text edit","from the conversation",
        "watching for something","examples","reply display","answer to which one","skill explained","typed follow-up",
        "verified isolated interruption","verified page","known presses","speech dispatched","request","route",
        "full transcript empty","full transcript selected","streaming transcript retained","target from full transcript",
        "follow-up","follow-up queued","follow-up declined after queue expiry","follow-up declined at capacity",
        "queued control could not be identified","queued control changed or unavailable","queued pointer unavailable or changed",
        "response","end","cancelled","launch dispatch","launch returned","launch placement verified",
        "click proposed","click needs a yes","click validating","click input returned","click before input",
        "click execution returned","click checking destination","click destination verified","click destination unconfirmed",
        "early app left open","early screen answer used","early screen answer failed","app opened early"
    ];
    static readonly string[] categories=[
        "browser selected","known presses","known steps","another way","nothing done","first reading","third reader",
        "looked twice","second look","skill pick","skill","site observed","site timeout","loudness","overlay",
        "speech dispatched","streaming transcript","follow-up queued","early words","action started","action completed","action failed","action returned"
    ];
    internal static string? Kept(string stage){
        if(stage.StartsWith("window sample",StringComparison.Ordinal))return null; // Every five seconds, about pictures.
        // Closed vocabulary. Never log the requested site, app or transcript.
        if(stage is "audio quiet" or "audio failed reading" or "audio no reading yet")return stage;
        if(System.Text.RegularExpressions.Regex.IsMatch(stage,@"\Aaudio playing [a-zA-Z0-9_ .-]{1,40}\z"))return stage;
        if(stage is "chat reported command" or "chat read-only" or "chat other sound" or "chat conversation" or
           "route other sound" or "route unresolved" or "site dispatch" or "installed dispatch" or
           "direct user control" or "local screen read" or "input takeover")return stage;
        if(events.Contains(stage))return stage;
        if(stage.StartsWith("intent ",StringComparison.Ordinal) || stage.StartsWith("route ",StringComparison.Ordinal)){
            string[] parts=stage.Split(' ',3);
            return parts[1] is "chat" or "see" or "app" or "site" or "windows" or "system" or "search" or
                "youtube" or "navigation" or "view" or "link" or "keys" or "control" ? parts[0]+" "+parts[1] : parts[0];
        }
        if(System.Text.RegularExpressions.Regex.IsMatch(stage,@"\Afollow-up queued depth=[0-9]{1,4}\z"))return stage;
        foreach(string label in categories)
            if(stage==label || stage.StartsWith(label+" ",StringComparison.Ordinal))return label;
        if(stage.StartsWith("installed ",StringComparison.Ordinal))return "installed";
        if(CredentialText.Contains(stage))return null;
        string first=stage.Split(' ')[0];
        if(!known.Contains(first))return "other step";
        // These two go on with the site and the place of the click.
        if(first=="dispatch" || first=="verified" && stage!="verified page")return first;
        if(first is "follow-up" or "queued" or "full" or "response" or "end" or "request" or "click" or "early" or "launch" or "browser")return first;
        return stage.Length>120?stage[..120]:stage;
    }
    internal void Add(int turn,string step){
        if(Kept(step) is not {} stage)return;
        lines.Writer.TryWrite($"{DateTime.Now:MM-dd HH:mm:ss.fff} {turn} {stage.Replace('\r',' ').Replace('\n',' ')}{Environment.NewLine}");
    }
    async Task Write(){
        var text=new StringBuilder();
        while(await lines.Reader.WaitToReadAsync().ConfigureAwait(false)){
            text.Clear();
            while(text.Length<32000 && lines.Reader.TryRead(out var line))text.Append(line);
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                if(new FileInfo(file) is {Exists:true,Length:>Limit})File.Move(file,file+".old",true);
                await File.AppendAllTextAsync(file,text.ToString()).ConfigureAwait(false);
            }catch(Exception e)when(e is IOException or UnauthorizedAccessException){} // A log never stops the assistant.
        }
    }
    internal void Close(){lines.Writer.TryComplete();writer.Wait(800);}
    internal static string Level(float[] sound){
        double square=0,peak=0;
        foreach(float v in sound){square+=v*v;peak=Math.Max(peak,Math.Abs(v));}
        static int Db(double v)=>(int)Math.Round(20*Math.Log10(Math.Max(v,1e-5)));
        return $"level average={Db(Math.Sqrt(square/Math.Max(1,sound.Length)))}dB peak={Db(peak)}dB";
    }
}
