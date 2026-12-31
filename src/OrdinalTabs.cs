using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;
namespace DrewOrbit;
public static partial class Desktop{
    [GeneratedRegex(@"^(?:(?:i want to|let s|can we|please|just|go ahead and) )*" +
        @"(?:(?:bring|pull|activate|switch|change|flip|move|jump|skip|take me|go|open|select|pick|choose|view|show me|click|hit|use|return|head|focus)(?: over| back| up)?(?: to| on| into)? )?" +
        @"(?:my |the )?(?:(first|second|third|fourth|fifth|sixth|seventh|eighth|ninth|tenth|last|leftmost|rightmost|[1-9](?:[0-9]?(?:st|nd|rd|th))?) (?:browser |chrome |folder |explorer )?tab" +
        @"|tab (?:number )?([1-9][0-9]?|one|two|three|four|five|six|seven|eight|nine|ten))" +
        @"(?: from the left| to the front| instead| for me)?$")]
    private static partial Regex OrdinalTabPattern();

    // A parser miss can be reinterpreted as a literal title or passed on to
    // model navigation. Stop malformed *commands* before punctuation is lost.
    const string TabLead=@"^(?:(?:i want to|let s|can we|please|just|go ahead and) )*" +
        @"(?:(?:bring|pull|activate|switch|change|flip|move|jump|skip|take me|go|open|select|pick|choose|view|show me|click|hit|use|return|head|focus|swap)(?: over| back| up)?(?: to| on| into)? )?" +
        @"(?:my |the )?";
    const string TabCue=@"(?:left|right|next|previous|prev|following|prior|other|first|second|third|fourth|fifth|sixth|seventh|eighth|ninth|tenth|last|leftmost|rightmost|\d+(?:st|nd|rd|th)?)";
    [GeneratedRegex(TabLead+@"(?:" +
        TabCue+@"(?: or| and)? "+TabCue+@" (?:browser |chrome )?tabs?|" +
        TabCue+@" (?:browser |chrome )?tabs? (?:from the right|or|no|wait|stop|cancel|not|actually|i mean|(?:and|then) (?:the )?"+TabCue+@")|" +
        @"tab (?:number )?(?:\d+|one|two|three|four|five|six|seven|eight|nine|ten) (?:or|no|wait|stop|actually|i mean|cancel|not|\d+)|" +
        @"(?:tab (?:number )?(?:0\d*|\d{3,}|\d+[a-z]+)|(?:0\d*|\d{3,})(?:st|nd|rd|th)? tab)|" +
        @"(?:do not|don t|dont|never|not|no|cancel|stop) (?:\w+ ){0,6}tabs?)\b")]
    private static partial Regex UnsafeTabRequest();

    // Retain the raw lead for authorization. Words alone turns “−(2)” into “2”.
    // The destructive normalization below is only used for rejection, never selection.
    internal enum TabDisposition { Candidate, Clarify }
    internal readonly record struct TabInput(string Raw,string Tokens,TabDisposition Disposition);
    [GeneratedRegex(@"[\p{Cf}\u034F\uFE00-\uFE0F]")]
    private static partial Regex InvisibleTabCharacters();
    [GeneratedRegex(@"[\p{Pd}−+＋﹢⁺⁻₊₋]|\uD803\uDD6E")]
    private static partial Regex TabSigns();
    [GeneratedRegex(TabLead+@"(?:(?:tab (?:number )?)?(?:(?:minus|plus|negative|positive|sign|menos|más|mas) )+(?:\d+\w*|uno|dos|tres|one|two|three|four|five|six|seven|eight|nine|ten|"+TabCue+@")\b|tab (?:number )?[0-9]*[\p{Nd}-[0-9]]\d*)")]
    private static partial Regex SignedTabRequest();
    [GeneratedRegex(TabLead+@"(?:tab(?:s)?\b|"+TabCue+@" (?:browser |chrome )?tabs?\b)")]
    private static partial Regex TabCommandLead();

    // Normalize canonically for matching. Compatibility folding would turn
    // superscripts or full-width digits into ordinary authorized positions.
    [GeneratedRegex(@"[\p{M}\p{Pi}\p{Pf}\p{Ps}\p{Pe}\p{Cf}\p{No}\p{Nl}""'`]")]
    private static partial Regex DecoratedTabSlot();
    [GeneratedRegex(@"\s+(?:and then|then|and)\s+(?:please )?(?:search|find|look up|type|enter)\b",
        RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)]
    private static partial Regex TabPayloadStart();
    [GeneratedRegex(TabLead+@"(?:tab (?:number )?(?:menos|más|mas|uno|dos|tres|cuatro|cinco|seis|siete|ocho|nueve|diez|anterior|siguiente)\b|(?:anterior|siguiente) tab\b)")]
    private static partial Regex MixedTabSlot();
    [GeneratedRegex(SpanishLead+@"(?:pestaña|(?:siguiente|anterior|otra) pestaña)\b")]
    private static partial Regex SpanishTabLead();
    [GeneratedRegex(@"\b(?:then|and|after that) (?:please )?(?:do not|don t|dont|no|not|never|cancel|stop|wait|actually|refresh or|reload or)\b")]
    private static partial Regex WithdrawnTabFollowup();
    [GeneratedRegex(TabLead+@"tab (?:named|called|titled) ")]
    private static partial Regex ExplicitTabTitle();
    [GeneratedRegex(TabLead+@"(?:\w+ ){1,6}tabs? (?:and|then|after that) ")]
    private static partial Regex NamedTabFollowup();

    internal static TabInput InspectTabInput(string text){
        string command=Actions.CommandText(text);
        if(!System.Text.Ascii.IsValid(command)){
            try{command=command.Normalize(System.Text.NormalizationForm.FormC);}
            catch(ArgumentException){return new(text,"",TabDisposition.Clarify);}
        }
        string visible=InvisibleTabCharacters().Replace(command,"");
        string words=Words(visible);
        bool unsafeLead=UnsafeTabRequest().IsMatch(words) || SignedTabRequest().IsMatch(words) ||
            MixedTabSlot().IsMatch(words);
        bool spanish=SpanishTabLead().IsMatch(words);
        if(!unsafeLead && (spanish || TabCommandLead().IsMatch(words) || NamedTabFollowup().IsMatch(words))){
            // Restrict punctuation and withdrawal checks to the instruction.
            // Quoted or signed search text is never an additional command.
            var payload=TabPayloadStart().Match(command);
            string lead=payload.Success?command[..payload.Index]:command;
            unsafeLead=(!ExplicitTabTitle().IsMatch(words) &&
                    (DecoratedTabSlot().IsMatch(lead) || TabSigns().IsMatch(lead))) ||
                WithdrawnTabFollowup().IsMatch(payload.Success?Words(lead):words);
        }
        if(!unsafeLead && TabSigns().IsMatch(visible))
            unsafeLead=SignedTabRequest().IsMatch(Words(TabSigns().Replace(visible," sign ")));
        return new(text,words,unsafeLead?TabDisposition.Clarify:TabDisposition.Candidate);
    }

    static string TabWords(string text){
        var input=InspectTabInput(text);
        if(input.Disposition==TabDisposition.Clarify)
            throw Error("Which tab do you mean? I stopped without switching.");
        return input.Tokens;
    }

    static bool MayMentionTab(string text)=>text.Contains("tab",StringComparison.OrdinalIgnoreCase) ||
        (text.Contains('t',StringComparison.OrdinalIgnoreCase) && InvisibleTabCharacters().IsMatch(text) &&
         InvisibleTabCharacters().Replace(text,"").Contains("tab",StringComparison.OrdinalIgnoreCase));

    internal static int TabPosition(string text){
        if(!MayMentionTab(text))return 0;
        string words=TabWords(text);
        var m=OrdinalTabPattern().Match(words);
        if(!m.Success)return 0;
        string n=m.Groups[1].Value+m.Groups[2].Value;
        if(char.IsAsciiDigit(n[0])){
            if(int.TryParse(n,out int number))return number;
            number=int.Parse(n[..^2]);
            string suffix=number is 11 or 12 or 13?"th":(number%10) switch{
                1=>"st",2=>"nd",3=>"rd",_=>"th"
            };
            if(!n.EndsWith(suffix,StringComparison.Ordinal))
                throw Error("Which tab do you mean? That number has an invalid ending.");
            return number;
        }
        return n switch{"one" or "first" or "leftmost"=>1,"second" or "two"=>2,"third" or "three"=>3,"fourth" or "four"=>4,"fifth" or "five"=>5,"sixth" or "six"=>6,"seventh" or "seven"=>7,"eighth" or "eight"=>8,"ninth" or "nine"=>9,"tenth" or "ten"=>10,"last" or "rightmost"=>-1,_=>0};
    }
    // Keep the same index contract as RunTabWork for searches and follow-ups.
    const int PreviousTab=-2, OtherTab=-3, NextTab=-4;
    [GeneratedRegex(@"^(?:(?:please|just|can we|let s|now) )*" +
        @"(?:(?:swap|switch|change|flip|move|go|jump|take me|show me|select|open)(?: over)?(?: to)? )?" +
        @"(?:the |my )?(?:(next|previous|prev|other|left|right|following|prior) )?(?:browser |chrome )?tabs?" +
        @"(?: to the (left|right))?(?: please| for me)?$")]
    private static partial Regex RelativeTabPattern();

    // Only whole Spanish requests. A correction must not leave an actionable prefix.
    const string SpanishLead=@"^(?:por favor )?(?:(?:puedes|podrías|podrias) (?:cambiar|ir|pasar) a |(?:cambia|ve|pasa) a |selecciona )?(?:la )?";
    [GeneratedRegex(SpanishLead+@"(?:(anterior|siguiente|otra) pestaña|pestaña (anterior|siguiente|(?:a |de )?la izquierda|(?:a |de )?la derecha))(?: por favor)?$")]
    private static partial Regex SpanishRelativeTab();

    [GeneratedRegex(SpanishLead+@"(?:(?:anterior|siguiente|otra) pestaña|pestaña (?:anterior|siguiente|de la|a la|la|menos|más|mas|next|previous|left|right|one|two|three|\d+)|(?:anterior|siguiente) o |(?:no|nunca) (?:cambies|vayas|selecciones|pases|cambiar|ir|pasar))\b")]
    private static partial Regex UnclearSpanishTab();

    internal static int RelativeTab(string raw){
        raw=WithoutDisplay(raw);
        if(raw.Contains("pesta",StringComparison.OrdinalIgnoreCase)){
            var words=TabWords(raw);
            var match=SpanishRelativeTab().Match(words);
            if(match.Success)return (match.Groups[1].Value+match.Groups[2].Value) switch{
                "anterior" or "la izquierda" or "a la izquierda" or "de la izquierda"=>PreviousTab,
                "siguiente" or "la derecha" or "a la derecha" or "de la derecha"=>NextTab,
                "otra"=>OtherTab,
                _=>0
            };
            if(UnclearSpanishTab().IsMatch(words))
                throw Error("Which tab do you mean? ¿Qué pestaña quieres seleccionar?");
        }
        if(!MayMentionTab(raw))return 0;
        string q=TabWords(raw);
        if(Intent.IsDiscussion(raw))return 0;
        var m=RelativeTabPattern().Match(q);
        if(!m.Success)return UprightTab(q);
        int direction=m.Groups[1].Value switch{
            "left" or "previous" or "prev" or "prior"=>PreviousTab,
            "right" or "next" or "following"=>NextTab,
            "other"=>OtherTab,
            _=>0
        };
        int side=m.Groups[2].Value switch{"left"=>PreviousTab,"right"=>NextTab,_=>0};
        // A bare switch and "other" both need exactly two visible tabs.
        if(direction==OtherTab)return OtherTab;
        if(direction==0 && side==0)
            return Regex.IsMatch(q,@"\b(swap|switch|change|flip) (?:the )?tabs?\b")?OtherTab:0;
        // A no-match here could hand a conflicting command to model navigation.
        if(direction!=0 && side!=0 && direction!=side)
            throw Error("Which tab do you mean, the one to the left or the one to the right?");
        return direction!=0?direction:side;
    }
    // Runtime IDs are comparable only within this window and this operation.
    // Names alone are not identity (two tabs can show the same document).
    internal readonly record struct TabStamp(string Id,string Title,double Left,double Top,
        double Width,double Height,bool Offscreen,bool Enabled,bool Selected){
        // The browser's own count. Filled only for a vertical list.
        internal int Position{get;init;}
        internal int Size{get;init;}
    }

    static TabStamp Stamp(AutomationElement tab){
        var b=tab.Cached.BoundingRectangle;
        return new(string.Join(".",tab.GetRuntimeId()),TabName(tab.Cached.Name),b.Left,b.Top,b.Width,b.Height,
            tab.Cached.IsOffscreen,tab.Cached.IsEnabled,
            tab.GetCachedPropertyValue(SelectionItemPattern.IsSelectedProperty) is true);
    }

    internal static bool HorizontalTabs(TabStamp[] row,double left,double right,double limit){
        if(row.Length==0)return false;
        var ids=new System.Collections.Generic.HashSet<string>();
        double mid=row[0].Top+row[0].Height/2;
        for(int i=0;i<row.Length;i++){
            var t=row[i];
            if(t.Offscreen || t.Id.Length==0 || !ids.Add(t.Id) ||
                !(t.Width>0 && t.Height>0 && t.Left>=left && t.Left+t.Width<=right &&
                  t.Top<=mid && mid<t.Top+t.Height && t.Top+t.Height<=limit))return false;
            // Adjacent Chrome tabs may overlap at the edges, never across either center.
            if(i>0){
                var prior=row[i-1];
                if(prior.Left+prior.Width/2>=t.Left || t.Left+t.Width/2<prior.Left+prior.Width)return false;
            }
        }
        return true;
    }

    internal static bool SameTabs(TabStamp[] original,TabStamp[] current)=>
        original.AsSpan().SequenceEqual(current);

    // Count every slot in the ordered strip. Test eligibility only after resolving
    // the requested slot. A disabled neighbor must never shift the ordinal.
    internal static int TabSlot(int index,int count,int active){
        if(index>0)return index<=count?index-1:-1;
        if(index==-1)return count-1;
        if(count<2 || active<0 || active>=count)return -1;
        if(index==OtherTab && count!=2)return -1;
        return index switch{
            PreviousTab=>(active+count-1)%count,
            NextTab or OtherTab=>(active+1)%count,
            _=>-1
        };
    }

    // Reuse only the request definition on its owner thread. Activation
    // still acquires new property values for every discovery and guard.
    [ThreadStatic] static CacheRequest? tabProperties;
    static CacheRequest CreateTabProperties(){
        var cache=new CacheRequest();
        cache.Add(AutomationElement.BoundingRectangleProperty);
        cache.Add(AutomationElement.IsOffscreenProperty);
        cache.Add(AutomationElement.NameProperty);
        cache.Add(AutomationElement.IsEnabledProperty);
        cache.Add(SelectionItemPattern.IsSelectedProperty);
        return cache;
    }

    internal static bool SupportedTabDirection(int extendedStyle)=>
        (extendedStyle & 0x00400000)==0; // WS_EX_LAYOUTRTL

    internal static string ChooseTab(IntPtr h,int index,CancellationToken ct,bool test=false,Action? before=null)=>
        SwitchTab(h,index,TabWay.Any,ct,test,before);
    internal static string SwitchTab(IntPtr h,int index,TabWay way,CancellationToken ct,bool test=false,Action? before=null){
        ct.ThrowIfCancellationRequested();Check(h);
        var idle=Measure();
        var root=AutomationElement.FromHandle(h);
        var frame=root.Current.BoundingRectangle;
        ct.ThrowIfCancellationRequested();
        bool browser=Browser(h);
        var doc=browser && !test?FirstRead(()=>MainDocument(root),x=>x!=null && Val(x).Length>0,QuietWait(ct)):MainDocument(root);
        ct.ThrowIfCancellationRequested();
        if(browser && !test && !SupportedTabDirection(NativeStyle(h,-20)))
            return "I can't confirm tab order in this mirrored window.";
        if(browser && doc==null && !test)return "I couldn't separate the browser tabs from the page yet.";
        var limit=browser&&doc!=null?doc.Current.BoundingRectangle.Top:frame.Top+175;
        // One UIA discovery pass. Never renumber a visible disabled tab away.
        var cache=tabProperties??=CreateTabProperties();
        AutomationElement[] tabs;
        bool column=false;
        var page=browser&&doc!=null?BoxOf(doc):default;
        using(cache.Activate()){
            var visible=Controls(root,ControlType.TabItem).Where(t=>!t.Cached.IsOffscreen && !t.Cached.BoundingRectangle.IsEmpty);
            tabs=browser&&doc!=null?BrowserTabs(visible,page,out column):
                visible.Where(t=>t.Cached.BoundingRectangle.Bottom<=limit).OrderBy(t=>t.Cached.BoundingRectangle.Left).ToArray();
        }
        ct.ThrowIfCancellationRequested();
        int active=-1;
        for(int i=0;i<tabs.Length;i++){
            if(tabs[i].GetCachedPropertyValue(SelectionItemPattern.IsSelectedProperty) is not true)continue;
            if(active>=0){active=-2;break;}
            active=i;
        }
        bool relative=index is PreviousTab or NextTab or OtherTab;
        if((browser || relative) && active<0)return "I need one selected tab.";
        var anchor=active>=0?tabs[active]:null;
        if(relative && tabs.Length<2)return "I need two visible tabs and one selected tab.";
        if(WrongWay(way,column) is string direction)return direction;
        AutomationElement? list=null;
        if(column){
            // A number or a neighbor means nothing until the whole list is known.
            list=ColumnStrip(anchor!,tabs.Length,root,doc!,out bool scrolls);
            if(list==null)return UnclearColumn;
            if(ColumnProblem(tabs.Select(ColumnStamp).ToArray(),page,BoxOf(frame),scrolls) is string problem)return problem;
            // Tabs that are scrolled away can still be listed.
            if(Controls(list,ControlType.TabItem).Count()!=tabs.Length)return HiddenTabs;
        }
        if(index==OtherTab && tabs.Length!=2)return "Which tab? I see more than two.";
        int ix=TabSlot(index,tabs.Length,active);
        if(ix<0 || ix>=tabs.Length)return "I can identify "+tabs.Length+" visible tabs in that window.";
        var tab=tabs[ix];var name=TabName(tab.Cached.Name);
        var b=tab.Cached.BoundingRectangle;
        if(!tab.Cached.IsEnabled || !tab.Current.IsEnabled)return "That tab is disabled.";
        // A programmatic switch need not change focus, cursor or last input time.
        // Check the original selection after the caller's guard, including at commit.
        void Recheck(){
            before?.Invoke();
            ct.ThrowIfCancellationRequested();
            if(anchor!=null && anchor.GetCurrentPropertyValue(SelectionItemPattern.IsSelectedProperty) is not true)
                throw Error("The tab changed before selection. I stopped.");
        }
        var p=new System.Drawing.Point((int)(b.Left+b.Width/2),(int)(b.Top+b.Height/2));
        if(!tab.TryGetCurrentPattern(SelectionItemPattern.Pattern,out var pattern))return "The app doesn’t expose that tab for selection.";
        ct.ThrowIfCancellationRequested();
        if(!test && browser){
            var original=tabs.Select(t=>column?ColumnStamp(t):Stamp(t)).ToArray();
            if(!column && !HorizontalTabs(original,frame.Left,frame.Right,limit))
                return "I need one unambiguous, visible row of tabs.";
            var strip=column?list:TreeWalker.ControlViewWalker.GetParent(anchor!);
            if(strip==null)return "I couldn't identify the tab strip.";
            var oldDocument=doc!.GetRuntimeId();
            string oldUrl=Val(doc);
            void VerifyOrder(){
                var livePage=TabPage(h);
                if(!oldDocument.SequenceEqual(livePage.GetRuntimeId()) || Val(livePage)!=oldUrl)
                    throw Error("The original tab document changed. I stopped.");
                // Query the live strip, not the page or the discovery cache.
                // Include hidden/overflowed members here: an incomplete row
                // must not silently change 'last', 'next' or 'other'.
                using(cache.Activate()){
                    // Provider order must agree with the visual sequence, left to right or
                    // top to bottom. Re-sorting here would hide a reversed or stale strip.
                    var current=ReadTabs(strip,column);
                    ct.ThrowIfCancellationRequested();
                    if(!SupportedTabDirection(NativeStyle(h,-20)) || !SameTabs(original,current))
                        throw Error("The tab changed or the strip is incomplete. I stopped.");
                }
            }
            idle.RequireUnchanged();Recheck();idle.RequireUnchanged();
            BrowserFocus(h,ct);
            idle.RequireInput(Measure(),false);
            return ActivateTab(h,tab,(SelectionItemPattern)pattern,ct,Recheck,"Showing tab "+(ix+1)+": "+ShortTitle(name)+".",(name,b),VerifyOrder,oldDocument);
        }
        Activity ready=default;
        if(!test){
            Recheck();
            Focus(h);ready=Measure();
            // Reading the tabs can take a second. A click or key since the request must win here too.
            // Moving the mouse on another display still doesn't stop it.
            if(!idle.SameInput(ready) && !SeparateMotion(idle with{Window=ready.Window},ready,Bounds(h),InputHeld(),MovementAt(ready)))idle.RequireInput(ready,false);
            if(TopAt(p)!=h)throw Error(Covering(h,p,"That tab"));
            RequireFocus(h);if(!Receives(tab,p))return Covering(h,p,"That tab",tab);
            AnnounceIndependent(p,ct,area:b);
            Recheck();RequireFocus(h);
            if(TopAt(p)!=h || !Receives(tab,p))return Covering(h,p,"That tab",tab);
        }
        ct.ThrowIfCancellationRequested();
        if(TabName(tab.Current.Name)!=name || tab.Current.BoundingRectangle!=b)return "The tab moved.";
        var item=(SelectionItemPattern)pattern;
        if(!test){
            // A click or a spoken stop during the arrow's trip or the reads above must win.
            before?.Invoke();
            GuardLinkInput(ready,Bounds(h),true,false);RequireFocus(h);
            if(TopAt(p)!=h)return Covering(h,p,"That tab",tab);
        }
        ct.ThrowIfCancellationRequested();item.Select();
        return SpinWait.SpinUntil(()=>item.Current.IsSelected,1300)?"Showing tab "+(ix+1)+": "+ShortTitle(name)+".":"The tab did not switch.";
    }
    static string ActivateTab(nint h,AutomationElement tab,SelectionItemPattern selected,CancellationToken ct,Action? before,string message,
                              (string Title,System.Windows.Rect Box)? expected=null,Action? verifyOrder=null,int[]? oldDocument=null){
        var idle=Measure();
        var (title,box)=expected??(TabName(tab.Current.Name),tab.Current.BoundingRectangle);
        var key=string.Join(".",tab.GetRuntimeId());
        var p=ActionPoint(tab);
        void CheckTarget(){
            ct.ThrowIfCancellationRequested();RequireFocus(h);idle.RequireUnchanged();before?.Invoke();
            ct.ThrowIfCancellationRequested();RequireFocus(h);
            if(box!=tab.Current.BoundingRectangle || title!=TabName(tab.Current.Name) || tab.Current.IsOffscreen ||
               !tab.Current.IsEnabled || TopAt(p)!=h || !Receives(tab,p))
                throw Error("The tab moved or is covered. I stopped.");
        }
        void Guard(){
            CheckTarget();
            verifyOrder?.Invoke();
            ct.ThrowIfCancellationRequested();idle.RequireUnchanged();RequireFocus(h);
        }
        CheckTarget();
        bool switching=!selected.Current.IsSelected;
        if(switching){
            AnnounceIndependent(p,ct,area:box);
            SelectBrowserTab(h,tab,selected,Guard,ct);
        }else verifyOrder?.Invoke();
        // Read immediately when the provider has already committed. Keep
        // the previous wait budget for an asynchronous tab/document change.
        for(int i=0;i<=14;i++){
            if(i>0 && ct.WaitHandle.WaitOne(75))ct.ThrowIfCancellationRequested();
            ct.ThrowIfCancellationRequested();
            idle.RequireInput(Measure(),true);RequireFocus(h);
            if(!selected.Current.IsSelected)continue;
            var doc=MainDocument(AutomationElement.FromHandle(h));
            if(doc==null || (oldDocument!=null && switching==oldDocument.SequenceEqual(doc.GetRuntimeId())))continue;
            if(key!=CurrentTabKey(h,doc) || TabName(tab.Current.Name)!=title || !selected.Current.IsSelected)continue;
            idle.RequireInput(Measure(),true);RequireFocus(h);ct.ThrowIfCancellationRequested();
            return message;
        }
        return "I couldn't verify that the requested tab is active.";
    }
    // A display preference is not evidence of which browser a user meant.
    internal static nint UniqueBrowser(System.Collections.Generic.IEnumerable<nint> candidates){
        nint only=0;
        foreach(var h in candidates){
            if(h==0 || h==only)continue;
            if(only!=0)throw Error("Several browser windows are open. Select the one you mean and try again.");
            only=h;
        }
        return only;
    }
    internal static IntPtr BrowserTarget(IntPtr old){
        if(old!=0 && !Viewable(old))throw Error("The original window is unavailable. Select the intended window and try again.");
        if(Browser(old))return old;
        var under=AtCursorForBrowser();
        if(Browser(under) && Viewable(under))return under;
        // Windows() caps its list. Stop as soon as a second candidate disproves uniqueness.
        var matches=new System.Collections.Generic.List<nint>(2);
        bool complete=EnumWindows((h,_)=>{
            if(!IsIconic(h) && Browser(h))matches.Add(h);
            return matches.Count<2;
        },IntPtr.Zero);
        if(!complete && matches.Count<2)throw Error("I couldn't check the available browsers. Select one and try again.");
        return UniqueBrowser(matches);
    }
    static IntPtr AtCursorForBrowser()=>GetCursorPos(out var pt)?GetAncestor(WindowFromPoint(pt),2):0;
}

