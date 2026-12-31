using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;
namespace DrewOrbit;
public static partial class Desktop{
    internal static bool Browser(IntPtr h){
        try{return h!=0 && ProcessName(Check(h)) is "chrome" or "msedge" or "brave" or "firefox" or "vivaldi" or "opera";}catch{return false;}
    }
    internal static string? Destination(string text){
        string q=Words(Actions.CommandText(text));
        bool polite=Regex.IsMatch(q,@"^(?:mind|do you mind|could we|can we) ");
        if(polite)q=Regex.Replace(q,@"^(?:mind|do you mind|could we|can we) (?:please )?","");
        if(polite)q=Regex.Replace(q,@"^(?:(?:pull|bring|load|open)ing up|opening|visiting|(?:taking|bringing|getting) me (?:over )?to) ","open ");
        q=Regex.Replace(q,@"^(?:(?:pull|bring|load|open) up|(?:take|bring|get) me (?:over )?to|(?:head|go) over to) ","open ");
        var match=Regex.Match(q,@"^(?:find(?: me)?|bring me to|get me(?: to)?|open|launch|take me to|go to|show me|pull up|navigate to|let s go to|i need|i want to see|i m looking for|i want to visit|i d like to visit) (?:the )?(.+?)(?: site| website| homepage)?$");
        if(!match.Success||Intent.IsDiscussion(text))return null;
        string named=match.Groups[1].Value.Replace(" ","");
        // "Find" and "I need" with a shop are searches. Only the names of the everyday sites follow those.
        return Intent.Sites.Keys.FirstOrDefault(s=>Words(s).Replace(" ","")==named) ??
            (Regex.IsMatch(q,@"^(?:open|launch|go to|navigate to|take me to|bring me to|pull up|i want to visit|i d like to visit) ")?Intent.SiteCalled(named) is {} site && !Apps.Has(site)?site:null:null);
    }
    internal static int AnotherLink(string q){
        var text=Words(Actions.CommandText(q));
        var m=Regex.Match(text,@"^(?:(?:open|choose|try|show me|let s try|go with|click on|take me to) )?(?:the )?(first|second|third|fourth|fifth|last) one(?: please| for me| instead)?$");
        return m.Success?LinkNumber("open the "+m.Groups[1].Value+" link"):0;
    }
    internal static int LinkNumber(string q){
        var m=Regex.Match(Words(Actions.CommandText(q)),@"^(?:open|click|hit|select|follow|visit|tap|choose|pick)(?: on)? (?:the )?(?:(first|second|third|fourth|fifth|last|[1-9]) (?:visible |search )?(?:link|result)|(?:link|result)(?: number)? ([1-9]|one|two|three|four|five))$");
        if(!m.Success)return 0;
        string n=m.Groups[1].Value+m.Groups[2].Value;
        return n switch{"first" or "one"=>1,"second" or "two"=>2,"third" or "three"=>3,"fourth" or "four"=>4,"fifth" or "five"=>5,"last"=>-1,_=>int.Parse(n)};
    }
    internal static string? PageQuery(string cmd){
        if(ScreenLookup.Parse(cmd.TrimEnd('.','?','!'))!=null)return null;
        cmd=Regex.Replace(cmd,@"(?i)^could you (?=search this (?:site|page|website) for )","");
        cmd=Regex.Replace(cmd,@"(?i)^busca (.+) en esta página$","search this page for $1");
        cmd=Regex.Replace(cmd,@"(?i)^¿podrías buscar en este sitio (.+)$","search this site for $1");
        var m=Regex.Match(cmd,@"(?i)^(?:(?:on|in|using|inside) (?:this|the current) (?:page|site|website|tab)[, ]+)?(?:search(?: up)?(?: here| this site| this page| this website)?(?: for)?|look for|look up|find(?! out\b)(?: me)?) (?!and\b|(?:my|the|all) (?:e?mails?|inbox|messages)\b|(?:e-?mails?|mail|inbox|messages) (?:for|from|about)\b)(.{1,160}?)(?: (?:on|in) (?:this|the current) (?:page|site|website|tab))?$");
        if(!m.Success || Regex.IsMatch(m.Groups[1].Value,@"(?i)\b(?:another tab|new tab|in the .{1,48} tab|actually|and (?:then|open|click|send|submit)|then (?:click|open|press|submit)|address bar|search on google|on youtube|on google|on wikipedia|on github|password|pin code|token|private|secret|my screen|my desktop|clipboard|in my files|the web)\b|[\p{Cc}\p{Cf}@]"))return null;
        if(Regex.IsMatch(m.Groups[1].Value,@"(?i)^(?:google|bing|github|youtube|wikipedia)(?: for |$)"))return null;
        var term=m.Groups[1].Value;
        // "Search how to report a lost card" asks the web, unless the person names this page.
        if(!Regex.IsMatch(cmd,@"(?i)\b(?:here|this|current)\b") && Actions.AsksWeb(term))return null;
        // "Find my next appointment with Anna" and "find a recipe and send it" are not for the box on this page.
        if(!Regex.IsMatch(cmd,@"(?i)\b(?:here|this (?:page|site|website|tab)|current)\b") && (PlainSpeech.Own(term) || !Regex.IsMatch(cmd,@"(?i)\bsearch(?: up)? for\b") && (PlainSpeech.ForTheWeb(term) || Regex.IsMatch(term,@"(?i)\b(?:music|songs?)\b(?! (?:videos?|store))"))))return null;
        // "Find me when you're done" and "find an uber" are not for the box either.
        if(!OnThisPage(cmd) && !Regex.IsMatch(cmd,@"(?i)\b(?:here|(?:this|the current|the) (?:page|site|website|webpage|tab|shop|store|list|table|document|article))\b") && !SaidLiterally.ForThePage(cmd,term))return null;
        if(Regex.IsMatch(term,@"(?i)\binstead of\b") && !Regex.IsMatch(term,"^(?:“[^“”]+”|\"[^\"]+\")$"))return null;
        return Actions.WithoutPlease(term);
    }
    internal static bool OnThisPage(string cmd)=>Regex.IsMatch(cmd,@"(?i)\b(?:this|the current) (?:page|tab|website|site)\b|^search here\b");
    internal static bool SearchFocus(string q)=>Regex.IsMatch(Words(Actions.CommandText(q)),@"^(?:go to|select|click|hit|focus|press|tap|activate)(?: on)? (?:the |this )?(?:website |page |wikipedia )?search (?:box|bar|field|input)$");
    // Chrome describes a page only after someone asks for it, so the first read after it
    // starts can be empty. Waits up to 600 ms, only before anything is sent, and stops
    // waiting when the person does something.
    internal static T FirstRead<T>(Func<T> read,Func<T,bool> ready,Func<bool> wait){
        for(int i=0;i<4;i++){
            try{var value=read();if(ready(value))return value;}
            catch(InvalidOperationException){}
            if(!wait())break;
        }
        return read();
    }
    static Func<bool> QuietWait(CancellationToken ct){
        var start=Measure();
        return ()=>{
            if(ct.WaitHandle.WaitOne(150))ct.ThrowIfCancellationRequested();
            return !InputHeld() && start.SameInput(Measure());
        };
    }
    static AutomationElement FirstPage(IntPtr h,CancellationToken ct,Func<IntPtr,AutomationElement> read){
        if(!Browser(h))return read(h);
        return FirstRead(()=>read(h),page=>Val(page).Length>0,QuietWait(ct));
    }
    static AutomationElement WebPage(IntPtr h){
        if(!Browser(h))throw Error("I need a browser window.");
        var d=MainDocument(AutomationElement.FromHandle(h),_=>false);
        return d??throw (MainDocument(AutomationElement.FromHandle(h)) is {} own && Val(own).Length>0
            ?Error("This browser page isn’t a website, so I can’t do that here.",StopReason.PageType)
            :Error("The browser hasn’t shown me this page yet. Try again in a moment.",StopReason.PageNotReady));
    }
    // Switching tabs, scrolling, Back and Reload never need a website. They also
    // work from the browser's own reading pages. Settings, extensions, passwords
    // and flags stay out, and so does every unlisted internal page.
    internal static bool ReadablePage(string? address){
        if(!Uri.TryCreate(address,UriKind.Absolute,out var uri))return false;
        if(uri.Scheme is "http" or "https" or "file")return true;
        return uri.Scheme is "chrome" or "edge" or "brave" or "opera" or "vivaldi" &&
            uri.Host is "newtab" or "new-tab-page" or "new-tab-page-third-party" or "history" or "downloads" or "bookmarks" or "favorites";
    }
    // A website always wins, so a side panel can't replace the page next to it.
    static AutomationElement? MainDocument(AutomationElement root,Func<AutomationElement,bool>? other=null){
        var visible=Controls(root,ControlType.Document).Where(x=>!x.Current.IsOffscreen).ToArray();
        var facts=visible.Select(x=>{var r=x.Current.BoundingRectangle;return (Val(x),r.IsEmpty?0:r.Width*r.Height);}).ToArray();
        int at=PageRule.Page(facts,a=>ReadablePage(a));
        // The caller can want a certain kind of page. A website is always one of them.
        return at>=0 && (other==null || PageRule.Website(facts[at].Item1) || other(visible[at]))?visible[at]:null;
    }
    static AutomationElement ReadingPage(IntPtr h){
        if(!Browser(h))throw Error("I need a browser window.");
        for(int i=0;;i++){
            var root=AutomationElement.FromHandle(h);
            if(MainDocument(root,x=>ReadablePage(Val(x))) is {} page)return page;
            // Right after a click the new page can be there without its address, or not be there yet. Only a page that says it is another kind is refused at once.
            bool own=MainDocument(root) is {} shown && Val(shown).Length>0;
            if(own || i>=9)throw own?Error("I don’t scroll, go back or reload on this browser page.",StopReason.PageType)
                :Error("The browser hasn’t shown me this page yet. Try again in a moment.",StopReason.PageNotReady);
            Thread.Sleep(150);
        }
    }
    // Only for switching between tabs. Nothing inside the page is used.
    static AutomationElement TabPage(IntPtr h){
        if(!Browser(h))throw Error("I need a browser window.");
        return MainDocument(AutomationElement.FromHandle(h))??throw Error("The browser hasn’t shown me this page yet. Try again in a moment.",StopReason.PageNotReady);
    }
    internal static bool SiteSearchResult(string origin,string url,string text){
        if(string.IsNullOrWhiteSpace(text) || url==origin || !Uri.TryCreate(origin,UriKind.Absolute,out var before) ||
           !Uri.TryCreate(url,UriKind.Absolute,out var after) || after.Scheme is not ("http" or "https") ||
           after.UserInfo!="" || before.GetLeftPart(UriPartial.Authority)!=after.GetLeftPart(UriPartial.Authority) ||
           before.PathAndQuery==after.PathAndQuery)return false;
        var queries=after.Query.TrimStart('?').Split('&').Select(x=>x.Split('=',2))
            .Where(x=>System.Net.WebUtility.UrlDecode(x[0]) is "q" or "query" or "search" or "search_query" or "s" or "term").ToArray();
        return queries.Length==1 && queries[0].Length==2 && System.Net.WebUtility.UrlDecode(queries[0][1])==text;
    }
    internal static bool SameSite(string a,string b)=>Uri.TryCreate(a,UriKind.Absolute,out var one) && Uri.TryCreate(b,UriKind.Absolute,out var two) &&
        (two.Scheme is "http" or "https") && two.UserInfo=="" && one.GetLeftPart(UriPartial.Authority)==two.GetLeftPart(UriPartial.Authority);
    internal static string InPage(IntPtr h,string? text,CancellationToken ct,bool submit=true,Action? guard=null,bool opened=false){
        var doc=FirstPage(h,ct,WebPage);string original=Val(doc);
        string tab=CurrentTabKey(h,doc);
        LastTyped=null;
        if(tab.Length==0)throw Error("I couldn't verify the search tab.");
        var document=doc.GetRuntimeId();
        AutomationElement[] Fields(){
            return Controls(doc,ControlType.Edit,ControlType.ComboBox).Where(e=>
                UsableText(e) && (SearchName(e.Current.Name) || Regex.IsMatch(e.Current.Name+" "+e.Current.AutomationId+" "+e.Current.HelpText,
                    @"(?i)\b(search|find|query|buscar|rechercher|suchen)\b|searchbox|searchinput|search[-_]?(?:field|query|text|input)"))).Take(8).ToArray();
        }
        AutomationElement? box=null;
        for(int attempt=0;attempt<6;attempt++){
            ct.ThrowIfCancellationRequested();
            if(Val(doc)!=original || doc.Current.IsOffscreen)throw Error("The page changed before I found the search box.");
            var fields=Fields();
            if(fields.Length>0){box=BestField(fields);break;}
            if(attempt<5)ct.WaitHandle.WaitOne(160);
        }
        if(box==null){
            // Many pages keep the field behind a magnifying glass, above all in a narrow window. Opening it changes nothing.
            var glass=opened?null:Controls(doc,ControlType.Button,ControlType.Hyperlink).FirstOrDefault(b=>!b.Current.IsOffscreen && b.Current.IsEnabled &&
                (SearchName(b.Current.Name) || Regex.IsMatch(b.Current.Name??"",@"(?i)^(?:open|show|toggle|expand|display) (?:the )?search(?: (?:box|bar|field|form|menu|panel|overlay))?$")) &&
                b.TryGetCurrentPattern(InvokePattern.Pattern,out _));
            if(glass==null)return opened?"I opened the search on this page but found no field to type in.":"I found no accessible search field on this page. I left the tab unchanged.";
            guard?.Invoke();ct.ThrowIfCancellationRequested();Focus(h);
            var spot=ActionPoint(glass);
            if(TopAt(spot)!=h || !Receives(glass,spot))throw Error(Covering(h,spot,"The search button"));
            AnnounceIndependent(spot,ct,area:glass.Current.BoundingRectangle);guard?.Invoke();
            RequireFocus(h);if(CurrentTabKey(h,WebPage(h))!=tab || Val(WebPage(h))!=original)throw Error("The page changed before I opened its search.");
            Press(glass);
            if(ct.WaitHandle.WaitOne(350))ct.ThrowIfCancellationRequested();
            // The page may have opened its search page instead. It has to be the same tab and the same site.
            var after=FirstPage(h,ct,WebPage);
            if(CurrentTabKey(h,after)!=tab || !Uri.TryCreate(Val(after),UriKind.Absolute,out var now) || now.Host!=new Uri(original).Host)
                throw Error("The page changed after I opened its search. I typed nothing.");
            return InPage(h,text,ct,submit,guard,true);
        }
        var field=box.GetRuntimeId();
        var rect=box.Current.BoundingRectangle;
        var initial=Val(box);
        guard?.Invoke();ct.ThrowIfCancellationRequested();Focus(h);
        var point=new System.Drawing.Point((int)(rect.Left+rect.Width/2),(int)(rect.Top+rect.Height/2));
        void ValidateField(string expected,bool focused){
            ct.ThrowIfCancellationRequested();
            RequireFocus(h);
            var live=WebPage(h);
            if(!document.SequenceEqual(live.GetRuntimeId()) || Val(live)!=original || CurrentTabKey(h,live)!=tab)
                throw Error("The search tab or document changed.");
            var current=Fields();
            if(!current.Any(f=>f.GetRuntimeId().SequenceEqual(field)) ||
               Val(box)!=expected || (focused?!ExactFocus(box):box.Current.BoundingRectangle!=rect))
                throw Error("The search field changed.");
            // Nothing is clicked here: the text and Enter go to the focus. Many fields grow or open a list over themselves
            // once they have it, so their place counts only before that.
            if(!focused && TopAt(point)!=h)throw Error(Covering(h,point,"The search field"));
            RequireFocus(h);ct.ThrowIfCancellationRequested();
        }
        ValidateField(initial,false);
        AnnounceIndependent(point,ct,area:rect);guard?.Invoke();
        ValidateField(initial,false);
        box.SetFocus();
        for(int retry=0;retry<16 && !box.Current.HasKeyboardFocus;retry++){
            if(ct.WaitHandle.WaitOne(40))ct.ThrowIfCancellationRequested();
            RequireFocus(h);
            if(Val(doc)!=original)throw Error("The page changed before I typed.");
        }
        if(text==null && box.Current.HasKeyboardFocus)ValidateField(initial,true);
        if(text==null)return box.Current.HasKeyboardFocus?"Search field focused.":"The page didn’t focus the search field.";
        ct.ThrowIfCancellationRequested();RequireFocus(h);
        if(!box.Current.HasKeyboardFocus || Val(doc)!=original)throw Error("Search focus changed.");
        guard?.Invoke();
        ValidateField(initial,true);
        var button=submit?SearchButton():null;
        var buttonId=button?.GetRuntimeId();
        var writer=(ValuePattern)box.GetCurrentPattern(ValuePattern.Pattern);
        ct.ThrowIfCancellationRequested();
        writer.SetValue(text);
        // The page reports the text only after it has taken it.
        ShortPause.Wait(()=>Val(box)==text && box.Current.HasKeyboardFocus,140,ct);ct.ThrowIfCancellationRequested();RequireFocus(h);
        // Some sites search while it is typed and write the words into their address.
        string typedAt=Val(doc);
        if(typedAt!=original){
            if(ct.WaitHandle.WaitOne(250))ct.ThrowIfCancellationRequested();
            var live=WebPage(h);typedAt=Val(live);
            if(CurrentTabKey(h,live)==tab && SiteSearchResult(original,typedAt,text)){RequireFocus(h);LastTyped=null;return "Opened search results in this tab.";}
            // Still the same page with the same words in the same field, so it goes on from there.
            if(document.SequenceEqual(live.GetRuntimeId()) && SameSite(original,typedAt))original=typedAt;
        }
        if(Val(doc)!=original || Val(box)!=text || !box.Current.HasKeyboardFocus)throw Error("I couldn’t verify the search field after typing.");
        guard?.Invoke();
        ValidateField(text,true);
        NoteTyped(h,box,text);
        if(!submit)return "Typed “"+text+"” in the search field. Say “search” to send it.";
        AutomationElement? SearchButton(){
            var buttons=Controls(doc,ControlType.Button).Where(b=>!b.Current.IsOffscreen && b.Current.IsEnabled && SearchName(b.Current.Name)).Take(2).ToArray();
            var near=SubmitNear(doc,box);
            if(buttons.Length>1 || buttons.Length==1 && (near==null || !Automation.Compare(near,buttons[0])))
                return null; // More than one could be meant. Enter in the field is never the wrong one.
            return near;
        }
        guard?.Invoke();
        ValidateField(text,true);
        var fresh=SearchButton();
        // Typing often brings a button up or replaces it. Then Enter in the field sends the search.
        if(buttonId==null || fresh==null || !buttonId.SequenceEqual(fresh.GetRuntimeId()))fresh=null;
        RequireFocus(h);ct.ThrowIfCancellationRequested();
        if(!box.Current.HasKeyboardFocus || Val(box)!=text || Val(doc)!=original)throw Error("Search focus changed.");
        ct.ThrowIfCancellationRequested();
        string shown=SearchView(h);
        if(fresh!=null)Press(fresh);else Send(Key(13,0),Key(13,2));
        LastTyped=null;
        for(int i=0;i<20;i++){
            // A button that did nothing: the same words still stand in the same field of the same page. Enter sends them, once.
            if(i==12 && fresh!=null && SearchView(h)==shown){
                try{
                    if(Val(doc)==original && Val(box)==text && UsableText(box)){
                        if(!ExactFocus(box))box.SetFocus();
                        guard?.Invoke();ValidateField(text,true);fresh=null;Send(Key(13,0),Key(13,2));
                    }
                }catch(ElementNotAvailableException){}
            }
            if(ct.WaitHandle.WaitOne(125))ct.ThrowIfCancellationRequested();
            try{
                RequireFocus(h);
                var result=WebPage(h);
                if(CurrentTabKey(h,result)!=tab)break;
                var url=Val(result);
                if(url==original)continue;
                if(!SiteSearchResult(original,url,text))break;
                if(ct.WaitHandle.WaitOne(125))ct.ThrowIfCancellationRequested();
                var settled=WebPage(h);
                RequireFocus(h);
                if(!Automation.Compare(result,settled) || CurrentTabKey(h,settled)!=tab || Val(settled)!=url)break;
                ct.ThrowIfCancellationRequested();
                return "Opened search results in this tab.";
            }
            catch(Exception ex)when(ex is InvalidOperationException or ElementNotAvailableException){}
        }
        // Some pages show the results without a new address.
        return SearchView(h) is {Length:>0} seen && seen!=shown?"Searched.":"I sent the search once, but I see no change on the page.";
    }
    internal static string PickLink(IntPtr h,int position,string q,CancellationToken ct,bool test=false,Action<PageStep>? record=null,PageStep? restored=null){
        var doc=FirstPage(h,ct,WebPage);string original=Val(doc);var area=doc.Current.BoundingRectangle;
        var tabKey=CurrentTabKey(h,doc);
        var bounds=Bounds(h);
        var cache=new CacheRequest();
        foreach(var prop in new[]{AutomationElement.NameProperty,AutomationElement.IsEnabledProperty,AutomationElement.IsOffscreenProperty,AutomationElement.BoundingRectangleProperty,ValuePattern.ValueProperty})cache.Add(prop);
        AutomationElement[] all;
        using(cache.Activate())all=Controls(doc,ControlType.Hyperlink);
        var visible=all.Where(e=>{
            var c=e.Cached;var r=c.BoundingRectangle;
            if(c.IsOffscreen || !c.IsEnabled || r.IsEmpty || !area.Contains(r.Left+r.Width/2,r.Top+r.Height/2)||string.IsNullOrWhiteSpace(c.Name))return false;
            if(Regex.IsMatch(c.Name,@"(?i)\b(?:donat\w*|fundrais\w*|sponsor\w*|advertisement|support wikipedia|contributions?|help us|read more|sign up|subscribe|payment|gift)\b"))return false;
            if(WikiUrl(original)){
                var raw=e.GetCachedPropertyValue(ValuePattern.ValueProperty,true) as string;
                if(!Uri.TryCreate(raw,UriKind.Absolute,out var link) || !WikiUrl(raw) || !link.AbsolutePath.StartsWith("/wiki/") || link.AbsolutePath.Contains(':') || link.AbsolutePath=="/wiki/Main_Page" || link.Fragment!="" || link.AbsolutePath==new Uri(original).AbsolutePath)return false;
                if(r.Left<area.Left+area.Width*.14 || r.Top<area.Top+64)return false;
            }
            if(Regex.IsMatch(c.Name,@"(?i)^(skip to|jump to|main menu|search|log in|create account|privacy|terms|sign in|wikipedia,? the free encyclopedia)"))return false;
            return true;
        }).OrderBy(e=>Math.Round(e.Cached.BoundingRectangle.Top/9)).ThenBy(e=>e.Cached.BoundingRectangle.Left).ToList();
        bool results=restored?.ResultsOnly??q.Contains("result",StringComparison.OrdinalIgnoreCase);
        if(results){
            visible=visible.Where(e=>e.Cached.BoundingRectangle.Height>=19 && e.Cached.Name.Length>8 && !Regex.IsMatch(e.Cached.Name,@"(?i)\b(advertisement|sponsored)\b")).ToList();
        }
        string fingerprint=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(string.Join("\n",visible.Select(e=>e.Cached.Name+"\t"+(e.GetCachedPropertyValue(ValuePattern.ValueProperty,true) as string))))));
        if(restored!=null && (restored.LinkSet!=fingerprint || !restored.Matches(h,Check(h),tabKey,original,Environment.TickCount64)))
            throw Error("The visible links changed. Which link should I open?");
        int ix=position<0?visible.Count-1:position-1;
        if(ix<0||ix>=visible.Count)return "That link isn’t visible on this page.";
        var a=visible[ix];var name=a.Cached.Name;
        var cachedUrl=a.GetCachedPropertyValue(ValuePattern.ValueProperty,true) as string;
        if(LastingEffect(name) || Binds("Hyperlink",name) || cachedUrl!=Val(a) || !Uri.TryCreate(cachedUrl,UriKind.Absolute,out var dest)||dest.Scheme is not ("https" or "http") || Sensitive(dest.AbsolutePath))return "I couldn’t verify a normal web link there.";
        var r=a.Cached.BoundingRectangle;
        if(!test){
            ct.ThrowIfCancellationRequested();BrowserFocus(h,ct);
            var p=ActionPoint(a); // A link over two lines has other text in the middle of its box.
            if(TopAt(p)!=h)throw Error(Covering(h,p,"That link",a));
            RequireFocus(h);if(!Receives(a,p))throw Error(Covering(h,p,"That link",a));AnnounceIndependent(p,ct,area:r);
            // The page may have pushed this same link a little. Everything is checked again below.
            var place=a.Current.BoundingRectangle;
            if(SmallMove(r,place) && area.Contains(place.Left+place.Width/2,place.Top+place.Height/2)){
                r=place;p=ActionPoint(a);
                if(TopAt(p)!=h || !Receives(a,p))throw Error(Covering(h,p,"That link",a));
                AnnounceIndependent(p,ct,area:r);
            }
        }
        ct.ThrowIfCancellationRequested();
        if(Val(doc)!=original || a.Current.Name!=name || r!=a.Current.BoundingRectangle || a.Current.IsOffscreen || !Uri.TryCreate(Val(a),UriKind.Absolute,out var again)||again!=dest)throw Error("The link changed.");
        var point=ActionPoint(a);
        if(!a.Current.IsEnabled || Val(WebPage(h))!=original || bounds!=Bounds(h) ||
           (tabKey!="" && CurrentTabKey(h,doc)!=tabKey) || TopAt(point)!=h || !Receives(a,point))
            throw Error("The link or page changed. I stopped.");
        void BeforeLink(){
            ct.ThrowIfCancellationRequested();
            if(!test)RequireFocus(h);
            if(a.Current.Name!=name || a.Current.BoundingRectangle!=r || !a.Current.IsEnabled || a.Current.IsOffscreen ||
               Val(a)!=cachedUrl || Val(WebPage(h))!=original || Bounds(h)!=bounds ||
               (tabKey!="" && CurrentTabKey(h,doc)!=tabKey) || TopAt(point)!=h || !Receives(a,point))
                throw Error("The link changed before activation.");
            ct.ThrowIfCancellationRequested();
        }
        if(!AccessibleButton(h,new Item(a,"Hyperlink",name,r),BeforeLink,ct,null)){BeforeLink();Press(a);}
        for(int i=0;i<32;i++){
            ct.WaitHandle.WaitOne(140);ct.ThrowIfCancellationRequested();
            if(!test)RequireFocus(h);
            try{
                var after=WebPage(h);
                var url=Val(after);
                if(url==original || !Uri.TryCreate(url,UriKind.Absolute,out var loaded) ||
                   loaded.AbsoluteUri!=dest.AbsoluteUri || string.IsNullOrWhiteSpace(after.Current.Name))continue;
                if(tabKey!="" && CurrentTabKey(h,after)!=tabKey)break;
                if(Regex.IsMatch(after.Current.Name,@"(?i)site can.t be reached|privacy error|access denied"))break;
                var snap=CaptureMoment(h);
                if(snap.Area!=bounds || Val(after)!=url || !Current(snap))continue;
                ct.ThrowIfCancellationRequested();
                if(tabKey!="")record?.Invoke(new PageStep(h,Check(h),tabKey,original,url,Environment.TickCount64){LinkSet=fingerprint,ResultsOnly=results});
                return "Showing "+ShortTitle(after.Current.Name)+".";
            }catch(ElementNotAvailableException){}catch(InvalidOperationException){}
        }
        throw Error("I activated the link but couldn't verify that page in this tab. I didn't retry.");
    }
}



