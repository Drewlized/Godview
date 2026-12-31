using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using Point=System.Drawing.Point;

namespace DrewOrbit;

/// <summary>Reads and presses what is on the taskbar and beside the clock, by the names Windows gives.</summary>
public static partial class Desktop
{
    /// <param name="Program">A program's button. False: a part of Windows, such as Start or the clock.</param>
    internal sealed record BarButton(AutomationElement Element,nint Bar,BarRequest.Button Named,Rectangle Box,bool Program);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="FindWindowExW")] static extern nint NextWindow(nint parent,nint after,string type,string? name);

    static nint[] Bars()
    {
        var found=new List<nint>();
        foreach(string type in new[]{"Shell_TrayWnd","Shell_SecondaryTrayWnd"})
            for(nint h=0;(h=NextWindow(0,h,type,null))!=0;)if(IconHost(h))found.Add(h);
        return [..found];
    }
    // The small window with the icons that don't fit beside the clock, in Windows 11 and in Windows 10.
    static nint HiddenIcons()=>new[]{"TopLevelWindowForOverflowXamlIsland","NotifyIconOverflowWindow"}
        .Select(type=>NextWindow(0,0,type,null)).FirstOrDefault(h=>h!=0 && IsWindowVisible(h) && (DwmGetWindowAttribute(h,14,out int cloaked,4)!=0 || cloaked==0));

    internal static bool HiddenOpen(){return HiddenIcons()!=0;}

    static List<BarButton> BarButtons(nint bar,bool allTray=false)
    {
        var found=new List<BarButton>();
        var corner=!allTray && NextWindow(bar,0,"TrayNotifyWnd",null) is var part && part!=0 && GetWindowRect(part,out var r)?Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom):Rectangle.Empty;
        foreach(var e in Controls(AutomationElement.FromHandle(bar),ControlType.Button,ControlType.SplitButton,ControlType.ListItem,ControlType.MenuItem))
            try{
                var c=e.Current;var b=c.BoundingRectangle;
                if(c.IsOffscreen || !c.IsEnabled || b.IsEmpty || b.Width<3 || b.Height<3)continue;
                var box=Rectangle.Round(new RectangleF((float)b.X,(float)b.Y,(float)b.Width,(float)b.Height));
                string id=c.AutomationId??"",type=c.ClassName??"";
                bool tray=allTray || type.StartsWith("SystemTray.",StringComparison.Ordinal) || id is "NotifyItemIcon" or "SystemTrayIcon" || corner.Contains(new Point(box.X+box.Width/2,box.Y+box.Height/2));
                var name=new BarRequest.Button(c.Name??"",id,tray);
                found.Add(new(e,bar,name,box,!tray && !(id is "StartButton" or "SearchButton" or "TaskViewButton" or "WidgetsButton") && !BarRequest.OfWindows(name)));
            }catch(ElementNotAvailableException){}
        return found;
    }
    /// <summary>Everything in that place now. The same program on the bar of another screen counts once, the main bar first.</summary>
    internal static List<BarButton> ReadBars(BarRequest.At place)
    {
        var all=new List<BarButton>();
        foreach(nint bar in Bars()){
            var here=BarButtons(bar).Where(b=>b.Named.Tray==(place==BarRequest.At.Tray)).ToList();
            var known=all.Select(b=>b.Named.Short).ToHashSet(StringComparer.OrdinalIgnoreCase);
            all.AddRange(here.Where(b=>!known.Contains(b.Named.Short)));
        }
        if(place==BarRequest.At.Tray && HiddenIcons() is var more && more!=0)all.AddRange(BarButtons(more,true));
        return all;
    }
    static BarButton? Arrow()=>Bars().SelectMany(b=>BarButtons(b)).FirstOrDefault(b=>BarRequest.OpensHidden(b.Named));
    /// <summary>Opens or closes the hidden icons. True when they are now as wanted.</summary>
    internal static bool ShowHidden(bool show,CancellationToken token,Action ready)
    {
        if((HiddenIcons()!=0)==show)return true;
        if(Arrow() is not {} arrow)return false;
        ready();
        Press(arrow,token,ready);
        return Until(()=>(HiddenIcons()!=0)==show && (!show || BarButtons(HiddenIcons(),true).Count>0),1500,token);
    }
    static bool Same(BarButton b)
    {
        try{var c=b.Element.Current;return c.IsEnabled && BarRequest.Still(b.Named,c.Name??"");}
        catch(ElementNotAvailableException){return false;}
    }
    static void Press(BarButton b,CancellationToken token,Action ready)
    {
        // A program beside the clock listens to the mouse. Everything else takes the press itself, without borrowing it.
        bool program=b.Named.Tray && !BarRequest.OfWindows(b.Named);
        if(!program && b.Element.TryGetCurrentPattern(InvokePattern.Pattern,out var p)){
            ready();token.ThrowIfCancellationRequested();((InvokePattern)p).Invoke();
        }
        else MousePress(b,1,false,token,ready);
    }
    static void MousePress(BarButton b,int count,bool right,CancellationToken token,Action ready)
    {
        ready();
        // The press itself brings the bar forward. Doing it before keeps that apart from another window that comes in between.
        // A bar that hides by itself comes out this way, too.
        if(GetForegroundWindow()!=b.Bar){SetForegroundWindow(b.Bar);Until(()=>GetForegroundWindow()==b.Bar,300,token);}
        Point At(){var r=b.Element.Current.BoundingRectangle;return new((int)(r.X+r.Width/2),(int)(r.Y+r.Height/2));}
        Until(()=>TopAt(At())==b.Bar,600,token);
        var at=At();
        void Check(){
            if(!Settled(()=>Same(b) && At()==at && TopAt(at)==b.Bar,token))throw Error("That icon moved or something covers it, so I stopped.");
        }
        Check();
        AnnounceIndependent(at,token);
        MouseGesture.Click(new WindowsMouse(ready),at,count,right,Check,token);
    }
    static HashSet<nint> OpenNow(){var all=new HashSet<nint>();EnumWindows((h,_)=>{if(Candidate(h))all.Add(h);return true;},IntPtr.Zero);return all;}

    /// <summary>Presses once and says only what was seen afterwards.</summary>
    internal static string PressInBar(BarRequest.Do act,BarButton b,nint target,CancellationToken token,Action ready)
    {
        string name=b.Named.Short;
        if(b.Named.Tray && b.Bar!=HiddenIcons() && !Bars().Contains(b.Bar)){
            // The hidden icons close by themselves, for example while a question is open.
            if(!ShowHidden(true,token,ready))throw Error($"The hidden icons closed, so I didn’t press “{name}”.");
            var again=ReadBars(BarRequest.At.Tray).Where(o=>BarRequest.Still(b.Named,o.Named.Name)).ToArray();
            if(again.Length!=1)throw Error($"“{name}” isn’t there any more, so I pressed nothing.");
            b=again[0];
        }
        if(!Same(b))throw Error($"“{name}” isn’t there any more, so I pressed nothing.");
        var before=OpenNow();nint front=GetForegroundWindow();
        bool wasMinimized=target!=0 && IsIconic(target);
        if(act==BarRequest.Do.Click)Press(b,token,ready);
        else MousePress(b,act==BarRequest.Do.Double?2:1,act==BarRequest.Do.Right,token,ready);
        string did=act switch{BarRequest.Do.Right=>$"I right-clicked “{name}”",BarRequest.Do.Double=>$"I double-clicked “{name}”",_=>$"I pressed “{name}”"};
        string said="";
        bool Seen(){
            if(!wasMinimized && target!=0 && IsIconic(target)){said=", and the window that was in front went down to the taskbar.";return true;}
            if(OpenNow().Any(h=>!before.Contains(h))){said=act==BarRequest.Do.Right?", and its menu should be open now.":", and something opened.";return true;}
            var now=GetForegroundWindow();
            if(now!=front && now!=target && Candidate(now)){said=", and another window is in front now.";return true;}
            return false;
        }
        return did+(Until(Seen,2000,token)?said:", but I didn’t see anything open.");
    }
    /// <summary>The bar as it is on the screen, and where these buttons are in it. Null when something covers it.</summary>
    internal static (string Picture,List<Rectangle> Boxes)? BarPicture(nint bar,IReadOnlyList<BarButton> buttons)
    {
        if(buttons.Count==0 || !GetWindowRect(bar,out var r))return null;
        var area=Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom);
        if(area.Width is <8 or >12000 || area.Height is <8 or >4000)return null;
        using var own=OwnOverlay.LeaveOut();
        if(buttons.Any(b=>!area.Contains(b.Box) || TopAt(new(b.Box.X+b.Box.Width/2,b.Box.Y+b.Box.Height/2))!=bar))return null;
        using var picture=new Bitmap(area.Width,area.Height,PixelFormat.Format24bppRgb);
        using(var g=Graphics.FromImage(picture))g.CopyFromScreen(area.Location,Point.Empty,area.Size);
        using var stream=new MemoryStream();picture.Save(stream,ImageFormat.Png);
        return (Convert.ToBase64String(stream.GetBuffer(),0,checked((int)stream.Length)),buttons.Select(b=>{var x=b.Box;x.Offset(-area.X,-area.Y);return x;}).ToList());
    }
}

public partial class Popup
{
    /// <summary>"Right-click Discord in the tray". Null when the words name no such place, or another route should open the program.</summary>
    async Task<string?> BarTurn(string q,IntPtr target,CancellationToken token)
    {
        if(BarRequest.Read(q) is not {} asked || asked.Act==BarRequest.Do.Window || Intent.IsDiscussion(q))return null;
        bool tray=asked.Place==BarRequest.At.Tray;string where=tray?"tray":"taskbar";
        Task<List<Desktop.BarButton>> Read()=>Task.Run(()=>Desktop.ReadBars(asked.Place),token).WaitAsync(TimeSpan.FromSeconds(5),token);
        State(2,"Looking");
        if(asked.Act==BarRequest.Do.List){
            var there=await Read();
            string said=BarRequest.Listing(there.Where(b=>tray || b.Program).Select(b=>b.Named).Where(n=>!BarRequest.OpensHidden(n)),where);
            return said+(tray && there.Any(b=>BarRequest.OpensHidden(b.Named))?" More may be hidden. Say “show hidden icons” to see them.":"");
        }
        if(asked.Act==BarRequest.Do.Show)
            return await Everyday(q,null,"Show the hidden icons?","Show",async ct=>{
                await TaskCheckpoint(ct);RequireReadyToDispatch();
                return await Task.Run(()=>Desktop.ShowHidden(true,ct,RequireReadyToDispatch),ct)?"The hidden icons are open.":"I don’t see any hidden icons here.";
            },token);
        var all=await Read();
        int[] Hits()=>asked.Order==0?BarRequest.Pick(asked.What,all.Select(b=>b.Named).ToArray()):[];
        var hits=Hits();
        // With automatic actions off, nothing is opened to look inside. What is hidden may be there all the same.
        bool opened=false;
        if(tray && asked.Order==0 && hits.Length==0 && Navigate.IsChecked==true && all.Any(b=>BarRequest.OpensHidden(b.Named))){
            await TaskCheckpoint(token);
            bool shut=!await Task.Run(Desktop.HiddenOpen,token);
            if(await Task.Run(()=>Desktop.ShowHidden(true,token,RequireReadyToDispatch),token)){opened=shut;all=await Read();hits=Hits();}
        }
        async Task<string> Nothing(string said){
            // What was opened only to look inside is closed again.
            if(opened)await Task.Run(()=>Desktop.ShowHidden(false,token,RequireReadyToDispatch),token);
            return said;
        }
        if(asked.Order!=0){
            // The icons are counted as they are seen. Start and Search aren't programs, and neither is the arrow.
            var row=all.Where(b=>tray?!BarRequest.OpensHidden(b.Named):b.Program).ToList();
            int at=BarRequest.Ordered(asked.Order,row.Select(b=>b.Named).ToArray());
            if(at<0)return $"I only see {row.Count} icon{(row.Count==1?"":"s")} in the {where}.";
            hits=[all.IndexOf(row[at])];
        }
        if(hits.Length>1)
            return await Nothing($"I see more than one in the {where}: "+string.Join(", ",hits.Select(i=>all[i].Named.Short).Distinct().Take(5))+". Say the whole name of the one you mean.");
        if(hits.Length==0){
            // "Open Excel from the taskbar" only wants Excel. The routes that open programs know what to do.
            if(asked.Opens && !tray)return null;
            if(await LookAlike(asked,all,token) is {} like){
                string guess=BarRequest.NeedsYes(like.Named,Desktop.LastingEffect)?BarRequest.Whole(like.Named):like.Named.Short;
                Notice(target);
                return await Everyday(q,$"Do you mean {guess} in the {where}?",$"Press {guess} in the {where}?","Press",ct=>Act(like,ct),token);
            }
            return await Nothing($"I don’t see “{asked.What}” in the {where}, so I pressed nothing.");
        }
        var one=all[hits[0]];string name=one.Named.Short;
        // "Open Spotify" when it is in front already must not send it away.
        if(asked.Opens && asked.Act==BarRequest.Do.Click && one.Program && Desktop.BelongsTo(target,name))return $"{name} is in front already.";
        // Such as "Safely Remove Hardware", or a program that waits with "Restart now". A right-click only opens a menu.
        // Windows and many programs say that behind their own name: "Updater - Restart now". Then all of it is in the question.
        bool lasting=asked.Act!=BarRequest.Do.Right && BarRequest.NeedsYes(one.Named,Desktop.LastingEffect);
        if(lasting)name=BarRequest.Whole(one.Named);
        string does=asked.Act switch{BarRequest.Do.Right=>"Right-click",BarRequest.Do.Double=>"Double-click",_=>"Press"};
        return await Everyday(q,lasting?$"{does} {name} in the {where}?":null,$"{does} {name} in the {where}?",does,ct=>Act(one,ct),token);

        async Task<string> Act(Desktop.BarButton b,CancellationToken ct){
            await TaskCheckpoint(ct);RequireReadyToDispatch();State(2,"Acting");
            return await Task.Run(()=>Desktop.PressInBar(asked.Act,b,target,ct,RequireReadyToDispatch),ct);
        }
    }
    // By its look, only here on this PC. The program's own name is said in the question.
    async Task<Desktop.BarButton?> LookAlike(BarRequest asked,List<Desktop.BarButton> all,CancellationToken token)
    {
        if(!brain.Ready || asked.What.Length<3)return null;
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(token);limit.CancelAfter(TimeSpan.FromSeconds(12));
        try{
            // The hidden icons first: when they are open, the others had no such name either, and more programs are in there.
            foreach(var bar in all.Where(b=>b.Named.Short!="" && (b.Program || b.Named.Tray && !BarRequest.OfWindows(b.Named))).GroupBy(b=>b.Bar).Reverse()){
                var buttons=bar.ToList();
                if(await Task.Run(()=>Desktop.BarPicture(bar.Key,buttons),limit.Token) is not {} seen)continue;
                if(await SmallIcon.Among(brain,seen.Picture,seen.Boxes,asked.What,limit.Token) is >=0 and var number)return buttons[number];
            }
        }catch(Exception)when(!token.IsCancellationRequested){}
        return null;
    }
}
