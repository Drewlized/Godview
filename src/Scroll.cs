using System;
using System.Text;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;

namespace DrewOrbit;

public static partial class Desktop
{
    // Interpret a direction separately from cadence and distance. One turn gets
    // one bounded move, even if the speaker repeats "down" or says "keep".
    // These immutable grammars are reused rather than competing for the
    // framework's small global static Regex cache with other routes.
    const string ScrollSurface=@"(?:(?:the|this|that) )?(?:web ?page|window|screen|page|list|article|document|feed)";
    const string ScrollDistance=@"(?:(?:(?:a (?:tiny )?)?(?:little(?: bit)?|bit|touch|tad)|slightly|some)(?: (?:more|further|farther))?|further|farther|more|another page)";
    const string ScrollVerb=@"(?:(?:continue|keep(?: on)?|carry on) (?:to )?scroll(?:ing)?|scroll(?:ing)?|move|go|page|show me|take me)";
    static readonly Regex ScrollQuoted=new(@"(?<![\p{L}\p{N}])['‘’]|['‘’](?![\p{L}\p{N}])|^\s*>");
    static readonly Regex ScrollLead=new(@"^(?:(?:um+|uh+|hey|just|please|can we|could we|mind|do you mind|would you mind|let s) )+");
    static readonly Regex ScrollRepeated=new(@"\b(scroll|down|up|left|right)(?: (?:uh |um )?\1\b)+");
    static readonly Regex ScrollSmooth=new(@"\b(?:smooth(?:ly)?|gently|slow(?:ly)?)\b");
    static readonly Regex ScrollShort=new(@"\b(?:little|bit|slightly|tiny|gently|slow(?:ly)?|touch|tad)\b");
    static readonly Regex ScrollSpace=new(@"\s+");
    static readonly Regex ScrollPointing=new(@"^(?:show me|take me) (?:up|down)$");
    static readonly Regex ScrollVertical=new("^(?:"+ScrollVerb+"(?: "+ScrollSurface+")?|(?="+ScrollDistance+" )) ?(?:"+ScrollDistance+@" )?(?<dir>up|down)(?: "+ScrollDistance+")?(?: (?:on |in )?"+ScrollSurface+@")?(?: again| for me| please)?$");
    static readonly Regex ScrollHorizontal=new(@"^scroll (?:the (?:page|window|spreadsheet|panel) )?(?:"+ScrollDistance+@" )?(?:to the )?(?<dir>left|right)(?: "+ScrollDistance+@")?(?: again| for me| please)?$");
    static readonly Regex ScrollRepeat=new(@"^(?:keep(?: on)? scrolling|carry on scrolling|continue scrolling|scroll again|scroll (?:some|a little|a bit) more|scroll (?:further|farther))$");
    internal static string? ScrollRequest(string text){
        if(text.Length>250 || Intent.IsDiscussion(text) || text.IndexOfAny(['"','“','”','«','»','\u0060'])>=0 || ScrollQuoted.IsMatch(text))return null;
        string q=Words(Actions.CommandText(text));
        q=ScrollLead.Replace(q,"");
        q=ScrollRepeated.Replace(q,"$1");
        bool smooth=ScrollSmooth.IsMatch(q);
        bool shortStep=ScrollShort.IsMatch(q);
        q=ScrollSmooth.Replace(q,"").Trim();
        q=ScrollSpace.Replace(q," ");
        if(ScrollPointing.IsMatch(q))return null;
        var m=ScrollVertical.Match(q);
        string direction;
        if(m.Success)direction=m.Groups["dir"].Value;
        // Explicit horizontal scroll only; do not consume general movement.
        else if(ScrollHorizontal.Match(q) is {Success:true} horizontalMatch)
            direction=horizontalMatch.Groups["dir"].Value;
        else if(ScrollRepeat.IsMatch(q))direction="repeat";
        else return null;
        return "scroll "+direction+(shortStep?" small":"")+(smooth?" smooth":"");
    }

    // Retain only geometry and ephemeral identifiers, never document text.
    sealed record ScrollStep(nint Window,uint Pid,Rectangle Bounds,string Owner,int Page,bool Up,bool Horizontal,bool Small,bool Smooth,double Position,double ViewSize,long When);
    static ScrollStep? lastScroll;
    // No concurrent dispatches or stale continuation publication. This lock
    // protects only small in-memory state; never hold it across UIA or callbacks.
    static readonly object scrollLeaseLock=new();
    static bool scrollActive;
    static volatile bool scrollSuperseded;
    static ScrollStep? BeginScroll(CancellationToken token){
        lock(scrollLeaseLock){
            var previous=lastScroll;
            lastScroll=null;
            if(scrollActive){
                scrollSuperseded=true;
                token.ThrowIfCancellationRequested();
                throw Error("Another scroll is still finishing. I stopped the overlapping request.");
            }
            token.ThrowIfCancellationRequested();
            scrollActive=true;
            scrollSuperseded=false;
            return previous;
        }
    }
    static void RequireScrollLease(CancellationToken token){
        token.ThrowIfCancellationRequested();
        // The owning operation cannot be replaced until EndScroll. All
        // writes remain under scrollLeaseLock; this read never waits for it.
        if(scrollSuperseded)throw Error("A newer scroll request interrupted this scroll.");
        token.ThrowIfCancellationRequested();
    }
    static void EndScroll(){
        lock(scrollLeaseLock){scrollActive=false;scrollSuperseded=false;}
    }

    static AutomationElement? ScrollOwner(Point point,nint h,CancellationToken token,bool horizontal=false){
        RequireScrollLease(token);
        if(GetAncestor(WindowFromPoint(point),2)!=h)return null;
        var node=AutomationElement.FromPoint(new System.Windows.Point(point.X,point.Y));
        for(int depth=0;node!=null && depth<32;depth++,node=TreeWalker.ControlViewWalker.GetParent(node)){
            RequireScrollLease(token);
            if(!node.Current.IsOffscreen && node.Current.IsEnabled && node.Current.BoundingRectangle.Contains(point.X,point.Y)
                && node.TryGetCurrentPattern(ScrollPattern.Pattern,out var pattern) && AxisScrollable((ScrollPattern)pattern,horizontal))return node;
            if(node.Current.NativeWindowHandle==h.ToInt64())break;
        }
        return null;
    }
    // Read-only candidate, NOT used by ordinary dispatch or final verification.
    // One fresh element-only batch per traversal step; no retained target state.
    // Benchmark against the live route before considering integration.
    // Reuse the immutable PROPERTY REQUEST definition on its owning thread,
    // not any AutomationElement, cached value or provider identity.
    [ThreadStatic] static CacheRequest? verticalOwnerCache,horizontalOwnerCache;
    static CacheRequest CreateScrollOwnerCache(bool horizontal){
        var axis=horizontal?ScrollPattern.HorizontallyScrollableProperty:ScrollPattern.VerticallyScrollableProperty;
        var cache=new CacheRequest{TreeScope=TreeScope.Element,AutomationElementMode=AutomationElementMode.Full};
        cache.Add(AutomationElement.IsOffscreenProperty);
        cache.Add(AutomationElement.IsEnabledProperty);
        cache.Add(AutomationElement.BoundingRectangleProperty);
        cache.Add(AutomationElement.NativeWindowHandleProperty);
        cache.Add(AutomationElement.IsScrollPatternAvailableProperty);
        cache.Add(axis);
        return cache;
    }
    internal static AutomationElement? ScrollOwnerBatched(Point point,nint h,CancellationToken token,bool horizontal)=>
        ScrollOwnerBatchedCore(point,h,token,horizontal,CreateScrollOwnerCache(horizontal));
    internal static AutomationElement? ScrollOwnerBatchedReusable(Point point,nint h,CancellationToken token,bool horizontal)=>
        ScrollOwnerBatchedCore(point,h,token,horizontal,horizontal?
            horizontalOwnerCache??=CreateScrollOwnerCache(true):verticalOwnerCache??=CreateScrollOwnerCache(false));
    static AutomationElement? ScrollOwnerBatchedCore(Point point,nint h,CancellationToken token,bool horizontal,CacheRequest cache){
        RequireScrollLease(token);
        if(GetAncestor(WindowFromPoint(point),2)!=h)return null;
        var axis=horizontal?ScrollPattern.HorizontallyScrollableProperty:ScrollPattern.VerticallyScrollableProperty;
        AutomationElement? node;
        using(cache.Activate())node=AutomationElement.FromPoint(new System.Windows.Point(point.X,point.Y));
        for(int depth=0;node!=null&&depth<32;depth++,node=TreeWalker.ControlViewWalker.GetParent(node,cache)){
            RequireScrollLease(token);
            // Preserve the existing UIA default-value semantics for missing
            // ordinary element properties; never infer axis support.
            if(node.GetCachedPropertyValue(AutomationElement.IsOffscreenProperty) is not bool off||
                node.GetCachedPropertyValue(AutomationElement.IsEnabledProperty) is not bool enabled||
                node.GetCachedPropertyValue(AutomationElement.BoundingRectangleProperty) is not System.Windows.Rect box||
                node.GetCachedPropertyValue(AutomationElement.NativeWindowHandleProperty) is not int hwnd)
                return null;
            if(!off&&enabled&&box.Contains(point.X,point.Y)){
                var available=node.GetCachedPropertyValue(AutomationElement.IsScrollPatternAvailableProperty,true);
                var value=node.GetCachedPropertyValue(axis,true);
                if(available is bool hasPattern&&hasPattern&&value is bool canScroll&&canScroll)return node;
                if((available is not bool||available is true&&value is not bool)&&
                    node.TryGetCurrentPattern(ScrollPattern.Pattern,out var raw)&&AxisScrollable((ScrollPattern)raw,horizontal))return node;
            }
            if(hwnd==h.ToInt64())break;
        }
        return null;
    }
    static bool AxisScrollable(ScrollPattern scroll,bool horizontal)=>horizontal?scroll.Current.HorizontallyScrollable:scroll.Current.VerticallyScrollable;
    static double AxisPosition(ScrollPattern scroll,bool horizontal)=>horizontal?scroll.Current.HorizontalScrollPercent:scroll.Current.VerticalScrollPercent;
    static double AxisSize(ScrollPattern scroll,bool horizontal)=>horizontal?scroll.Current.HorizontalViewSize:scroll.Current.VerticalViewSize;
    static bool OwnsScroll(AutomationElement node,Point point,nint h,CancellationToken token,bool horizontal=false)=>
        ScrollOwner(point,h,token,horizontal) is {} current && Automation.Compare(node,current);

    // An ancestor and its nested child are one branch; two independent branches
    // are ambiguous without a pointing request. Use actual UIA ancestry, not
    // rectangle containment (overlapping sibling panels need not be nested).
    static bool ScrollAncestor(AutomationElement ancestor,AutomationElement element,CancellationToken token){
        AutomationElement? node=element;
        for(int depth=0;node!=null && depth<32;depth++){
            RequireScrollLease(token);
            if(Automation.Compare(ancestor,node))return true;
            node=TreeWalker.RawViewWalker.GetParent(node);
        }
        return false;
    }

    static (AutomationElement Owner,Point Point) VisibleScroll(nint h,Rectangle bounds,CancellationToken token,bool horizontal=false){
        var center=new Point(bounds.Left+bounds.Width/2,bounds.Top+bounds.Height/2);
        if(GetAncestor(WindowFromPoint(center),2)!=h)throw Error("The window is covered.");
        var centerOwner=ScrollOwner(center,h,token,horizontal);
        bool browser=Browser(h);
        // Keep the existing native center route. In a browser a center hit is
        // insufficient: UIA can return one of two independent panes at a gutter.
        if(!browser && centerOwner!=null)return(centerOwner,center);
        var root=browser?WebPage(h):AutomationElement.FromHandle(h);
        var filter=new AndCondition(new PropertyCondition(AutomationElement.IsScrollPatternAvailableProperty,true),
            new PropertyCondition(AutomationElement.IsOffscreenProperty,false),
            new PropertyCondition(AutomationElement.IsEnabledProperty,true));
        // Fresh, element-only cache for candidate discovery, never retained
        // across scans or used as proof of final dispatch/settlement.
        var cache=new CacheRequest{TreeScope=TreeScope.Element,AutomationElementMode=AutomationElementMode.Full};
        cache.Add(AutomationElement.BoundingRectangleProperty);
        var axisProperty=horizontal?ScrollPattern.HorizontallyScrollableProperty:ScrollPattern.VerticallyScrollableProperty;
        cache.Add(axisProperty);
        AutomationElementCollection options;
        using(cache.Activate())options=root.FindAll(TreeScope.Subtree,filter);
        RequireScrollLease(token);
        if(options.Count>40)throw Error("Several areas can scroll. Choose the panel first.");
        AutomationElement? deepest=centerOwner;
        (AutomationElement Owner,Point Point)? choice=null;
        foreach(AutomationElement node in options){
            RequireScrollLease(token);
            var axis=node.GetCachedPropertyValue(axisProperty,true);
            if(axis is bool canScroll){
                if(!canScroll)continue;
            }else if(!node.TryGetCurrentPattern(ScrollPattern.Pattern,out var raw) || !AxisScrollable((ScrollPattern)raw,horizontal))continue;
            var box=System.Windows.Rect.Intersect(node.Cached.BoundingRectangle,new(bounds.Left,bounds.Top,bounds.Width,bounds.Height));
            if(box.IsEmpty || box.Width<48 || box.Height<48)continue;
            if(browser){
                if(deepest==null || ScrollAncestor(deepest,node,token))deepest=node;
                else if(!ScrollAncestor(node,deepest,token))throw Error("I see two scrollable areas. Which panel do you mean?");
                if(centerOwner!=null)continue;
            }
            var p=new Point((int)(box.X+box.Width*.5),(int)(box.Y+box.Height*.5));
            if(!OwnsScroll(node,p,h,token,horizontal))continue;
            if(choice!=null){
                if(!browser)throw Error("I see two scrollable areas. Which panel do you mean?");
                if(!ScrollAncestor(choice.Value.Owner,node,token))continue;
            }
            choice=(node,p);
        }
        if(centerOwner!=null)return(centerOwner,center);
        return choice??throw Error("No visible scrollable area in this window.");
    }
    static int ScrollPage(nint h,AutomationElement owner){
        if(!Browser(h))return HashCode.Combine(Name(h),owner.Current.AutomationId);
        // Always observe the active browser document, not a cached/detached owner.
        var page=WebPage(h);
        if(page.Current.IsOffscreen)throw Error("The scroll page is no longer visible.");
        return HashCode.Combine(Val(page),string.Join(".",page.GetRuntimeId()));
    }

    static void RequireScrollTarget(nint h,Point point,AutomationElement owner,int page,Rectangle bounds,CancellationToken token,bool horizontal=false){
        RequireScrollLease(token);RequireFocus(h);
        if(bounds!=Bounds(h) || !OwnsScroll(owner,point,h,token,horizontal) || page!=ScrollPage(h,owner))
            throw Error("The scroll target or page changed. I couldn't verify the scroll.");
        RequireScrollLease(token);
    }

    internal static string NavigateScroll(nint h,string value,CancellationToken token,Action? before=null){
        // Consume continuation even if the new request was cancelled before entry.
        var previous=BeginScroll(token);
        try{
            RequireScrollLease(token);
            if(!Regex.IsMatch(value,@"^scroll (?:up|down|left|right|repeat)(?: small)?(?: smooth)?$"))throw Error("I need a scroll direction.");
            bool repeat=value.StartsWith("scroll repeat",StringComparison.Ordinal);
            uint pid=Check(h);
            var bounds=Bounds(h);
            const string expired="The scroll context changed. Should I scroll up or down?";
            if(repeat && (previous==null || previous.Window!=h || previous.Pid!=pid || previous.Bounds!=bounds ||
                          Environment.TickCount64-previous.When is <0 or >20000))throw Error(expired);
            bool horizontal=repeat?previous!.Horizontal:value.StartsWith("scroll left",StringComparison.Ordinal)||value.StartsWith("scroll right",StringComparison.Ordinal);
            before?.Invoke();RequireScrollLease(token);BrowserFocus(h,token);RequireFocus(h);
            var idle=Measure();
            var (owner,p)=VisibleScroll(h,bounds,token,horizontal);
            int page=ScrollPage(h,owner);
            var key=string.Join(".",owner.GetRuntimeId());
            bool up=repeat?previous!.Up:value.StartsWith("scroll up",StringComparison.Ordinal)||value.StartsWith("scroll left",StringComparison.Ordinal);
            bool small=value.Contains(" small"),smooth=value.Contains(" smooth");
            // A bare continuation keeps the last verified step size/cadence.
            // Explicit modifiers or a fresh direction select a new cadence.
            if(repeat && !small && !smooth){small=previous!.Small;smooth=previous.Smooth;}
            var scroll=(ScrollPattern)owner.GetCurrentPattern(ScrollPattern.Pattern);
            // The compositor can round the last few pixels after UIA reports a
            // settled frame. Allow up to 4% of one viewport in the same pane.
            double visible=AxisSize(scroll,horizontal);
            double tolerance=visible>0 && visible<100?Math.Min(1,4*visible/(100-visible)):0;
            double position=AxisPosition(scroll,horizontal);
            if(repeat && (previous!.Page!=page || previous.Owner!=key || previous.ViewSize!=visible ||
                         !double.IsFinite(position) || Math.Abs(previous.Position-position)>tolerance))throw Error(expired);
            void Guard(bool dispatched){
                if(!dispatched)before?.Invoke();
                RequireScrollLease(token);
                if(bounds!=Bounds(h))throw Error("The window moved. I stopped scrolling.");
                GuardLinkInput(idle,bounds,true,dispatched);
            }
            double otherStart=horizontal?AxisPosition(scroll,false):0;
            Guard(false);
            var settled=ApplyScroll(h,p,owner,scroll,up,token,Guard,small,smooth,page,bounds,true,horizontal,otherStart);
            Guard(true);
            RequireScrollTarget(h,p,owner,page,bounds,token,horizontal);
            if(AxisPosition(scroll,horizontal)!=settled.Position || AxisSize(scroll,horizontal)!=settled.ViewSize ||
               (horizontal && AxisPosition(scroll,false)!=otherStart))
                throw Error("The scroll position changed before I could confirm it.");
            Guard(true);
            token.ThrowIfCancellationRequested();
            lock(scrollLeaseLock){
                RequireScrollLease(token);
                lastScroll=new(h,pid,bounds,key,page,up,horizontal,small,smooth,settled.Position,settled.ViewSize,Environment.TickCount64);
            }
            if(horizontal)return up?"Scrolled left.":"Scrolled right.";
            return up?"Scrolled up.":"Scrolled down.";
        }finally{EndScroll();}
    }
    static void IndependentScroll(nint h,Point point,bool up,CancellationToken token,Action<bool>? checkInput=null){
        BeginScroll(token);
        try{
            RequireScrollLease(token);RequireFocus(h);
            var owner=ScrollOwner(point,h,token)??throw Error("This area doesn't expose independent scrolling. I left your mouse in place.");
            var scroll=(ScrollPattern)owner.GetCurrentPattern(ScrollPattern.Pattern);
            ApplyScroll(h,point,owner,scroll,up,token,checkInput,false,false,ScrollPage(h,owner),Bounds(h));
            RequireScrollLease(token);
        }finally{EndScroll();}
    }
    // Experimental typed interface: only an already grounded, live element
    // is accepted. No free-text search, speculative realization, click or
    // automatic wheel fallback. Keep unwired until integration is approved.
    internal static string RevealScrollItem(nint h,AutomationElement item,CancellationToken token,Action? before=null){
        BeginScroll(token);
        try{
            RequireScrollLease(token);Check(h);RequireFocus(h);
            // Never activate a window for an already-grounded item.
            // Do not invoke a caller callback before read-only grounding checks.
            var bounds=Bounds(h);
            var idle=Measure();
            bool browser=Browser(h);
            AutomationElement Root()=>browser?WebPage(h):AutomationElement.FromHandle(h);
            var initialRoot=Root();
            int page=ScrollPage(h,item);
            var identity=item.GetRuntimeId();
            void Verify(bool dispatched){
                RequireScrollLease(token);RequireFocus(h);
                if(bounds!=Bounds(h))throw Error("The window moved. I stopped scrolling.");
                GuardLinkInput(idle,bounds,true,dispatched);
                var root=Root();
                if(!Automation.Compare(root,initialRoot) || page!=ScrollPage(h,item) ||
                   !identity.SequenceEqual(item.GetRuntimeId()) || !ScrollAncestor(root,item,token))
                    throw Error("The item or page changed. I couldn't verify the scroll.");
                RequireScrollLease(token);
            }
            System.Windows.Rect? VisibleBox(){
                if(item.Current.IsOffscreen)return null;
                var box=System.Windows.Rect.Intersect(item.Current.BoundingRectangle,
                    new System.Windows.Rect(bounds.Left,bounds.Top,bounds.Width,bounds.Height));
                if(box.IsEmpty || box.Width<2 || box.Height<2)return null;
                var p=new Point((int)(box.X+box.Width*.5),(int)(box.Y+box.Height*.5));
                if(GetAncestor(WindowFromPoint(p),2)!=h)return null;
                var hit=AutomationElement.FromPoint(new System.Windows.Point(p.X,p.Y));
                return ScrollAncestor(item,hit,token)?box:null;
            }
            Verify(false);
            before?.Invoke();
            Verify(false);
            if(VisibleBox()!=null){
                Verify(false);
                if(VisibleBox()==null)throw Error("The item visibility changed. I stopped scrolling.");
                RequireScrollLease(token);
                return "Item is already visible.";
            }
            if(!item.TryGetCurrentPattern(ScrollItemPattern.Pattern,out var raw))
                throw Error("This item doesn't expose scroll-into-view. I didn't scroll.");
            before?.Invoke();
            Verify(false);
            // Revalidate after the dispatch callback. No automatic retries.
            if(VisibleBox()!=null){
                Verify(false);
                if(VisibleBox()==null)throw Error("The item visibility changed. I stopped scrolling.");
                RequireScrollLease(token);
                return "Item is already visible.";
            }
            RequireScrollLease(token);
            ((ScrollItemPattern)raw).ScrollIntoView();
            System.Windows.Rect? last=null;int stable=0;
            for(int n=0;n<38;n++){
                Verify(true);
                var box=VisibleBox();
                stable=box.HasValue && last.HasValue && box.Value==last.Value?stable+1:0;
                if(box.HasValue && stable>=4 && (!browser || n>=22)){
                    Verify(true);
                    if(VisibleBox()==box){
                        GuardLinkInput(idle,bounds,true,true);
                        RequireScrollLease(token);
                        return "Item is visible.";
                    }
                    stable=0;
                }
                last=box;
                token.WaitHandle.WaitOne(30);
            }
            throw Error("I couldn't verify that the item became visible. I didn't retry.");
        }catch(ElementNotAvailableException){
            RequireScrollLease(token);
            throw Error("The item is no longer available. I stopped scrolling.");
        }finally{EndScroll();}
    }

    internal enum ScrollSearchOutcome { Visible, Boundary, BudgetExhausted, Cancelled, Uncertain }
    // Adapter-shaped, ephemeral grant. W03 owns actual durable intent and
    // idempotency; this type cannot create or authenticate a journal record.
    internal sealed record ScrollDispatchIdentity(string TaskId,string ActionId,string IdempotencyKey,
        long PlanVersion,string AttemptId,string SpecSha256,long ContextRevision);
    internal sealed record ScrollDispatchReceipt(ScrollDispatchIdentity Identity,bool Attempted,
        bool ProviderMovementObserved,bool LocalVerificationCompleted);
    internal sealed class ScrollDispatchGrant {
        internal ScrollDispatchIdentity Identity {get;}
        readonly Func<bool> current;
        readonly CancellationToken cancellation;
        int claimed;
        internal ScrollDispatchGrant(string taskId,string actionId,string idempotencyKey,long planVersion,
            string attemptId,string specSha256,long contextRevision,Func<bool> current,CancellationToken cancellation){
            static bool Bounded(string x,int max)=>!string.IsNullOrWhiteSpace(x)&&x.Length<=max;
            if(!Bounded(taskId,128)||!Bounded(actionId,128)||!Bounded(idempotencyKey,256)||
                planVersion<1||contextRevision<1||!Guid.TryParseExact(attemptId,"N",out var attempt)||
                specSha256==null||specSha256.Length!=64||!specSha256.All(Uri.IsHexDigit))
                throw new ArgumentException("Invalid durable scroll identity.");
            Identity=new(taskId,actionId,idempotencyKey,planVersion,attempt.ToString("N"),specSha256.ToLowerInvariant(),contextRevision);
            this.current=current??throw new ArgumentNullException(nameof(current));
            this.cancellation=cancellation;
        }
        internal void RequireCancellation()=>cancellation.ThrowIfCancellationRequested();
        internal void RequireCurrent(){
            RequireCancellation();
            if(!current())throw Error("The scroll action authorization is no longer current.");
            cancellation.ThrowIfCancellationRequested();
        }
        internal void Claim(){
            RequireCurrent();
            if(Interlocked.Exchange(ref claimed,1)!=0)throw Error("The scroll action grant was already consumed.");
        }
    }
    internal sealed record ScrollSearchResult(ScrollSearchOutcome Outcome,int AuthorizedActions,
        int AttemptedActions,int ObservedMovementActions,int CompletedActions,bool ExternalEffectPossible,string? FailureKind,
        ScrollDispatchReceipt[] Receipts);
    sealed class ScrollSearchLedger {
        internal int Authorized,Attempted,Observed,Completed;
        internal Action? ValidateDispatch,FinalLocalGuard;
        ScrollDispatchGrant? grant;
        readonly System.Collections.Generic.List<ScrollDispatchReceipt> receipts=new(8);
        internal ScrollDispatchReceipt? Previous=>receipts.Count==0?null:receipts[^1];
        internal void Authorize(ScrollDispatchGrant next){
            // Local verification is only a prerequisite, not W03's
            // independent durable reconciliation. Never advance this
            // ledger past an unfinished or uncertain prior step.
            if(Authorized!=Completed)throw Error("A prior scroll action is not verified.");
            var identity=next.Identity;
            if(receipts.Count>0&&(identity.TaskId!=receipts[0].Identity.TaskId||
                identity.PlanVersion!=receipts[0].Identity.PlanVersion||
                identity.ContextRevision<receipts[^1].Identity.ContextRevision||
                receipts.Any(r=>r.Identity.ActionId==identity.ActionId||r.Identity.IdempotencyKey==identity.IdempotencyKey||
                    r.Identity.AttemptId==identity.AttemptId)))throw Error("The durable scroll identity changed or was reused.");
            next.Claim();
            grant=next;
            receipts.Add(new(identity,false,false,false));
            Authorized++;
        }
        internal void RequireCurrent()=> (grant??throw Error("No authorized scroll action remains.")).RequireCurrent();
        internal void BeforeDispatch(nint h,nint renderer,Point point,CancellationToken token){
            RequireCurrent();
            ValidateDispatch?.Invoke();
            RequireCurrent();
            FinalLocalGuard?.Invoke();
            if(WindowFromPoint(point)!=renderer||GetAncestor(renderer,2)!=h)
                throw Error("The native scroll destination changed.");
            RequireFocus(h);
            RequireScrollLease(token);
            // Grant revocation is independent of the scroll lease. The
            // monitor/local guard above may have blocked or revoked it.
            // Last authority callback must be a bounded, local, read-only
            // check; it cannot query a provider or dispatch another action.
            RequireCurrent();
            RequireScrollLease(token);
            grant!.RequireCancellation();
            if(Attempted>=Authorized)throw Error("No authorized scroll action remains.");
            // External calls cannot be atomically fenced against OS/user changes.
            // Commit the possible-effect record BEFORE crossing the boundary.
            receipts[^1]=receipts[^1] with {Attempted=true};
            Attempted++;
            // Cancellation during receipt allocation is still a refusal,
            // but keep the conservative attempted/possible-effect receipt.
            // No provider, callback or monitor-lock acquisition here.
            grant!.RequireCancellation();
            RequireScrollLease(token);
        }
        internal void ObserveMovement(){
            if(Observed>=Attempted)return;
            receipts[^1]=receipts[^1] with {ProviderMovementObserved=true};
            Observed=Attempted;
        }
        internal void Complete(){
            RequireCurrent();
            if(Attempted!=Authorized||Observed!=Attempted||Completed!=Attempted-1)
                throw Error("No verified scroll movement is ready to complete.");
            receipts[^1]=receipts[^1] with {LocalVerificationCompleted=true};
            Completed++;
        }
        internal ScrollSearchResult Result(ScrollSearchOutcome outcome,string? failureKind=null)=>
            new(outcome,Authorized,Attempted,Observed,Completed,Attempted>0,failureKind,receipts.ToArray());
    }
    // Pure conservative rectangular coverage, including negative and rotated
    // monitor geometry. Excluded overlap is refused even on cloned displays.
    internal static bool ScrollDisplayCovered(Rectangle target,Rectangle[] selected,Rectangle[] excluded){
        if(target.Width<=0||target.Height<=0||selected.Length==0||selected.Length>32||excluded.Length>32||
            excluded.Any(r=>Rectangle.Intersect(r,target) is {Width:>0,Height:>0}))return false;
        var pending=new System.Collections.Generic.List<Rectangle>{target};
        foreach(var screen in selected){
            var next=new System.Collections.Generic.List<Rectangle>();
            foreach(var piece in pending){
                var i=Rectangle.Intersect(piece,screen);
                if(i.Width<=0||i.Height<=0){next.Add(piece);continue;}
                void Add(int l,int t,int r,int b){if(r>l&&b>t)next.Add(Rectangle.FromLTRB(l,t,r,b));}
                Add(piece.Left,piece.Top,piece.Right,i.Top);
                Add(piece.Left,i.Bottom,piece.Right,piece.Bottom);
                Add(piece.Left,i.Top,i.Left,i.Bottom);
                Add(i.Right,i.Top,piece.Right,i.Bottom);
            }
            if(next.Count>1024)return false;
            pending=next;if(pending.Count==0)return true;
        }
        return false;
    }
    // Unwired integration contract. The trusted scope owner must invalidate
    // generation on selection, DPI, topology or active-display changes.
    internal sealed class ScrollMonitorPermit {
        readonly Monitor[] layout;
        readonly Rectangle[] selected,excluded;
        readonly long generation;
        readonly Func<long> currentGeneration;
        internal ScrollMonitorPermit(long generation,Func<long> currentGeneration,string[] devices){
            this.generation=generation;this.currentGeneration=currentGeneration??throw new ArgumentNullException(nameof(currentGeneration));
            layout=Monitors();
            if(devices.Length==0||devices.Distinct(StringComparer.Ordinal).Count()!=devices.Length||
               devices.Any(d=>!layout.Any(m=>m.Device==d)))throw Error("No authorized scroll display.");
            selected=layout.Where(m=>devices.Contains(m.Device,StringComparer.Ordinal)).Select(m=>m.Bounds).ToArray();
            excluded=layout.Where(m=>!devices.Contains(m.Device,StringComparer.Ordinal)).Select(m=>m.Bounds).ToArray();
        }
        internal void RequireGeneration(){
            if(currentGeneration()!=generation)throw Error("The scroll display authorization changed.");
        }
        internal void Require(Rectangle window,Point point){
            RequireGeneration();
            if(!layout.SequenceEqual(Monitors())||
               !window.Contains(point)||!ScrollDisplayCovered(window,selected,excluded))
                throw Error("The scroll display authorization changed or excludes this window.");
            RequireGeneration();
        }
    }
    // Unwired bounded prototype: caller grounds a single existing item AND its
    // intended viewport. Never searches by guessed text or realizes placeholders.
    // Deadline is cooperative: a synchronous provider call may overrun it.
    internal static ScrollSearchResult FindGroundedScrollItem(nint h,AutomationElement pane,AutomationElement item,
        Point point,bool horizontal,bool up,int maxActions,TimeSpan maxElapsed,CancellationToken cancellation,ScrollMonitorPermit permit,
        Func<int,ScrollDispatchReceipt?,ScrollDispatchGrant?> authorize){
        if(maxActions is <1 or >8 || maxElapsed<=TimeSpan.Zero || maxElapsed>TimeSpan.FromSeconds(15))
            throw new ArgumentOutOfRangeException(nameof(maxActions),"Require a bounded scroll budget.");
        var ledger=new ScrollSearchLedger();
        try{BeginScroll(cancellation);}
        catch(OperationCanceledException){return ledger.Result(ScrollSearchOutcome.Cancelled);}
        catch(InvalidOperationException){return ledger.Result(ScrollSearchOutcome.Uncertain);}
        try{
            using var deadline=CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            deadline.CancelAfter(maxElapsed);
            var token=deadline.Token;
            try{
                RequireScrollLease(token);
                uint pid=Check(h);
                using var process=System.Diagnostics.Process.GetProcessById(checked((int)pid));
                long processStart=process.StartTime.ToUniversalTime().Ticks;
                // Typed search never activates a window. Require the current
                // authorized foreground before accessing the grounded provider.
                var bounds=Bounds(h);
                if(permit==null||authorize==null)return ledger.Result(ScrollSearchOutcome.Uncertain);
                permit.Require(bounds,point);RequireFocus(h);
                var idle=Measure();
                bool browser=Browser(h);
                AutomationElement Root()=>browser?WebPage(h):AutomationElement.FromHandle(h);
                var root=Root();int page=ScrollPage(h,pane);
                var paneId=pane.GetRuntimeId();var itemId=item.GetRuntimeId();
                if(!pane.TryGetCurrentPattern(ScrollPattern.Pattern,out var raw))
                    return ledger.Result(ScrollSearchOutcome.Uncertain);
                var scroll=(ScrollPattern)raw;
                if(!AxisScrollable(scroll,horizontal))return ledger.Result(ScrollSearchOutcome.Uncertain);
                double range=AxisSize(scroll,horizontal),other=AxisPosition(scroll,!horizontal);
                double previous=AxisPosition(scroll,horizontal);
                if(!double.IsFinite(range)||range<=0||range>100||!double.IsFinite(previous)||previous<0||previous>100||
                    !double.IsFinite(other)||other<ScrollPattern.NoScroll||other>100)
                    return ledger.Result(ScrollSearchOutcome.Uncertain);
                var seen=new System.Collections.Generic.HashSet<double>{previous};
                void Guard(bool dispatched){
                    RequireScrollLease(token);RequireFocus(h);
                    permit.Require(Bounds(h),point);
                    if(bounds!=Bounds(h)||AxisPosition(scroll,!horizontal)!=other||AxisSize(scroll,horizontal)!=range)
                        throw Error("The viewport changed. I stopped scrolling.");
                    GuardLinkInput(idle,bounds,true,dispatched);
                    RequireScrollLease(token);
                }
                void Verify(){
                    Guard(ledger.Attempted>0);
                    if(Check(h)!=pid||process.HasExited||process.StartTime.ToUniversalTime().Ticks!=processStart||
                        !Automation.Compare(root,Root())||!paneId.SequenceEqual(pane.GetRuntimeId())||
                        !itemId.SequenceEqual(item.GetRuntimeId())||!ScrollAncestor(root,pane,token)||
                        !ScrollAncestor(pane,item,token))
                        throw Error("The grounded target changed. I stopped scrolling.");
                    RequireScrollTarget(h,point,pane,page,bounds,token,horizontal);
                }
                bool Visible(){
                    if(item.Current.IsOffscreen)return false;
                    var box=System.Windows.Rect.Intersect(item.Current.BoundingRectangle,pane.Current.BoundingRectangle);
                    box.Intersect(new System.Windows.Rect(bounds.Left,bounds.Top,bounds.Width,bounds.Height));
                    if(box.IsEmpty||box.Width<2||box.Height<2)return false;
                    var p=new Point((int)(box.X+box.Width*.5),(int)(box.Y+box.Height*.5));
                    return GetAncestor(WindowFromPoint(p),2)==h&&
                        ScrollAncestor(item,AutomationElement.FromPoint(new System.Windows.Point(p.X,p.Y)),token);
                }
                while(true){
                    Verify();
                    if(Visible()){
                        Verify();
                        if(!Visible())return ledger.Result(ScrollSearchOutcome.Uncertain);
                        Guard(ledger.Attempted>0);
                        RequireScrollLease(token);
                        return ledger.Result(ScrollSearchOutcome.Visible);
                    }
                    if(ledger.Authorized>=maxActions)return ledger.Result(ScrollSearchOutcome.BudgetExhausted);
                    double position=AxisPosition(scroll,horizontal);
                    if(position!=previous)return ledger.Result(ScrollSearchOutcome.Uncertain);
                    if(up?position==0:position==100)return ledger.Result(ScrollSearchOutcome.Boundary);
                    void StepGuard(bool dispatched){
                        Guard(dispatched||ledger.Attempted>0);
                        if(dispatched)ledger.RequireCurrent();
                        if(!dispatched){
                            Verify();
                            if(Visible())throw Error("The item visibility changed before dispatch.");
                        }
                    }
                    // W03 adapter must reconcile the prior local receipt with
                    // fresh independent evidence before issuing another grant.
                    var grant=authorize(ledger.Authorized,ledger.Previous);
                    if(grant==null)return ledger.Result(ScrollSearchOutcome.Uncertain);
                    ledger.Authorize(grant);
                    ledger.ValidateDispatch=()=>{
                        Verify();
                        if(Visible())throw Error("The item visibility changed before dispatch.");
                        if(AxisPosition(scroll,horizontal)!=previous)throw Error("Scroll target changed.");
                    };
                    ledger.FinalLocalGuard=()=>{
                        RequireFocus(h);
                        GuardLinkInput(idle,bounds,true,ledger.Attempted>0);
                        GetWindowThreadProcessId(h,out uint finalPid);
                        if(finalPid!=pid||Bounds(h)!=bounds)throw Error("The native scroll window changed.");
                        permit.RequireGeneration();
                        RequireScrollLease(token);
                    };
                    var result=ApplyScroll(h,point,pane,scroll,up,token,StepGuard,false,false,page,bounds,false,horizontal,horizontal?other:0,ledger);
                    Verify();
                    if(AxisPosition(scroll,horizontal)!=result.Position||result.ViewSize!=range||
                        (up?result.Position>=previous:result.Position<=previous)||!seen.Add(result.Position))
                        return ledger.Result(ScrollSearchOutcome.Uncertain);
                    ledger.Complete();
                    previous=result.Position;
                }
            }catch(OperationCanceledException){
                return ledger.Result(cancellation.IsCancellationRequested?ScrollSearchOutcome.Cancelled:ScrollSearchOutcome.Uncertain);
            }catch(ElementNotAvailableException){return ledger.Result(cancellation.IsCancellationRequested?ScrollSearchOutcome.Cancelled:ScrollSearchOutcome.Uncertain);}
            catch(InvalidOperationException){return ledger.Result(cancellation.IsCancellationRequested?ScrollSearchOutcome.Cancelled:ScrollSearchOutcome.Uncertain);}
            catch(Exception e) when(e is not (OutOfMemoryException or StackOverflowException or AccessViolationException)){
                // Preserve the dispatch ledger for unexpected nonfatal provider
                // or process failures. Do not leak provider/document text.
                return ledger.Result(cancellation.IsCancellationRequested?ScrollSearchOutcome.Cancelled:ScrollSearchOutcome.Uncertain,e.GetType().Name);
            }
        }finally{EndScroll();}
    }

    // A new element-only snapshot per polling iteration batches the two
    // cross-process properties. Never reuse a snapshot across iterations.
    // Final dispatch and settlement confirmation still use live reads.
    static (double Position,double Size) ReadScrollSample(AutomationElement owner,ScrollPattern scroll,CacheRequest cache,bool horizontal){
        var snapshot=owner.GetUpdatedCache(cache);
        var position=snapshot.GetCachedPropertyValue(horizontal?ScrollPattern.HorizontalScrollPercentProperty:ScrollPattern.VerticalScrollPercentProperty,true);
        var size=snapshot.GetCachedPropertyValue(horizontal?ScrollPattern.HorizontalViewSizeProperty:ScrollPattern.VerticalViewSizeProperty,true);
        if(position is double p && size is double v)return(p,v);
        // Some providers do not expose cached pattern properties. Read live
        // instead; do not swallow element-unavailable or other provider errors.
        return(AxisPosition(scroll,horizontal),AxisSize(scroll,horizontal));
    }

    static (double Position,double ViewSize) ApplyScroll(nint h,Point point,AutomationElement owner,ScrollPattern scroll,bool up,CancellationToken token,Action<bool>? check,bool small,bool smooth,int page,Rectangle bounds,bool unpointed=false,bool horizontal=false,double otherStart=0,ScrollSearchLedger? ledger=null){
        double start=AxisPosition(scroll,horizontal);
        void CheckOtherAxis(){
            if(horizontal && AxisPosition(scroll,false)!=otherStart)
                throw Error("The other scroll axis changed. I couldn't verify the scroll.");
        }
        CheckOtherAxis();
        if(up?start==0:start==100)throw Error(horizontal?(up?"Already at the left edge.":"Already at the right edge."):(up?"Already at the top.":"Already at the bottom."));
        if(!double.IsFinite(start) || start<0 || start>100)throw Error("The scroll position is unavailable.");
        AnnounceIndependent(point,token);
        RequireScrollTarget(h,point,owner,page,bounds,token,horizontal);
        if(AxisPosition(scroll,horizontal)!=start)throw Error("Scroll target changed.");
        double size=AxisSize(scroll,horizontal);
        if(!double.IsFinite(size) || size<0 || size>100)throw Error("The scroll range is unavailable.");
        bool browser=Browser(h);
        // Chromium can hold a SetScrollPercent call for seconds. Deliver one
        // wheel message to the verified renderer. This leaves the user's real
        // pointer untouched and lets Chromium animate according to its settings.
        var renderer=WindowFromPoint(point);
        var name=new StringBuilder(128);
        var role=owner.Current.ControlType;
        bool wheel=browser && point.X is >=short.MinValue and <=short.MaxValue &&
            point.Y is >=short.MinValue and <=short.MaxValue && renderer!=h &&
            GetAncestor(renderer,2)==h && GetClassName(renderer,name,name.Capacity)>0 &&
            name.ToString()=="Chrome_RenderWidgetHostHWND" &&
            (role==ControlType.Document || role==ControlType.Group || role==ControlType.Pane || role==ControlType.Custom);
        check?.Invoke(false);
        RequireScrollLease(token);
        if(unpointed && browser){
            var selected=VisibleScroll(h,bounds,token,horizontal);
            if(selected.Point!=point || !Automation.Compare(selected.Owner,owner))
                throw Error("The scroll target changed. I stopped scrolling.");
        }
        RequireScrollTarget(h,point,owner,page,bounds,token,horizontal);
        CheckOtherAxis();
        if(AxisPosition(scroll,horizontal)!=start || AxisSize(scroll,horizontal)!=size ||
            WindowFromPoint(point)!=renderer || GetAncestor(renderer,2)!=h)throw Error("Scroll target changed.");
        RequireScrollLease(token);
        if(wheel){
            // Screen coordinates packed as signed 16-bit halves. No keys or
            // modifier bits; never resend after an uncertain acknowledgement.
            int delta=(horizontal?(up?-1:1):(up?1:-1))*(small?120:smooth?240:360);
            ledger?.BeforeDispatch(h,renderer,point,token);
            if(ButtonMessage(renderer,horizontal?0x020Eu:0x020Au,delta<<16,(point.X&65535)|(point.Y<<16),0x22,300,out _)==0)
                throw Error("The browser didn't acknowledge scrolling. I didn't retry.");
        }else if(browser && size>0 && size<100){
            double distance=(small?30:85)*size/(100-size);
            double destination=Math.Clamp(start+(up?-distance:distance),0,100);
            ledger?.BeforeDispatch(h,renderer,point,token);
            scroll.SetScrollPercent(horizontal?destination:ScrollPattern.NoScroll,horizontal?ScrollPattern.NoScroll:destination);
        }else{
            var amount=small?(up?ScrollAmount.SmallDecrement:ScrollAmount.SmallIncrement):
                (up?ScrollAmount.LargeDecrement:ScrollAmount.LargeIncrement);
            ledger?.BeforeDispatch(h,renderer,point,token);
            scroll.Scroll(horizontal?amount:ScrollAmount.NoAmount,horizontal?ScrollAmount.NoAmount:amount);
        }
        check?.Invoke(true);
        // Chrome can report a one-pixel motion and pause during compositor animation.
        // Wait through that pause before making this a follow-up reference.
        double last=start;int stable=0;
        var sampleCache=new CacheRequest{TreeScope=TreeScope.Element,AutomationElementMode=AutomationElementMode.None};
        sampleCache.Add(horizontal?ScrollPattern.HorizontalScrollPercentProperty:ScrollPattern.VerticalScrollPercentProperty);
        sampleCache.Add(horizontal?ScrollPattern.HorizontalViewSizeProperty:ScrollPattern.VerticalViewSizeProperty);
        double minimum=size>0 && size<100?Math.Min(100,3*size/(100-size)):0;
        for(int n=0;n<38;n++){
            RequireScrollLease(token);RequireFocus(h);
            check?.Invoke(true);
            RequireScrollLease(token);
            // Percent can change without movement if content is added or removed.
            // Without a stable range, UIA alone cannot prove the intended move.
            CheckOtherAxis();
            var sample=ReadScrollSample(owner,scroll,sampleCache,horizontal);
            if(sample.Size!=size)throw Error("The scroll range changed. I couldn't verify the scroll.");
            double after=sample.Position;
            if(!double.IsFinite(after) || after<0 || after>100 || (up?after>start:after<start))
                throw Error("The scroll position changed unexpectedly.");
            if(after!=start)ledger?.ObserveMovement();
            stable=last==after?stable+1:0;
            bool moved=after!=start && (!wheel || after==0 || after==100 || Math.Abs(after-start)>=minimum);
            if(moved && stable>=4 && (!wheel || n>=22)){
                RequireScrollTarget(h,point,owner,page,bounds,token,horizontal);
                CheckOtherAxis();
                double confirmed=AxisPosition(scroll,horizontal);
                if(AxisSize(scroll,horizontal)!=size)throw Error("The scroll range changed. I couldn't verify the scroll.");
                if(!double.IsFinite(confirmed) || confirmed<0 || confirmed>100 || (up?confirmed>start:confirmed<start))
                    throw Error("The scroll position changed unexpectedly.");
                check?.Invoke(true);
                RequireScrollLease(token);
                if(confirmed==after)return (confirmed,size);
                stable=0;
            }
            last=after;
            token.WaitHandle.WaitOne(30);
        }
        throw Error(last==start?"No scroll change detected. The page may be at the edge.":"The page was still moving. I stopped.");
    }
}
