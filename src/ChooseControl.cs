using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

public static partial class Desktop
{
    /// <summary>The person said yes to exactly this control. It is looked up again, and a changed one is never used.</summary>
    internal sealed record Decision(IntPtr Window,string Goal,string Kind,string Name,Rectangle Box,Point? Spot=null);
    /// <summary>Several things fit equally well. Order: best guess first.</summary>
    internal sealed record Doubt(IntPtr Window,string Goal,Candidate[] Things,int[] Order,ChoiceClues Clues,long At){internal object[] Held=[];internal RiskyPress?[] Picks=[];}
    static volatile Doubt? doubt;
    static volatile Decision? decided;
    static (IntPtr Window,Rectangle Box,long At)? lastUsed;
    static readonly object usedLock=new();

    internal static Doubt? TakeDoubt(IntPtr h,string goal)
    {
        var open=doubt;doubt=null;
        return open!=null && open.Window==h && open.Goal==goal && Environment.TickCount64-open.At is >=0 and <15000?open:null;
    }
    internal static void Decide(Decision? choice){decided=choice;agreed=choice!=null;doubt=null;}
    static volatile bool agreed; // A yes presses once.
    /// <summary>After a yes to a control the AI model had picked: its number in the new list, so the model isn't asked to pick again.</summary>
    internal static string Agreed(IntPtr h,string goal)
    {
        if(!agreed || decided is not {Spot:null} choice || choice.Window!=h || choice.Goal!=goal)return "";
        agreed=false;
        var view=RequireView(h);
        int at=view.Items.FindIndex(i=>Is(choice,i));
        return at<0?"":(at+1).ToString();
    }
    /// <summary>The number of a control in the list the AI model just saw. A name instead of a number counts when exactly one control has it. "" when it is neither.</summary>
    internal static string Listed(IntPtr h,string value)
    {
        var view=RequireView(h);
        string plain=value.Trim().TrimStart('#');
        if(int.TryParse(plain,out int id))return id>=1 && id<=view.Items.Count?plain:"";
        string name=ControlName(value);
        if(name.Length<2)return "";
        int only=-1;
        for(int n=0;n<view.Items.Count;n++)if(ControlName(view.Items[n].Label)==name || ControlName(Shown(view.Items[n]))==name){if(only>=0)return "";only=n;}
        return only<0?"":(only+1).ToString();
    }
    /// <summary>A request for one press, such as "click the part about the weather". Not a task with more steps.</summary>
    internal static bool OnePress(string goal)
    {
        string words=Words(Actions.CommandText(goal));
        return !Operator.Sequence(goal) && !Regex.IsMatch(words,@"\b(?:and|then|after|until|every|all|both)\b") &&
            Regex.IsMatch(words,@"^(?:(?:please|now|just|okay|ok|so|can you|could you|i want you to|i need you to|go ahead and) )*(?:click|press|tap|hit|select|choose|pick|open|go to|take me to|show me|bring up|switch to)\b");
    }
    static readonly HashSet<string> nameable=["Button","SplitButton","Hyperlink","MenuItem","TabItem","ListItem","TreeItem","CheckBox","RadioButton","ComboBox","Image"];
    /// <summary>The name for the question before a press the AI model picked and the person didn't name. "" when it can't be offered: no name, not on screen anymore, or it could send, buy, delete or change something for good.</summary>
    internal static string NameToAsk(IntPtr h,string goal,string value)
    {
        if(value=="" || Intent.IsDiscussion(goal) || Regex.IsMatch(Words(goal),@"\b(?:never|without|except|avoid|not|don t|dont|instead of)\b"))return "";
        try{
            if(ResolveItem(h,value,0,0) is not {} item || !Unchanged(item) || !nameable.Contains(item.Kind))return "";
            string name=Shown(item);
            return Words(name).Length<2 || name.Length>90 || Guarded(item) || LastingEffect(name)?"":name;
        }catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException){return "";}
    }
    internal static bool DecidedOn(IntPtr h,string goal,string value,int x,int y)
    {
        if(decided is not {} choice || choice.Window!=h || choice.Goal!=goal)return false;
        if(choice.Spot is {} spot)return value=="" && ImagePoint(Bounds(h),x,y) is var p && Math.Abs(p.X-spot.X)<=8 && Math.Abs(p.Y-spot.Y)<=8;
        if(value=="")return false;
        try{return ResolveItem(h,value,0,0) is {} item && Is(choice,item);}catch(InvalidOperationException){return false;}
    }
    static bool Is(Decision choice,Item item)=>item.Kind==choice.Kind && Shown(item)==choice.Name && PixelBox(item.Rect) is var r &&
        Math.Abs(r.X-choice.Box.X)<=3 && Math.Abs(r.Y-choice.Box.Y)<=3 && Math.Abs(r.Width-choice.Box.Width)<=3 && Math.Abs(r.Height-choice.Box.Height)<=3;
    static Rectangle PixelBox(System.Windows.Rect r)=>r.IsEmpty?Rectangle.Empty:new((int)r.Left,(int)r.Top,(int)r.Width,(int)r.Height);

    /// <summary>What was clicked last helps with the next "click Edit".</summary>
    internal static void NoteUsed(IntPtr h,string value)
    {
        var view=current;
        if(view?.Window!=h || !int.TryParse(value,out int id) || id<1 || id>view.Items.Count)return;
        lock(usedLock)lastUsed=(h,PixelBox(view.Items[id-1].Rect),Environment.TickCount64);
    }
    static ChoiceClues Clues(IntPtr h,string goal,double dpi)
    {
        Rectangle? used=null;
        lock(usedLock)if(lastUsed is {} last && last.Window==h && Environment.TickCount64-last.At<90000)used=last.Box;
        var window=Bounds(h);
        return new(Words(Actions.CommandText(goal)),GetCursorPos(out var p) && window.Contains(p)?p:null,used,window,Math.Max(96,dpi)/96d);
    }

    // The best of several controls with a fitting name, or null with one short question.
    static Item? Settle(View view,string goal,Item[] matches,out string question,int near=4,bool ask=false)
    {
        question="";
        if(decided is {Spot:null} choice && choice.Window==view.Window && choice.Goal==goal){
            var same=matches.Where(i=>Is(choice,i)).ToArray();
            if(same.Length>0)return same[0]; // Listed twice in the same place is still one control.
        }
        matches=matches.Take(24).ToArray();
        var places=Places(view,matches);
        var things=matches.Select((i,n)=>new Candidate(Shown(i),i.Kind,PixelBox(i.Rect),near,Guarded(i),
            Leads(i),places[n].Group,places[n].Row,places[n].Front,i.Element.Cached.HasKeyboardFocus)).ToArray();
        var clues=Clues(view.Window,goal,view.Dpi);
        var picked=BestChoice.Pick(things,clues);
        if(picked.Sure && !ask)return matches[picked.Order[0]];
        question=picked.Question;
        doubt=new(view.Window,goal,things,picked.Order,clues,Environment.TickCount64){Held=[..matches]};
        return null;
    }
    /// <summary>Keeps the first two controls of the question as they are now, so a yes presses that one at once. A long list isn't read again.</summary>
    internal static void HoldPicks(Doubt asked)
    {
        if(asked.Held.Length!=asked.Things.Length || asked.Picks.Length>0)return;
        var picks=new RiskyPress?[asked.Things.Length];string title=Name(asked.Window);var page=CurrentPage(asked.Window);
        foreach(int n in asked.Order.Take(2))
            try{
                if(asked.Held[n] is not Item item || asked.Things[n].Lasting || LastingEffect(asked.Things[n].Name))continue;
                picks[n]=new(asked.Window,asked.Things[n].Name,asked.Things[n].Box,asked.Things.Length>1,title,page,item.Kind=="Hyperlink"?Val(item.Element):null,RowOf(item.Element),item){Pick=true};
            }catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException){}
        asked.Picks=picks;
    }
    static bool Guarded(Item i)=>new[]{Named(i),i.Label}.Distinct().Any(l=>LastingEffect(l) && !BestChoice.Harmless(l)) || UnclearCommand(i.Kind,i.Label);
    static string Leads(Item item)
    {
        if(item.Kind!="Hyperlink")return "";
        try{return Val(item.Element);}
        catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException){return "";}
    }
    // The toolbar, the menu, a named group, or the text at the start of the same row. For the question and for what is in front.
    static (string Group,string Row,bool Front)[] Places(View view,Item[] items)
    {
        var result=new (string Group,string Row,bool Front)[items.Length];
        var cache=new CacheRequest();
        cache.Add(AutomationElement.NameProperty);cache.Add(AutomationElement.ControlTypeProperty);
        cache.Add(AutomationElement.NativeWindowHandleProperty);cache.Add(AutomationElement.IsDialogProperty);
        var time=Stopwatch.StartNew();
        for(int n=0;n<items.Length;n++){
            var item=items[n];string group="";bool front=false;
            try{
                var node=item.Element;
                for(int depth=0;depth<16 && time.ElapsedMilliseconds<700;depth++){
                    node=TreeWalker.ControlViewWalker.GetParent(node,cache);
                    if(node==null || node.Cached.NativeWindowHandle==view.Window.ToInt64())break;
                    var type=node.Cached.ControlType;string name=Clean(node.Cached.Name??"",60);
                    bool dialog=node.GetCachedPropertyValue(AutomationElement.IsDialogProperty,true) is true || type==ControlType.Window;
                    front|=dialog || type==ControlType.Menu;
                    if(group.Length==0)group=
                        type==ControlType.ToolBar?"toolbar":type==ControlType.StatusBar?"status bar":type==ControlType.Menu || type==ControlType.MenuBar?"menu":dialog && name.Length==0?"dialog":
                        name.Length is >1 and <=44 && name!=view.Title && Words(name)!=Words(Named(item)) && (dialog || type==ControlType.Group || type==ControlType.Pane || type==ControlType.List || type==ControlType.Table || type==ControlType.DataItem || type==ControlType.ListItem || type==ControlType.TreeItem || type==ControlType.TabItem)?name:"";
                }
            }catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException){}
            result[n]=(group,RowText(view,item),front);
        }
        // When all of them are in a menu or dialog, that says nothing.
        if(result.All(r=>r.Front))for(int n=0;n<result.Length;n++)result[n].Front=false;
        return result;
    }
    static string RowText(View view,Item item)
    {
        var r=item.Rect;double middle=r.Top+r.Height/2;
        return view.Captions.Concat(view.Items.Where(i=>i.Cell)).Where(c=>!ReferenceEquals(c,item) && c.Label.Length is >1 and <=60 && Words(c.Label)!=Words(Named(item)) &&
                middle>=c.Rect.Top && middle<=c.Rect.Bottom && !c.Rect.IntersectsWith(System.Windows.Rect.Inflate(r,-3,-3)))
            .OrderBy(c=>c.Rect.Left).Select(c=>c.Label).FirstOrDefault()??"";
    }

    /// <summary>Text that was only found in the picture of the window, in more than one place.</summary>
    internal static Point? SettleText(IntPtr h,string goal,string label,RectangleF[] found)
    {
        var area=Bounds(h);
        Point In(Point p)=>Normalize(area,p) is var (x,y)?new(x,y):default;
        var boxes=found.Select(r=>Rectangle.Round(r)).Select(r=>new Rectangle(r.X+area.X,r.Y+area.Y,r.Width,r.Height)).ToArray();
        if(decided is {Spot:{} spot} choice && choice.Window==h && choice.Goal==goal && boxes.Count(b=>b.Contains(spot))==1)return In(spot);
        var clues=Clues(h,goal,GetDpiForWindow(h));
        var things=boxes.Select(b=>new Candidate(label,"",b,4,LastingEffect(label) && !BestChoice.Harmless(label))).ToArray();
        var picked=BestChoice.Pick(things,clues);
        if(picked.Sure && picked.Order is [var first,..])return In(new(boxes[first].Left+boxes[first].Width/2,boxes[first].Top+boxes[first].Height/2));
        doubt=new(h,goal,things,picked.Order,clues,Environment.TickCount64);
        return null;
    }
    // Several links or videos fit the words. A click on a link can be taken back with "go back".
    static WebLink? BestLink(IntPtr h,PageRequest request,WebLink[] links,out Doubt? unsure)
    {
        unsure=null;
        // Only a title can find the same link again after the answer.
        links=links.Where(l=>Words(l.Title).Length>1).Take(24).ToArray();
        if(links.Length==0)return null;
        var clues=Clues(h,"open "+request.Title,GetDpiForWindow(h));
        var things=links.Select(l=>new Candidate(l.Title,"Hyperlink",PixelBox(l.Box),
            request.Title==""?3:Words(l.Title)==request.Title?4:Words(l.Title).StartsWith(request.Title+" ",StringComparison.Ordinal)?3:2,LastingEffect(l.Title),l.Url)).ToArray();
        var picked=BestChoice.Pick(things,clues);
        if(picked.Sure)return links[picked.Order[0]];
        unsure=new(h,request.Title,things,picked.Order,clues,Environment.TickCount64);
        return null;
    }
    static bool PreferPanel(System.Windows.Rect one,System.Windows.Rect other)
    {
        if(GetCursorPos(out var p)){
            bool here=one.Contains(p.X,p.Y),there=other.Contains(p.X,p.Y);
            if(here!=there)return here;
        }
        return one.Width*one.Height>other.Width*other.Height;
    }
    // One page can have a search field at the top and another in a list or footer.
    static AutomationElement BestField(AutomationElement[] fields)=>fields.OrderByDescending(f=>f.Current.HasKeyboardFocus)
        .ThenBy(f=>Math.Round(f.Current.BoundingRectangle.Top/60)).ThenByDescending(f=>f.Current.BoundingRectangle.Width).First();
    /// <summary>Where the arrow goes when several names fit.</summary>
    internal static Choice? BestGuide(Board board,string label)
    {
        var fit=board.Items.Select(i=>(i,n:LabelScore(label,i.Label))).Where(x=>x.n>0).ToArray();
        if(fit.Length==0 || board.State is not View view)return null;
        int high=fit.Max(x=>x.n);
        var best=fit.Where(x=>x.n==high).Select(x=>x.i).ToArray();
        var picked=BestChoice.Pick(best.Select(i=>new Candidate(i.Label,view.Items[i.Id-1].Kind,i.Bounds,high)).ToArray(),Clues(board.Window,"click "+label,view.Dpi));
        return best[picked.Order[0]];
    }
    /// <summary>One known control that needs a yes before it is used.</summary>
    internal static Doubt? AskAbout(IntPtr h,string goal,string value,string label,int x,int y)
    {
        var view=RequireView(h);
        if(value==""){
            // Only read from the picture. A word that can send, buy or delete goes another way.
            if(LastingEffect(label))return null;
            var p=ImagePoint(view.Bounds,x,y);
            return new(h,goal,[new(label,"",new(p.X-24,p.Y-12,48,24))],[0],Clues(h,goal,view.Dpi),Environment.TickCount64);
        }
        if(ResolveItem(h,value,0,0) is not {} item)return null;
        doubt=null;
        Settle(view,goal,[item],out _,ask:true);
        return TakeDoubt(h,goal);
    }
}

// Dispatcher-owned. One best guess, an arrow on it, and a yes or no. Numbers are only shown when the person asks for them.
public partial class Popup
{
    sealed record OpenPick(Candidate[] Things,int[] Order,int At,ChoiceClues Clues,Func<int,CancellationToken,int,Task<string>> Do,long Asked,long Until){internal long Until{get;set;}=Until;}
    OpenPick? pick;
    // "No, the other one" answers the question, so it isn't a correction of the request before it.
    partial void AnswerPick(string words,ref string prior){
        if(PickOpen && ReadPick(pick!,words)!=(BestChoice.Reply.None,null))prior="";
    }
    // Words spoken before the question was asked can't be its answer.
    partial void DropPick(long spokenAt){if(spokenAt<=pick?.Asked)pick=null;}
    bool PickOpen=>pick is {} open && Now<open.Until;

    string AskPick(Candidate[] things,int[] order,int at,ChoiceClues clues,Func<int,CancellationToken,int,Task<string>> run)
    {
        pick=new(things,order,at,clues,run,Now,Now+40000);
        var thing=things[order[at]];
        HideGuide();
        // The arrow shows which one is meant, so the question can stay short.
        if(!thing.Box.IsEmpty)try{
            guideArrow=GuideOverlay.Create(thing.Box,BestChoice.Short(thing.Name.Length>0?thing.Name:"This one",24)+"?");guideArrow?.Show();
        }catch(System.ComponentModel.Win32Exception){guideArrow=null;}
        return BestChoice.Question(order[at],order[at..],things,clues);
    }
    static (BestChoice.Reply Reply,int? Named) ReadPick(OpenPick open,string words)=>BestChoice.Read(words,open.Order,open.At,open.Things,open.Clues);
    /// <summary>The answer to an open question, or null when these words are a request of their own. The question is over either way.</summary>
    Func<CancellationToken,int,Task<string>>? TakePick(string words,bool click=false)
    {
        var open=PickOpen?pick:null;pick=null;
        if(open==null)return null;
        HideGuide();
        var (reply,named)=ReadPick(open,words);
        int left=open.Order.Length-open.At;
        if(reply==BestChoice.Reply.Yes)return Take(open.Order[open.At]);
        // With two, "the other one" can only mean one thing.
        if(reply==BestChoice.Reply.Other && left==2)return Take(open.Order[open.At+1]);
        if(reply is BestChoice.Reply.No or BestChoice.Reply.Other){
            string text=left>1 && open.At<3?AskPick(open.Things,open.Order,open.At+1,open.Clues,open.Do):"Okay, I left it alone. Point at the one you want and say “click this”.";
            return (_,_)=>Task.FromResult(text);
        }
        if(named is int chosen)return Take(chosen);
        return null;
        // Over another app's sound a spoken yes may not be the person's. The button is.
        Func<CancellationToken,int,Task<string>> Take(int n)=>async(token,trace)=>{
            if(click)await Review(words,BestChoice.Question(n,open.Order,open.Things,open.Clues),"Yes",token,true);
            return await open.Do(n,token,trace);
        };
    }
    // Yes only says which one. Everything that asks before it acts still asks.
    // Steps: what this task has already done. Goal and intended are those of the task: found.Goal can be made up from a
    // label ("click settings"), and a made-up sentence must never count as the person's own.
    async Task<string> AskDoubt(Desktop.Doubt found,string goal,string? intended,List<string> steps,List<string> pressed,LongTask job,CancellationToken now,int id)
    {
        long asked=job.Now;Task held=Task.CompletedTask;
        // Save, delete and the like go through the usual approval below, which never presses them by itself. A question first would only be a second one.
        if(found.Things.All(t=>Desktop.LastingEffect(t.Name)))return await Use(found.Order[0],now,id);
        // It was pressed a moment ago, after a yes. Asking about it once more would go round in a circle.
        if(found.Things[found.Order[0]] is {Name.Length:>0} done && pressed.Contains(done.Name) && !Operator.Sequence(goal)){HistoryComplete(id);return "Clicked “"+BestChoice.Short(done.Name,44)+"”.";}
        // Read while the person reads the question. It takes no time from the answer.
        held=Task.Run(()=>Desktop.HoldPicks(found));
        return AskPick(found.Things,found.Order,0,found.Clues,Use);
        async Task<string> Use(int n,CancellationToken token,int trace){
            job.Waited(asked);asked=job.Now;
            var thing=found.Things[n];
            if(!Desktop.Viewable(found.Window))return "That window isn’t available anymore.";
            Desktop.Decide(new(found.Window,found.Goal,thing.Kind,thing.Name,thing.Box,thing.Kind==""?new Point(thing.Box.Left+thing.Box.Width/2,thing.Box.Top+thing.Box.Height/2):null));
            try{
                await Task.WhenAny(held,Task.Delay(700,token));
                var pick=held.IsCompletedSuccessfully && found.Picks.Length>n?found.Picks[n]:null;
                Attach(2);return await Operate(goal,found.Window,token,trace,intended,done:steps,before:pressed,going:job,risk:pick);
            }
            finally{Desktop.Decide(null);}
        }
    }
}
