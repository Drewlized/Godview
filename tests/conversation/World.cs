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
        internal int Screen=screen;internal bool Min,Max;internal Rectangle Area=new((screen-1)*1920+100+(int)(h%4)*330,120+(int)(h%3)*160,300,240);internal string Page=browser?"Example Domain":"Notes";
    }
    internal static World Now=new();
    internal static bool Floats;
    internal static long Shift;
    internal static long Ticks=>Environment.TickCount64+Interlocked.Read(ref Shift);
    internal readonly List<Win> All=[];
    internal int Screens=2;nint next=100;
    internal World(){Add("Chrome","chrome",1,true);Add("Notepad","notepad",1);Add("Word","winword",1);Add("Spotify","spotify",2);}
    Win Add(string app,string process,int screen,bool browser=false){var w=new Win(++next,app,process,screen,browser);All.Add(w);return w;}
    internal Win? At(nint h)=>All.FirstOrDefault(w=>w.H==h);
    internal nint Front=>All.FirstOrDefault(w=>!w.Min)?.H??0;
    internal string Title(nint h)=>At(h) is {} w?w.Page+" - "+(w.Browser?"Google Chrome":w.App):"";
    internal bool Visible(nint h)=>At(h) is {Min:false};
    internal bool Browser(nint h)=>At(h)?.Browser==true;
    internal nint FrontOn(int screen)=>All.FirstOrDefault(w=>!w.Min && w.Screen==screen)?.H??throw new InvalidOperationException("Choose a visible app on Display "+screen+" first.");
    internal string Label(nint h)=>At(h) is {Min:false} w?"Display "+w.Screen:"No window";
    internal bool Is(string name,int pid)=>All.Any(w=>(int)w.H==pid && Called(w,name));
    static bool Called(Win w,string name)=>name.Equals(w.App,StringComparison.OrdinalIgnoreCase) || name.Equals("Google "+w.App,StringComparison.OrdinalIgnoreCase) || name.Equals("Microsoft "+w.App,StringComparison.OrdinalIgnoreCase);
    internal Desktop.Monitor[] Monitors()=>Enumerable.Range(1,Screens).Select(n=>new Desktop.Monitor(n,"DISPLAY"+n,new Rectangle((n-1)*1920,0,1920,1080),n==1)).ToArray();
    internal static int Screen(string q,nint h)=>Desktop.RequestedNumber(q,Now.At(h)?.Screen??1);
    internal void Raise(Win w){w.Min=false;All.Remove(w);All.Insert(0,w);}
    internal void Lower(Win w){All.Remove(w);All.Add(w);}
#if CONVERSATION
    internal Desktop.WindowFact? Fact(nint h)=>At(h) is {} w?new(w.H,(uint)w.H,w.Process,w.Process,w.App,w.Browser,w.Min,w.Max,w.Screen,Screens,w.Area):null;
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
            case "close":All.Remove(w);reply="Closed "+w.App+".";break;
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
    internal string Close(nint target,string goal){
        if(At(target) is not {} w)return "I couldn’t identify a target window.";
        if(goal.EndsWith("tab") || w.Browser && goal is "it" or "this" or "that")return SpokenProbe.Act("tab:close","Requested tab close.");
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
        var x=effect.Split(':',3);
        Win Chrome(){var w=All.FirstOrDefault(w=>w.Browser)??Add("Chrome","chrome",1,true);Raise(w);return w;}
        if(x[0]=="app"){
            string app=x[1].Replace("Google ","").Replace("Microsoft ","");
            Raise(All.FirstOrDefault(w=>w.App==app)??Add(app,app=="Paint"?"mspaint":app.ToLowerInvariant(),1));
        }
        else if(x[0]=="site")Chrome().Page=x[1];
        else if(x[0]=="search")Chrome().Page=x[^1]+" - "+x[1];
    }
    internal static string OneSpelling(string effect){
        string e=Regex.Replace(effect.Trim(),@"[.!?]+$","");
        if(Regex.Match(e,@"^path:https://www\.google\.com/search\?q=(.+)$") is {Success:true} asked)return "search:Google:"+Uri.UnescapeDataString(asked.Groups[1].Value);
        if(Regex.Match(e,@"^path:https://www\.youtube\.com/results\?search_query=(.+)$") is {Success:true} watched)return "search:YouTube:"+Uri.UnescapeDataString(watched.Groups[1].Value);
        foreach(var (path,app) in new[]{(@"\\notepad\.exe$","Notepad"),(@"\\calc\.exe$","Calculator"),(@"\\mspaint\.exe$","Paint"),(@"\\explorer\.exe$","File Explorer"),(@"microsoft-edge:$","Microsoft Edge")})
            e=Regex.Replace(e,"(?i)^path:.*"+path,"app:"+app);
        return e switch{"unmute"=>"volume:unmute","tab:close"=>e,_=>Regex.Replace(e,"^key:Escape$","key:Esc")};
    }
}
public partial class Popup
{
    internal Desktop.WindowMemory? LastMinimized{get=>recentMinimized;set=>recentMinimized=value;}

    async Task Flow(){
        using var log=new StreamWriter("verification.txt"){AutoFlush=true};
        try{
            // The person takes about this long before the next request. The longer pause is past the time for corrections.
            foreach(string file in new[]{"conversations","fresh","answer","pointing"})foreach(int pause in new[]{6,20}){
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
            log.WriteLine("END OF FLOW");
        }catch(Exception e){log.WriteLine("BROKEN "+e.ToString().ReplaceLineEndings(" "));Environment.ExitCode=1;}
    }
    async Task<(string Bad,string Seen,int Judged,int Right,int Acted)> Converse(string line,int pause){
        StopSession();EndTurn();ResetTurns();ClearQueuedSpeech();
        SpokenProbe.Sound=false;World.Now=new();SpokenProbe.After=e=>World.Now.After(World.OneSpelling(e));recentMinimized=null;SpokenProbe.Fresh?.Invoke(this);
        using var mic=new CancellationTokenSource();live=mic;previous=World.Now.Front;
        recent=lastLive=earlyDone=echo=priorSpeech="";issuedAt=echoEnd=0;negativeUntil=0;recentPage=null;restoredLinks=null;pendingChoice=null;lastSpoken=null;standby=false;
        FreshConversation();Navigate.IsChecked=true;
        string bad="";var seen=new List<string>();int judged=0,right=0,acted=0;
        foreach(string turn in line.Split(" | ")){
            if(turn[0]=='!'){
                var x=turn[1..].Split(' ',2);var w=World.Now.All.FirstOrDefault(w=>w.App==x[1]);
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
                    case "sound":SpokenProbe.Sound=x[1]=="on";break;
                    case "wait":World.Shift+=int.Parse(x[1])*1000L;break;
                    default:throw new InvalidDataException(turn);
                }
                continue;
            }
            var part=turn.Split(" > ");string want=part[1];
            World.Shift+=pause*1000L;
            World.Floats=judged+seen.Count>0;
            SpokenProbe.Effects.Clear();SpokenProbe.Models.Clear();Answer.Text="";
            if(live==null){live=mic;}
#if POINTING
            Gesture(part[0]);
#endif
            DeliverWords(StampDelivery(),part[0],true,[],mic.Token);
            await Idle(mic);
            var effects=SpokenProbe.Effects.Select(World.OneSpelling).ToArray();
            string got=string.Join("+",effects),reply=Answer.Text+" "+PillText.Text;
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
        Point Spot(string s)=>World.Now.All.FirstOrDefault(w=>w.App==s) is {} w?new(w.Area.X+w.Area.Width/2,w.Area.Y+w.Area.Height/2):new(int.Parse(s.Split(',')[0]),int.Parse(s.Split(',')[1]));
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
