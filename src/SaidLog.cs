#if GODVIEW_LOCAL
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
namespace DrewOrbit;

// The words of each request, for a test copy whose owner agreed to it. An ordinary build doesn't contain this file's code,
// and a test copy only writes while a file named save-words.on lies in its own profile. Text only, deleted after seven days.
internal sealed class SaidLog
{
    internal const int Days=7,Limit=2_000_000;
    readonly string file;
    readonly Channel<string> lines=Channel.CreateBounded<string>(new BoundedChannelOptions(2000){SingleReader=true,FullMode=BoundedChannelFullMode.DropWrite});
    readonly Task writer;
    DateTime cleaned;
    SaidLog(string file){this.file=file;writer=Task.Run(Write);}
    internal static SaidLog? Open(string folder)
    {
        string file=Path.Combine(folder,"said-words.log");
        if(File.Exists(Path.Combine(folder,"save-words.on")))return new(file);
        if(File.Exists(file))_=new SaidLog(file); // Switched off: nothing new is written, and the old words still go after seven days.
        return null;
    }
    internal static bool Failed(string answer)=>answer.Length<=200 && Regex.IsMatch(answer,@"^(?:Stopped · |I (?:couldn|wasn|didn|can)[’']?t\b|I (?:stopped|left)\b|That |Which |What should |Say |Press |No )|\?$");
    /// <summary>What may be kept of a text. The rest is only named.</summary>
    internal static string Safe(string text,bool hidden)
    {
        text=Regex.Replace(text,@"\s+"," ").Trim();
        if(text.Length==0)return "(nothing)";
        if(hidden || BarStory.Private(text) ||
            Regex.IsMatch(text,@"(?i)@|\b(?:pass ?(?:word|code|phrase|key)s?|secret|tokens?|credit card|social security|bank|pin|(?:security|verification|recovery) codes?|address|phone number|private|medical)\b|\d{6,}|(?:\d[ -]?){6,}"))return "(private)";
        return text.Length>240?text[..240]+"…":text;
    }
    internal void Add(DateTime at,int turn,string what,string text)=>lines.Writer.TryWrite(Line(at,turn,what,text));
    internal static string Line(DateTime at,int turn,string what,string text)=>at.ToString("yyyy-MM-dd HH:mm:ss.fff",CultureInfo.InvariantCulture)+$" {turn} {what} · {text}";
    /// <summary>The lines that are not older than seven days. One without a readable date goes too.</summary>
    internal static List<string> Recent(IEnumerable<string> all,DateTime now)=>all.Where(l=>l.Length>=19 &&
        DateTime.TryParseExact(l[..19],"yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture,DateTimeStyles.None,out var at) && at>now.AddDays(-Days) && at<now.AddDays(1)).ToList();
    void Clean()
    {
        if(DateTime.Now-cleaned<TimeSpan.FromHours(1))return;
        cleaned=DateTime.Now;
        if(!File.Exists(file))return;
        var all=File.ReadAllLines(file);var keep=Recent(all,DateTime.Now);
        while(keep.Sum(l=>(long)l.Length)>Limit)keep.RemoveRange(0,keep.Count/4+1);
        if(keep.Count<all.Length)File.WriteAllLines(file,keep);
    }
    async Task Write()
    {
        try{Clean();}catch(Exception e)when(e is IOException or UnauthorizedAccessException){}
        while(true){
            // Old words also go while the copy stays open and nobody speaks.
            using var hour=new CancellationTokenSource(TimeSpan.FromHours(1));bool more=true;
            try{more=await lines.Reader.WaitToReadAsync(hour.Token).ConfigureAwait(false);}catch(OperationCanceledException){}
            var text=new StringBuilder();
            while(lines.Reader.TryRead(out var line))text.AppendLine(line);
            try{
                if(text.Length>0)await File.AppendAllTextAsync(file,text.ToString()).ConfigureAwait(false);
                Clean();
            }catch(Exception e)when(e is IOException or UnauthorizedAccessException){} // A log never stops the assistant.
            if(!more)return;
        }
    }
}

public partial class Popup
{
    static readonly Lazy<SaidLog?> said=new(()=>{try{return SaidLog.Open(Folder);}catch(Exception e)when(e is IOException or UnauthorizedAccessException){return null;}});
    int saidTurn=int.MinValue;
    // While the keyboard is in a password field, or that isn't known, nothing is kept. A soft voice across the room,
    // or sound of another app, may be somebody else, so only the fact is kept.
    partial void Said(int id,string what,string words,float[]? samples)
    {
        if(check || fieldMode || said.Value is not {} log)return;
        // What was chosen or answered for a typed request can repeat what was typed.
        if(what=="request")saidTurn=id;else if(what is "chosen" or "answer" && id!=saidTurn)return;
        if(samples is {Length:>0} && words.Trim().Length>0 && (FarVoice(samples) || OtherSoundDuring(samples) && !NearVoice.StoodOut(samples)) && !AnswerExpected){log.Add(DateTime.Now,id,what,"(maybe not the person)");return;}
        _=Keep(log,DateTime.Now,id,what,words,secretField && Now-secretAt<5000);
    }
    static async Task Keep(SaidLog log,DateTime at,int id,string what,string words,bool hidden)
    {
        if(!hidden)try{hidden=await Task.Run(Desktop.KeyboardInSecret).WaitAsync(TimeSpan.FromMilliseconds(600)).ConfigureAwait(false);}
        catch(Exception){hidden=true;} // An app that doesn't answer could hold a password.
        log.Add(at,id,what,SaidLog.Safe(words,hidden));
    }
    // An answer of the AI, or one about files, mail or messages, can repeat what is on the screen. Only a failure or a question is kept of those.
    partial void SaidAnswer(int id,string answer,bool fromAi)=>
        Said(id,"answer",windowsPrivate?"(about private things)":fromAi && !SaidLog.Failed(answer)?"(answer of the AI, "+answer.Length+" characters)":answer,null);
}
#endif
