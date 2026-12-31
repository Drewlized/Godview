using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
namespace DrewOrbit;

// Empty in every ordinary build. See SaidLog.cs, which only a test copy contains.
public partial class Popup
{
    partial void Said(int id,string what,string words,float[]? samples=null);
    partial void SaidAnswer(int id,string answer,bool fromAi);
}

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
    // Whole phrases, for steps whose first word alone could also begin something else.
    static readonly string[] phrases=["answer · ","answer to which one","another way","before and after","confirmation disagreement","confirmation discarded provisional decode",
        "control not in the list","enabled","everyday words","examples","first reading","from the conversation","half a sentence after a gap left out","half heard, not shown","half-heard correction",
        "input takeover","known presses","known steps","late words about the screen skipped","looked twice","loudness request=","not meant for me","nothing done ·","opening or menu style",
        "own setting","part of a sentence held","read once","reason ","refusal heard in one reading","reply display","reply goes on","second look","setting put back","several requests",
        "skill explained","skill pick","stale decoded confirmation","stale multilingual confirmation","stale queued confirmation","still in the old folder","stop kept across a task change",
        "text edit","third reader","typed follow-up","undo text edit","watching for something","what is new","what's new not saved"];
    // What follows these is a site, an app or a skill.
    static readonly string[] bare=["another way","known presses","known steps","second look","site dispatch","site observed","site timeout","skill explained","skill pick","skill"];
    /// <summary>Where in GODVIEW's own code a request ended, such as "reason Popup.cs:468". No message, because one can hold a title.</summary>
    internal static string Reason(Exception error){
        foreach(var frame in new System.Diagnostics.StackTrace(error,true).GetFrames()){
            if(frame.GetMethod()?.DeclaringType is not {} type || type.Assembly!=typeof(StepLog).Assembly)continue;
            if(frame.GetFileName() is {Length:>0} source)return "reason "+Path.GetFileName(source)+":"+frame.GetFileLineNumber();
            return "reason "+(type.DeclaringType??type).Name+"+"+frame.GetILOffset();
        }
        return "reason outside";
    }
    internal static string? Kept(string stage){
        if(stage.StartsWith("window sample",StringComparison.Ordinal))return null; // Every five seconds, about pictures.
        foreach(string only in bare)if(stage==only || stage.StartsWith(only+" ",StringComparison.Ordinal))return only;
        foreach(string phrase in phrases)if(stage.StartsWith(phrase,StringComparison.Ordinal))return stage.Length>120?stage[..120]:stage;
        string first=stage.Split(' ')[0];
        if(!known.Contains(first))return "other step";
        // These two go on with the site and the place of the click.
        if(first=="dispatch" || first=="verified" && stage!="verified page")return first;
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
