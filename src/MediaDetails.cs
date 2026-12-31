using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Automation;

namespace DrewOrbit;

public static partial class Desktop
{
    internal sealed record MediaDetail(decimal? Views=null,string Age="",string Channel="");
    const string CountText=@"(?<n>\d{1,12}(?:\.\d{1,3})?)\s*(?<u>billion|million|thousand|k|m|b)?";
    static readonly string[] SpokenNumbers=("zero one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen nineteen twenty").Split();
    static string MediaNumbers(string s){
        s=Regex.Replace(s.ToLowerInvariant(),@"(?<=\d),(?=\d{3}\b)","");
        s=Regex.Replace(s,@"\b("+string.Join('|',SpokenNumbers)+@")\b",m=>Array.IndexOf(SpokenNumbers,m.Value).ToString());
        return Regex.Replace(s,@"(?<=\d) point (?=\d)",".");
    }
    static decimal ViewAmount(Match m)=>decimal.Parse(m.Groups["n"].Value,CultureInfo.InvariantCulture)*
        (m.Groups["u"].Value switch{"k" or "thousand"=>1000m,"m" or "million"=>1000000m,"b" or "billion"=>1000000000m,_=>1m});
    const string AgeText=@"(?<number>[1-9]\d{0,3}|an?)\s*(?<unit>minute|hour|day|week|month|year|min|hr|wk|mo|yr|m|h|d|w|y)s?\s+ago";
    static string AgeMarker(Match m)=>(m.Groups["number"].Value is "a" or "an"?"1":m.Groups["number"].Value)+
        (m.Groups["unit"].Value.StartsWith("mo",StringComparison.Ordinal)?"mo":m.Groups["unit"].Value[..1]);
    static PageRequest? MediaRequest(string speech){
        string s=Actions.CommandText(speech).TrimEnd('.','?','!').ToLowerInvariant();
        if(Regex.IsMatch(Words(s),@"\b(?:dont|stop|wait|unless|twice|repeat|whether|example|quote|tell me|why|explain|instead|cancel|avoid|never|without|except|then|or|not|don t|no|delete|post|subscribe|share|download|buy|new tab|other tab)\b"))return null;
        s=Regex.Replace(s,@"^(?:(?:um+|uh+|i(?:'d| would) like to|i want to|could we|can we|let['’]s|please|just)[,. ]+)+","");
        s=Regex.Replace(s,@"(?:,? (?:for me|please|on this page|on my screen))+$","");
        var menu=Regex.Match(s,@"^(?:open|click(?: on)?|press|show(?: me)?|hit|tap|select|bring up) (?:the )?(?:three dots?|3 dots?|more options|options|more actions|menu)(?: button)? (?:for|on|of|next to|beside|under) (.+)$");
        if(menu.Success){
            if(!Regex.IsMatch(menu.Groups[1].Value,@"^(?:(?:the|this|that) )?(?:"+PositionWord+@" )?(?:video|clip|thumbnail)\b"))return null;
            var inner=PageIntent("play "+menu.Groups[1].Value);
            return inner?.Kind is "video" or "image"?inner with{Menu=true}:null;
        }
        var action=Regex.Match(s,@"^(?:play|watch|start playing|open|choose|click(?: on)?|show me|pick|select|take me to|put on|pull up|i(?:'d| would) like|i want) (?:(?:the|this|that|a) )?(?:one|video|clip|thumbnail) (.+)$");
        if(!action.Success)return null;
        string detail=action.Groups[1].Value;
        var by=Regex.Match(detail,@"^(?:by|from|uploaded by|posted by|on|from the channel|by the channel|made by) (?:the channel )?@?([\p{L}\d][\p{L}\d _.'-]{1,74})$");
        if(by.Success && !Regex.IsMatch(detail,@"\b(?:ago|views?|and|to|screen|youtube)\b") && Words(by.Groups[1].Value).Length>=2)
            return new("open","video","",0,false){Detail=new(Channel:Words(by.Groups[1].Value))};
        string numeric=MediaNumbers(detail);
        var views=Regex.Match(numeric,@"^(?:with|that has|that got|with about|showing|that's got) "+CountText+@"(?: views?| plays?)?$");
        if(views.Success && (views.Groups["u"].Success || numeric.EndsWith("views") || numeric.EndsWith("view") || numeric.EndsWith("plays")))
            return new("open","video","",0,false){Detail=new(Views:ViewAmount(views))};
        var when=Regex.Match(numeric,@"^(?:that |which |was |posted |uploaded |released |published |from |that came out )*"+AgeText+"$");
        if(when.Success)return new("open","video","",0,false){Detail=new(Age:AgeMarker(when))};
        return null;
    }
    internal static bool MatchesMedia(MediaDetail ask,string text,bool creator=false){
        if(text.Length is 0 or >1400)return false;
        if(ask.Channel!=""){
            var line=Words(text);
            return creator && line==ask.Channel || Regex.IsMatch(line,@"(?:^| )by "+Regex.Escape(ask.Channel)+@"(?:$| \d+ (?:day|hour|week|month|year|minute|second|view)s?\b)");
        }
        var normalized=MediaNumbers(text.Replace('\u00a0',' '));
        if(ask.Age!="")return Regex.Matches(normalized,@"(?<![\d.])\b"+AgeText+@"\b").Any(m=>ask.Age==AgeMarker(m));
        return ask.Views!=null && Regex.Matches(normalized,@"(?<![\d.])\b"+CountText+@"(?:\s*(?:views?|plays?)\b|(?<=\d[kmb])(?=\s*(?:[·•|]|$|\d+\s*(?:d|h|w|mo|y)\s+ago)))").Any(m=>ViewAmount(m)==ask.Views);
    }
    // Group adjacent text under the tightest enclosing card. A row or feed
    // containing another video is never allowed to lend the current card data.
    static AutomationElement? CardOwner(AutomationElement page,WebLink link,List<WebLink> all){
        var node=link.Node;
        AutomationElement? owner=null;
        var viewport=page.Current.BoundingRectangle;
        for(int depth=0;depth<8;depth++){
            node=TreeWalker.RawViewWalker.GetParent(node);
            if(node==null || Automation.Compare(node,page))break;
            var r=node.Current.BoundingRectangle;
            if(r.IsEmpty || r.Width<4 || r.Height<4)continue;
            if(!r.IntersectsWith(link.Box) || r.Height>viewport.Height*.9 || r.Width>viewport.Width*.95 && r.Height>viewport.Height*.55 ||
               all.Any(other=>other.Video && !SameVideo(link.Url,other.Url) && r.Contains(new Point(other.Box.Left+other.Box.Width/2,other.Box.Top+other.Box.Height/2))))break;
            owner=node;
            if(node.Current.ControlType==ControlType.ListItem)break;
        }
        return owner;
    }
    static List<WebLink> FilterMedia(AutomationElement page,List<WebLink> links,MediaDetail ask,CancellationToken ct){
        var result=new List<WebLink>();
        var viewport=page.Current.BoundingRectangle;
        var all=OrderedLinks(links.Where(l=>l.Video));
        if(all.Length>48)throw Error("Too many videos are visible. Tell me which row to check.");
        var cache=new CacheRequest();
        cache.Add(AutomationElement.NameProperty);cache.Add(AutomationElement.ControlTypeProperty);
        cache.Add(AutomationElement.IsOffscreenProperty);cache.Add(AutomationElement.BoundingRectangleProperty);
        foreach(var item in all){
            ct.ThrowIfCancellationRequested();
            var group=links.Where(l=>SameVideo(l.Url,item.Url)).ToArray();
            if(group.Any(l=>MatchesMedia(ask,l.Title))){result.AddRange(group);continue;}
            var owner=CardOwner(page,item,links);
            if(owner==null)continue;
            var region=owner.Current.BoundingRectangle;
            using(cache.Activate()){
                var fields=Controls(owner,ControlType.Text,ControlType.Hyperlink);
                if(fields.Any(n=>{
                    var c=n.Cached;
                    var box=c.BoundingRectangle;
                    if(c.IsOffscreen || box.IsEmpty || !region.IntersectsWith(box) || !viewport.IntersectsWith(box))return false;
                    if(ask.Channel!="" && group.Any(l=>l.Title==c.Name))return false;
                    return MatchesMedia(ask,c.Name??"",true);
                }))result.AddRange(group);
            }
        }
        return result;
    }
    static LinkOutcome OpenCardMenu(nint h,AutomationElement page,WebLink chosen,PageRequest request,
        System.Drawing.Point? point,CancellationToken ct,Action check,Action? checkpoint,Action? guard){
        AutomationElement? Find(){
            var links=PageCandidates(page,ct);
            var pool=request.Detail==null?links:FilterMedia(page,links,request.Detail,ct);
            var fresh=ChoosePageLink(pool,request,point,out _);
            if(fresh==null || !Automation.Compare(fresh.Node,chosen.Node) || fresh.Box!=chosen.Box ||
               fresh.Url!=chosen.Url || fresh.Title!=chosen.Title)return null;
            var card=CardOwner(page,chosen,links);
            if(card==null)return null;
            var hits=Controls(card,ControlType.Button).Where(b=>b.Current.IsEnabled && !b.Current.IsOffscreen &&
                !b.Current.IsPassword && Regex.IsMatch(Words(b.Current.Name??""),
                @"^(?:(?:open|show) )?(?:action menu|more actions|more options|options|video options|more|menu|video menu)$")).Take(2).ToArray();
            return hits.Length==1?hits[0]:null;
        }
        bool MenuVisible()=>Controls(page,ControlType.Menu,ControlType.MenuItem).Any(m=>!m.Current.IsOffscreen && !m.Current.BoundingRectangle.IsEmpty);
        check();
        var button=Find();
        if(button==null || !button.TryGetCurrentPattern(InvokePattern.Pattern,out var action))
            return new("I couldn't verify a unique options button for that video.");
        if(MenuVisible())return new("A menu is already open. I left it alone.");
        var p=ActionPoint(button);
        AnnounceIndependent(p,ct,area:button.Current.BoundingRectangle);
        checkpoint?.Invoke();check();
        var now=Find();
        if(now==null || !Automation.Compare(now,button) || !Receives(now,p) || TopAt(p)!=h)
            return new("The options button moved or is covered.");
        guard?.Invoke();check();ct.ThrowIfCancellationRequested();
        ((InvokePattern)action).Invoke();
        for(int i=0;i<12;i++){
            if(ct.WaitHandle.WaitOne(95))ct.ThrowIfCancellationRequested();
            check();
            if(MenuVisible())return new("Opened video options.");
        }
        return new("I pressed options once but couldn't verify a menu.");
    }
}
