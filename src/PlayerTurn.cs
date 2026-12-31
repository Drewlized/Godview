using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

public static partial class Desktop
{
    /// <summary>The video in front: its picture and its controls. Only what stands on the picture or right next to it counts, so "Settings" of the page is never pressed.</summary>
    sealed class PlayerView(nint h,CancellationToken ct,Action guard)
    {
        internal sealed record Part(AutomationElement Node,string Name,ControlType Kind,Rectangle Box,string Id);
        internal Rectangle Film;internal int Players;
        internal string Stands="";
        List<Part> all=new();
        AutomationElement page=null!;

        internal bool Find(){
            page=WebPage(h);
            var buttons=PlayerButtons(page);
            Point? mouse=GetCursorPos(out var at) && TopAt(at)==h?at:null;
            var last=lastPlayer.Window==h && Environment.TickCount64-lastPlayer.At<600000?lastPlayer.Player:Rectangle.Empty;
            var films=Pictures(page);var found=buttons.Select(b=>b.Seen).ToArray();
            (Film,Players)=PlayerNames.Meant(found,films,mouse,last);
            int shown=PlayerNames.Shown(found,films,mouse,last);
            Stands=shown<0?"":found[shown].Says=="play"?"pause":"play";
            if(!Film.IsEmpty)Read();
            return !Film.IsEmpty;
        }
        internal void Read(){
            var cache=new CacheRequest();
            foreach(var p in new[]{AutomationElement.NameProperty,AutomationElement.ControlTypeProperty,AutomationElement.IsEnabledProperty,AutomationElement.BoundingRectangleProperty,AutomationElement.RuntimeIdProperty})cache.Add(p);
            AutomationElement[] found;
            using(cache.Activate())found=Controls(page,ControlType.Button,ControlType.MenuItem,ControlType.CheckBox,ControlType.RadioButton,ControlType.ListItem,ControlType.Slider,ControlType.ComboBox,ControlType.SplitButton,ControlType.Hyperlink);
            all=found.Where(e=>e.Cached.IsEnabled && e.Cached.BoundingRectangle is {IsEmpty:false,Width:>=2,Height:>=2}).Select(e=>new Part(e,e.Cached.Name??"",e.Cached.ControlType,Whole(e.Cached.BoundingRectangle),
                string.Join('.',(int[])e.GetCachedPropertyValue(AutomationElement.RuntimeIdProperty)))).ToList();
        }
        bool Near(Part p){var r=Film;r.Inflate(90,90);return r.IntersectsWith(p.Box);}
        // "More" right under a video opens its description on many pages. On the picture it belongs to the player.
        bool Its(Part p){var r=Film;r.Inflate(6,6);return r.Contains(p.Box) || !PlayerParts.General(p.Name);}
        internal Part? One(Func<string,bool> name,params ControlType[] kinds)=>all.Where(p=>Near(p) && (kinds.Length==0 || kinds.Contains(p.Kind)) && name(p.Name)).OrderBy(p=>Film.Contains(p.Box)?0:1).FirstOrDefault();
        internal Part? Anywhere(Func<string,bool> name)=>all.Where(p=>p.Kind!=ControlType.Slider && name(p.Name)).OrderBy(p=>!Film.IsEmpty && Near(p)?0:1).FirstOrDefault();
        internal Part? Slider(Func<string,bool> name)=>One(name,ControlType.Slider);
        /// <summary>Presses once. An entry of a menu gets the keyboard and Enter: the browsers' own menus don't take a press through Windows.</summary>
        internal void Press(Part p,bool menu=false){
            guard();ct.ThrowIfCancellationRequested();
            if((p.Node.Current.Name??"")!=p.Name)throw Error("The player changed. I stopped before pressing.");
            if(menu || p.Kind==ControlType.MenuItem){
                RequireFocus(h);
                try{p.Node.SetFocus();}catch(InvalidOperationException){}
                for(int i=0;i<10 && !p.Node.Current.HasKeyboardFocus;i++)if(ct.WaitHandle.WaitOne(30))ct.ThrowIfCancellationRequested();
                if(p.Node.Current.HasKeyboardFocus){guard();RequireFocus(h);Send(Key(13),Key(13,2));return;}
            }
            if(p.Node.TryGetCurrentPattern(InvokePattern.Pattern,out var press))((InvokePattern)press).Invoke();
            else if(p.Node.TryGetCurrentPattern(TogglePattern.Pattern,out var toggle))((TogglePattern)toggle).Toggle();
            else if(p.Node.TryGetCurrentPattern(SelectionItemPattern.Pattern,out var pick))((SelectionItemPattern)pick).Select();
            else throw Error("That player control isn’t available.");
        }
        internal static bool? On(Part p){
            try{return p.Node.TryGetCurrentPattern(TogglePattern.Pattern,out var t)?((TogglePattern)t).Current.ToggleState==ToggleState.On:p.Node.TryGetCurrentPattern(SelectionItemPattern.Pattern,out var s)?((SelectionItemPattern)s).Current.IsSelected:null;}
            catch(Exception e)when(Unreadable(e)){return null;}
        }
        /// <summary>The menus that opened on the picture after a press. What else is new on the page is left out.</summary>
        internal List<Part[]> Opened(Part from,bool menu=false){
            var before=all.Select(p=>p.Id+p.Name).ToHashSet();
            Press(from,menu);
            List<Part[]> seen=new();
            for(int i=0;i<12;i++){
                if(ct.WaitHandle.WaitOne(120))ct.ThrowIfCancellationRequested();
                Read();
                var fresh=all.Where(p=>!before.Contains(p.Id+p.Name)).ToArray();
                var now=PlayerParts.Menus(fresh.Select(p=>(p.Kind.ProgrammaticName.Replace("ControlType.",""),p.Name,p.Box)).ToArray(),Film).Select(m=>m.Select(k=>fresh[k]).ToArray()).ToList();
                // Two looks alike: the menu has stopped growing.
                if(now.Count>0 && now.Sum(m=>m.Length)==seen.Sum(m=>m.Length))return now;
                seen=now;
            }
            return seen;
        }
        /// <summary>The only menu that fits. Null when there is none, or more than one.</summary>
        internal static Part[]? Only(List<Part[]> menus,Func<string[],bool> fits)=>menus.Where(m=>fits(m.Select(p=>p.Name).ToArray())).Take(2).ToArray() is [var one]?one:null;
        Part? opener;
        /// <summary>The control with this name, from the bar of the player or from its settings menu.</summary>
        internal Part? Reach(Func<string,bool> name,Func<string,bool>? entry,out bool inMenu){
            inMenu=false;
            if(One(name) is {} direct){inMenu=direct.Kind==ControlType.MenuItem;return direct;}
            foreach(var button in all.Where(p=>Near(p) && (p.Kind==ControlType.Button || p.Kind==ControlType.SplitButton) && PlayerParts.Options(p.Name) && Its(p)).OrderBy(p=>PlayerParts.General(p.Name)?1:0).Take(2).ToArray()){
                opener=button;
                bool Fits(string n)=>name(n) || entry?.Invoke(n)==true;
                var found=Only(Opened(button),m=>m.Any(Fits))?.FirstOrDefault(p=>Fits(p.Name));
                if(found!=null){inMenu=true;return found;}
                Close();
            }
            return null;
        }
        /// <summary>Closes the settings menu again when it is still open.</summary>
        internal void Close(){
            if(opener is not {} button)return;
            opener=null;
            try{
                Read();
                if(all.Any(p=>p.Kind==ControlType.MenuItem && Near(p)) || button.Node.TryGetCurrentPattern(ExpandCollapsePattern.Pattern,out var e) && ((ExpandCollapsePattern)e).Current.ExpandCollapseState==ExpandCollapseState.Expanded)
                    Press(button);
            }catch(Exception e)when(Unreadable(e) || e is InvalidOperationException){}
        }
        internal bool Wait(Func<bool> done,int ms)=>Until(done,ms,ct);
    }

    /// <summary>Whether the page in front shows more than one video. Windows knows only one of them.</summary>
    internal static bool SeveralPlayers(nint h){
        try{
            var page=WebPage(h);
            return PlayerNames.Meant(PlayerButtons(page).Select(b=>b.Seen).ToArray(),Pictures(page),null,Rectangle.Empty).Players>1;
        }catch(Exception e)when(Unreadable(e)){return false;}
    }
    static HashSet<nint> WindowsOfProgram(nint h){
        GetWindowThreadProcessId(h,out uint pid);var list=new HashSet<nint>();
        EnumWindows((w,_)=>{GetWindowThreadProcessId(w,out uint own);if(own==pid && IsWindowVisible(w))list.Add(w);return true;},0);
        return list;
    }
    static bool SmallVideo(nint w)=>Regex.IsMatch(Name(w),@"(?i)^(?:picture[- ]in[- ]picture|bild[- ]im[- ]bild|imagen en imagen|image dans l.image|画中画|ピクチャー ?イン ?ピクチャー)$");

    /// <summary>What a request does with the player of the page in front. Null when the page shows no player or has no control for it.</summary>
    /// <param name="rate">The speed as Windows hears it from the browser. Null or 0 when it doesn't say.</param>
    internal static string? PlayerOnPage(nint h,PlayerJob job,Func<double?> rate,CancellationToken ct,Action guard){
        if(!Browser(h))return null;
        PlayerView? view=null;
        try{
            Focus(h);
            if(job.Do==PlayerDo.Pip && !job.On)return CloseSmallVideo(h,ct,guard);
            view=new PlayerView(h,ct,guard);
            bool film=view.Find();
            if(!film && job.Do is not (PlayerDo.Episode or PlayerDo.SkipPart))return null;
            switch(job.Do){
                case PlayerDo.Skip or PlayerDo.GoTo:return SkipOnPage(view,job);
                case PlayerDo.Speed:return SpeedOnPage(view,job,rate);
                case PlayerDo.Captions:return CaptionsOnPage(view,job.On);
                case PlayerDo.Mute:{
                    if(view.One(n=>PlayerParts.Mute(n,job.On),ControlType.Button,ControlType.CheckBox) is not {} button)return view.One(n=>PlayerParts.Mute(n,!job.On),ControlType.Button)!=null?job.On?"The video is already muted.":"The video isn’t muted.":null;
                    view.Press(button);
                    return view.Wait(()=>{view.Read();return view.One(n=>PlayerParts.Mute(n,!job.On))!=null;},1500)?job.On?"The video is muted.":"The video has sound again.":"I pressed the sound button once, but nothing changed.";
                }
                case PlayerDo.Volume:{
                    if(view.Slider(PlayerParts.Volume) is not {} bar || !bar.Node.TryGetCurrentPattern(RangeValuePattern.Pattern,out var p))return null;
                    var range=(RangeValuePattern)p;var is_=range.Current;
                    if(is_.IsReadOnly || is_.Maximum<=is_.Minimum)return null;
                    double now=(is_.Value-is_.Minimum)/(is_.Maximum-is_.Minimum)*100,to=Math.Clamp(job.Step?now+job.Amount:job.Amount,0,100);
                    guard();ct.ThrowIfCancellationRequested();
                    try{range.SetValue(is_.Minimum+(is_.Maximum-is_.Minimum)*to/100);}catch(InvalidOperationException){return null;}
                    // A page that draws its own slider doesn't take a value. The volume mixer does it then.
                    return view.Wait(()=>Math.Abs((range.Current.Value-is_.Minimum)/(is_.Maximum-is_.Minimum)*100-to)<2,600)?$"The video’s volume is {Math.Round(to)}%.":null;
                }
                case PlayerDo.Pip:return SmallVideoOnPage(h,view,ct);
                default:return NextOnPage(h,view,job,film);
            }
        }catch(Exception e)when(e is ElementNotAvailableException or COMException){return null;}
    }
    static string? SkipOnPage(PlayerView view,PlayerJob job){
        if(view.Slider(PlayerParts.Seek) is {} bar && bar.Node.TryGetCurrentPattern(RangeValuePattern.Pattern,out var p)){
            var range=(RangeValuePattern)p;var line=range.Current;
            // Some bars count from 0 to 1 or to 100 instead of in seconds. The browsers' own ones never do.
            bool seconds=line.Maximum is not (1 or 100 or 1000) || Regex.IsMatch(bar.Name,"(?i)^(?:video|audio) time scrubber$");
            if(!line.IsReadOnly && line.Maximum>line.Minimum && seconds){
                double to=Math.Clamp(job.Do==PlayerDo.GoTo?job.Amount:line.Value+job.Amount,line.Minimum,line.Maximum);
                if(job.Do==PlayerDo.GoTo && job.Amount>line.Maximum)return $"It is only {PlayerJob.Clock(line.Maximum)} long.";
                try{range.SetValue(to);}catch(InvalidOperationException){}
                if(view.Wait(()=>Math.Abs(range.Current.Value-to)<3,900))return $"Now at {PlayerJob.Clock(to)}.";
            }
        }
        if(job.Do!=PlayerDo.Skip)return null;
        // "Skip forward 10 seconds" three times is 30 seconds.
        int way=Math.Sign(job.Amount);
        if(view.One(n=>PlayerParts.Jump(n)*way>0 && Math.Abs(job.Amount)%PlayerParts.Jump(n)==0 && Math.Abs(job.Amount/PlayerParts.Jump(n))<=12,ControlType.Button) is not {} button)return null;
        int times=(int)Math.Abs(job.Amount/PlayerParts.Jump(button.Name));
        for(int i=0;i<times;i++){view.Press(button);Thread.Sleep(90);}
        return $"I pressed “{BestChoice.Short(button.Name,44)}” {(times==1?"once":times+" times")}.";
    }
    static string? SpeedOnPage(PlayerView view,PlayerJob job,Func<double?> rate){
        try{
            if(view.Reach(PlayerParts.Speed,null,out bool menu) is not {} entry)return null;
            if(PlayerView.Only(view.Opened(entry,menu),PlayerParts.Speeds) is not {} list)return "I opened the speed control, but I can’t tell for sure which entries are the speeds, so I pressed none.";
            var values=list.Select(p=>PlayerJob.Option(p.Name)).ToArray();
            double now=rate() is >0 and double told?told:Enumerable.Range(0,list.Length).Where(i=>values[i]!=null && PlayerView.On(list[i])==true).Select(i=>values[i]!.Value).FirstOrDefault(1);
            int pick=PlayerJob.PickSpeed(values,job,now);
            if(pick<0)return job.Step?$"It already plays at {PlayerJob.Times(now)}. The player doesn’t go {(job.Amount>0?"faster":"slower")}.":
                "This player only offers "+string.Join(", ",values.Where(v=>v!=null).Select(v=>v!.Value).Distinct().Order().Select(v=>v==1?"normal":PlayerJob.Times(v)))+".";
            double to=values[pick]!.Value;
            view.Press(list[pick],true);
            double? heard=null;
            if(view.Wait(()=>(heard=rate()) is >0 and double r && Math.Abs(r-to)<0.011,2500))return to==1?"Playing at normal speed.":$"Playing at {PlayerJob.Times(to)}.";
            // A video that stands still has no speed yet.
            return heard is >0 and double old?$"I chose {PlayerJob.Times(to)}, but it still plays at {PlayerJob.Times(old)}.":$"I chose {PlayerJob.Times(to)} in the player.";
        }finally{view.Close();}
    }
    static string? CaptionsOnPage(PlayerView view,bool on){
        const string Now="Captions are ";string so=on?"on.":"off.";
        try{
            if(view.Reach(PlayerParts.Captions,PlayerParts.CaptionEntry,out bool menu) is not {} button)return null;
            if(PlayerParts.NoCaptions(button.Name))return "This video has no captions.";
            bool? State(PlayerView.Part p)=>PlayerView.On(p)??PlayerParts.CaptionsOn(p.Name);
            if(!menu && State(button) is {} was){
                if(was==on)return Now+"already "+so;
                view.Press(button);
                // The button stays, or another one with the other name takes its place.
                return view.Wait(()=>{view.Read();return view.One(PlayerParts.Captions) is {} after && State(after)==on;},1500)?Now+so:"I pressed the captions button once, but it still says that they are "+(on?"off.":"on.");
            }
            // "Subtitles Off": the entry says how it stands.
            if(menu && !on && PlayerParts.EndsOff(button.Name))return Now+"already "+so;
            if(PlayerView.Only(view.Opened(button,menu),PlayerParts.Tracks) is not {} list)
                return menu?"I opened the captions menu, but I can’t tell for sure which entry is meant, so I pressed none.":"I pressed the captions button once. I can’t see whether they are "+so;
            // Another language is on already. It stays.
            if(on && list.Any(p=>PlayerView.On(p)==true && PlayerParts.Track([p.Name],true)==0))return Now+"already on.";
            int pick=PlayerParts.Track(list.Select(p=>p.Name).ToArray(),on);
            if(pick<0)return "The captions menu has no entry that turns them "+so;
            if(PlayerView.On(list[pick])==true)return Now+"already "+so;
            string name=list[pick].Name;
            view.Press(list[pick],true);
            return on?$"I chose “{BestChoice.Short(name,44)}” captions.":"I turned the captions off.";
        }finally{view.Close();}
    }
    static string? SmallVideoOnPage(nint h,PlayerView view,CancellationToken ct){
        if(WindowsOfProgram(h).Any(SmallVideo))return "The video is already in its small window.";
        var before=WindowsOfProgram(h);
        bool Came()=>WindowsOfProgram(h).Any(w=>!before.Contains(w) && SmallVideo(w));
        try{
            if(view.Reach(PlayerParts.Pip,null,out bool menu) is not {} button)return null;
            view.Press(button,menu);
            return Until(Came,3000,ct)?"The video plays in its small window.":"I pressed “"+BestChoice.Short(button.Name,44)+"” once, but no small window came.";
        }finally{view.Close();}
    }
    static string? CloseSmallVideo(nint h,CancellationToken ct,Action guard){
        nint small=Windows().Concat(WindowsOfProgram(h)).FirstOrDefault(SmallVideo);
        if(small==0)return "No video is in a small window.";
        var buttons=Controls(AutomationElement.FromHandle(small),ControlType.Button);
        var back=buttons.FirstOrDefault(b=>Regex.IsMatch(b.Current.Name??"","(?i)^(?:back to tab|zurück zum tab|volver a la pestaña)$"))??buttons.FirstOrDefault(b=>Regex.IsMatch(b.Current.Name??"","(?i)^(?:close|schließen|cerrar|exit picture[- ]in[- ]picture)$"));
        if(back==null)return "I found no button to close the small window.";
        guard();ct.ThrowIfCancellationRequested();Press(back);
        return Until(()=>!IsWindowVisible(small),2500,ct)?"The small window is closed.":"I pressed close once, but the small window is still there.";
    }
    static string? NextOnPage(nint h,PlayerView view,PlayerJob job,bool film){
        bool part=job.Do==PlayerDo.SkipPart;
        if(!film)view.Read();
        // These names say themselves what they do, so they count anywhere on the page.
        var button=view.Anywhere(n=>part?PlayerParts.Skip(n,(int)job.Amount):PlayerParts.Episode(n,job.Amount>0));
        if(button==null)return null;
        string before=Name(h)+"\n"+Val(WebPage(h));
        view.Press(button);
        bool Changed(){
            if(Name(h)+"\n"+Val(WebPage(h))!=before)return true;
            if(!part)return false;
            view.Read();return view.Anywhere(n=>n==button.Name)==null;
        }
        return view.Wait(Changed,part?2500:6000)?part?"Skipped.":job.Amount>0?"Next episode.":"Previous episode.":$"I pressed “{BestChoice.Short(button.Name,44)}” once, but I can’t see a change yet.";
    }

    // VLC says nothing to Windows about its films, so its own keys do it: Alt and Ctrl with the arrows for 10 seconds and a minute, "=" and "[" and "]" for the speed.
    internal static string? PlayerInVlc(nint h,PlayerJob job,CancellationToken ct,Action guard){
        if(!string.Equals(ProcessName(Check(h)),"vlc",StringComparison.OrdinalIgnoreCase))return null;
        void Tap(int key,int with=0,int flags=0){guard();ct.ThrowIfCancellationRequested();RequireFocus(h);if(with==0)Send(Key(key,flags),Key(key,flags|2));else Send(Key(with),Key(key,flags),Key(key,flags|2),Key(with,2));Thread.Sleep(40);}
        // Where a sign lies depends on the keyboard. 0 when it needs Shift or another key.
        static int Sign(char c){short k=VkKeyScan(c);return k==-1 || (k>>8)!=0?0:k&255;}
        if(job.Do==PlayerDo.Skip){
            int left=(int)Math.Round(Math.Abs(job.Amount)),arrow=job.Amount>0?0x27:0x25,all=0;
            if(left>1800)return null;
            Focus(h);
            for(;left>=60;left-=60,all+=60)Tap(arrow,0x11,1);
            for(;left>=10;left-=10,all+=10)Tap(arrow,0x12,1);
            for(;left>=3;left-=3,all+=3)Tap(arrow,0x10,1);
            return all==0?null:$"I told VLC to go {(job.Amount>0?"ahead":"back")} {all} seconds.";
        }
        if(job.Do==PlayerDo.Speed){
            int normal=Sign('='),up=Sign(']'),down=Sign('[');
            int steps=job.Step?(int)job.Amount*2:(int)Math.Round((job.Amount-1)*10);
            if(!job.Step && normal==0 || steps>0 && up==0 || steps<0 && down==0 || steps is >30 or <-8)return null;
            Focus(h);
            if(!job.Step)Tap(normal);
            for(int i=0;i<Math.Abs(steps);i++)Tap(steps>0?up:down);
            return job.Step?"I told VLC to play "+(steps>0?"faster.":"slower."):$"I told VLC to play at {PlayerJob.Times(1+steps/10.0)}.";
        }
        return null;
    }
    [DllImport("user32.dll",EntryPoint="VkKeyScanW",CharSet=CharSet.Unicode)] static extern short VkKeyScan(char sign);
}

internal static class PlayerPick
{
    internal sealed record Seen(string App,string Kind,bool Playing,bool Front);
    static readonly string[] browsers=["Chrome","Edge","Firefox","Brave","Opera","Vivaldi"];
    /// <summary>A program that shows one thing at a time, so its window doesn't have to carry the title.</summary>
    internal static bool Music(string app)=>app!="" && !browsers.Contains(app);
    /// <summary>The player that is meant, as a place in the list. -1: none. -2: more than one could be meant.</summary>
    internal static int Choose(IReadOnlyList<Seen> all,string said,bool frontOnly)
    {
        var left=Enumerable.Range(0,all.Count).ToList();
        if(said is not ("" or "music" or "video"))left=left.Where(i=>all[i].App.Replace(" ","").Equals(said.Replace(" ",""),StringComparison.OrdinalIgnoreCase)).ToList();
        else if(said!=""){
            // Browsers often don't say what they play. A music program is never the video.
            var fit=left.Where(i=>all[i].Kind==said).ToList();
            var maybe=left.Where(i=>all[i].Kind==said || all[i].Kind=="" && (said=="video")==browsers.Contains(all[i].App)).ToList();
            left=fit.Any(i=>all[i].Playing) || maybe.Count==0?fit:maybe;
        }
        if(left.Where(i=>all[i].Front).ToList() is {Count:>0} front && said is not "music")left=front;
        else if(frontOnly)return -1;
        if(left.Count>1 && left.Where(i=>all[i].Playing).ToList() is {Count:>0} playing)left=playing;
        return left.Count==0?-1:left.Count==1?left[0]:-2;
    }
}

public partial class Popup
{
    /// <summary>Speed, captions, volume, jumping, episodes and the small window of a player. Null when it isn't about one, or none is there.</summary>
    async Task<string?> PlayerJobTurn(string q,nint target,CancellationToken token,int traceId)
    {
        // "Next episode" was turned into "next song" for the music programs. A video page has its own button, so the person's words count here.
        var job=PlayerJob.Read(Actions.CommandText(asSaid.Said??"")) is {Do:PlayerDo.Episode} episode?episode:PlayerJob.Read(Actions.CommandText(q));
        if(job==null)return null;
        string? answer=await DoPlayerJob(job,target,token);
        if(answer!=null)Flow(traceId,"player "+job.Do.ToString().ToLowerInvariant());
        return answer;
    }
    async Task<string?> DoPlayerJob(PlayerJob job,nint target,CancellationToken token)
    {
        var (app,title,browser)=await Task.Run(()=>(Desktop.PlayerApp(target),Desktop.Name(target),Desktop.Browser(target)),token);
        var (list,seen)=await WindowsWork.Listed(app,title,token);
        // The page in front shows one, and it is the only one of this browser: its title is only another than the tab's.
        bool named=job.Player is not ("" or "music" or "video");
        bool here=!named?job.Player!="music":job.Player.Equals(app,StringComparison.OrdinalIgnoreCase);
        int pick=PlayerPick.Choose(seen,job.Player,false);
        var one=pick>=0?list[pick]:null;
        double? Rate()=>one is {} p && p.App==app?p.Times?.Rate:null;
        bool front=pick>=0 && seen[pick].Front;
        await TaskCheckpoint(token);
        Task<string?> OnPage()=>!browser || !here?Task.FromResult<string?>(null):Page();
        async Task<string?> Page()=>await Uncovered(target,token,()=>Desktop.PlayerOnPage(target,job,Rate,token,RequireReadyToDispatch)??"") is {Length:>0} said?said:null;
        bool vlc=app=="VLC" && here;
        string which(){
            var names=seen.Where(s=>s.Playing || !seen.Any(x=>x.Playing)).Select(s=>s.App).Distinct().ToArray();
            return names.Length>1?"Which one: "+string.Join(" or ",names)+"? Say it with the name.":"Two videos are open in "+names.FirstOrDefault("the browser")+". Put the one you mean in front.";
        }
        switch(job.Do){
            case PlayerDo.Skip or PlayerDo.GoTo:{
                if(vlc)return await Task.Run(()=>Desktop.PlayerInVlc(target,job,token,RequireReadyToDispatch),token);
                if(job.Do==PlayerDo.GoTo && !job.Sure && !front)return await OnPage();
                // Two players on one page: Windows knows only one of them.
                if(!front && await OnPage() is {} there)return there;
                if(front && browser && await Task.Run(()=>Desktop.SeveralPlayers(target),token) && await OnPage() is {} meant)return meant;
                if(pick==-2)return which();
                if(one==null)return job.Sure && job.Do==PlayerDo.Skip?"I found no video or music that is open.":null;
                return await WindowsWork.Skip(one,job,token)??await OnPage()??one.App+" doesn’t let me skip here.";
            }
            case PlayerDo.Speed:{
                if(vlc)return await Task.Run(()=>Desktop.PlayerInVlc(target,job,token,RequireReadyToDispatch),token);
                if(!job.Sure && !front && !browser)return null;
                if(one!=null && (front || job.Sure) && await WindowsWork.Speed(one,job,token) is {} set)return set;
                return await OnPage()??(front || job.Sure && one!=null?one!.App+" shows no speed control that I can use.":null);
            }
            case PlayerDo.Captions or PlayerDo.Pip:return await OnPage();
            case PlayerDo.SkipPart:return await OnPage();
            case PlayerDo.Episode:{
                if(await OnPage() is {} next)return next;
                // A page can tell Windows that it has a next one. Other players do that for their podcast already.
                return front && browser && one!.Can(job.Amount>0?"next":"previous")?await WindowsWork.Step(one,job.Amount>0?"next":"previous",token):null;
            }
            default:{
                if(await OnPage() is {} set)return set;
                if(pick==-2)return which();
                string program=one?.App??(browser && here || vlc || named && job.Player.Equals(app,StringComparison.OrdinalIgnoreCase)?app:named?job.Player:"");
                if(program=="")return null;
                return await Task.Run(()=>PlayerSound(program,job),token);
            }
        }
    }
    static string? PlayerSound(string program,PlayerJob job)
    {
        bool Fits(string process)=>WindowsHardware.AppName(process).Equals(program,StringComparison.OrdinalIgnoreCase);
        (float Level,bool Muted)? now;
        try{
            now=OtherSound.Mixer(Fits,(level,muted)=>job.Do==PlayerDo.Mute?(level,job.On):((float)Math.Clamp(job.Step?level+job.Amount/100:job.Amount/100,0,1),job.Amount>0?false:muted));
        }catch(Exception e)when(e is COMException or InvalidCastException){return null;}
        if(now is not {} got)return null;
        string name=char.ToUpperInvariant(program[0])+program[1..];
        return got.Muted?name+" is muted.":job.Do==PlayerDo.Mute?name+" has sound again.":$"{name} is at {Math.Round(got.Level*100)}% in the volume mixer.";
    }
}
