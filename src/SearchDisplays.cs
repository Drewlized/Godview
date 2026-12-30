using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
namespace DrewOrbit;
public static partial class Desktop{
    internal static string? ScreenTerm(string cmd){
        var m=Regex.Match(cmd,@"^(?:find|locate|show me|look for|where is|where s|point to|highlight) (?:the (?:words?|text|title) )?(.+?) (?:anywhere )?(?:on|across|in) (?:all |all of )?(?:my |the )?(?:three |3 )?(?:screens?|monitors?|displays?|desktop)$");
        return m.Success && m.Groups[1].Value.Length>=2?VideoGoal.Clean(m.Groups[1].Value):null;
    }
    static byte[] ReadDisplayPatch(Bitmap image,Rectangle crop){
        var bits=image.LockBits(crop,ImageLockMode.ReadOnly,PixelFormat.Format24bppRgb);
        try{return DisplayPatch.Rows(bits.Scan0,bits.Stride,crop.Size);}
        finally{image.UnlockBits(bits);}
    }

    internal static async Task<(Rectangle area,string text)> LocateScreen(string label,CancellationToken ct,Monitor[]? fixture=null,Action<Graphics,Rectangle>? draw=null){
        var layout=fixture??Monitors();
        var results=await Task.WhenAll(layout.Select(m=>Task.Run(async()=>{
            ct.ThrowIfCancellationRequested();
            var a=m.Bounds;using var b=new Bitmap(a.Width,a.Height,PixelFormat.Format24bppRgb);
            using(var g=Graphics.FromImage(b)){if(draw!=null)draw(g,a);else g.CopyFromScreen(a.Location,Point.Empty,a.Size);}
            var match=await DetailReader.Read(b,label,ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            var crop=DisplayPatch.Crop(match.MatchBounds,b.Size,new Point(match.X,match.Y));
            var pixels=crop.IsEmpty?Array.Empty<byte>():ReadDisplayPatch(b,crop);
            return(m,x:match.X,y:match.Y,crop,pixels);
        },ct)));
        ct.ThrowIfCancellationRequested();
        if(fixture==null && !layout.SequenceEqual(Monitors()))throw Error("Display layout changed. Ask again.");
        var matches=results.Where(s=>s.x!=-1).ToArray();
        if(matches.Length==0)return (Rectangle.Empty,"I couldn’t read that label on any display.");
        if(matches.Length>1 || matches[0].x==-2)return (Rectangle.Empty,"More than one match on display "+string.Join(", ",matches.Select(s=>s.m.Number))+".");
        var hit=matches[0];var bounds=hit.m.Bounds;
        // Another monitor may finish much later. Recheck the actual phrase,
        // not a cached frame or a few pixels at its center.
        const string changed="That text changed while I was looking. Please ask again.";
        if(hit.crop.IsEmpty)return (Rectangle.Empty,changed);
        var source=hit.crop.Location;
        source.Offset(bounds.Location);
        using var fresh=new Bitmap(hit.crop.Width,hit.crop.Height,PixelFormat.Format24bppRgb);
        using(var g=Graphics.FromImage(fresh)){
            if(draw==null)g.CopyFromScreen(source,Point.Empty,fresh.Size);
            else{
                g.TranslateTransform(-hit.crop.Left,-hit.crop.Top);
                draw(g,bounds);
            }
        }
        var currentPixels=ReadDisplayPatch(fresh,new Rectangle(Point.Empty,fresh.Size));
        ct.ThrowIfCancellationRequested();
        if(!hit.pixels.AsSpan().SequenceEqual(currentPixels))return (Rectangle.Empty,changed);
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

    async Task<string> FindOnDisplays(string term,CancellationToken token){
        HideGuide();
        floatingWords?.Hide();
        var result=await RunDisplaySearch(async ct=>{
            await Task.Delay(80,ct);
            return await Task.Run(()=>Desktop.LocateScreen(term,ct),ct);
        },token);
        token.ThrowIfCancellationRequested();
        if(!result.area.IsEmpty){HideGuide();guideArrow=GuideOverlay.Create(result.area,term);guideArrow?.Show();}
        return result.text;
    }
}

