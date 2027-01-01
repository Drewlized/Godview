using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;

namespace DrewOrbit;
public static partial class Desktop
{
    // A user's reference to the current page is deliberately separate from a web search.
    internal sealed record PageRequest(string Operation,string Kind,string Title,int Index,bool Point)
    {
        internal MediaDetail? Detail {get;init;}
        internal bool Menu {get;init;}
        internal bool Copies=>Operation!="open";
        internal bool NeedsLink=>Operation is "open" or "address" or "label";
    }
    internal static PageRequest? PageIntent(string speech)
    {
        if(string.IsNullOrWhiteSpace(speech) || speech.Length>400 || Intent.IsDiscussion(speech))return null;
        var text=Regex.Replace(Words(Actions.CommandText(speech)),@"\bthumb nail\b","thumbnail");
        text=Regex.Replace(text,@"^(?:(?:oh+|uh+|um+|so|okay|please|just|go ahead and|can (?:we|i|you)|could (?:we|i|you)|would you|i want to|i d (?:like|love) to|i would like to|let (?:s|me)|would you mind|do you mind|mind) )+","");
        text=Regex.Replace(text,@" (?:for me|please|on this page|on the screen|on this screen|that s on the screen|i can see|to (?:my |the )?clipboard)$","");
        if(Regex.IsMatch(text,@"\b(?:no|don t|never|not|without|avoid|except|instead|then|or|unless|cancel|if|and (?:also |please )?(?:open|click|type|enter|remove|press|close|send|post|buy|go|download|install|copy|paste|fill|submit))\b"))return null;
        if(MediaRequest(speech) is {} media)return media;
        text=PageLanguage(text);
        var m=Regex.Match(text,@"^(?<verb>copy|follow|visit|open(?:ing)?|click(?:ing)?(?: on| through to)?|press|tap(?: on)?|select|hit|choose|pick|go to|show me|play|watch|put on|take a look at|check out) (?<rest>.+)$");
        if(!m.Success)return null;
        var rest=m.Groups["rest"].Value;
        bool copy=m.Groups["verb"].Value=="copy";
        string operation=copy?"address":"open";
        if(copy){
            var page=Regex.Match(rest,@"^(?:(?:this|the|current|this current|the current) )?(?:(?:page|website|tab|site)(?: s)? )?(url|address|title|link)(?: (?:of|to|for) (?:this|the|the current) (?:page|website|tab|site))?$");
            if(page.Success && (Regex.IsMatch(rest,@"\b(page|website|tab|site|current)\b") || page.Groups[1].Value is "url" or "address"))
                return new(page.Groups[1].Value=="title"?"pageTitle":"pageUrl","","",0,false);
            if(Regex.IsMatch(rest,@"^(?:(?:the|this|that) )?(?:text|title|label|name) (?:on|of|for|from) | (?:link|video|thumbnail|clip)(?: s)? (?:text|title|label|name)$"))operation="label";
            rest=Regex.Replace(rest,@"^(?:(?:this|the|that) )?(?:link address|link|url|address|title|text|label|name) (?:on|of|to|for|from) (?=(?:this|that|the) (?:\w+ )?(?:link|thumbnail|video|clip)\b)","");
            rest=Regex.Replace(rest,@" (?:s )?(?:address|url|text|title|label|name)$","");
        }
        if(Regex.IsMatch(rest,@"\b(?:new|another|separate) tab$"))return null; // preserve the dedicated new-tab path
        if(!copy && rest is "the current video" or "the current clip" or "the current page")return null;
        rest=Regex.Replace(rest,@"^(?:the )?link (?:to|for|on) (?=(?:the |this |that )?(?:\w+ )?(?:video|clip|thumbnail|image|picture)\b)","");
        rest=Regex.Replace(rest,@"^(?:(?:the|this|that) )?link (?:on|to|for|in) (?:the |that |this )?(video|clip|thumbnail|image|picture)$",x=>Regex.IsMatch(rest,@"\b(this|that)\b")?"this "+x.Groups[1].Value:"the "+x.Groups[1].Value);
        bool point=Regex.IsMatch(rest,@"^(this|that) | (?:here|there|under (?:the|my) (?:mouse|pointer|cursor)|i m pointing at|i am pointing at)$");
        rest=Regex.Replace(rest,@" (?:right |over )?(?:here|there|under (?:the|my) (?:mouse|pointer|cursor)|i m pointing at|i am pointing at)$","");
        rest=Regex.Replace(rest,@"^(?:this|the|that) ","");
        rest=Regex.Replace(rest,@"^(video|clip|thumbnail|picture|image)(?: s)? link$","$1");
        const string role=@"(?<kind>video|clip|thumbnail|picture|photo|image|link|hyperlink|headline|article|result)";
        const string ordinal=@"(?<n>first|second|third|fourth|fifth|sixth|seventh|eighth|ninth|tenth|last|top|bottom|[1-9]\d?(?:st|nd|rd|th)?|one|two|three|four|five)";
        var target=Regex.Match(rest,"^(?:"+ordinal+@" )?(?:visible )?"+role+"(?: (?:number )?"+ordinal+")?$");
        if(!target.Success)target=Regex.Match(rest,"^"+role+@" (?:titled|named|called|labelled|labeled|that (?:reads|says)|with (?:the )?(?:name|title|text|words)|for|to|about|saying|reading) (?<title>.+)$");
        if(!target.Success)target=Regex.Match(rest,@"^(?<title>.+?) "+role+"$");
        if(!target.Success)return null;
        var n=target.Groups["n"];if(n.Captures.Count>1)return null;
        var title=target.Groups["title"].Value;
        if(title.Length is 1 or >200 || Regex.IsMatch(title,@"^(?:a|any|my|some|other|next|previous|current|new|another|youtube|a new|one more|the other|an)$"))return null;
        string kind=target.Groups["kind"].Value switch{"video" or "clip"=>"video","thumbnail" or "picture" or "photo" or "image"=>"image",_=>"link"};
        if(kind=="image" && copy && operation=="address" && !Regex.IsMatch(text,@"\b(?:link|address|url)\b"))return null;
        if(kind=="image" && !copy && !text.Contains("thumbnail") && !text.Contains("link") && title=="")return null;
        if(!copy && kind=="link" && LinkNumber(text)!=0)return null;
        int index=n.Value switch{""=>0,"first" or "top" or "one"=>1,"second" or "two"=>2,"third" or "three"=>3,"fourth" or "four"=>4,"fifth" or "five"=>5,"sixth"=>6,"seventh"=>7,"eighth"=>8,"ninth"=>9,"tenth"=>10,"last" or "bottom"=>-1,_=>int.Parse(Regex.Match(n.Value,@"^\d+").Value)};
        return new(operation,kind,title,index,point && title=="" && index==0);
    }
    internal static bool PageAnchor(nint h,Pointing point,CancellationToken ct){
        ct.ThrowIfCancellationRequested();
        point.CheckClick(h);
        // Walking back from the hit can stop at a renderer boundary after navigation.
        // Instead descend from the checked browser document and verify the hit against it.
        if(h!=point.Window || GetAncestor(WindowFromPoint(point.Cursor),2)!=h || !Browser(h))return false;
        AutomationElement page;
        try{page=WebPage(h);}catch(InvalidOperationException){return false;}
        if(!page.Current.BoundingRectangle.Contains(point.Cursor.X,point.Cursor.Y))return false;
        return PageCandidates(page,ct).Any(l=>l.Box.Contains(point.Cursor.X,point.Cursor.Y) &&
            !l.Node.Current.IsPassword && Receives(l.Node,point.Cursor));
    }

    // For a bare title, only promote a uniquely named accessible link. A competing
    // visible control or a missing label leaves the normal application router in charge.
    internal static string BareLinkTitle(string speech){
        if(Intent.IsDiscussion(speech))return "";
        var q=Words(Actions.CommandText(speech));
        var m=Regex.Match(q,@"^(?:click(?: on)?|open|visit|follow|tap(?: on)?|go to|watch|play) (.{3,180})$");
        if(!m.Success || AtPointer(q) || Regex.IsMatch(q,@"\b(?:then|instead|never|not|without|don t|or|except|and (?:open|click|go|press|type|buy|send|install|post)|tab|button|window|menu|field|search|first|second|third|last|here|there|next|previous)\b"))return "";
        return m.Groups[1].Value;
    }
    internal static PageRequest? MatchPageTitle(nint h,string title,CancellationToken ct){
        try{
            var page=WebPage(h);
            var links=PageCandidates(page,ct);
            if(!links.Any(l=>Words(l.Title)==title))return null;
            var byName=new CacheRequest();
            byName.Add(AutomationElement.NameProperty);byName.Add(AutomationElement.IsOffscreenProperty);
            using(byName.Activate()){
                if(Controls(page,ControlType.Button,ControlType.Edit,ControlType.MenuItem,ControlType.TabItem,ControlType.CheckBox)
                    .Any(n=>!n.Cached.IsOffscreen && Words(n.Cached.Name??"")==title))return null;
            }
            return new("open","exact",title,0,false);
        }catch(Exception ex)when(ex is ElementNotAvailableException or InvalidOperationException or System.Runtime.InteropServices.COMException){return null;}
    }

    internal sealed record LinkOutcome(string Message,string? Clipboard=null, PageStep? Step=null,PageChoice? Choices=null,Desktop.Doubt? Several=null);
    internal sealed record WebLink(AutomationElement Node,string Title,string Url,System.Windows.Rect Box,string Id)
    {
        internal bool Video=>Regex.IsMatch(Url,@"(?i)/(?:watch|videos?|shorts|live|clips?|embed|reels?)(?:[/?#]|$)|\.(?:mp4|webm|mov)(?:[?#]|$)|^https?://(?:www\.)?(?:youtu\.be|vimeo\.com)/") ||
            Regex.IsMatch(Title+" "+Id,@"(?i)\b(?:video|trailer|clip)\b");
        internal bool Thumbnail=>Id=="thumbnail" || Box.Width>=65 && Box.Height>=46;
    }
    static List<WebLink> PageCandidates(AutomationElement page,CancellationToken ct)
    {
        var viewport=page.Current.BoundingRectangle;
        var cache=new CacheRequest();
        foreach(var property in new[]{AutomationElement.NameProperty,AutomationElement.IsEnabledProperty,AutomationElement.IsOffscreenProperty,
            AutomationElement.BoundingRectangleProperty,AutomationElement.AutomationIdProperty,ValuePattern.ValueProperty})cache.Add(property);
        AutomationElement[] nodes;
        using(cache.Activate())nodes=Controls(page,ControlType.Hyperlink);
        var result=new List<WebLink>();
        foreach(var el in nodes){
            ct.ThrowIfCancellationRequested();
            var c=el.Cached;var box=c.BoundingRectangle;
            if(c.IsOffscreen || !c.IsEnabled || box.IsEmpty || box.Width<2 || box.Height<2 || !viewport.IntersectsWith(box))continue;
            var url=el.GetCachedPropertyValue(ValuePattern.ValueProperty,true) as string;
            if(!Uri.TryCreate(url,UriKind.Absolute,out var uri) || uri.Scheme is not ("https" or "http") || uri.UserInfo!="")continue;
            result.Add(new(el,c.Name??"",url!,box,c.AutomationId??""));
        }
        return result;
    }
    static bool SameVideo(string a,string b)=>a==b || VideoId(a) is {Length:>0} id && VideoId(b)==id;
    static string MatchWords(string s)=>Regex.Replace(Words(s),@"\bversus\b","vs");
    // Treat spacing and "versus" as transcription variants only across a
    // word-bounded phrase. Keep digits and every letter, and reject duplicates.
    static bool TitlePhrase(string title,string query){
        if(query.Length<6 || !query.Contains(' '))return false;
        var wanted=MatchWords(query).Replace(" ","");
        if(wanted.Length<6)return false;
        var words=MatchWords(title);
        for(int start=0;start<words.Length;start++){
            if(start!=0 && words[start-1]!=' ')continue;
            int i=0,j=start;
            for(;i<wanted.Length && j<words.Length;j++){
                if(words[j]==' ')continue;
                if(wanted[i]!=words[j])break;
                i++;
            }
            if(i==wanted.Length && (j==words.Length || words[j]==' '))return true;
        }
        return false;
    }
    // The duration strip, padding, and hover preview often sit outside the hit
    // boxes of both links. Only join aligned parts of the SAME visible video.
    // Never substitute a nearest neighbour or use the gap as a click location.
    internal static WebLink? VideoCardAt(List<WebLink> links,System.Drawing.Point point){
        if(links.Any(l=>l.Box.Contains(point.X,point.Y)))return null;
        WebLink? target=null;
        foreach(var thumb in links){
            var r=thumb.Box;
            if(!thumb.Video || !thumb.Thumbnail || r.Width<64 || r.Height<40 ||
               point.X<r.Left || point.X>r.Right || point.Y<r.Bottom || point.Y>r.Bottom+Math.Min(100,r.Height*.85))continue;
            foreach(var caption in links){
                var b=caption.Box;
                if(caption==thumb || !SameVideo(caption.Url,thumb.Url) || string.IsNullOrWhiteSpace(caption.Title) ||
                   b.Top<r.Bottom-2 || b.Top-r.Bottom>Math.Min(64,r.Height*.5) || b.Bottom<point.Y ||
                   b.Height>Math.Min(110,r.Height*.8) || b.Left<r.Left-r.Width*.25 ||
                   b.Right>r.Right+r.Width*.4 || b.Left+b.Width*.5<r.Left || b.Left+b.Width*.5>r.Right)continue;
                if(target!=null && target!=caption)return null;
                target=caption;
            }
        }
        return target;
    }
    static bool PassiveCardPoint(AutomationElement page,System.Drawing.Point p){
        if(!page.Current.BoundingRectangle.Contains(p.X,p.Y))return false;
        var hit=AutomationElement.FromPoint(new System.Windows.Point(p.X,p.Y));
        for(int depth=0;depth<16 && hit!=null;depth++){
            if(Automation.Compare(page,hit))return true;
            var t=hit.Current.ControlType;
            if((t!=ControlType.Text && t!=ControlType.Image && t!=ControlType.Group &&
                t!=ControlType.Pane && t!=ControlType.ListItem && t!=ControlType.List && t!=ControlType.Custom) ||
               hit.Current.IsKeyboardFocusable || hit.Current.IsPassword ||
               hit.TryGetCurrentPattern(InvokePattern.Pattern,out _))return false;
            hit=TreeWalker.RawViewWalker.GetParent(hit);
        }
        return false;
    }
    internal static WebLink? ChoosePageLink(List<WebLink> links,PageRequest request,System.Drawing.Point? anchor,out string why,Action<WebLink[]>? ambiguity=null)
    {
        why="";
        var list=links.AsEnumerable();
        if(request.Kind=="video")list=list.Where(l=>l.Video);
        if(request.Kind=="image" && request.Title=="")list=list.Where(l=>l.Thumbnail);
        if(request.Title!=""){
            var exact=list.Where(l=>Words(l.Title)==request.Title).ToArray();
            list=exact.Length>0 || request.Kind=="exact"?exact:list.Where(l=>request.Title.Contains(' ') &&
                ((" "+Words(l.Title)+" ").Contains(" "+request.Title+" ") || TitlePhrase(l.Title,request.Title)));
        }
        var candidates=list.ToArray();
        if(request.Point){
            if(anchor==null){why="Point at the link or tell me its title.";return null;}
            var p=anchor.Value;
            candidates=candidates.Where(l=>l.Box.Contains(p.X,p.Y)).ToArray();
            if(candidates.Length==0 && request.Kind=="video" && request.Operation=="open" &&
                request.Index==0 && request.Title=="" && VideoCardAt(links,p) is {} card)return card;
        }else if(request.Title=="" && request.Index==0 && anchor!=null){
            var at=candidates.Where(l=>l.Box.Contains(anchor.Value.X,anchor.Value.Y)).ToArray();
            if(at.Length>0)candidates=at;
        }
        if(candidates.Length==0){
            var role=request.Kind is "link" or "exact"?"link":request.Kind+" link";
            why=request.Point?"There’s no accessible "+role+" at that spot. Tell me its title.":"I couldn’t match a visible "+role+" on this page.";
            return null;
        }
        var groups=OrderedLinks(candidates);
        if(request.Index==0 && groups.Length!=1){
            ambiguity?.Invoke(groups);
            why="I found several "+(request.Kind=="video"?"videos":"links")+". Which title or position?";return null;
        }
        int i=request.Index<0?groups.Length-1:Math.Max(0,request.Index-1);
        if(i>=groups.Length){why="That position isn’t visible on this page.";return null;}
        return groups[i];
    }
    static WebLink[] OrderedLinks(IEnumerable<WebLink> candidates){
        // Title and thumbnail anchors on one card often point to the same video.
        // Cards can have unequal top edges while sharing a row. Sort within
        // the vertical overlap, without letting one tall item join two rows.
        var ordered=new List<WebLink>();var row=new List<WebLink>();
        double bottom=double.NegativeInfinity;
        foreach(var c in candidates.OrderBy(x=>x.Box.Top)){
            if(c.Box.Top+Math.Min(c.Box.Height*.4,8)>bottom){
                ordered.AddRange(row.OrderBy(x=>x.Box.Left));row.Clear();bottom=c.Box.Bottom;
            }
            bottom=Math.Min(bottom,c.Box.Bottom);row.Add(c);
        }
        ordered.AddRange(row.OrderBy(x=>x.Box.Left));
        return ordered.GroupBy(l=>VideoId(l.Url) is {Length:>0} id?"video:"+id:l.Url)
            .Select(group=>group.OrderByDescending(l=>l.Title.Length>1).First()).ToArray();
    }
    // Chrome's standard accessibility bridge can perform the same action with
    // much less blocking. The role, name, URL, bounds and host must all agree.
    static bool WebAccessible(nint h,WebLink link,System.Drawing.Point point,bool activate,CancellationToken ct,Action commit){
        Accessibility.IAccessible element;
        object child;
        try{
            if(AccessibleObjectFromPoint(point,out element,out child)!=0 || element==null || child is not int id || id<0)return false;
            for(int i=0;i<6;i++){
                if(element.get_accRole(child) is not int role)return false;
                if(role==30)break;
                if(role is not (41 or 40 or 20 or 16))return false;
                if(child is int index && index!=0){child=0;continue;}
                if(element.accParent is not Accessibility.IAccessible parent)return false;
                element=parent;child=0;
            }
            if(WindowFromAccessibleObject(element,out var owner)!=0 || GetAncestor(owner,2)!=h ||
               element.get_accRole(child) is not int value || value!=30 || element.get_accName(child)!=link.Title ||
               element.get_accState(child) is not int state || (state & 0x18001)!=0)return false;
            element.accLocation(out var x,out var y,out var w,out var height,child);
            if(new System.Windows.Rect(x,y,w,height)!=link.Box)return false;
            var href=element.get_accValue(child);
            if(string.IsNullOrEmpty(href))return false;
            if(href!=link.Url)throw Error("The browser reported a different destination. I stopped.");
        }catch(System.Runtime.InteropServices.COMException){return false;}catch(NotImplementedException){return false;}
        commit();
        ct.ThrowIfCancellationRequested();
        if(activate)element.accDoDefaultAction(child);
        else element.accSelect(1,child);
        return true;
    }
    internal static LinkOutcome UsePage(nint h,PageRequest request,Pointing? anchor,CancellationToken ct,Action? checkpoint=null,Action? dispatchGuard=null,PageChoice? replyTo=null)
    {
        bool video=request is {Operation:"open",Kind:"video",Menu:false};
        var reads=new PageReadGuard(video,ct);
        return reads.RunOnce(()=>UsePageCore(h,request,anchor,ct,checkpoint,dispatchGuard,replyTo,reads),
            message=>new LinkOutcome(message));
    }
    static LinkOutcome UsePageCore(nint h,PageRequest request,Pointing? anchor,CancellationToken ct,Action? checkpoint,Action? dispatchGuard,PageChoice? replyTo,PageReadGuard reads)
    {
        ct.ThrowIfCancellationRequested();
        BrowserFocus(h,ct);
        var start=Measure();
        var bounds=Bounds(h);
        bool independent=!request.Point && !request.Copies && request.NeedsLink && (request.Title!="" || request.Index!=0);
        void RecheckWindow(){
            RequireFocus(h);
            if(bounds!=Bounds(h))throw Error("The window changed. I stopped.");
            GuardLinkInput(start,bounds,independent,reads.ActivationStarted);
        }
        AutomationElement ReadyPage(){
            for(int i=0;;i++){
                try{return WebPage(h);}
                catch(InvalidOperationException)when(i<4){
                    if(ct.WaitHandle.WaitOne(150))ct.ThrowIfCancellationRequested();
                    RequireFocus(h);GuardLinkInput(start,bounds,independent,false);
                }
            }
        }
        var page=reads.Read(ReadyPage,RecheckWindow);
        string origin=reads.Read(()=>Val(page),RecheckWindow);
        var tab=CurrentTabKey(h,page);
        void CheckPage(){
            ct.ThrowIfCancellationRequested();
            RequireFocus(h);
            if(bounds!=Bounds(h) || page.Current.IsOffscreen || Val(page)!=origin ||
                (tab!="" && CurrentTabKey(h,page)!=tab))throw Error("The page changed. I stopped.");
            GuardLinkInput(start,bounds,independent,false);
        }
        if(!request.NeedsLink){
            var title=page.Current.Name;
            CheckPage();
            if(request.Operation=="pageTitle")return string.IsNullOrWhiteSpace(title)||page.Current.Name!=title?
                new("I couldn’t verify this page’s title."):new("Copied the page title.",title);
            return new("Copied the page address.",origin);
        }
        // A spoken answer selects among the choices actually offered, never
        // whatever happens to be under the user's pointer a moment later.
        var point=replyTo==null && anchor?.Window==h?anchor.Cursor:(System.Drawing.Point?)null;
        string[]? choices=null;
        WebLink[]? several=null;Doubt? unsure=null;
        List<WebLink> CurrentLinks()=>reads.Read(ReadLinks,CheckPage);
        List<WebLink> ReadLinks(){
            var current=PageCandidates(page,ct);
            return request.Detail==null?current:FilterMedia(page,current,request.Detail,ct);
        }
        void CheckChoices(List<WebLink> fresh){
            if(replyTo==null)return;
            string[]? current=null;
            ChoosePageLink(fresh,replyTo.Request,null,out _,items=>current=ChoiceKeys(items));
            if(replyTo.Handle!=h || replyTo.Tab!=tab || replyTo.Page!=origin || replyTo.Expired ||
               !replyTo.Document.SequenceEqual(page.GetRuntimeId()) || current==null || !current.SequenceEqual(replyTo.Keys))
                throw Error("The page or the choices changed. I stopped before selecting one.");
        }
        List<WebLink> links=new();
        WebLink? chosen=null;
        string why="";
        for(int attempt=0;attempt<3;attempt++){
            if(attempt>0){if(ct.WaitHandle.WaitOne(130))ct.ThrowIfCancellationRequested();CheckPage();}
            links=CurrentLinks();
            CheckChoices(links);
            chosen=ChoosePageLink(links,request,point,out why,items=>{choices=ChoiceKeys(items);several=items;});
            if(chosen==null && several!=null && BestLink(h,request,several,out unsure) is {} best){chosen=best;why="";}
            if(chosen!=null || why.Contains("several"))break;
        }
        if(chosen==null){
            CheckPage();
            if(request.Detail!=null && choices==null)why="I couldn't verify those details on any visible video.";
            return new(why,Several:unsure,Choices:choices is {Length:>1 and <=100} && tab!="" && !request.Point
                ?new PageChoice(h,tab,origin,page.GetRuntimeId(),request,choices,Environment.TickCount64):null);
        }
        var a=chosen.Node;
        var name=chosen.Title;
        var sibling=links.FirstOrDefault(l=>l.Title.Length>2 && SameVideo(l.Url,chosen.Url));
        if(name.Length==0 && sibling!=null)name=sibling.Title;
        var dest=new Uri(chosen.Url);
        bool anchored=point.HasValue && chosen.Box.Contains(point.Value.X,point.Value.Y) && request.Index==0 && request.Title=="";
        var p=anchored?point!.Value:ActionPoint(a);
        // The very same link, pushed a little by the page. Validate still checks its new place.
        bool Followed(){
            if(anchored || request.Point || request.Copies)return false;
            CheckPage();
            var box=a.Current.BoundingRectangle;
            if(!SmallMove(chosen.Box,box) || a.Current.Name!=chosen.Title || Val(a)!=chosen.Url)return false;
            chosen=chosen with{Box=box};p=ActionPoint(a);
            return true;
        }
        void Validate()=>reads.Read(()=>{ValidateLink();return true;},RecheckWindow);
        void ValidateLink(){
            CheckPage();
            if(anchored || request.Point)anchor!.CheckClick(h);
            if(request.Point && !anchored && !PassiveCardPoint(page,point!.Value))
                throw Error("That spot is a separate control. Point at the video or its title.");
            // Hover previews and address-bar popups briefly invalidate Chromium's hit-test cache.
            // A read may be repeated. An invocation must not be.
            TopAt(p);
            bool hit=Receives(a,p);
            for(int retry=0;!hit && retry<3;retry++){
                if(ct.WaitHandle.WaitOne(65))ct.ThrowIfCancellationRequested();
                CheckPage();
                if(anchored || request.Point)anchor!.CheckClick(h);
                hit=Receives(a,p);
            }
            if(!a.Current.IsEnabled || a.Current.IsOffscreen || a.Current.IsPassword || a.Current.Name!=chosen.Title ||
                a.Current.BoundingRectangle!=chosen.Box || Val(a)!=chosen.Url ||
                !page.Current.BoundingRectangle.Contains(p.X,p.Y) || TopAt(p)!=h ||
                !hit)throw Error(!hit && a.Current.BoundingRectangle==chosen.Box?Covering(h,p,"That link"):"The link moved, changed or is covered. I stopped.");
            if(chosen.Title=="" && sibling!=null && (sibling.Node.Current.Name!=name || sibling.Node.Current.IsOffscreen ||
                Val(sibling.Node)!=sibling.Url))throw Error("The video title changed. I stopped.");
            ct.ThrowIfCancellationRequested();
        }
        if(!request.Copies && (string.IsNullOrWhiteSpace(name) || LastingEffect(name) || Binds("Hyperlink",name) || Sensitive(Uri.UnescapeDataString(dest.AbsolutePath)) ||
            Regex.IsMatch(Uri.UnescapeDataString(dest.PathAndQuery),@"(?i)(?:^|[/?&=_.-])(?:logout|unsubscribe|delete|checkout|purchase|approve|confirm|download|authorize|signout|install)(?:$|[/&=_.?-])")))
            return new("I couldn’t verify this as an ordinary navigation link. I left it alone.");
        if(!request.Copies && !a.TryGetCurrentPattern(InvokePattern.Pattern,out _))return new("This link doesn’t expose an accessible click.");
        if(request.Menu){
            void MenuGuard(){
                CheckPage();
                if(request.Point){
                    anchor!.CheckClick(h);
                    if(anchored?!Receives(a,p):!PassiveCardPoint(page,point!.Value))throw Error("I couldn't verify the pointed video.");
                }
            }
            return OpenCardMenu(h,page,chosen,request,point,ct,MenuGuard,checkpoint,dispatchGuard);
        }
        Validate();
        // Chromium may expose an old href until the link receives accessibility focus.
        void VerifySelection(){
            if(anchored)return;
            var current=CurrentLinks();
            CheckChoices(current);
            var live=ChoosePageLink(current,request,point,out _);
            if(live==null || !Automation.Compare(a,live.Node) || live.Url!=chosen.Url)
                throw Error("The visible choices changed. I stopped.");
        }
        // Chromium can still expose the old hit-test node after a cover
        // appears. Compare a small physical-pixel patch across the final
        // callbacks. A match never substitutes for the live UIA checks.
        int[] DispatchPixels(){
            ct.ThrowIfCancellationRequested();
            const int side=17;
            using var image=new System.Drawing.Bitmap(side,side);
            HiddenCover.Settle();
            using(var graphics=System.Drawing.Graphics.FromImage(image))
                graphics.CopyFromScreen(p.X-side/2,p.Y-side/2,0,0,image.Size);
            var pixels=new int[side*side];
            for(int y=0;y<side;y++)
                for(int x=0;x<side;x++)pixels[y*side+x]=image.GetPixel(x,y).ToArgb();
            return pixels;
        }
        int[]? activationPixels=null;
        void BeforeInput(){
            Validate();
            dispatchGuard?.Invoke();
            ct.ThrowIfCancellationRequested();
            // A guard can wait for OCR or other external work. Recheck the
            // selection after that wait, including focus at activation only.
            if(activationPixels!=null || dispatchGuard!=null){
                VerifySelection();
                Validate();
                if(activationPixels!=null){
                    if(!a.Current.HasKeyboardFocus)throw Error("The link lost focus.");
                    if(!activationPixels.SequenceEqual(DispatchPixels()))
                        throw Error("The link changed or is covered. I stopped.");
                }
                ct.ThrowIfCancellationRequested();
            }
        }
        if(!a.Current.HasKeyboardFocus && !WebAccessible(h,chosen,p,false,ct,BeforeInput)){
            BeforeInput();a.SetFocus();
        }
        for(int i=0;i<10 && !a.Current.HasKeyboardFocus;i++)if(ct.WaitHandle.WaitOne(30))ct.ThrowIfCancellationRequested();
        if(ct.WaitHandle.WaitOne(110))ct.ThrowIfCancellationRequested();
        if(!a.Current.HasKeyboardFocus)throw Error("The link didn’t receive focus.");
        if(request.Copies && Val(a)!=chosen.Url){
            // Reading an address is safe to refresh. Never retarget a click.
            var fresh=ChoosePageLink(PageCandidates(page,ct),request,point,out _);
            if(fresh==null || !Automation.Compare(a,fresh.Node) || fresh.Title!=chosen.Title || fresh.Box!=chosen.Box || fresh.Url!=Val(a))
                throw Error("The link changed. Nothing copied.");
            chosen=fresh;
        }
        if(request.Copies){checkpoint?.Invoke();Validate();if(replyTo!=null)CheckChoices(PageCandidates(page,ct));}
        if(request.Operation=="label")return string.IsNullOrWhiteSpace(name)?new("The link has no readable label."):new("Copied the link text.",name);
        if(request.Operation=="address")return new("Copied the link address.",chosen.Url);
        Action? resting=independent?()=>GuardLinkInput(start,bounds,true,false):null;
        if(Followed())Validate();
        AnnounceIndependent(p,ct,resting,chosen.Box);
        if(Followed()){Validate();AnnounceIndependent(p,ct,resting,chosen.Box);}
        activationPixels=DispatchPixels();
        VerifySelection();
        checkpoint?.Invoke();
        Validate();
        if(!a.Current.HasKeyboardFocus)throw Error("The link lost focus.");
        GuardLinkInput(start,bounds,independent,false);ct.ThrowIfCancellationRequested();
        void BeforeActivation(){
            BeforeInput();
            reads.Activating();
        }
        if(!WebAccessible(h,chosen,p,true,ct,BeforeActivation)){
            if(!a.TryGetCurrentPattern(InvokePattern.Pattern,out var invoke))throw Error("The link is no longer available.");
            BeforeActivation();((InvokePattern)invoke).Invoke();
        }
        var clock=System.Diagnostics.Stopwatch.StartNew();
        while(clock.ElapsedMilliseconds<4000){
            if(ct.WaitHandle.WaitOne(90))ct.ThrowIfCancellationRequested();
            RequireFocus(h);GuardLinkInput(start,bounds,independent,true);
            try{
                var (after,url,title)=reads.Read(()=>{
                    var document=WebPage(h);
                    return (document,Val(document),document.Current.Name);
                },RecheckWindow);
                if(url==origin || !SameVideo(url,chosen.Url) || string.IsNullOrWhiteSpace(title) ||
                    Regex.IsMatch(title,@"(?i)site can.t be reached|privacy error|access denied|page not found"))continue;
                if(ct.WaitHandle.WaitOne(90))ct.ThrowIfCancellationRequested();
                RequireFocus(h);
                if(!reads.Read(()=>Val(WebPage(h))==url && !after.Current.IsOffscreen,RecheckWindow))continue;
                return new("Opened "+ShortTitle(title)+".",null,tab!="" && CurrentTabKey(h,after)==tab?
                    new PageStep(h,Check(h),tab,origin,url,Environment.TickCount64):null);
            }catch(ElementNotAvailableException){}catch(InvalidOperationException){}
        }
        return new("I clicked once but couldn’t verify the destination. I didn’t retry.");
    }
}

