using System;
using System.Linq;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
namespace DrewOrbit;
public static partial class Desktop{
    [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
    [DllImport("user32.dll")]static extern bool IsZoomed(IntPtr h);
    internal static string RemoveDisplay(string cmd){
        // Only remove an explicit destination suffix understood by the monitor resolver.
        var suffix=Regex.Match(cmd,@"(?i)\s+(?:on|to|over\s+(?:on|to)|in)\s+"+DisplayName+@"[.!?]?\s*$");
        return suffix.Success && RequestedMonitor(suffix.Value)!=null ? cmd[..suffix.Index].Trim() : cmd.Trim();
    }
    // Every way to name one display that RequestedMonitor understands. An action and a click share it.
    const string DisplayName=@"(?:(?:my|the)\s+)?(?:(?:left(?:most)?|right(?:most)?|middle|center|centre|main|primary|secondary|other|first|second|third|fourth|top|upper|lower|bottom|laptop|(?:portrait|vertical)(?:[ -]+(?:4\s*k|four\s+k))?)(?:[ -]hand)?\s+(?:screen|monitor|display)"+
        @"|(?:display|screen|monitor)\s+(?:(?:number\s+|\#\s*)?(?:one|two|three|four|five|six|seven|eight|[1-9]\d?)|(?:over\s+)?on\s+(?:the\s+|my\s+)?(?:left|right|middle|center|centre))"+
        @"|laptop)";
    // "Scroll down on display 2" names a window and an action. The window comes from the whole request.
    // This leaves the action, so a "right" in the display's name is never read as a direction.
    // "To display 2" moves something there, so it stays.
    internal static string WithoutDisplay(string text){
        var words=Regex.Replace(text.Trim(),@"(?i)[\s,]+(?:please|for me)[.!?]*$","");
        var lead=Regex.Match(words,@"(?i)^on\s+"+DisplayName+@"\s*,?\s+(?=\S)");
        if(lead.Success && RequestedMonitor(lead.Value)!=null)return words[lead.Length..];
        var action=RemoveDisplay(words);
        return action.Length==words.Length || Regex.IsMatch(words[action.Length..],@"(?i)^\s+(?:over\s+)?to\b")?text:action;
    }
    internal static bool NamesDisplay(string text)=>RequestedMonitor(text)!=null;
    // One scroll or tab switch, heard once with "display two" and once with "display three".
    internal static bool DisplayConflict(string first,string final){
        if(DisplayKey(first) is not {} a || DisplayKey(final) is not {} b || a==b)return false;
        if(ScrollRequest(first) is {} scroll)return scroll==ScrollRequest(final);
        try{return RelativeTab(first) is var tab && tab!=0 && tab==RelativeTab(final);}
        catch(InvalidOperationException){return false;} // "Left or right?" is asked when the request runs.
    }
    static string? DisplayKey(string text)=>RequestedMonitor(text) switch{
        "one" or "first"=>"1","two" or "second"=>"2","three" or "third"=>"3","four" or "fourth"=>"4","five"=>"5","six"=>"6","seven"=>"7","eight"=>"8",
        "main"=>"primary","center" or "centre"=>"middle","vertical"=>"portrait","leftmost"=>"left","rightmost"=>"right","upper"=>"top","lower"=>"bottom",var name=>name};
    internal static string? DisplayMove(string cmd){
        if(Intent.IsDiscussion(cmd))return null;
        cmd=Words(Actions.CommandText(cmd));
        cmd=Regex.Replace(cmd,@"^(move|bring|put|send|shift|drag) (?:this|that|it|the window|this window|that window|the browser|this app|the app|this browser|this browser window)(?: over)? (?:to|onto|on) (?:the |my )?(left|right|main|primary|middle|center|vertical|portrait|laptop)(?: one| side| monitor| screen| display)?(?: please| for me)?$","move it to the $2 display");
        var shortForm=RemoveDisplay(cmd);
        if(shortForm!=cmd && Regex.IsMatch(shortForm,@"^(?:move|bring|put|send) (?:it|this|that|the window|this window|that window|the browser|this app|the app)$"))return cmd;
        return null;
    }
    internal static string Place(IntPtr h,string q,CancellationToken ct){
        ct.ThrowIfCancellationRequested();
        if(!Viewable(h) || !Candidate(h))return "I could not verify a visible window to move.";
        var proc=ProcessName(Check(h));
        var screens=Monitors();var b=Bounds(h);
        var selected=SelectMonitor(q,screens,Dominant(screens,b));
        if(selected==null)return "Which display should I use?";
        if(Dominant(screens,b)==selected){
            return PlacementStillMatches(screens,Monitors(),b,selected)?"Already on display "+selected.Number+".":"The display layout changed. I couldn’t verify placement.";
        }
        var work=System.Windows.Forms.Screen.FromRectangle(selected.Bounds).WorkingArea;
        bool zoom=IsZoomed(h);
        ct.ThrowIfCancellationRequested();
        // From the restore onward, every exit must ask for maximized again. A slow
        // app handles both requests in order, even after this method gave up.
        try{
        if(zoom){
            ShowWindowAsync(h,9);
            if(!SpinWait.SpinUntil(()=>!IsZoomed(h),650))return "Windows did not restore that window.";
            Thread.Sleep(100);b=Bounds(h);
        }
        var sourceWork=System.Windows.Forms.Screen.FromRectangle(b).WorkingArea;
        var fitted=FitOnDisplay(b,sourceWork,work);
        if(fitted.IsEmpty)return "The display has no usable work area.";
        ct.ThrowIfCancellationRequested();
        if(!screens.SequenceEqual(Monitors()))return "The display layout changed. Please choose the display again.";
        if(System.Windows.Forms.Screen.FromRectangle(selected.Bounds).WorkingArea!=work)return "The display work area changed. Please choose the display again.";
        if(ProcessName(Check(h))!=proc || !SetWindowPos(h,0,fitted.X,fitted.Y,fitted.Width,fitted.Height,0x14))return "Windows didn’t move that window.";
        KeepInWorkArea(work,()=>Bounds(h),r=>SetWindowPos(h,0,r.X,r.Y,r.Width,r.Height,0x14),()=>{
            ct.WaitHandle.WaitOne(50);ct.ThrowIfCancellationRequested();
        },now=>!InputHeld() && Dominant(screens,now)==selected);
        }finally{if(zoom)ShowWindowAsync(h,3);}
        if(zoom && !SpinWait.SpinUntil(()=>IsZoomed(h),700))return "Windows did not restore maximized view.";
        ct.ThrowIfCancellationRequested();Thread.Sleep(120);
        bool moved=SpinWait.SpinUntil(()=>PlacementStillMatches(screens,Monitors(),Bounds(h),selected),650);
        if(!screens.SequenceEqual(Monitors()))return "The display layout changed. I couldn’t verify the new position.";
        return moved?"Moved to display "+selected.Number+".":"I couldn’t verify the new position.";
    }
    internal static string LaunchDisplay(string q)=>RequestedMonitor(q)==null?"primary display":q;
    internal static bool PlacementStillMatches(Monitor[] original,Monitor[] current,Rectangle bounds,Monitor? expected)=>
        expected!=null && original.SequenceEqual(current) && Dominant(current,bounds)==expected;
    internal static bool BrowserShows(nint h,string expected){
        if(h==0 || !Browser(h) || IsIconic(h))return false;
        try{return LaunchHost(expected,Val(WebPage(h)));}
        catch(InvalidOperationException){return false;}
        catch(System.Windows.Automation.ElementNotAvailableException){return false;}
        catch(COMException){return false;}
    }
    internal static nint[] BrowserFrames()=>Windows().Where(Browser).ToArray();
    internal static async Task<string> PositionLaunch(string name,string q,CancellationToken token,Action? checkpoint=null,nint[]? previousFrames=null,Action<string>? trace=null){
        token.ThrowIfCancellationRequested();
        q=LaunchDisplay(q);
        bool website=Intent.Sites.TryGetValue(name,out var expected);
        var site=website?new SiteLaunch(trace):null;
        if(!website && !Apps.Has(name) && !Intent.DirectApp(name) && name is not ("Downloads" or "Documents" or "Paint" or "Google Chrome" or "Settings" or "Notepad" or "Calculator" or "File Explorer" or "Microsoft Edge"))return " I could not verify that window.";
        try{
            var origin=Measure();var layout=Monitors();
            for(int n=0;n<32;n++){
                await Task.Delay(160,token).ConfigureAwait(false);
                IntPtr h=Target(0);
                bool newBackground=false;
                if(website && previousFrames!=null && n%3==2 && !BrowserShows(h,expected!)){
                    var added=BrowserFrames().Except(previousFrames).Where(w=>BrowserShows(w,expected!)).Take(2).ToArray();
                    if(added.Length==1){h=added[0];newBackground=true;}
                }
                if(h==0 || !Viewable(h))continue;
                uint pid;string proc;
                try{pid=Check(h);proc=ProcessName(pid);}
                catch(InvalidOperationException){continue;}
                catch(ArgumentException){continue;}
                var match=name switch{
                    "Microsoft Edge"=>proc=="msedge","Paint"=>proc=="mspaint","Notepad"=>proc=="notepad","Google Chrome"=>proc=="chrome",
                    "Settings" or "Sound settings" or "Display settings" or "Bluetooth settings" or "Network settings" or "Volume mixer" or "Power settings" or "Mouse settings" or "Camera settings"=>IsSettings(proc,Name(h)),"Calculator"=>proc is "calculatorapp" or "calculator",
                    "File Explorer"=>proc=="explorer" && AutomationClass(h)=="CabinetWClass",
                    "Downloads" or "Documents" or "Videos" or "Music" or "Pictures" or "Desktop"=>proc=="explorer" && AutomationClass(h)=="CabinetWClass" && Name(h).StartsWith(name,StringComparison.OrdinalIgnoreCase),
                    _=>website?Browser(h):Apps.MatchesProcess(name,(int)pid)
                };
                if(!match)continue;
                if(website){
                    site!.BrowserSeen();
                    try{if(!site.Matches(expected!,Val(WebPage(h))))continue;}
                    catch(InvalidOperationException){continue;}
                    catch(System.Windows.Automation.ElementNotAvailableException){continue;}
                }
                if(!newBackground && Target(0)!=h){site?.LostFocus();continue;}
                var activeDisplay=Dominant(layout,Bounds(h));
                if(activeDisplay==SelectMonitor(q,layout,activeDisplay)){
                    await Task.Delay(180,token).ConfigureAwait(false);
                    if(!Viewable(h) || (website && !BrowserShows(h,expected!)))continue;
                    var currentLayout=Monitors();
                    if(!layout.SequenceEqual(currentLayout))return " The display layout changed. I couldn’t verify placement.";
                    if(!PlacementStillMatches(layout,currentLayout,Bounds(h),activeDisplay))continue;
                    if(website && !newBackground && Target(0)!=h){site!.LostFocus();continue;}
                    token.ThrowIfCancellationRequested();
                    trace?.Invoke("launch placement verified");
                    return " Verified on "+DisplayLabel(h)+".";
                }
                origin.RequireInput(Measure(),false);
                if(!layout.SequenceEqual(Monitors()))return " The display layout changed. I left the window in place.";
                if(!newBackground && Target(0)!=h){site?.LostFocus();continue;}
                if(website && !BrowserShows(h,expected!))continue;
                origin.RequireInput(Measure(),false);
                checkpoint?.Invoke();
                return " "+Place(h,q,token);
            }
            token.ThrowIfCancellationRequested();
            return site?.Timeout() ?? " I could not verify a matching window to move.";
        }catch(OperationCanceledException){throw;}
        // The launch was already requested. Say so when placement yields.
        catch(InputTakeoverException e){throw new InputTakeoverException("I asked Windows to open "+name+", but stopped before placing its window. "+e.Message,e.Cause);}
        catch(InvalidOperationException e){return " Placement stopped. "+e.Message;}
        catch(Exception){return " I could not verify placement. Check the window before retrying.";}
    }
}











