using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
namespace DrewOrbit;
public static partial class Desktop{
    internal static string? ScreenTerm(string cmd)=>
        ScreenLookup.Parse(cmd) is {} search ? DisplayPhrase.Key(search.Label) : null;

    internal static bool CurrentSearch(SearchSnapshot snapshot)=>snapshot.IsCurrent(Monitors(),Environment.TickCount64);

    internal static Monitor[] SearchLayout(Monitor[] layout,string? scope){
        if(scope==null)return layout;
        var targets=ScreenLookup.Targets(scope);
        if(targets.Length==0)throw Error("Which display should I search?");
        return targets.Select(name=>SelectMonitor(name,layout,null) ??
            throw Error("Which display should I search?")).Distinct().ToArray();
    }

    internal static async Task<(Rectangle area,string text)> LocateScreen(string label,CancellationToken ct,Monitor[]? fixture=null,Action<Graphics,Rectangle>? draw=null,string? scope=null,Action<SearchSnapshot>? onMatch=null){
        var layout=fixture??Monitors();
        var selected=SearchLayout(layout,scope);
        var results=await Task.WhenAll(selected.Select(m=>Task.Run(async()=>{
            var a=m.Bounds;
            var hit=await DetailReader.ReadDisplay(a.Size,g=>{
                if(draw!=null)draw(g,a);
                else g.CopyFromScreen(a.Location,Point.Empty,a.Size);
            },label,ct).ConfigureAwait(false);
            return(m,hit.x,hit.y,hit.crop,hit.pixels);
        },ct)));
        ct.ThrowIfCancellationRequested();
        if(fixture==null && !layout.SequenceEqual(Monitors()))throw Error("Display layout changed. Ask again.");
        var matches=results.Where(s=>s.x!=-1).ToArray();
        if(matches.Length==0){
            string where=scope==null?"any display":selected.Length==1?$"display {selected[0].Number}":
                "displays "+string.Join(", ",selected.Select(m=>m.Number));
            return (Rectangle.Empty,$"I couldn’t read that label on {where}.");
        }
        if(matches.Any(s=>s.x==-3))return (Rectangle.Empty,"I couldn’t confirm that number at both text sizes. Try zooming in.");
        if(matches.Length>1 || matches[0].x==-2)return (Rectangle.Empty,"More than one match on display "+string.Join(", ",matches.Select(s=>s.m.Number))+".");
        var hit=matches[0];var bounds=hit.m.Bounds;
        // Another monitor may finish much later. Recheck the actual phrase,
        // not a cached frame or a few pixels at its center.
        const string changed="That text changed while I was looking. Please ask again.";
        if(hit.crop.IsEmpty)return (Rectangle.Empty,changed);
        var source=hit.crop.Location;
        source.Offset(bounds.Location);
        using var fresh=new Bitmap(hit.crop.Width,hit.crop.Height,PixelFormat.Format24bppRgb);
        long recapturedAt=Environment.TickCount64;
        using(var g=Graphics.FromImage(fresh)){
            if(draw==null)g.CopyFromScreen(source,Point.Empty,fresh.Size);
            else{
                g.TranslateTransform(-hit.crop.Left,-hit.crop.Top);
                draw(g,bounds);
            }
        }
        var currentPixels=DetailReader.ReadDisplayPatch(fresh,new Rectangle(Point.Empty,fresh.Size));
        ct.ThrowIfCancellationRequested();
        if(!hit.pixels.AsSpan().SequenceEqual(currentPixels))return (Rectangle.Empty,changed);
        onMatch?.Invoke(new SearchSnapshot(layout,recapturedAt));
        int x=bounds.Left+hit.x,y=bounds.Top+hit.y;
        return (new Rectangle(x-4,y-4,8,8),$"I found {label} on display {hit.m.Number}.");
    }
}
public partial class Popup{
    // Dispatcher-owned. A replacement inherits the original opacity, never
    // the zero left by its predecessor. Only the last owner may restore it.
    CancellationTokenSource? displaySearch;
    double displayOpacity;
    async Task<(Rectangle area,string text)> RunDisplaySearch(
        Func<CancellationToken,Task<(Rectangle area,string text)>> search,CancellationToken token,int timeoutMs=8000){
        Dispatcher.VerifyAccess();
        token.ThrowIfCancellationRequested();
        var owner=CancellationTokenSource.CreateLinkedTokenSource(token);
        Task<(Rectangle area,string text)>? work=null;
        var previousSearch=displaySearch;
        if(previousSearch==null)displayOpacity=Opacity;
        displaySearch=owner;
        try{
            previousSearch?.Cancel();
            owner.Token.ThrowIfCancellationRequested();
            Opacity=0;
            work=search(owner.Token);
            // Bound the whole UI wait, even when a native OCR call ignores
            // cancellation. RetireDisplaySearch keeps its resources alive.
            var result=await work.WaitAsync(TimeSpan.FromMilliseconds(timeoutMs),owner.Token);
            owner.Token.ThrowIfCancellationRequested();
            return result;
        }catch(TimeoutException){
            owner.Token.ThrowIfCancellationRequested();
            owner.Cancel();
            return (Rectangle.Empty,"The display search timed out. Please try again.");
        }finally{
            // A decoder may outlive the UI wait. Keep its source until it retires.
            if(work==null)owner.Dispose();
            else _=RetireDisplaySearch(work,owner);
            if(ReferenceEquals(displaySearch,owner)){
                displaySearch=null;
                Opacity=displayOpacity;
            }
        }
    }

    static async Task RetireDisplaySearch(Task work,CancellationTokenSource owner){
        try{await work.ConfigureAwait(false);}
        catch(OperationCanceledException) when(owner.IsCancellationRequested){}
        catch(Exception ex){System.Diagnostics.Trace.WriteLine("Display search ended: "+ex.GetType().Name);}
        finally{owner.Dispose();}
    }

    async Task<string> FindOnDisplays(ScreenLookup lookup,CancellationToken token){
        string term=lookup.Label.Trim();
        if(!DisplayPhrase.Searchable(DisplayPhrase.Key(term)))return "Which words should I find on the display?";
        HideGuide();
        floatingWords?.Hide();
        Desktop.SearchSnapshot? snapshot=null;
        var result=await RunDisplaySearch(async ct=>{
            await Task.Delay(80,ct);
            return await Task.Run(()=>Desktop.LocateScreen(term,ct,scope:lookup.Scope,onMatch:match=>snapshot=match),ct);
        },token);
        token.ThrowIfCancellationRequested();
        if(!result.area.IsEmpty){
            // Dispatcher backlog or a display change can invalidate the worker's crop.
            if(snapshot==null || !Desktop.CurrentSearch(snapshot))
                return "The display changed or the search result expired. Please ask again.";
            HideGuide();
            guideArrow=GuideOverlay.Create(result.area,term);
            if(guideArrow==null)return "I found the text but couldn’t place the guide on screen.";
            guideArrow.Show();
        }
        return result.text;
    }
}

