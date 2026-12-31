using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

public static partial class Desktop
{
    /// <summary>Where a window was before GODVIEW moved something.</summary>
    internal sealed record WasAt(nint Handle,uint Process,string Class,string App,Rectangle At,bool Min,bool Max);
    internal static WasAt[] Positions()=>[..AppWindowList(out _).Select(w=>new WasAt(w.Fact.Handle,w.Fact.Process,w.Fact.Class,w.Fact.App,Bounds(w.Fact.Handle),w.Fact.Min,w.Fact.Max))];
    /// <summary>Only the windows that are somewhere else now. The others were not touched.</summary>
    internal static WasAt[] Moved(WasAt[] before)=>[..before.Where(w=>{
        if(ReadWindow(w.Handle) is not {} now || now.Process!=w.Process || now.Class!=w.Class)return false;
        // Where a minimized window says it is, means nothing.
        return now.Min!=w.Min || !w.Min && (now.Max!=w.Max || Bounds(w.Handle)!=w.At);
    })];
    static Rectangle WorkOf(Rectangle panel)=>System.Windows.Forms.Screen.FromRectangle(panel).WorkingArea;
    static bool PutBack(WasAt w,CancellationToken ct,Action guard)
    {
        if(w.Min){guard();ShowWindowAsync(w.Handle,6);return Until(()=>IsIconic(w.Handle),900,ct);}
        if(w.Max){
            var work=System.Windows.Forms.Screen.FromRectangle(w.At).WorkingArea;
            return SetSpot(w.Handle,new(work.X+work.Width/8,work.Y+work.Height/8,work.Width*3/4,work.Height*3/4),true,ct,guard);
        }
        return SetSpot(w.Handle,w.At,false,ct,guard);
    }
    /// <summary>The whole window, its invisible edges included, as Bounds reads it.</summary>
    static bool SetSpot(nint h,Rectangle to,bool max,CancellationToken ct,Action guard)
    {
        Check(h);guard();ct.ThrowIfCancellationRequested();
        if(FillsScreen(h) && !IsZoomed(h))return false;
        // A window that was maximized before it was minimized comes back maximized, so this can take two rounds.
        for(int i=0;i<2 && (IsIconic(h) || IsZoomed(h));i++){ShowWindowAsync(h,9);bool min=IsIconic(h);if(!Until(()=>min?!IsIconic(h):!IsZoomed(h),900,ct))return false;}
        // Twice: a screen with another scale changes the size on the way in.
        for(int i=0;i<2 && Bounds(h)!=to;i++){SetWindowPos(h,0,to.X,to.Y,to.Width,to.Height,0x14);Until(()=>Bounds(h)==to,300,ct);}
        if(max)ShowWindowAsync(h,3);
        return Until(()=>max?IsZoomed(h):Math.Abs(Bounds(h).X-to.X)<40 && Math.Abs(Bounds(h).Y-to.Y)<40,900,ct);
    }
    internal static string PutAllBack(WasAt[] those,nint front,CancellationToken ct,Action guard)
    {
        var here=those.Where(w=>ReadWindow(w.Handle) is {} now && now.Process==w.Process && now.Class==w.Class).ToArray();
        if(here.Length==0)return "Those windows are closed, so there is nothing to put back.";
        var not=new List<string>();
        foreach(var w in here)if(!Try(()=>PutBack(w,ct,guard)))not.Add(w.App);
        if(front!=0 && Candidate(front) && !IsIconic(front))SetForegroundWindow(front);
        int back=here.Length-not.Count,gone=those.Length-here.Length;
        return ((back==0?"":back==1?"One window is back where it was.":$"{back} windows are back where they were.")+(not.Count==0?"":$" {Names(not)} didn’t move.")+(gone==0?"":gone==1?" One is closed by now.":$" {gone} are closed by now.")).Trim();
    }
    // A window that can't be touched is told, and the others still go on. A stop or the person's own hand ends it all.
    static bool Try(Func<bool> move){try{return move();}catch(InvalidOperationException){return false;}}

    /// <summary>Looks at the open windows and says what the request comes to. It changes nothing. Null: the names are no windows.</summary>
    internal static ScreenPlan? PlanArrange(Arrangement job,nint target)
    {
        var screens=Monitors();var windows=AppWindowList(out _);
        var used=new HashSet<nint>();var steps=new List<(WindowFact Fact,Monitor On,string At)>();Monitor? shared=null;
        Arrangement.Place? others=null;Monitor? othersOn=null;
        foreach(var place in job.Places){
            if(place.App=="*"){others=place;continue;}
            var fits=windows.Where(w=>place.App==""?w.Fact.Handle==target:place.App is "browser" or "web browser"?w.Fact.Browser:Called(w.Fact,place.App)).ToArray();
            if(fits.Length==0){
                if(place.App=="")return new("Click the window you mean first, then ask again.");
                // Only a program that Windows knows is worth an answer. Other words belong to another way.
                return AppWindows.Programs.ContainsKey(place.App) || Apps.Has(place.App)?new((Apps.CanonicalName(place.App)??place.App)+" isn’t open, so I moved nothing."):null;
            }
            var free=fits.Where(w=>!used.Contains(w.Fact.Handle)).ToArray();
            if(free.Length==0)return new($"Only one {fits[0].Fact.App} window is open, so I moved nothing.");
            var it=free[0];used.Add(it.Fact.Handle);
            Monitor? on;
            if(place.Screen!=""){
                if(screens.Length<2)return new("I only see one screen, so I moved nothing.");
                on=Panel_(place.Screen,screens,it.On);
                if(on==null)return new($"I don’t see a {place.Screen}, so I moved nothing.");
            }else on=shared??=it.On??screens.FirstOrDefault(s=>s.Primary)??screens[0];
            if(place.At!="" && !Arrangement.Knows(place.At))return null;
            steps.Add((it.Fact,on,place.At));
        }
        if(others!=null){
            if(screens.Length<2)return new("I only see one screen, so I moved nothing.");
            othersOn=Panel_(others.Screen,screens,steps.Count>0?steps[0].On:null);
            if(othersOn==null)return new($"I don’t see a {others.Screen}, so I moved nothing.");
            steps.AddRange(windows.Where(w=>!w.Fact.Min && !used.Contains(w.Fact.Handle)).Select(w=>(w.Fact,othersOn,"")));
        }
        if(steps.FirstOrDefault(s=>FillsScreen(s.Fact.Handle) && !s.Fact.Max).Fact is {} film)return new(film.App+" is in full screen. Leave full screen first.");
        return new(null,null,(ct,guard)=>{
            var not=new List<string>();var done=new List<string>();int more=0;
            // The first one that was said ends up in front.
            foreach(var (fact,on,at) in steps.AsEnumerable().Reverse()){
                ct.ThrowIfCancellationRequested();
                bool rest=othersOn!=null && !used.Contains(fact.Handle);
                if(!Try(()=>Go(fact,on,at,ct,guard)))not.Add(fact.App);
                else if(rest)more++;
                else done.Insert(0,fact.App+(at==""?" is on the "+ScreenName(on.Bounds):" is "+At(at)+(job.Places.Any(p=>p.Screen!="")?" of the "+ScreenName(on.Bounds):"")));
            }
            if(more>0)done.Add((more==1?"one other window is":$"{more} other windows are")+" on the "+ScreenName(othersOn!.Bounds));
            return (done.Count==0?"":Names(done,true)+".")+(not.Count==0?"":(done.Count==0?"":" ")+Names(not)+" didn’t move there.");
        });
    }
    static string At(string at)=>at switch{"left" or "right"=>"on the "+at+" half","top" or "bottom"=>"on the "+at+" half","middle"=>"in the middle",_ when at.Contains("third")=>"on the "+at,_=>"in the "+at+" corner"};
    static bool Go(WindowFact f,Monitor on,string at,CancellationToken ct,Action guard)
    {
        Check(f.Handle);guard();
        if(IsIconic(f.Handle)){ShowWindowAsync(f.Handle,9);if(!Until(()=>!IsIconic(f.Handle),900,ct))return false;}
        if(at==""){
            bool there=Dominant(Monitors(),Bounds(f.Handle))==on;
            if(!there && !Place(f.Handle,"display "+on.Number,ct).StartsWith("Moved",StringComparison.Ordinal))return false;
            SetForegroundWindow(f.Handle);return true;
        }
        // The visible frame fills the part. The window reaches a few invisible pixels further.
        var want=Arrangement.Area(WorkOf(on.Bounds),at);
        bool Fits(){var now=Frame(f.Handle);return Math.Abs(now.X-want.X)<12 && Math.Abs(now.Y-want.Y)<12;}
        for(int i=0;i<2;i++){
            var outer=Bounds(f.Handle);var frame=IsZoomed(f.Handle)?outer:Frame(f.Handle);
            if(!SetSpot(f.Handle,new(want.X-(frame.X-outer.X),want.Y-(frame.Y-outer.Y),want.Width+outer.Width-frame.Width,want.Height+outer.Height-frame.Height),false,ct,guard))return false;
            var now=Frame(f.Handle);
            if(Fits() && Math.Abs(now.Width-want.Width)<12 && Math.Abs(now.Height-want.Height)<12)break;
        }
        SetForegroundWindow(f.Handle);
        // Some programs can't get that small. The right place still counts.
        return Fits();
    }

    internal static LayoutSpot[] LayoutNow()
    {
        var screens=Monitors();var panels=screens.Select(s=>s.Bounds).ToArray();
        return [..AppWindowList(out _).Where(w=>!w.Fact.Min && w.On!=null && !(FillsScreen(w.Fact.Handle) && !w.Fact.Max)).Take(LayoutStore.Windows)
            .Select(w=>LayoutSpot.Of(w.Fact.Program,w.Fact.Class,w.Fact.App,Bounds(w.Fact.Handle),w.Fact.Max,WorkOf(w.On!.Bounds),w.On.Bounds,panels))];
    }
    internal static string ApplyLayout(LayoutStore.Layout layout,CancellationToken ct,Action guard)
    {
        var screens=Monitors();var panels=screens.Select(s=>s.Bounds).ToArray();
        var windows=AppWindowList(out _).Select(w=>w.Fact).ToList();
        var closed=new List<string>();var not=new List<string>();int put=0,lost=0;nint first=0;
        var plan=new List<(WindowFact Fact,LayoutSpot Spot,Rectangle Panel)>();
        foreach(var spot in layout.Spots){
            var it=windows.FirstOrDefault(f=>f.Program==spot.Program && f.Class==spot.Class);
            if(it==null){closed.Add(spot.App);continue;}
            windows.Remove(it);
            if(spot.On(panels) is {} panel)plan.Add((it,spot,panel));else lost++;
        }
        foreach(var (it,spot,panel) in plan.AsEnumerable().Reverse()){
            ct.ThrowIfCancellationRequested();
            var work=WorkOf(panel);
            bool there=it.Max && spot.Max && Monitors().FirstOrDefault(m=>m.Number==it.Screen)?.Bounds==panel;
            if(!there && !Try(()=>SetSpot(it.Handle,spot.Max?new(work.X+work.Width/8,work.Y+work.Height/8,work.Width*3/4,work.Height*3/4):spot.In(work),spot.Max,ct,guard))){not.Add(it.App);continue;}
            put++;first=it.Handle;SetForegroundWindow(it.Handle);
        }
        return (put==0?$"I couldn’t set up the layout “{layout.Name}”.":$"Your layout “{layout.Name}” is set up.")+
            (closed.Count==0?"":$" {Names(closed)} {(closed.Count==1?"isn’t":"aren’t")} open.")+(not.Count==0?"":$" {Names(not)} didn’t move.")+
            (lost==0?"":lost==1?" One window stayed, because its screen isn’t connected.":$" {lost} windows stayed, because their screen isn’t connected.");
    }
}

public partial class Popup
{
    (Desktop.WasAt[] Windows,nint Front,long Time) arrangedBefore=([],0,0);
    LayoutStore? layouts;
    LayoutStore Layouts=>layouts??=new(Path.Combine(Folder,"window-layouts.bin"),b=>ProtectedData.Protect(b,null,DataProtectionScope.CurrentUser),b=>ProtectedData.Unprotect(b,null,DataProtectionScope.CurrentUser));
    const string LayoutsOff="I can keep a layout with a name, but that is switched off. Turn on “Layouts with a name” in Settings.";

    /// <summary>Runs something that moves windows, and remembers in memory where they were.</summary>
    async Task<string> Rearranging(nint front,CancellationToken ct,Func<Task<string>> run)
    {
        var before=await Task.Run(Desktop.Positions,ct);
        try{return await run();}
        finally{
            // Also after a stop halfway: what has moved until then can go back.
            var moved=await Task.Run(()=>Desktop.Moved(before));
            if(moved.Length>0)arrangedBefore=(moved,front,Environment.TickCount64);
        }
    }
    async Task<string?> ArrangeTurn(string q,IntPtr target,CancellationToken token)
    {
        if(Arrangement.Read(q) is not {} job || Intent.IsDiscussion(q) && job.Kind!=Arrangement.Do.List)return null;
        async Task<string> Go(Func<CancellationToken,string> run,CancellationToken ct){
            await TaskCheckpoint(ct);RequireReadyToDispatch();State(2,"Arranging windows");
            return await Rearranging(target,ct,()=>Task.Run(()=>run(ct),ct));
        }
        switch(job.Kind){
            case Arrangement.Do.Put:
                var plan=await Task.Run(()=>Desktop.PlanArrange(job,target),token).WaitAsync(TimeSpan.FromSeconds(5),token);
                if(plan==null || plan.Reply!=null)return plan?.Reply;
                return await Everyday(q,null,"Arrange these windows?","Continue",ct=>Go(c=>plan.Run!(c,RequireReadyToDispatch),ct),token);
            case Arrangement.Do.Back:
                var last=arrangedBefore;long age=Environment.TickCount64-last.Time;
                bool known=last.Windows.Length>0 && age is >=0 and <3600000;
                // Without "where they were" it can also mean the windows that were minimized since then.
                if(!known)return job.Sure?"I haven’t moved any windows lately, so there is nothing to put back.":null;
                if(!job.Sure && (age>600000 || minimizedTogether is {Windows.Length:>0} && minimizedTogether.Time>last.Time))return null;
                return await Everyday(q,null,"Put the windows back where they were?","Continue",async ct=>{
                    await TaskCheckpoint(ct);RequireReadyToDispatch();State(2,"Arranging windows");
                    string said=await Task.Run(()=>Desktop.PutAllBack(last.Windows,last.Front,ct,RequireReadyToDispatch),ct);
                    arrangedBefore=([],0,0);return said;
                },token);
        }
        // The names of layouts are looked up only while they are switched on. Then "work layout" can be one.
        if(!NewParts.Layouts)return job.Kind==Arrangement.Do.Save?LayoutsOff:null;
        try{
            switch(job.Kind){
                case Arrangement.Do.List:
                    var all=await Task.Run(()=>Layouts.All(),token);
                    return all.Length==0?"No layout is saved yet. Say “save this layout as work”.":"Your layouts: "+string.Join(", ",all.Select(l=>l.Name))+".";
                case Arrangement.Do.Save:
                    if(job.Name=="")return "What should I call it? Say “save this layout as work”.";
                    bool replaces=await Task.Run(()=>Layouts.Find(job.Name)!=null,token);
                    return await Everyday(q,replaces?$"You already have a layout “{job.Name}”. Replace it?":null,$"Save this layout as “{job.Name}”?","Save",async ct=>{
                        await TaskCheckpoint(ct);
                        var now=await Task.Run(Desktop.LayoutNow,ct);
                        if(now.Length==0)return "No window is open that I could keep.";
                        return await Task.Run(()=>Layouts.Keep(new(job.Name,now)),ct)?$"Saved the layout “{job.Name}” with {(now.Length==1?"one window":now.Length+" windows")}. Say “{job.Name} layout” to use it.":$"You have {LayoutStore.Most} layouts. Delete one first.";
                    },token);
                case Arrangement.Do.Delete:
                    if(await Task.Run(()=>Layouts.Find(job.Name),token) is not {} old)return null;
                    return await Everyday(q,$"Delete the layout “{old.Name}”? Your windows stay as they are.","Delete the layout?","Delete",async ct=>{
                        await TaskCheckpoint(ct);
                        return await Task.Run(()=>Layouts.Drop(old.Name),ct)?$"Deleted the layout “{old.Name}”.":"That layout is gone already.";
                    },token);
                default:
                    if(await Task.Run(()=>Layouts.Find(job.Name),token) is not {} layout)return null;
                    return await Everyday(q,null,$"Set up the layout “{layout.Name}”?","Continue",ct=>Go(c=>Desktop.ApplyLayout(layout,c,RequireReadyToDispatch),ct),token);
            }
        }catch(Exception e)when(e is IOException or UnauthorizedAccessException or InvalidDataException or CryptographicException){
            return "I couldn’t read or keep your layouts on this PC, so I changed nothing there.";
        }
    }
}
