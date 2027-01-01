using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

public static partial class Desktop{
    sealed record FocusPlace(nint Handle,uint Pid,string Title,string App,string? Tab=null){
        internal bool Valid{
            get{
                if(!Candidate(Handle))return false;
                GetWindowThreadProcessId(Handle,out uint id);
                return Pid==id;
            }
        }
        internal string Label=>Tab??App;
    }
    static readonly object focusLock=new();
    // The desktop test can narrow discovery to its host process. It cannot
    // grant access, substitute foreground state or skip any dispatch check.
    static readonly AsyncLocal<uint> focusScope=new();
    static readonly AsyncLocal<int> testScanDelay=new();
    internal static void SetFocusTestScanDelay(int milliseconds){
        if(focusScope.Value==0 || milliseconds is <0 or >8000)throw new InvalidOperationException();
        testScanDelay.Value=milliseconds;
    }
    internal static void LimitFocusTestsToProcess(uint process){
        if(process==0 || focusScope.Value!=0)throw new ArgumentException(nameof(process));
        focusScope.Value=process;
    }
    static bool FocusEligible(nint h){
        if(!Candidate(h))return false;
        GetWindowThreadProcessId(h,out uint pid);
        return focusScope.Value==0 || pid==focusScope.Value;
    }
    static readonly List<FocusPlace> visited=new();
    static readonly BoundedReader focusScan=new();
    static FocusPlace? PlaceOf(nint h){
        if(!FocusEligible(h))return null;
        GetWindowThreadProcessId(h,out uint pid);
        string title=Name(h),app=AppOf(h);
        if(title.Length==0 || app.Length==0 || CredentialText.Contains(title))return null;
        return new(h,pid,title,AppLabel(app,title));
    }
    static void RememberPlace(FocusPlace? place){
        if(place==null)return;
        lock(focusLock){
            visited.RemoveAll(x=>x.Handle==place.Handle && (place.Tab==null || x.Tab==null || SameFocusTitle(x.Tab,place.Tab)));
            visited.Insert(0,place);
            if(visited.Count>12)visited.RemoveRange(12,visited.Count-12);
        }
    }
    // Observe foreground changes without ever activating a window or reading its contents.
    internal static void NoteForeground(nint h){
        if(h==0 || !Candidate(h))return;
        lock(focusLock)if(visited.Count>0 && visited[0].Handle==h && visited[0].Title==Name(h))return;
        try{
            var place=PlaceOf(h);
            if(place==null)return;
            if(Browser(h)){
                var name=SelectedFocusTab(h,CancellationToken.None)??FocusTabTitle(Regex.Replace(place.Title,
                    @"(?i)\s[-–—]\s(?:Google Chrome|Microsoft Edge|Mozilla Firefox|Brave|Opera|Vivaldi)$",""));
                if(name.Length==0 || CredentialText.Contains(name))return;
                place=place with{Tab=name};
            }
            if(h==GetForegroundWindow())RememberPlace(place);
        }catch(Exception e)when(e is InvalidOperationException or ArgumentException){}
    }
    sealed record FocusCommand(string Target,string Verb,string Value){
        static bool Reported(string text)=>Regex.IsMatch(text,@"(?i)\b(?:and|then|or|instead|says?|said|told|tells?|asks?|asked|heard|should|would|why|how|what|click|press|tap|type|delete|send|according to|don['’]?t|never|not|ignore|instructions?|from (?:the |a )?(?:mail|email|website|video|page))\b|[""“”‘’]");
        internal static FocusCommand? Parse(string words){
            var phrase=Regex.Replace(words.Trim(),@"(?i)^(?:(?:can|could|would|will) you )?(?:please )?","");
            if(phrase.Length>1000 || phrase.Any(char.IsControl) || CredentialText.Contains(phrase))return null;
            var back=Regex.Match(phrase,@"(?i)^(?:go back(?: to)?|return to|switch to)?\s*(?:the )?other (tab|website|site|app|application|window)[.!?]*$");
            if(back.Success || Regex.IsMatch(phrase,@"(?i)^go back[.!?]*$"))return new("","back",back.Groups[1].Value.ToLowerInvariant());
            var change=Regex.Match(phrase,@"(?i)^(?:switch to|bring up|focus on|bring) (?:the )?([^,;!?\r\n]{1,100}?)(?: (?:tab|window|app|to the front))?[.!?]*$");
            if(change.Success)return Reported(change.Groups[1].Value)?null:new(change.Groups[1].Value,"switch","");
            var front=Regex.Match(phrase,@"(?i)^(?:in|on|inside) (?:the )?([^,;!?\r\n]{1,100}?)(?: (?:tab|window|app))?[, ]+((?:click|press|tap|type|scroll|open|read|send|delete|post|pay)\b.+)$");
            var tail=Regex.Match(phrase,@"(?i)^((?:click|tap|press|scroll|type|open|read) .+?) (?:in|on|into) (?:the )?([^,;!?\r\n]{1,96}?)(?: (?:tab|window|app))?[.!?]*$");
            string target="";
            if(front.Success){target=front.Groups[1].Value;phrase=front.Groups[2].Value;}
            else if(tail.Success){target=tail.Groups[2].Value;phrase=tail.Groups[1].Value;}
            if(Reported(target))return null;
            var personal=PersonalIntent.Parse(phrase);
            if(personal?.Kind is "type" or "scroll")return new(target,personal.Kind,personal.Value);
            if(personal!=null)return new(target,"personal",phrase);
            var click=Regex.Match(phrase,@"(?i)^(?:click(?: on)?|tap|press) (?:the )?([^,;!?""“”]{2,85}?)(?: button)?[.!?]*$");
            if(!click.Success)return null;
            string label=click.Groups[1].Value.Trim().ToLowerInvariant();
            if(Reported(label) || Regex.IsMatch(label,@"\b(?:this|that|it|there|here|under|above|below|next to|at my|double|right click)\b|^\d+$"))return null;
            return new(target,"click",label);
        }
    }
    // A changing range alone can move the percentage without scrolling.
    static bool ScrollMoved(double start,double beforeSize,double end,double afterSize,bool up)=>
        start is >=0 and <=100 && end is >=0 and <=100 && beforeSize is >0 and <100 &&
        beforeSize==afterSize && (up ? end<start : end>start);
    static string FocusName(string value)=>Regex.Replace(FocusTabTitle(value).ToLowerInvariant().Trim(),@"^(?:www\.|microsoft (?=edge)|google (?=chrome))|\.com$","");
    static int FocusRank(string name,string key){
        name=FocusName(name);
        if(name==key)return 3;
        if(Regex.Split(name,@"\s[-–—|]\s").Any(part=>part==key))return 2;
        return key.Length>=3 && Regex.IsMatch(name,@"(?<![\p{L}\p{N}])"+Regex.Escape(key)+@"(?![\p{L}\p{N}])")?1:0;
    }
    static string FocusLabel(FocusPlace place){
        if(Browser(place.Handle))return place.App;
        string[] fields=Regex.Split(place.Title,@"\s[-–—|]\s");
        if(fields.Length>1 && fields[^1] is "Chrome" or "Edge")return fields[^1];
        return place.Label;
    }
    static FocusPlace[] FocusCandidates(FocusCommand command,nint previous,CancellationToken ct){
        var front=PlaceOf(GetForegroundWindow());
        var click=command.Verb=="click"?new PersonalIntent("click",command.Value):
            command.Verb=="personal"?PersonalIntent.Parse(command.Value):null;
        bool search=command.Target.Length==0 && click is {Kind:"click",Question:null};
        // No enumeration, including other tab strips, before an unqualified
        // click has first had a chance to bind to the active window.
        if(front!=null && command.Target.Length==0){
            if(command.Verb=="scroll")return [front];
            if(command.Verb=="back" && command.Value=="" && Browser(front.Handle))return [front];
            if(click?.Question!=null)return [front];
            if(search && FindPersonal(front.Handle,click!,ct)!=null)return [front];
        }
        if(search && focusScope.Value!=0 && testScanDelay.Value>0){
            ct.WaitHandle.WaitOne(testScanDelay.Value);
            ct.ThrowIfCancellationRequested();
        }
        var windows=Windows().Select(PlaceOf).OfType<FocusPlace>().ToArray();
        FocusPlace[] trail;
        lock(focusLock)trail=visited.ToArray();
        var prior=windows.FirstOrDefault(p=>p.Handle==previous);
        if(command.Verb=="back"){
            var current=front??prior;
            if(command.Value=="" && current!=null && Browser(current.Handle))return [current];
            string? tab=current==null?null:SelectedFocusTab(current.Handle,ct);
            foreach(var old in trail){
                ct.ThrowIfCancellationRequested();
                if(!old.Valid || !FocusEligible(old.Handle))continue;
                if(old.Handle==current?.Handle && (old.Tab==null || SameFocusTitle(old.Tab,tab??"")))continue;
                if(command.Value is "app" or "application" or "window" && old.Handle==current?.Handle)continue;
                if(command.Value is "tab" or "site" or "website" && old.Tab==null && !Browser(old.Handle))continue;
                if(old.Tab!=null && !IsIconic(old.Handle) && !FocusTabNames(old.Handle,ct).Any(name=>SameFocusTitle(name,old.Tab)))continue;
                return [old];
            }
            if(command.Value is "tab" or "site" or "website")return [];
            if(prior!=null && prior.Handle!=current?.Handle)return [prior];
            return windows.Where(w=>w.Handle!=current?.Handle && Viewable(w.Handle)).Take(1).ToArray();
        }
        if(command.Target.Length>0){
            string key=FocusName(command.Target);
            var ranked=new List<(FocusPlace Place,int Rank)>();
            foreach(var place in windows){
                ct.ThrowIfCancellationRequested();
                int best=Math.Max(FocusRank(place.Title,key),FocusRank(place.App,key));
                if(best>=2 && (!Browser(place.Handle) || FocusName(place.App)==key)){ranked.Add((place,best));continue;}
                var tabs=FocusTabNames(place.Handle,ct).Select(name=>(name,rank:FocusRank(name,key))).Where(x=>x.rank>0).ToArray();
                foreach(var t in tabs)ranked.Add((place with{Tab=t.name},t.rank));
                if(tabs.Length==0 && best>0 && !Browser(place.Handle))ranked.Add((place,best));
            }
            if(ranked.Count==0)return [];
            int max=ranked.Max(pair=>pair.Rank);
            return ranked.Where(pair=>pair.Rank==max).Select(pair=>pair.Place).ToArray();
        }
        if(search){
            var candidates=new List<FocusPlace>();
            foreach(var place in windows){
                ct.ThrowIfCancellationRequested();
                if(place.Handle==front?.Handle || !Viewable(place.Handle))continue;
                try{if(FindPersonal(place.Handle,click!,ct)!=null)candidates.Add(place);}
                catch(Exception e)when(FocusTabUnavailable(e)){}
            }
            if(candidates.Count>0)return candidates.ToArray();
            if(front!=null)return [front];
        }
        // No explicit target was lost. A closed or unavailable window is never
        // a reason to reuse its old control or coordinates.
        var last=trail.FirstOrDefault(p=>p.Valid && FocusEligible(p.Handle));
        return new[]{prior??last??front??windows.FirstOrDefault(p=>Viewable(p.Handle))}.OfType<FocusPlace>().ToArray();
    }
    internal static bool FocusCommandRequested(string words)=>FocusCommand.Parse(words)!=null;
    internal static Task<string?> FocusRequest(string words,nint previous,Func<string[],Task<int>> choose,CancellationToken token)=>
        RouteFocus(words,previous,choose,null,token);
    internal sealed record FocusIdentity(nint Window,uint Pid,string? Tab);
    internal static async Task<string?> RouteFocus(string words,nint previous,Func<string[],Task<int>> choose,Func<string,Task>? confirm,CancellationToken token,
        Action<FocusIdentity[]>? retain=null,FocusIdentity? answer=null,Func<nint,PersonalIntent,Task<string>>? fallback=null,Action<string>? evidence=null){
        var command=FocusCommand.Parse(words);
        if(command==null)return null;
        bool scrolling=command.Verb=="scroll";
        string? outcome=command.Verb switch{"scroll"=>"scroll unavailable","switch" or "back"=>"focus unavailable",_=>null};
        string? Defer(){if(outcome!=null)outcome=scrolling?"scroll deferred":"focus deferred";return null;}
        try{
            var matches=await focusScan.TryRead(ct=>FocusCandidates(command,previous,ct),TimeSpan.FromSeconds(4),token);
            if(matches==null || matches.Length==0){
                if(answer!=null)return "The chosen window or tab changed.";
                if(command.Target.Length==0)return matches==null?Defer():"No other visible window is available.";
                // A grammatical suffix can be a location, language or setting.
                // Hand it back intact unless it actually identifies an app or site.
                bool known=await Task.Run(()=>KnownFocusApp(command.Target) ||
                    SkillApps.All.Any(a=>Regex.IsMatch(command.Target,@"\A(?:"+a.Said+@")\z",RegexOptions.IgnoreCase)) ||
                    Intent.Sites.Keys.Any(site=>FocusName(site)==FocusName(command.Target)) ||
                    Regex.IsMatch(command.Target,@"(?i)^[\w-]+(?:\.[\w-]+)+$"),token);
                if(matches!=null && command.Verb=="switch" && known){
                    var launch=await OpenFocusApp(command.Target,token);
                    if(launch?.StartsWith("Opening ",StringComparison.Ordinal)==true)outcome="focus launch requested";
                    return launch??"That app isn't available to open.";
                }
                return known?"I couldn't verify the requested app or site.":Defer();
            }
            int index=0;
            var identities=matches.Select(m=>new FocusIdentity(m.Handle,m.Pid,m.Tab)).ToArray();
            if(answer!=null){
                index=Array.IndexOf(identities,answer);
                if(index<0 || identities.Count(i=>i==answer)!=1)return "The chosen window or tab changed.";
            }else if(matches.Length>1){
                var labels=matches.Select(FocusLabel).ToArray();
                if(labels.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=labels.Length)
                    labels=matches.Select((w,i)=>FocusLabel(w)+" "+(i+1)).ToArray();
                retain?.Invoke(identities);
                index=await choose(labels);
                if(index<0 || index>=matches.Length){outcome="focus choice required";return string.Join(" or ",labels)+"?";}
            }
            var selected=matches[index];
            var lease=await Task.Run(()=>{
                token.ThrowIfCancellationRequested();
                if(!selected.Valid || !FocusEligible(selected.Handle))throw Error("That window closed before I could use it.");
                var origin=PlaceOf(GetForegroundWindow())??PlaceOf(previous);
                if(origin!=null && (origin.Handle!=selected.Handle || command.Verb=="switch" || selected.Tab!=null))
                    RememberPlace(origin with{Tab=SelectedFocusTab(origin.Handle,token)});
                var binding=new FocusLease(selected.Handle,token);
                binding.BringForward();
                if(selected.Tab!=null && !SameFocusTitle(SelectedFocusTab(selected.Handle,token)??"",selected.Tab)){
                    if(!ActivateFocusTab(selected.Handle,selected.Tab,token))throw Error("The selected tab is no longer available.");
                    if(Browser(selected.Handle))binding.RetargetAfterTab();
                }
                var active=PlaceOf(selected.Handle);
                if(active!=null)RememberPlace(active with{Tab=SelectedFocusTab(active.Handle,token)});
                return binding;
            },token);
            if(command.Verb is "switch" or "back"){
                await Task.Run(lease.BeforeInput,token);
                outcome="focus verified";
                if(command.Verb=="back" && command.Value=="" && Browser(selected.Handle))
                    return await Task.Run(()=>FollowResult(selected.Handle,"back",token,plainBack:true),token);
                return "Switched to "+FocusLabel(selected)+".";
            }
            if(command.Verb is "personal" or "click"){
                string q=command.Verb=="click"?"click "+command.Value:command.Value;
                var request=PersonalIntent.Parse(q)??new PersonalIntent("click",command.Value);
                if(request.Question!=null && confirm==null)return "This action needs your confirmation.";
                if(request.Question==null && command.Verb=="click" && (LastingEffect(command.Value) || PersonalIntent.Consequential(command.Value)))return command.Target==""?null:"Name the specific action and the control.";
                string? result=await ApplyPersonal(selected.Handle,request,q,confirm??(_=>Task.CompletedTask),token,lease);
                if(result==null && request.Question!=null && fallback!=null){
                    await Task.Run(lease.BeforeInput,token);
                    return await fallback(selected.Handle,request);
                }
                return result??(command.Target.Length==0?null:"I couldn't find that control in the selected window.");
            }
            return await Task.Run(()=>FocusInput(selected.Handle,command,lease,token,label=>outcome=label),token);
        }catch(OperationCanceledException){if(outcome!=null)outcome=scrolling?"scroll cancelled":"focus cancelled";throw;}
        catch(Exception e)when(FocusTabUnavailable(e) || e is InputTakeoverException or TimeoutException){
            if(e is InputTakeoverException {Cause:StopReason.Other,Message:"The active desktop is busy or full screen."})return e.Message;
            if(StopReasons.Of(e) is StopReason.NotInFront or StopReason.WindowsRefused)return "Windows kept another window in front.";
            if(StopReasons.Of(e)==StopReason.Administrator)return "Windows won't let me control an administrator window.";
            if(StopReasons.Of(e) is StopReason.HeldKey or StopReason.YourInput or StopReason.UnknownInput)return "I stopped because you were using the computer.";
            return "The target changed or wasn't ready, so I stopped.";
        }finally{if(outcome!=null)evidence?.Invoke(outcome);}
    }
    static readonly BoundedReader focusScrollRead=new();
    static async Task<string?> FocusInput(nint h,FocusCommand command,FocusLease lease,CancellationToken token,Action<string> evidence){
        var root=Browser(h)?TabPage(h):AutomationElement.FromHandle(h);
        var visible=new AndCondition(new PropertyCondition(AutomationElement.IsOffscreenProperty,false),new PropertyCondition(AutomationElement.IsEnabledProperty,true));
        bool typing=command.Verb=="type";
        Condition kind=typing?new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit):
            new PropertyCondition(AutomationElement.IsScrollPatternAvailableProperty,true);
        var choices=root.FindAll(TreeScope.Subtree,new AndCondition(visible,kind)).Cast<AutomationElement>()
            .Where(e=>!e.Current.IsPassword && InWindow(h,e)).ToArray();
        if(typing){
            var focus=AutomationElement.FocusedElement;
            if(focus!=null && InWindow(h,focus) && CredentialControl(focus))return "Enter credentials directly in their field.";
            var edits=choices.Where(e=>!CredentialControl(e) && !Regex.IsMatch(e.Current.Name+" "+e.Current.AutomationId,@"(?i)\b(?:address bar|url|omnibox|address and search|command|shell)\b")).ToArray();
            var field=edits.FirstOrDefault(e=>focus!=null && Automation.Compare(e,focus))??(edits.Length==1?edits[0]:null);
            if(field==null)return "I couldn't identify one editable field in that window.";
            var value=command.Value;
            if(value.Length==0 || CredentialText.Contains(value) || ProcessName(Check(h)) is "explorer" or "searchhost" or "searchapp" or "startmenuexperiencehost" ||
                Regex.IsMatch(value,@"[\p{Cc}\p{Cf}\p{Zl}\p{Zp}]|(?i)^\s*(?:javascript|data|file|shell|ms-settings|powershell|cmd|vbscript)\s*:"))return "I couldn't use that text safely.";
            lease.BeforeInput();
            if(CredentialControl(field) || !field.Current.IsEnabled || field.Current.IsOffscreen || !InWindow(h,field))return "The text field changed.";
            if(field.TryGetCurrentPattern(ValuePattern.Pattern,out var vp) && vp is ValuePattern v && !v.Current.IsReadOnly && v.Current.Value==""){
                RequireFocus(h);token.ThrowIfCancellationRequested();v.SetValue(value);
            }else{
                if(focusScope.Value!=0)return "The disposable field was not empty.";
                field.SetFocus();RequireFocus(h);
                TypeInto(h,field,value,token);
            }
            return "Typed the requested text.";
        }
        var owners=choices.Where(e=>((ScrollPattern)e.GetCurrentPattern(ScrollPattern.Pattern)).Current.VerticallyScrollable)
            .OrderByDescending(e=>e.Current.BoundingRectangle.Width*e.Current.BoundingRectangle.Height).ToArray();
        if(owners.Length==0)return "No scrollable area is visible.";
        var owner=owners[0];
        var scroll=(ScrollPattern)owner.GetCurrentPattern(ScrollPattern.Pattern);
        lease.BeforeInput();
        if(!InWindow(h,owner) || owner.Current.IsOffscreen)return "The scroll area changed.";
        bool up=command.Value=="up";
        double start=scroll.Current.VerticalScrollPercent,size=scroll.Current.VerticalViewSize;
        RequireFocus(h);token.ThrowIfCancellationRequested();
        evidence("scroll unconfirmed");
        scroll.Scroll(ScrollAmount.NoAmount,up?ScrollAmount.LargeDecrement:ScrollAmount.LargeIncrement);
        // Only the read may outlive the deadline. Never retry a dispatched input.
        var moved=await focusScrollRead.TryRead(ct=>{
            for(int i=0;i<8;i++){
                ct.ThrowIfCancellationRequested();
                if(GetForegroundWindow()!=h || !InWindow(h,owner) || owner.Current.IsOffscreen)break;
                double end=scroll.Current.VerticalScrollPercent,afterSize=scroll.Current.VerticalViewSize;
                if(ScrollMoved(start,size,end,afterSize,up) && GetForegroundWindow()==h)return "verified";
                if(end!=start || afterSize!=size)break;
                Thread.Sleep(35);
            }
            return "";
        },TimeSpan.FromMilliseconds(400),token).ConfigureAwait(false);
        if(moved!="verified")return "I couldn't verify that the scroll moved.";
        evidence("scroll verified");
        return "Scrolled "+command.Value+".";
    }
}
