using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

public static partial class Desktop
{
    internal static bool CursorAt(out Point p)=>GetCursorPos(out p);
    internal static int ScreenAt(Point p)=>Monitors().FirstOrDefault(m=>m.Bounds.Contains(p))?.Number??0;
    /// <summary>"the top left of display 2"</summary>
    internal static string SpotName(Point p)
    {
        if(Monitors().FirstOrDefault(m=>m.Bounds.Contains(p)) is not {} m)return "that spot";
        double x=(p.X-m.Bounds.X)/(double)m.Bounds.Width,y=(p.Y-m.Bounds.Y)/(double)m.Bounds.Height;
        string across=x<.34?"left":x>.66?"right":"",down=y<.34?"top":y>.66?"bottom":"";
        return "the "+(across+down==""?"middle":down==""?across+" side":across==""?down:down+" "+across)+" of display "+m.Number;
    }
    internal static bool Wallpaper(nint h)=>h!=0 && AutomationClass(h) is "Progman" or "WorkerW" && IconHost(h);
    /// <summary>A file or folder on the desktop or in a File Explorer window.</summary>
    internal static bool OnFile(Point p,nint window)=>(Wallpaper(window) || window!=0 && AutomationClass(window)=="CabinetWClass") && ItemAt(p,window)!=null;
    /// <summary>The name of the file, folder or tree entry at this spot. Null when it is empty there.</summary>
    internal static (string Name,bool Tree)? ItemAt(Point p,nint window)
    {
        try{
            if(TopAt(p)!=window)return null;
            var walker=TreeWalker.ControlViewWalker;
            var e=AutomationElement.FromPoint(new System.Windows.Point(p.X,p.Y));
            for(int i=0;e!=null && i<5;i++){
                var type=e.Current.ControlType;
                if(type==ControlType.ListItem || type==ControlType.DataItem || type==ControlType.TreeItem)return (e.Current.Name,type==ControlType.TreeItem);
                if(type==ControlType.List || type==ControlType.DataGrid || type==ControlType.Tree || type==ControlType.Window)return null;
                e=walker.GetParent(e);
            }
        }catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or System.Runtime.InteropServices.COMException or ArgumentException){}
        return null;
    }
}
public partial class Popup
{
    readonly PointTrail trail=new();
    // When each of the last sentences was said. The sound itself is not kept.
    readonly List<(int Id,long Start,long End,(int From,int To)[] Voiced,WordTime[]? Words)> phrases=[];
    /// <summary>For the listening code: when the first sample was taken, in TickCount64 milliseconds. Not known yet when 0.</summary>
    partial void HeardFrom(float[] samples,ref long start);
    /// <summary>For the listening code: the words of its best reader with their times. Null means they are worked out from the sound.</summary>
    partial void HeardWords(float[] samples,ref WordTime[]? words);

    async Task FollowMouse(CancellationToken token)
    {
        trail.Clear();phrases.Clear();
        try{
            await Task.Run(async ()=>{
                Point last=default;long still=Now;
                while(!token.IsCancellationRequested){
                    long now=Now;
                    if(Desktop.CursorAt(out var p)){
                        if(p!=last){last=p;still=now;}
                        trail.Add(now,p,()=>{try{return Desktop.PointNow();}catch(Exception e)when(e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception){return null;}});
                    }
                    // A resting mouse needs few looks.
                    await Task.Delay(now-still>3000?70:30,token).ConfigureAwait(false);
                }
            },token);
        }catch(OperationCanceledException){}
        finally{trail.Clear();}
    }
    partial void NotePhrase(int id,float[] samples)
    {
        long end=Now,start=0;WordTime[]? words=null;
        HeardFrom(samples,ref start);HeardWords(samples,ref words);
        if(words is {Length:>0})start=words[0].From;else if(start<=0)start=end-samples.Length/16;
        phrases.RemoveAll(p=>p.Id<=id-8);
        phrases.Add((id,start,end,words==null?PointedWords.Voiced(samples):[],words));
    }

    /// <summary>"Move this over there" with two places the mouse rested at while it was said.</summary>
    async Task<Conversation.Follow?> PointTurn(string q,nint target,int turn,CancellationToken token)
    {
        if(Pointed(q,turn) is not var (move,places,start))return null;
        return await Task.Run(()=>PointedAt(q,move,places,start,LookAround(target),token),token).WaitAsync(TimeSpan.FromSeconds(6),token);
    }
    // The mouse rested on one thing at "this" and somewhere else at "there".
    bool TwoPlaces(string q,int turn)=>Pointed(q,turn) is {Move.This:not "",Places:{This:not null,There:not null}};
    (PointedWords.Move Move,PointedWords.Places Places,long Start)? Pointed(string q,int turn)
    {
        if(PointedWords.Read(q) is not {} move || !phrases.Any(p=>p.Id==turn))return null;
        var phrase=phrases.Last(p=>p.Id==turn);
        // The name in front of a request takes time too, so the words are spread as they were said.
        string whole=lastLive.Contains(q.TrimEnd('.','!','?'),StringComparison.OrdinalIgnoreCase)?lastLive:q;
        var times=phrase.Words??PointedWords.Guess(whole,phrase.Voiced,phrase.Start);
        if(PointedWords.Find(times,move) is not {} said)return null;
        return (move,PointedWords.Match(trail.Since(phrase.Start-1500),said.This,said.There,phrase.Start,Now),phrase.Start);
    }
    async Task<Conversation.Follow?> PointedAt(string q,PointedWords.Move move,PointedWords.Places places,long start,Conversation.Pc pc,CancellationToken token)
    {
        Conversation.Follow Say(string reply)=>new(q,Reply:reply);
        if(places.There is not {} there){
            // Only one place, so "there" may be the screen of the last request.
            if(move.This=="" || conversation.Resolve(q,pc,true) is {} earlier && (earlier.Windows!=null))return null;
            return Say("I saw only one place. Rest the mouse on it while you say “"+move.This+"”, and on the new place while you say “"+move.There+"”.");
        }
        bool sure=places.Sure;Desktop.WindowFact? window;
        if(move.This==""){
            bool came=there.From>=start-1200; // The mouse went there for this sentence.
            if(!came && conversation.Resolve(q,pc,true) is {Windows:not null})return null;
            window=move.App=="it"?conversation.Current(pc):pc.App(move.App) is {} name?pc.Find(name):null;
            if(window==null)return null;
            sure&=came || window.Screen!=Desktop.ScreenAt(there.Spot);
        }
        else{
            if(places.This?.Under is not {} first)return Say("I don’t see a window where you pointed first.");
            // Without the file jobs, a file under the mouse must not move its whole window instead.
            if(!move.Copy && (move.Object=="file" || move.Object!="window" && Desktop.OnFile(places.This!.Spot,first.Window)))
                return Say("I can’t move files by pointing yet. For the whole window, say “move this window over there”.");
            window=Desktop.ReadWindow(first.Window);
            if(window==null || window.Process!=first.Process)return Say(Desktop.Wallpaper(first.Window)?"I don’t see a window where you pointed first.":"The window you pointed at first isn’t there anymore.");
        }
        if(move.Copy)return Say("I can’t copy anything by pointing yet.");
        int to=Desktop.ScreenAt(there.Spot);
        if(to==0)return null;
        string where=Desktop.SpotName(there.Spot);
        if(window.Max && window.Screen==to)return Say(window.App+" fills display "+to+". Say “make it smaller” first, then I can move it there.");
        return new("move "+window.App+" to "+where,[new("move",window.App,"display "+to,window.Handle,At:there.Spot,Ask:sure?null:"Move "+window.App+" to "+where+"?")]);
    }
}
