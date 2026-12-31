using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

public partial class Popup
{
    // Off until it has run on a real PC. ORBIT_VIDEO_EDIT=1 switches it on.
    static readonly bool VideoEditOn=Environment.GetEnvironmentVariable("ORBIT_VIDEO_EDIT")=="1";
    EditChain? edited;

    /// <summary>
    /// "Cut the silences", "add a title that says …", "make it punchier" for the video that is chosen in File Explorer, or for
    /// the one that was edited last. The original is only read. Null for everything else.
    /// </summary>
    async Task<string?> VideoEditTurn(string q,IntPtr target,CancellationToken token,int traceId)
    {
        if(!VideoEditOn || EditWords.Read(q) is not {} wishes || Intent.IsDiscussion(q) || DrewOrbit.Asked.Of(q)==DrewOrbit.Asked.Kind.Told)return null;
        string[]? files;
        try{files=await Task.Run(()=>Desktop.ChosenFiles(target),token).WaitAsync(TimeSpan.FromSeconds(4),token);}
        catch(Exception e) when(!token.IsCancellationRequested && e is TimeoutException or InvalidOperationException or System.Runtime.InteropServices.COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException){files=null;}
        string? now=edited is {} last && Environment.TickCount64-last.Used<2*3600_000 && File.Exists(last.File)?last.File:null;
        var player=files!=null || now==null?EditPick.Screen.None:target==IntPtr.Zero?EditPick.Screen.Unnamed:
            await Task.Run(()=>Desktop.PlaysVideos(target)?EditPick.Shows(Desktop.Name(target),[edited!.Source,..edited.Versions.Select(v=>v.File)]):EditPick.Screen.None,token);
        // Time to watch it once, and a few minutes more.
        bool fresh=now!=null && Environment.TickCount64-edited!.Used<300_000+(edited.Versions.Count>0?edited.Versions[^1].Seconds:0)*1000;
        if(EditPick.Make(wishes,files,now,player,fresh) is not {} pick)return null;
        if(pick.Ask!="")return pick.Ask;
        var chain=edited!=null && edited.Has(pick.Video!)?edited:new EditChain(pick.Video!);
        var next=EditList.With(chain.Now,wishes,pick.Song);
        bool silent=wishes.Any(w=>w.Do==EditDo.MusicLevel) && !wishes.Any(w=>w.Do==EditDo.Music) && chain.Now.Music=="";
        // "Turn the music down" when the edit has none: the person means what they hear.
        if(files==null && wishes.All(w=>w.Loose) && (silent || next==null))return null;
        if(silent)return "There is no music under this video yet. Choose the video and the song together in one folder, then say “put this music under it”.";
        if(next==null)return "The video already is like that, so I made no new one.";
        bool have=await VideoTool.Ready(token)!=null;
        return await Everyday(q,have?null:$"For this I need FFmpeg, a free video tool. It’s one download of {VideoTool.Bytes/1_000_000} MB. Shall I get it and then edit your video?",
            "Make a new, edited copy of this video?","Continue",ct=>EditVideo(q,chain,next,wishes.Any(w=>w.Do==EditDo.Shorter),ct,traceId),token);
    }
    async Task<string> EditVideo(string q,EditChain chain,VideoEdit next,bool shorter,CancellationToken token,int traceId)
    {
        await TaskCheckpoint(token);RequireReadyToDispatch();State(2,"Acting");
        Flow(traceId,"video edit "+next.Look);
        Thread(q,"Working on a copy of your video…");
        void Tell(string s)=>Dispatcher.InvokeAsync(()=>{if(!token.IsCancellationRequested)Thread(q,s);});
        string tools;
        try{
            int told=-1;
            tools=await VideoTool.Ready(token)??await VideoTool.Get(p=>{if(p/5!=told){told=p/5;Tell($"Getting the video tool, {p}%…");}},token);
        }catch(Exception e) when(!token.IsCancellationRequested && e is IOException or InvalidDataException or System.Net.Http.HttpRequestException or UnauthorizedAccessException or OperationCanceledException){
            return "I couldn’t get the video tool. Check your internet connection and ask again. Your video is unchanged.";
        }
        bool english=voice.Language=="en" && voice.WhisperModel=="default";
        var mind=new EditMind((sound,ct)=>Task.Run(()=>{ct.ThrowIfCancellationRequested();var r=voice.Dictated(sound);return DictationText.Words(r.Text,r.Tokens,r.Times);},ct),
            // A reader without times gets short pieces, so the words still come at about the right moment.
            english?20:6,async(said,ct)=>await brain.Short("What is said in the video:\n"+said+"\n\nThe title:",null,FilmPlan.TitleGrammar,24,ct,FilmPlan.TitleRules));
        var time=Stopwatch.StartNew();
        var done=await VideoEditor.Make(chain,next,shorter,tools,mind,Tell,token);
        if(!done.Ok)return done.Say;
        Flow(traceId,$"video edit done in {time.Elapsed.TotalSeconds:0.0} s for {done.Seconds:0.0} s, {done.Encoder}");
        chain.Versions.Add((done.Edit!,done.File!,done.Seconds));chain.Used=Environment.TickCount64;edited=chain;
        UndoLog.Add(new("setting","made a new version of your video"){Back=_=>{
            if(edited!=chain || chain.Versions.Count==0 || chain.Versions[^1].File!=done.File)return Task.FromResult<string?>("That is no longer the newest version of the video");
            chain.Versions.RemoveAt(chain.Versions.Count-1);chain.Used=Environment.TickCount64;
            return Task.FromResult(File.Exists(chain.File)?Play(chain.File)?null:"The version before is the current one again, but I couldn’t open it":"The version before isn’t there any more");
        }});
        string opened=Play(done.File!)?"":" I couldn’t open it, but it is in the same folder.";
        return done.Say+opened;
    }
    // Only files that this turn made or that the person chose, and only videos.
    static bool Play(string file)
    {
        try{using var _=Process.Start(new ProcessStartInfo(file){UseShellExecute=true});return true;}
        catch(Exception e) when(e is System.ComponentModel.Win32Exception or InvalidOperationException or FileNotFoundException){return false;}
    }
}

public static partial class Desktop
{
    internal static bool PlaysVideos(IntPtr h)=>ProcessOf(h).ToLowerInvariant() is "vlc" or "microsoft.media.player" or "mediaplayer" or "photos" or "microsoft.photos" or "wmplayer" or "video.ui" or "mpv" or "mpc-hc" or "mpc-hc64" or "mpc-be64" or "potplayermini64";
}
