using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;

namespace DrewOrbit;

public static partial class Desktop
{
    internal sealed record VideoRecord(string Id,string Title);
    internal sealed record VideoQueue(VideoRecord[] Entries,string Query,string? Current=null,string? Previous=null)
    {
        internal VideoRecord? Select(VideoGoal request){
            int now=Array.FindIndex(Entries,e=>e.Id==Current);
            int index=request.Mode switch{
                "index"=>request.Index-1,
                "previous" when Previous!=null=>Array.FindIndex(Entries,x=>x.Id==Previous),
                "previous"=>now-1,
                "other" when Previous!=null=>Array.FindIndex(Entries,x=>x.Id==Previous),
                "other" when Entries.Length==2 && now>=0=>1-now,
                "next" when now>=0=>now+1,
                _=>-1
            };
            return index>=0 && index<Entries.Length?Entries[index]:null;
        }
        internal VideoQueue Advance(string id)=>id==Current?this:this with{Current=id,Previous=Current};
        internal static VideoQueue From(List<Clip> entries,string url){
            string query="";
            if(VideoUri(url,out var uri) && uri.AbsolutePath=="/results"){
                var raw=Regex.Match(uri.Query,@"[?&]search_query=([^&]+)").Groups[1].Value;
                query=Uri.UnescapeDataString(raw.Replace('+',' '));
            }
            var items=entries.Take(30).Select(c=>new VideoRecord(c.Id,c.Title)).ToArray();
            return new(items,query);
        }
    }
    internal sealed record VideoResult(string Message,string[]? Options=null,string? Id=null,VideoQueue? Queue=null);
    internal static IntPtr SelectVideoTab(CancellationToken ct){
        foreach(var h in Windows().Take(24)){
            ct.ThrowIfCancellationRequested();
            try{
                if(ProcessName(Check(h)) is not ("chrome" or "msedge" or "brave" or "firefox" or "vivaldi" or "opera"))continue;
                var root=AutomationElement.FromHandle(h);
                var area=Controls(root,ControlType.Document).FirstOrDefault(x=>!x.Current.IsOffscreen)?.Current.BoundingRectangle;
                if(area==null)continue;
                var tab=StripTabs(Controls(root,ControlType.TabItem).Where(t=>!t.Current.BoundingRectangle.IsEmpty),BoxOf,BoxOf(area.Value)).FirstOrDefault(t=>
                    Regex.IsMatch(t.Current.Name,@"(?i)(?:^| - )YouTube(?:$| - |,|$)"));
                if(tab==null || !tab.TryGetCurrentPattern(SelectionItemPattern.Pattern,out var select))continue;
                ct.ThrowIfCancellationRequested();Focus(h);ct.ThrowIfCancellationRequested();
                ((SelectionItemPattern)select).Select();
                if(SpinWait.SpinUntil(()=>VideoWindow(h),1800))return h;
                throw Error("The tab didn’t finish switching.");
            }catch(ElementNotAvailableException){}catch(System.ComponentModel.Win32Exception){}
            catch(InvalidOperationException)when(!VideoWindow(h)){}
        }
        return 0;
    }
    internal static string ShortTitle(string title)=>Regex.Replace(title,@"\s+"," ").Trim() is string t && t.Length>78?t[..76]+"…":title;
    static bool SearchPage(AutomationElement doc,string terms){
        if(!VideoUri(Val(doc),out var uri) || uri.AbsolutePath!="/results")return false;
        var query=Regex.Match(uri.Query,@"[?&]search_query=([^&]+)").Groups[1].Value;
        return VideoGoal.Clean(Uri.UnescapeDataString(query.Replace('+',' ')))==VideoGoal.Clean(terms);
    }
    static AutomationElement? Button(AutomationElement doc,string name){
        return doc.FindFirst(TreeScope.Descendants,new AndCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button),new PropertyCondition(AutomationElement.NameProperty,name)));
    }
    static AutomationElement? Player(AutomationElement doc,bool playing){
        var word=playing?"Pause":"Play";
        var known=new[]{" (k)"," keyboard shortcut k"," (K)"," keyboard shortcut K"," (space)"};
        var labels=known.Select(s=>new PropertyCondition(AutomationElement.NameProperty,word+s)).Cast<Condition>().ToArray();
        return doc.FindFirst(TreeScope.Descendants,new AndCondition(
            new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button),new OrCondition(labels)))
            // YouTube in another language, or with another shortcut in the name.
            ??PlayerButtons(doc).Where(b=>b.Seen.Says==(playing?"pause":"play")).OrderByDescending(b=>(long)b.Seen.Player.Width*b.Seen.Player.Height).Select(b=>b.Node).FirstOrDefault();
    }
    static string WatchId(AutomationElement doc)=>VideoId(Val(doc));
    internal static VideoResult VideoTask(IntPtr h,VideoGoal request,Pointing? pointer,Action guard,Action<string> report,CancellationToken ct,string[]? selection=null,VideoQueue? queue=null,Action? ownInput=null)
    {
        void CheckTurn(){ct.ThrowIfCancellationRequested();guard();}
        void Wait(int ms){if(ct.WaitHandle.WaitOne(ms))ct.ThrowIfCancellationRequested();CheckTurn();}
        CheckTurn();
        AutomationElement OpenPage(){
            for(int i=0;;i++){
                CheckTurn();
                try{return Page(h);}
                catch(InvalidOperationException) when(i<6 && VideoWindow(h)){Wait(160);}
                catch(ElementNotAvailableException) when(i<6 && VideoWindow(h)){Wait(160);}
            }
        }
        bool separate=request.SeparateTab;
        var doc=OpenPage();
        string startingUrl=Val(doc);
        var terms=request.Terms.Trim();
        if(request.Mode=="home")return new("YouTube is open.");
        bool visibleOnly=request.Mode is "visible" or "region" or "pointed";
        if(visibleOnly){queue=null;selection=null;}
        bool searched=false;
        List<Clip> choices=new();
        Clip? match=null;
        string startingId=WatchId(doc);
        bool hadList=queue!=null;
        if(queue!=null && (queue.Current!=null && queue.Current!=startingId ||
           queue.Current==null && queue.Query!="" && !SearchPage(doc,queue.Query))){queue=null;selection=null;}
        if(hadList && queue==null && request.Mode is "listed" or "index")return new("The video list changed. Please choose from the current page.");
        if(request.Mode=="listed"){
            var selected=queue?.Select(new VideoGoal("index","",request.Index));
            if(selected==null || selected.Title!=request.Terms)return new("The list changed. I stopped before selecting a video.");
            request=new VideoGoal("index","",request.Index);
        }
        bool relative=request.Mode is "index" or "next" or "other" or "previous";
        VideoRecord? wantedEntry=relative?queue?.Select(request):null;
        if(request.Mode=="resume" && startingId=="")request=new VideoGoal("point");
        if(request.Mode=="point" && startingId!="" && pointer==null)request=new VideoGoal("resume");
        if(relative && queue!=null && wantedEntry==null){
            if(request.Mode=="other"){
                var alternatives=queue.Entries.Where(v=>v.Id!=queue.Current).Select(v=>new Clip(v.Id,v.Title,default,true,null)).ToList();
                if(alternatives.Count>1)return Offer(alternatives,"") with {Queue=queue with{Entries=alternatives.Select(v=>new VideoRecord(v.Id,v.Title)).ToArray()}};
            }
            return new("Which video title did you mean?",Queue:queue);
        }
        if(visibleOnly || relative || request.Mode is "play" or "point"){

            report("Reading YouTube titles…");
            choices=Clips(doc);
            if(request.Mode=="index" && wantedEntry==null){
                for(int retry=0;retry<7 && choices.Count<request.Index;retry++){
                    Wait(180);doc=Page(h);
                    if(Val(doc)!=startingUrl)return new("The page changed while the videos loaded.");
                    choices=Clips(doc);
                }
            }
            CheckTurn();
            if(visibleOnly){
                for(int i=0;i<6 && choices.Count==0;i++){
                    Wait(160);doc=Page(h);
                    if(Val(doc)!=startingUrl)return new("The page changed. Please choose from the current page.");
                    choices=Clips(doc);
                }
                if(request.Mode=="visible"){
                    match=MatchTitle(choices,terms);
                    if(match==null || Similarity(terms,match.Title)<1)return new("I could not match that title to one visible video. I kept this page open.");
                }
                if(request.Mode=="region"){
                    match=RegionalClip(choices,terms);
                    if(match==null)return new("Which video in that area? I need a title or position.");
                }
                if(request.Mode=="pointed")request=new VideoGoal("point");
            }
            if(request.Mode=="play") match=MatchTitle(choices,terms);
            if(wantedEntry!=null){
                match=choices.FirstOrDefault(v=>v.Id==wantedEntry.Id);
                if(match==null && startingId!=wantedEntry.Id){
                    if(request.Mode=="index")return new("That video is no longer visible. I left this tab in place.");
                    // The watch page often drops all links from the prior search.
                    // Restore that search inside the same tab. A changed ordering
                    // can never silently replace the requested video ID.
                    if(queue!.Query.Length==0)return new("That list is no longer visible. Which title should I play?",Queue:queue);
                    terms=queue.Query;
                    request=new VideoGoal("play",terms);
                }
            }
            else if(request.Mode is "other" or "next" or "previous"){
                if(request.Mode=="next" && startingId!=""){
                    var next=Button(doc,"Next (SHIFT+n)")??Button(doc,"Next (Shift+n)")??Button(doc,"Next keyboard shortcut SHIFT+n");
                    if(next!=null){
                        CheckTurn();Press(next);
                        for(int i=0;i<15;i++){Wait(200);doc=Page(h);if(WatchId(doc)!="" && WatchId(doc)!=startingId)break;}
                        if(WatchId(doc)==startingId || WatchId(doc)=="")return new("The next video didn’t start.");
                    }else return Offer(choices,startingUrl);
                }else return Offer(choices,startingUrl);
            }
            else if(request.Mode=="index"){
                if(selection!=null && request.Index>0 && request.Index<=selection.Length){
                    var wanted=selection[request.Index-1];
                    match=choices.FirstOrDefault(v=>v.Id==wanted);
                    if(match==null)return new("Those results changed. Tell me the title you see.");
                }else if(request.Index>=1 && request.Index<=choices.Count)match=choices[request.Index-1];
                else return new("I couldn’t find that result. Which title do you want?");
            }
            if(request.Mode=="point"){
                if(pointer!=null && pointer.Window==h && pointer.Area==Bounds(h)){
                    var hit=new System.Windows.Point(pointer.Cursor.X,pointer.Cursor.Y);
                    var under=choices.Where(v=>v.Visible && v.Area.Contains(hit)).ToArray();
                    if(under.Length==1 && under[0].Link is {} link && Receives(link,pointer.Cursor))match=under[0];
                    if(match==null){
                        // Thumbnails are often a separate link with the same video ID.
                        var element=AutomationElement.FromPoint(hit);
                        for(int depth=0;depth<7 && element!=null;depth++){
                            if(element.Current.ControlType==ControlType.Hyperlink){
                                var underId=VideoId(Val(element));
                                match=choices.FirstOrDefault(v=>v.Id==underId);break;
                            }
                            element=TreeWalker.ControlViewWalker.GetParent(element);
                        }
                    }
                    if(match!=null)pointer.CheckClick(h);
                }
                if(visibleOnly && match==null)return new("I could not match your pointer to a visible video. Which title or position did you mean?");
                if(match==null && WatchId(doc)==""){
                    var visible=choices.Where(v=>v.Visible).ToList();
                    if(visible.Count==1)match=visible[0];
                    else return Offer(visible.Count==0?choices:visible,startingUrl);
                }
            }
        }
        if(visibleOnly && match==null)return new("I did not find that video in view.");
        if(request.Mode=="search" || request.Mode=="play" && match==null){
            if(terms.Length is <1 or >220 || terms.Any(char.IsControl) || Regex.IsMatch(terms,@"(?i)^(this|that|the video|it|something|that one|this one|video|here|the first one)$"))
                return Offer(choices,startingUrl);
            bool onResults=SearchPage(doc,terms);
            if(wantedEntry==null && !onResults && request.Mode=="play" && MatchTitle(choices,terms)==null && choices.Count(c=>Similarity(terms,c.Title)>=.78)>1)
                return Offer(choices.Where(c=>Similarity(terms,c.Title)>=.78).ToList(),startingUrl);
            string Signature(List<Clip> list)=>string.Join(",",list.Take(8).Select(x=>x.Id));
            string prior="";
            if(!onResults){
                prior=Signature(request.Mode=="play"?choices:Clips(doc));
                report("Searching in this YouTube tab…");
                SearchThisTab(h,doc,startingUrl,terms,CheckTurn,report,ct,ownInput);
                var clock=Stopwatch.StartNew();
                while(clock.ElapsedMilliseconds<9500){
                    Wait(190);
                    try{doc=Page(h);if(SearchPage(doc,terms)){onResults=true;break;}}
                    catch(ElementNotAvailableException){}catch(InvalidOperationException){}
                }
                if(!onResults)return new("I couldn’t verify the results. I stopped in this tab.");
                Wait(460);
            }
            searched=true;
            bool refreshed=false;
            string lastSignature="";
            for(int attempt=0;attempt<18;attempt++){
                doc=Page(h);
                if(!SearchPage(doc,terms))throw Error("The results page changed. I stopped.");
                choices=Clips(doc);
                string signature=Signature(choices);
                if(signature.Length>0 && signature!=prior && signature==lastSignature){
                    refreshed=true;
                    match=wantedEntry==null?MatchTitle(choices,terms):choices.FirstOrDefault(v=>v.Id==wantedEntry.Id);
                    if(match!=null || request.Mode=="search" || attempt>=5)break;
                }else{refreshed=false;match=null;}
                lastSignature=signature;
                Wait(260);
            }
            if(!refreshed)return new("The page hasn’t shown fresh results yet. I didn’t click anything.");
            if(request.Mode=="search" || match==null){
                var ranked=request.Mode=="search"?choices:choices.OrderByDescending(v=>Similarity(terms,v.Title)).ToList();
                if(request.Mode=="search" && ranked.Count>0)
                    return new("Showing results for “"+terms+"”.",ranked.Take(10).Select(v=>v.Id).ToArray(),Queue:VideoQueue.From(ranked,Val(doc)));
                return Offer(ranked,Val(doc));
            }
        }
        string id=match?.Id??WatchId(doc);
        if(id=="")return new("I don’t see a video player in this tab.");
        if(match!=null && (queue==null || !queue.Entries.Any(v=>v.Id==id)))queue=VideoQueue.From(choices,Val(doc));
        if(match!=null && WatchId(doc)!=id){
            report("Opening "+ShortTitle(match.Title)+"…");
            CheckTurn();
            if(match.Link==null || match.Link.Current.IsOffscreen || !match.Link.Current.IsEnabled ||
                match.Link.Current.BoundingRectangle!=match.Area || VideoId(Val(match.Link))!=id ||
                (searched?!SearchPage(doc,terms):Val(doc)!=startingUrl))
                throw Error("The video changed before I clicked. I stopped.");
            if(visibleOnly && request.Mode=="point")pointer?.CheckClick(h);
            if(separate){
                if(ownInput==null || !Regex.IsMatch(id,@"^[A-Za-z0-9_-]{11}$"))return new("I cannot verify that link.");
                int Tabs()=>Controls(AutomationElement.FromHandle(h),ControlType.TabItem).Count(x=>!x.Current.IsOffscreen);
                int before=Tabs();
                if(before<1)return new("I could not verify the browser tabs.");
                CheckTurn();RequireFocus(h);Navigate(h,"new tab",ct);ownInput();
                AutomationElement? bar=null,newPage=null;
                for(int n=0;n<16;n++){
                    Wait(100);RequireFocus(h);
                    var a=AutomationElement.FocusedElement;
                    if(a==null || a.Current.ControlType!=ControlType.Edit || Val(a)!="" || Tabs()!=before+1)continue;
                    newPage=Controls(AutomationElement.FromHandle(h),ControlType.Document).FirstOrDefault(x=>AddressField(h,x,a));
                    if(newPage!=null){bar=a;break;}
                }
                if(bar==null || newPage==null)return new("I couldn’t verify the new tab. I didn’t type.");
                string url="https://www.youtube.com/watch?v="+id;
                CheckTurn();RequireFocus(h);
                if(!AddressField(h,newPage,bar) || Val(bar)!="")return new("The address bar changed.");
                ((ValuePattern)bar.GetCurrentPattern(ValuePattern.Pattern)).SetValue(url);
                Wait(130);RequireFocus(h);
                if(!AddressField(h,newPage,bar) || Val(bar)!=url || Tabs()!=before+1)return new("The new tab changed. I stopped.");
                CheckTurn();Send(Key(13),Key(13,2));ownInput();
                for(int n=0;n<30;n++){
                    Wait(200);RequireFocus(h);
                    if(!VideoWindow(h))continue;
                    try{if(WatchId(Page(h))==id && Tabs()==before+1)return new("Opened the video in a new tab.");}
                    catch(ElementNotAvailableException){}catch(InvalidOperationException){}
                }
                return new("I couldn’t verify the video in the new tab.");
            }
            CheckTurn();Press(match.Link);
        }
        report("Checking the player…");
        bool pause=request.Mode=="pause",pressed=false,arrived=false;
        int stable=0;
        var elapsed=Stopwatch.StartNew();
        while(elapsed.ElapsedMilliseconds<11500){
            Wait(match==null?75:185);
            try{
                doc=Page(h);
                if(WatchId(doc)!=id){if(arrived)return new("The video changed, so I stopped.");continue;}
                arrived=true;
                var desired=Player(doc,!pause);
                if(desired!=null){
                    if(++stable<2 || match!=null && elapsed.ElapsedMilliseconds<1400)continue;
                    string title=ShortTitle(match?.Title??Regex.Replace(doc.Current.Name,@" - YouTube$",""));
                    return new((pause?"Paused “":"Playing “")+title+"”.",null,id,queue?.Advance(id));
                }
                stable=0;
                if(!pressed && (match==null || elapsed.ElapsedMilliseconds>2000)){
                    var action=Player(doc,pause);
                    if(action!=null && WatchId(doc)==id){
                        CheckTurn();pressed=true;report("Using "+action.Current.Name+"…");Press(action);
                    }
                }
            }
            catch(ElementNotAvailableException){}
        }
        return new(arrived?"The video opened, but I couldn’t confirm the player state.":"I couldn’t verify the requested video. I stopped.");
    }
    internal static Clip? RegionalClip(List<Clip> choices,string region){
        if(choices.Count==0)return null;
        double Edge(Clip clip)=>region switch{
            "at the top"=>clip.Area.Top,"at the bottom"=>-clip.Area.Bottom,
            "on the left"=>clip.Area.Left,"on the right"=>-clip.Area.Right,_=>double.NaN
        };
        var edge=choices.Min(Edge);
        var group=choices.Where(c=>Math.Abs(Edge(c)-edge)<16).Take(2).ToArray();
        return group.Length==1?group[0]:null;
    }
    static VideoResult Offer(List<Clip> choices,string url){
        if(choices.Count==0)return new("I couldn’t identify a video here. Which title do you want?");
        var top=choices.Take(2).ToArray();
        return new("Do you mean “"+ShortTitle(top[0].Title)+"”?",choices.Take(10).Select(v=>v.Id).ToArray(),Queue:VideoQueue.From(choices,url));
    }
}









