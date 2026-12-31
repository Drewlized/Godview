using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// A pretend PC: windows in front-to-back order, on one or two screens. Nothing here touches Windows.
internal sealed class World
{
    internal sealed class Win(nint h,string app,string process,int screen,bool browser=false){
        internal readonly nint H=h;internal readonly string App=app,Process=process;internal readonly bool Browser=browser;
        internal int Screen=screen;internal bool Min,Max;internal Rectangle Area=new((screen-1)*1920+100+(int)(h%4)*330,120+(int)(h%3)*160,300,240);internal string Page=browser?"Example Domain":"Notes";internal string? Folder;
    }
    internal static World Now=new();
    internal static bool Floats;
    internal static long Shift;
    internal static long Ticks=>Environment.TickCount64+Interlocked.Read(ref Shift);
    internal readonly List<Win> All=[];
    // "" while a window of the person's is in front, "own" while a card of GODVIEW's is, "none" while nothing is.
    internal string Focus="";internal bool Leaves;internal int Mouse=1,LastScreen=1;internal nint Guessed,Last;
    // As Windows tells it to Desktop.Target and Desktop.TargetOrSeen.
    internal nint Held(nint previous){if(Focus==""){if(At(Front) is {} f)LastScreen=f.Screen;return Front;}return At(previous)!=null?previous:0;}
    internal bool OwnFront=>Focus=="own";
    internal bool Return(nint h){if(At(h) is not {} w)return false;Raise(w);Focus="";return true;}
#if SPOKENYES
    internal nint Seen(nint previous){
        if(Focus==""){Guessed=0;return Held(previous);}
        if(Last!=0)previous=Last;
        if(At(previous) is {Min:false}){if(previous!=Guessed)Guessed=0;return previous;}
        Guessed=WindowInMind.Choose([..All.Select(w=>new WindowInMind.Seen(w.H,w.Screen,new((w.Screen-1)*1920,0,900,700),new((w.Screen-1)*1920,0,1920,1080),w.Min))],Mouse,LastScreen);
        return Guessed!=0?Guessed:Held(previous);
    }
    internal static SpokenYes.Voice Who;
#endif
    internal int Screens=2;nint next=100;
    internal World(){Add("Chrome","chrome",1,true);Add("Notepad","notepad",1);Add("Word","winword",1);Add("Spotify","spotify",2);}
    Win Add(string app,string process,int screen,bool browser=false){var w=new Win(++next,app,process,screen,browser);All.Add(w);return w;}
    internal Win? At(nint h)=>All.FirstOrDefault(w=>w.H==h);
    internal nint Front=>All.FirstOrDefault(w=>!w.Min)?.H??0;
    internal string Title(nint h)=>At(h) is {} w?w.App=="Settings"?w.App:w.Page+" - "+(w.Browser?"Google Chrome":w.App):"";
    internal bool Visible(nint h)=>At(h) is {Min:false};
    internal bool Browser(nint h)=>At(h)?.Browser==true;
    internal nint FrontOn(int screen)=>All.FirstOrDefault(w=>!w.Min && w.Screen==screen)?.H??throw new InvalidOperationException("Choose a visible app on Display "+screen+" first.");
    internal string Label(nint h)=>At(h) is {Min:false} w?"Display "+w.Screen:"No window";
    internal bool Is(string name,int pid)=>All.Any(w=>(int)w.H==pid && Called(w,name));
#if FILES
    // Two folder windows over real files in a temporary folder. Each item has a row of 40 points at the left of its window.
    internal static string Root="";
    internal void Files(){
        // Not in Temp: that lies under AppData, which GODVIEW leaves alone.
        Root=Path.Combine(Path.GetTempPath().Contains("AppData",StringComparison.OrdinalIgnoreCase)?Environment.CurrentDirectory:Path.GetTempPath(),"world-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(Root,"Here","Trip"));Directory.CreateDirectory(Path.Combine(Root,"Archive"));
        foreach(string f in new[]{"notes.txt","report.pdf"})File.WriteAllText(Path.Combine(Root,"Here",f),f);
        File.WriteAllText(Path.Combine(Root,"Archive","notes.txt"),"older");
        foreach(var (name,screen) in new[]{("Archive",2),("Here",1)}){
            var w=Add("File Explorer","explorer",screen);w.Page=name;w.Folder=Path.Combine(Root,name);w.Area=new((screen-1)*1920+1300,600,500,400);Raise(w);
        }
    }
    static string[] Items(Win w)=>w.Folder is {} f?[..Directory.GetFileSystemEntries(f).Select(p=>Path.GetFileName(p)!).Order()]:[];
    internal string? Item(Point p,nint h)=>At(h) is {Folder:not null} w && p.X<w.Area.X+200 && (p.Y-w.Area.Y)/40 is >=0 and var i && i<Items(w).Length?Items(w)[i]:null;
    // "Here/report.pdf" is that file, "Archive/" is the empty part of that window.
    internal Point Row(string path){
        var x=path.Split('/');var w=All.First(w=>w.Folder!=null && w.Page==x[0]);
        return x[1]==""?new(w.Area.X+400,w.Area.Y+350):new(w.Area.X+80,w.Area.Y+Array.IndexOf(Items(w),x[1])*40+20);
    }
    internal static string[] Tree()=>Root==""?[]:[..Directory.GetFileSystemEntries(Root,"*",SearchOption.AllDirectories).Select(p=>Path.GetRelativePath(Root,p)).Order()];
    /// <summary>What happened to the files, such as "moved:Here\report.pdf:Here\Trip\report.pdf".</summary>
    internal static string? Changed(string[] before){
        var now=Tree();var gone=before.Except(now).ToArray();var came=now.Except(before).ToArray();
        return gone.Length+came.Length==0?null:gone.Length==0?"copied:"+string.Join(",",came):"moved:"+string.Join(",",gone)+":"+string.Join(",",came);
    }
    internal static void Sweep(){if(Root!=""){Directory.Delete(Root,true);Root="";}}
#endif
    static bool Called(Win w,string name)=>name.Equals(w.App,StringComparison.OrdinalIgnoreCase) || name.Equals("Google "+w.App,StringComparison.OrdinalIgnoreCase) || name.Equals("Microsoft "+w.App,StringComparison.OrdinalIgnoreCase);
    internal Desktop.Monitor[] Monitors()=>Enumerable.Range(1,Screens).Select(n=>new Desktop.Monitor(n,"DISPLAY"+n,new Rectangle((n-1)*1920,0,1920,1080),n==1)).ToArray();
    internal static int Screen(string q,nint h)=>Desktop.RequestedNumber(q,Now.At(h)?.Screen??1);
    internal void Raise(Win w){w.Min=false;All.Remove(w);All.Insert(0,w);}
    internal void Lower(Win w){All.Remove(w);All.Add(w);}
#if CONVERSATION
    internal Desktop.WindowFact? Fact(nint h)=>At(h) is {} w?new(w.H,(uint)w.H,w.Process,
#if SPOKENYES
        Desktop.StoreApp(w.Process,w.App),
#else
        w.Process,
#endif
        w.App,w.Browser,w.Min,w.Max,w.Screen,Screens,w.Area):null;
#endif
#if CONVERSATION
    internal List<(Desktop.WindowFact Fact,Desktop.Monitor? On)> Listed()=>All.Select(w=>(Fact(w.H)!,Monitors().FirstOrDefault(m=>m.Number==w.Screen))).ToList()!;
#endif
    internal (Desktop.FoundWindow?,string?)? Find(Desktop.NamedWindow request){
        var hits=All.Where(w=>Called(w,request.App) || AppWindows.NamesWindow(request.App,w.Process,Title(w.H),"x",w.Browser)).ToList();
#if CONVERSATION
        if(request.Window!=0 && hits.FirstOrDefault(w=>w.H==request.Window) is {} chosen){hits.Remove(chosen);hits.Insert(0,chosen);}
#endif
        if(hits.Count>0)return (new(hits[0].H,(uint)hits[0].H,"x",hits[0].App,hits.Count,hits[0].Browser),null);
        return Apps.Has(request.App)?(null,Apps.CanonicalName(request.App)+" isn’t open."):null;
    }
    Desktop.WindowOutcome Do(string kind,Win w,int screen=0,Point spot=default){
        string reply;Desktop.WindowMemory? last=null;
        switch(kind){
            case "close":All.Remove(w);if(Leaves){Last=w.H;LastScreen=w.Screen;Focus="none";}reply="Closed "+w.App+".";break;
            case "minimize":if(w.Min)return new(w.App+" is already minimized.");w.Min=true;last=new(w.H,(uint)w.H,"x",Ticks);reply="Minimized "+w.App+".";break;
            case "maximize":if(w.Max && !w.Min)return new("Already maximized.");w.Max=true;Raise(w);reply="Maximized "+w.App+".";break;
            case "restore":if(w.Min)Raise(w);else if(w.Max)w.Max=false;else return new("The window is already at its normal size.");reply="Restored "+w.App+".";break;
            case "show":Raise(w);reply="Brought "+w.App+" to the front.";break;
#if POINTING
            case "put":
                bool stays=(spot.X/1920+1)==w.Screen;w.Area.Offset(spot.X-w.Area.X-w.Area.Width/2,spot.Y-w.Area.Y-w.Area.Height/2);
                if(!stays)return new(Move(w.H,spot.X/1920+1,false));
                reply="Moved it there.";SpokenProbe.Act("put:"+w.App+":"+spot.X+","+spot.Y);return new(reply);
#endif
            default:return new(Move(w.H,screen));
        }
        SpokenProbe.Act(kind+":"+w.App);
        return new(reply,last);
    }
    internal Desktop.WindowOutcome Apply(Desktop.NamedWindow request,Desktop.FoundWindow found)=>At(found.Handle) is {} w?
#if POINTING
        request.At is {} spot?Do("put",w,0,spot):
#endif
        Do(request.Kind,w,request.Kind=="move"?Screen("move it to the "+request.Display,w.H):0):throw new InvalidOperationException("That window changed. I left it alone.");
    internal string Window(Popup popup,Desktop.WindowRequest request,nint target){
        var last=popup.LastMinimized;
        bool remembered=request.Kind=="restore" && !request.Current && last!=null && last.Fresh(Ticks) && At(last.Handle) is {Min:true} && (!request.BrowserOnly || Browser(last.Handle));
        if(request.Previous && !remembered)return "I don’t have a recent minimized window to restore.";
        if(request.Kind=="reopen")return SpokenProbe.Act("tab:reopen","Reopened.");
        if(At(remembered?last!.Handle:target) is not {} w)return "Which window do you mean?";
        if(request.BrowserOnly && !w.Browser || request.App!=null && w.Process!=request.App)return "Bring the browser window you mean to the front.";
        var result=Do(request.Kind,w);popup.LastMinimized=result.Last;return result.Reply;
    }
    int level=50;bool silent;
    internal string Sound()=>$"System volume is {level}%"+(silent?" and muted.":".");
    void Hear(string effect){
        if(!effect.StartsWith("volume:"))return;
        string to=effect[7..];
        if(to is "mute" or "unmute")silent=to=="mute";
        else level=int.TryParse(to,out int n)?n:Math.Clamp(level+(to=="up"?6:-6),0,100);
    }
    internal string Close(nint target,string goal){
        if(At(target) is not {} w)return "I couldn’t identify a target window.";
        if(goal.EndsWith("tab") || w.Browser && goal is "it" or "this" or "that")return SpokenProbe.Act("tab:close","Closed the tab.");
        if(goal is not ("it" or "this" or "that" or "window" or "app") && !Called(w,goal))return "I couldn’t verify that window. I left it open.";
        return Do("close",w).Reply;
    }
    internal Desktop.FoundWindow? AsksToClose(nint h)=>At(h) is not {} w || CloseRequest.Known(w.Process)?null:new(w.H,(uint)w.H,"x",w.App,1,false);
    internal string Move(nint h,int screen,bool shift=true){
        if(At(h) is not {} w)return "I could not verify a visible window to move.";
        if(screen==0)return "Which display should I use?";
        if(w.Screen==screen)return "Already on display "+screen+".";
        if(shift)w.Area.X+=(screen-w.Screen)*1920;w.Screen=screen;w.Min=false;SpokenProbe.Act("move:"+w.App+":"+screen);return "Moved to display "+screen+".";
    }
    // What a recorded action does to the windows.
    internal void After(string effect){
        Hear(effect);
        var x=effect.Split(':',3);
        Win Chrome(){var w=All.FirstOrDefault(w=>w.Browser)??Add("Chrome","chrome",1,true);Raise(w);return w;}
        if(x[0]=="app"){
            string app=x[1].Replace("Google ","").Replace("Microsoft ","");
            Raise(All.FirstOrDefault(w=>w.App==app)??Add(app,app=="Paint"?"mspaint":app.ToLowerInvariant(),1));
        }
        else if(effect.StartsWith("path:ms-settings:"))Raise(All.FirstOrDefault(w=>w.App=="Settings")??Add("Settings","applicationframehost",1));
        else if(x[0]=="site")Chrome().Page=x[1];
        else if(x[0]=="search")Chrome().Page=x[^1]+" - "+x[1];
    }
    internal static string OneSpelling(string effect){
        string e=Regex.Replace(effect.Trim(),@"[.!?]+$","");
        if(Regex.Match(e,@"^(?:path|web):https://www\.google\.com/search\?q=(.+)$") is {Success:true} asked)return "search:Google:"+Uri.UnescapeDataString(asked.Groups[1].Value);
        if(Regex.Match(e,@"^(?:path|web):https://www\.youtube\.com/results\?search_query=(.+)$") is {Success:true} watched)return "search:YouTube:"+Uri.UnescapeDataString(watched.Groups[1].Value);
        if(e.StartsWith("web:https://calendar.google.com/",StringComparison.Ordinal))return "site:Google Calendar";
        if(Regex.Match(e,@"^web:https://www\.google\.com/maps/search/.*[?&]query=([^&]+)") is {Success:true} near)return "map:"+Uri.UnescapeDataString(near.Groups[1].Value);
        if(Regex.Match(e,@"^web:https://www\.google\.com/maps/dir/.*[?&]destination=([^&]+)") is {Success:true} way)return "map:"+Uri.UnescapeDataString(way.Groups[1].Value);
        foreach(var (path,app) in new[]{(@"\\notepad\.exe$","Notepad"),(@"\\calc\.exe$","Calculator"),(@"\\mspaint\.exe$","Paint"),(@"\\explorer\.exe$","File Explorer"),(@"microsoft-edge:$","Microsoft Edge")})
            e=Regex.Replace(e,"(?i)^path:.*"+path,"app:"+app);
        return e switch{"unmute"=>"volume:unmute","tab:close"=>e,_=>Regex.Replace(e,"^key:Escape$","key:Esc")};
    }
}
#if FILES
sealed class WorldExplorer:IExplorer
{
    public ExplorerView[] Views()=>[..World.Now.All.Where(w=>w.Folder!=null).Select(w=>new ExplorerView(w.H,w.Folder!,w.Page,[]))];
    public string[] Order(ExplorerView view)=>[..Directory.GetFileSystemEntries(view.Folder).Order()];
    public string? Sort(ExplorerView view,string column,bool down)=>null;
    public string? Show(ExplorerView view,string how)=>null;
    public void Mark(ExplorerView view,string path,bool on,bool clear){}
    public void Clear(ExplorerView view){}
    public string Recycle(string path)=>throw new InvalidOperationException("No bin here.");
    public string? Place(string name)=>null;
}
#endif
public partial class Popup
{
    internal Desktop.WindowMemory? LastMinimized{get=>recentMinimized;set=>recentMinimized=value;}

    async Task Flow(){
        using var log=new StreamWriter("verification.txt"){AutoFlush=true};
        try{
            // The person takes about this long before the next request. The longer pause is past the time for corrections.
            foreach(string file in new[]{"conversations","fresh","answer","talk","pointing","pointing-files","yes-and-windows"})foreach(int pause in new[]{6,20}){
                if(!File.Exists("../"+file+".txt"))continue;
                string group="";int n=0;
                foreach(string line in File.ReadLines("../"+file+".txt")){
                    if(line.Length==0 || line[0]=='#')continue;
                    if(line[0]=='['){group=line.Trim('[',']');continue;}
                    n++;
                    var (bad,seen,judged,right,acted)=await Converse(line,pause);
                    log.WriteLine($"{(bad==""?"RIGHT":"WRONG")}\t{file}\t{pause}\t{group}\t{n}\t{right}\t{judged}\t{line}\t{bad}\t{seen}\t{acted}");
                }
            }
            foreach(string file in Directory.GetFiles("..","long*.txt").Select(x=>Path.GetFileNameWithoutExtension(x)!).Order())await Sessions(File.ReadAllLines("../"+file+".txt"),file,log);
            foreach(string r in Replies)log.WriteLine(r);
            log.WriteLine("END OF FLOW");
        }catch(Exception e){log.WriteLine("BROKEN "+e.ToString().ReplaceLineEndings(" "));Environment.ExitCode=1;}
    }
    static readonly System.Text.RegularExpressions.Regex Again=new(@"(?i)please (?:say|name|repeat|tell)|say (?:the whole|it again|that again|its name|the name)|try again|didn.t catch|not sure what you meant|be more specific|which one|name (?:one|the)|i only remember|i don.t have another");
    // Every turn of a long session counts, also after one that went wrong.
    async Task Sessions(string[] lines,string file,StreamWriter log){
        CancellationTokenSource? mic=null;string name="";int n=0;bool waited=false;var pauses=new[]{7,15,30,11,50,20};
        foreach(string line in lines){
            if(line.Length==0 || line[0]=='#')continue;
            if(line.StartsWith("== ")){mic?.Cancel();mic=Begin();name=line[3..];n=0;continue;}
            if(line[0]=='!'){waited|=line.StartsWith("!wait");Event(line);continue;}
            var part=line.Split(" > ");
            // "Stop" also ends listening. The person starts it again.
            if(mic!.IsCancellationRequested){mic=new();live=mic;}
            // An answer is up for some seconds, and its words are kept for half a minute.
            int pause=pauses[n++%pauses.Length];
            var (got,reply)=await Say(part[0],pause,mic!,n>1 && pause<40 && !waited);waited=false;
            bool model=SpokenProbe.Models.Count>0;
            // Pressing a control that says this. No AI model is asked for the words.
            if(got=="" && SpokenProbe.Models.FirstOrDefault(x=>x.StartsWith("operate:")) is {} press)got=press;
            bool ok=part[1].Split('/').Any(w=>w=="-"?got=="":w[0]=='?'?got=="" && reply.Contains(w[1..],StringComparison.OrdinalIgnoreCase):got.Equals(w,StringComparison.OrdinalIgnoreCase));
            string how=got=="" && Again.IsMatch(reply) && !(ok && part[1].Contains('?'))?"ASKED":ok?"RIGHT":got!=""?"ACTED":model?"MODEL":"LOST";
            log.WriteLine($"TURN\t{file}\t{name}\t{n}\t{how}\t{part[0]}\t{part[1]}\t{got}{(model?" {model}":"")}\t{(got==""?Answer.Text.ReplaceLineEndings(" "):"")}");
            if(mode==4){DropReview();await Idle(mic!);}
        }
        live=null;mic?.Cancel();
    }
    // Every answer, for the check of the words GODVIEW says.
    readonly List<string> Replies=new(),lastAnswers=new();
    async Task<(string Got,string Reply)> Say(string words,int pause,CancellationTokenSource mic,bool floats){
            World.Shift+=pause*1000L;
            World.Floats=floats;
            SpokenProbe.Effects.Clear();SpokenProbe.Models.Clear();Answer.Text="";
            if(live==null){live=mic;}
#if POINTING
            Gesture(words);
#endif
#if FILES
            var tree=World.Tree();
#endif
            // "<click>" presses the button of the card, which brings GODVIEW's own window to the front.
            if(words=="<click>"){World.Now.Focus="own";CardActionClick(this,new());}
            else if(full is {} second){full=null;int heardAs=++phrase;var sound=new float[4800];StampTurn(heardAs,sound);await FinalizeWords(words,sound,heardAs,mic.Token,null,speechEpoch,null,()=>Task.FromResult(second));}
            else DeliverWords(StampDelivery(),words,true,[],mic.Token);
            await Idle(mic);
#if FILES
            if(World.Changed(tree) is {} files)SpokenProbe.Act(files);
#endif
            var effects=SpokenProbe.Effects.Select(World.OneSpelling).ToArray();
            string got=string.Join("+",effects),reply=Answer.Text+" "+PillText.Text+(cardNote?" "+CardText.Text:"");
            string own=Answer.Text;
            // The AI model isn't here, and some parts of the PC are only named by one word.
            bool stand=SpokenProbe.Models.Count>0 || own is "Answer." or "Tab." or "Read." or "Playing." or "Done.";
            List<string> bad=stand?[]:AnswerRules.Turn(words,got,SpokenProbe.Models.Count>0,own,PillText.Text,lastAnswers);
            lastAnswers.Add(own);
            Replies.Add($"REPLY\t{words}\t{got}\t{string.Join("+",SpokenProbe.Models.Select(x=>x.Split(':')[0]))}\t{own.ReplaceLineEndings(" / ")}\t{PillText.Text}\t{string.Join("; ",bad)}");
            return (got,reply);
    }
    string? full;
    void Event(string turn){
                var x=turn[1..].Split(' ',2);var w=World.Now.All.FirstOrDefault(w=>w.App==x[^1]);
                switch(x[0]){
                    case "front":World.Now.Raise(w!);break;
                    case "gone":World.Now.All.Remove(w!);break;
                    case "open":World.Now.After("app:"+x[1]);break;
                    case "screens":World.Now.Screens=int.Parse(x[1]);foreach(var each in World.Now.All)each.Screen=Math.Min(each.Screen,World.Now.Screens);break;
                    case "radios":foreach(bool wifi in new[]{true,false})((SpokenWindows)windows).Power[wifi]=[x[1]=="off"?RadioPower.Off:RadioPower.On];break;
                    case "automatic":Navigate.IsChecked=x[1]=="on";break;
#if POINTING
                    case "mouse":mouse=x[1];break;
#endif
#if FILES
                    case "files":World.Now.Files();break;
#endif
                    // Which screen a window is on, where the mouse is, what has the front, and who the voice sounds like.
                    case "on":{var to=x[1].Split(' ');World.Now.All.First(w=>w.App==to[0]).Screen=int.Parse(to[1]);break;}
                    case "pointer":World.Now.Mouse=int.Parse(x[1]);break;
                    case "focus":if(World.Now.Focus=="")World.Now.Last=World.Now.Front;World.Now.Focus=x[1]=="window"?"":x[1];break;
                    case "leaves":World.Now.Leaves=true;break; // After a close nothing is selected.
                    case "full":full=x[1]=="-"?"":x[1];break; // What the second reader hears of the next sentence.
#if SPOKENYES
                    case "voice":World.Who=Enum.Parse<SpokenYes.Voice>(x[1],true);break;
#else
                    case "voice":break;
#endif
                    case "sound":SpokenProbe.Sound=x[1]=="on";break;
                    case "wait":World.Shift+=int.Parse(x[1])*1000L;break;
                    default:throw new InvalidDataException(turn);
                }
    }
    CancellationTokenSource Begin(){
        StopSession();EndTurn();ResetTurns();ClearQueuedSpeech();
        SpokenProbe.Sound=false;World.Now=new();full=null;
#if SPOKENYES
        World.Who=SpokenYes.Voice.Unclear;
#endif
        SpokenProbe.After=e=>World.Now.After(World.OneSpelling(e));recentMinimized=null;SpokenProbe.Fresh?.Invoke(this);
        lastAnswers.Clear();var mic=new CancellationTokenSource();live=mic;previous=World.Now.Front;
        recent=lastLive=earlyDone=echo=priorSpeech="";issuedAt=echoEnd=0;negativeUntil=0;recentPage=null;restoredLinks=null;pendingChoice=null;lastSpoken=null;standby=false;
        FreshConversation();Navigate.IsChecked=true;
        return mic;
    }
    async Task<(string Bad,string Seen,int Judged,int Right,int Acted)> Converse(string line,int pause){
        using var mic=Begin();
        string bad="";var seen=new List<string>();int judged=0,right=0,acted=0;
        foreach(string turn in line.Split(" | ")){
            if(turn[0]=='!'){Event(turn);continue;}
            var part=turn.Split(" > ");string want=part[1];
            var (got,reply)=await Say(part[0],pause,mic,judged+seen.Count>0);
            seen.Add((got==""?"nothing":got)+(SpokenProbe.Models.Count>0?" {model}":"")+(got=="" || want[0]=='?'?" “"+Answer.Text+"”":""));
            if(want=="*")continue;
            judged++;
            bool ok=want=="-"?got=="":want[0]=='?'?got=="" && (SpokenProbe.Models.Count==0 || mode==4) && // A card looks like model work to the stand-in.
                 reply.Contains(want[1..],StringComparison.OrdinalIgnoreCase):
                want.Split('/').Select(w=>w=="-"?"":w).Contains(got,StringComparer.OrdinalIgnoreCase);
            if(ok)right++;else{if(bad=="")bad=part[0];if(got!="")acted++;}
            if(mode==4){DropReview();await Idle(mic);}
        }
        live=null;mic.Cancel();
#if FILES
        World.Sweep();
#endif
        return (bad,string.Join(" | ",seen),judged,right,acted);
    }
#if POINTING
    // "!mouse Word 3000,500": the next sentence is said with the mouse on Word at first and at that spot from "over" on.
    string? mouse;WordTime[]? said;
    partial void HeardWords(float[] samples,ref WordTime[]? words)=>words=said;
    void Gesture(string text){
        trail.Clear();said=null;
        if(mouse is not {} way)return;
        mouse=null;
        var words=text.Split(' ');long start=World.Ticks-words.Length*300-500;
        said=[..words.Select((w,i)=>new WordTime(w,start+i*300,start+i*300+260,PointedWords.Known))];
        Point Spot(string s)=>
#if FILES
            s.Contains('/')?World.Now.Row(s):
#endif
            World.Now.All.FirstOrDefault(w=>w.App==s) is {} w?new(w.Area.X+w.Area.Width/2,w.Area.Y+w.Area.Height/2):new(int.Parse(s.Split(',')[0]),int.Parse(s.Split(',')[1]));
        var stops=way.Split(' ').Select(Spot).ToArray();
        // The last "there" is one word before the end when "please" follows.
        int first=Array.FindIndex(words,w=>w is "this" or "that" or "it" or "the"),last=Array.FindLastIndex(words,w=>w.StartsWith("there") || w.StartsWith("here") || w is "that" or "this");
        double from=start+first*300+300,to=start+last*300-40;
        for(long t=start-800;t<World.Ticks;t+=30){
            double f=Math.Clamp((t-from)/Math.Max(60,to-from),0,1)*(stops.Length-1);int k=Math.Min((int)f,stops.Length-1);f-=k;
            // The mouse rests, then moves quickly.
            f=k+1<stops.Length?Math.Clamp((f-.45)/.5,0,1):0;Point a=stops[k],b=stops[Math.Min(k+1,stops.Length-1)],p=new((int)(a.X+(b.X-a.X)*f),(int)(a.Y+(b.Y-a.Y)*f));
            trail.Add(t,p,()=>World.Now.All.FirstOrDefault(w=>!w.Min && w.Area.Contains(p)) is {} w?new Desktop.Pointing(w.H,p,w.Area,t,(uint)w.H,w.Page):null);
        }
    }
#endif
    void DropReview(){EndTurn();State(1,"Listening");}
#if !CONVERSATION
    void FreshConversation(){}
#else
    void FreshConversation()=>conversation.Clear();
#endif
}
