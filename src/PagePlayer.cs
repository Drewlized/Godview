using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;

namespace DrewOrbit;

/// <summary>What the play and pause buttons of video players are called. No Windows calls here.</summary>
internal static class PlayerNames
{
    // The names that YouTube, the browsers' own player and the common web players use. Composed, small letters, only words.
    static readonly HashSet<string> play=Set("play|resume|play video|play audio|play track|play song|play trailer|play clip|play movie|play episode|play podcast|resume playback|resume video|start video|watch video|watch trailer|"+
        "wiedergabe|wiedergeben|abspielen|video abspielen|fortsetzen|reproducir|reproducir vídeo|reproducir video|reanudar|ver vídeo|lecture|lire|lire la vidéo|regarder|reprendre|riproduci|riproduci video|riprendi|reproduzir|reproduzir vídeo|assistir|retomar|"+
        "afspelen|video afspelen|hervatten|odtwórz|odtwórz film|wznów|смотреть|воспроизвести|воспроизведение|oynat|devam ettir|再生|動画を再生|재생|동영상 재생|播放|播放视频|播放影片|继续播放|spela|spela upp|afspil|spill av|toista|přehrát|prehrať|lejátszás|redare|αναπαραγωγή|відтворити|تشغيل|הפעלה|putar|phát|เล่น|चलाएं");
    static readonly HashSet<string> pause=Set("pause|pause video|pause audio|pause track|pause song|pause trailer|pause clip|pause movie|pause episode|pause podcast|pause playback|"+
        "pausieren|anhalten|video pausieren|wiedergabe anhalten|pausa|pausar|pausar vídeo|pausar video|detener|suspendre|mettre en pause|metti in pausa|sospendi|"+
        "pauzeren|onderbreken|wstrzymaj|pauza|пауза|приостановить|duraklat|一時停止|일시중지|일시정지|일시 중지|暂停|暫停|暂停播放|paus|pausa video|sett på pause|sæt på pause|keskeytä|tauko|pozastavit|pozastaviť|szünet|întrerupe|παύση|призупинити|إيقاف مؤقت|השהיה|jeda|tạm dừng|หยุดชั่วคราว|रोकें");
    static readonly HashSet<string> both=Set("play pause|play or pause|toggle play|toggle playback|toggle play pause|pause play|wiedergabe pause|lecture pause|reproducir pausar");
    // These also stand on a checkout, a subscription or a download: "Fortsetzen" is "Continue" there. They count only on a page that shows a video.
    static readonly HashSet<string> general=Set("resume|fortsetzen|reanudar|reprendre|riprendi|retomar|hervatten|wznów|devam ettir|assistir|regarder|anhalten|pausieren|detener|suspendre|sospendi|onderbreken|wstrzymaj|приостановить|duraklat|suspender");
    internal static bool General(string? label)=>general.Contains(Desktop.Words((label??"").Trim()));
    static HashSet<string> Set(string names)=>names.Split('|').Select(Desktop.Words).ToHashSet(StringComparer.Ordinal);
    /// <summary>"play", "pause", "both" for a button that turns over without saying how it stands, or "".</summary>
    internal static string Read(string? label)
    {
        if(string.IsNullOrWhiteSpace(label) || label.Length>160)return "";
        // "Pause (k)", "Play keyboard shortcut k", "Wiedergabe (k)".
        string name=Regex.Replace(Desktop.Words(Regex.Replace(label.Trim(),@"\s*[\(（][^()（）]{1,14}[\)）]\s*$","")),@" (?:(?:keyboard )?shortcut )?(?:k|p|space|spacebar)$","");
        if(play.Contains(name))return "play";
        if(pause.Contains(name))return "pause";
        if(both.Contains(name))return "both";
        // "Play video: Red Mountain in winter". The title says which one, not what the button does.
        var titled=Regex.Match(label.Trim(),@"(?i)^(play|pause)(?: the)? (?:video|trailer|clip|movie|film|episode|podcast|audio)(?:\s*[:,–-]\s*|\s+(?:of|for|about)\s+)\S");
        return titled.Success?titled.Groups[1].Value.ToLowerInvariant():"";
    }

    internal sealed record Found(string Says,Rectangle Box,Rectangle Player,bool Seen);
    /// <summary>Which button to press, as a place in the list. -1 when there is none. Of several players: the one under the mouse, the one used last, or the largest that can be seen.</summary>
    internal static int Choose(IReadOnlyList<Found> all,string action,Point? mouse,Rectangle last)
    {
        var fit=Enumerable.Range(0,all.Count).Where(i=>all[i].Says==action).ToList();
        if(fit.Count==0)fit=Enumerable.Range(0,all.Count).Where(i=>all[i].Says=="both").ToList();
        if(fit.Count<2)return fit.Count==1?fit[0]:-1;
        if(fit.Any(i=>all[i].Seen))fit=fit.Where(i=>all[i].Seen).ToList();
        if(mouse is {} m && fit.Where(i=>all[i].Player.Contains(m)).ToList() is {Count:>0} under)fit=under;
        else if(!last.IsEmpty && fit.Where(i=>all[i].Player.IntersectsWith(last)).ToList() is {Count:>0} used)fit=used;
        static long Area(Rectangle r)=>(long)r.Width*r.Height;
        long most=fit.Max(i=>Area(all[i].Player));
        // Equal ones, such as a row of clips: the first one on the page. In one player the bigger button comes first.
        return fit.Where(i=>Area(all[i].Player)*10>=most*7).OrderBy(i=>all[i].Player.Top/40).ThenBy(i=>all[i].Player.Left/40).ThenByDescending(i=>Area(all[i].Box)).First();
    }
}

public static partial class Desktop
{
    internal static string PlayerApp(nint h){try{return h==0?"":WindowsHardware.AppName(ProcessName(Check(h)));}catch(Exception e)when(e is InvalidOperationException or ArgumentException or System.ComponentModel.Win32Exception){return "";}}
    internal const string AlreadyPaused="It’s already paused.";
    // Where a player was that GODVIEW played or paused last, in its window. "Unpause it" means that one.
    static (nint Window,Rectangle Player,long At) lastPlayer;
    static Rectangle Whole(System.Windows.Rect r)=>r.IsEmpty || double.IsInfinity(r.Width)?Rectangle.Empty:Rectangle.FromLTRB((int)r.Left,(int)r.Top,(int)r.Right,(int)r.Bottom);
    // The smallest part around a button that has the size and the shape of a picture.
    static Rectangle PlayerBox(AutomationElement button,Rectangle box){
        var node=button;
        for(int i=0;i<9;i++){
            node=TreeWalker.RawViewWalker.GetParent(node);
            if(node==null)break;
            var r=Whole(node.Current.BoundingRectangle);
            if(r.Width>=180 && r.Height>=100 && r.Width<r.Height*4)return r;
            if(node.Current.ControlType==ControlType.Document)break;
        }
        return box;
    }
    static List<(AutomationElement Node,PlayerNames.Found Seen)> PlayerButtons(AutomationElement page){
        var cache=new CacheRequest();
        foreach(var p in new[]{AutomationElement.NameProperty,AutomationElement.IsEnabledProperty,AutomationElement.IsOffscreenProperty,AutomationElement.BoundingRectangleProperty})cache.Add(p);
        AutomationElement[] all;
        // A page can hold hundreds of buttons. Their names come in one answer.
        using(cache.Activate())all=Controls(page,ControlType.Button);
        var view=Whole(page.Current.BoundingRectangle);var list=new List<(AutomationElement,PlayerNames.Found)>();
        bool? video=null;
        foreach(var b in all){
            string says=PlayerNames.Read(b.Cached.Name);var box=Whole(b.Cached.BoundingRectangle);
            if(says=="" || !b.Cached.IsEnabled || box.Width<2 || box.Height<2)continue;
            if(PlayerNames.General(b.Cached.Name) && !(video??=Films(page).Any()))continue;
            try{list.Add((b,new(says,box,PlayerBox(b,box),!b.Cached.IsOffscreen && view.Contains(box.Left+box.Width/2,box.Top+box.Height/2))));}
            catch(ElementNotAvailableException){}
            if(list.Count==40)break;
        }
        return list;
    }
    /// <summary>The page's own play button. One press, and the button must turn over. Null when the page shows no player.</summary>
    /// <param name="playing">Whether Windows says that this browser plays something. A button that only says "play/pause" needs it.</param>
    internal static string? PressPlayer(nint h,string action,CancellationToken ct,Action guard,Action? ownInput=null,bool playing=false){
        if(!Browser(h))return null;
        try{
            Focus(h);
            var page=WebPage(h);
            var all=PlayerButtons(page);
            Point? mouse=GetCursorPos(out var at) && TopAt(at)==h?at:null;
            var last=lastPlayer.Window==h && Environment.TickCount64-lastPlayer.At<600000?lastPlayer.Player:Rectangle.Empty;
            string other=action=="play"?"pause":"play";
            int Pick(){int n=PlayerNames.Choose(all.Select(x=>x.Seen).ToArray(),action,mouse,last);return n>=0 && all[n].Seen.Says=="both" && playing!=(action=="pause")?-1:n;}
            int one=Pick();
            // Nothing to start, and one that plays: it is so already.
            if(one<0 && all.Any(x=>x.Seen.Says==other && x.Seen.Seen))return action=="play"?"It’s already playing.":AlreadyPaused;
            // Some players show their buttons only while the mouse is over the picture.
            if(one<0 && UncoverPlayer(h,page,ct,guard,ownInput,()=>{all=PlayerButtons(page);one=Pick();return one>=0;})==false)return null;
            if(one<0 || !all[one].Node.TryGetCurrentPattern(InvokePattern.Pattern,out _))return null;
            var (node,seen)=all[one];
            int Count(string says)=>PlayerButtons(page).Count(x=>x.Seen.Says==says);
            int had=all.Count(x=>x.Seen.Says==other);
            guard();ct.ThrowIfCancellationRequested();RequireFocus(h);
            if(PlayerNames.Read(node.Current.Name)!=seen.Says)return null;
            Press(node);lastPlayer=(h,seen.Player,Environment.TickCount64);
            string done=action=="play"?"Playing.":"Paused.";
            for(int i=0;i<16;i++){
                if(ct.WaitHandle.WaitOne(120))ct.ThrowIfCancellationRequested();
                bool gone=false;
                try{if(PlayerNames.Read(node.Current.Name)==other)return done;gone=node.Current.IsOffscreen || node.Current.BoundingRectangle.IsEmpty;}
                catch(ElementNotAvailableException){gone=true;}
                // The big button in the middle goes away, and the small one below says how it stands.
                if((gone || i%4==3) && Count(other)>had || gone && i>=5 && Count(action)==0)return done;
            }
            return seen.Says=="both"?"I pressed the play and pause button once.":"I pressed the "+action+" button once, but nothing changed.";
        }catch(Exception e)when(e is ElementNotAvailableException or COMException){return null;}
    }
    static IEnumerable<AutomationElement> Films(AutomationElement page)=>Controls(page,ControlType.Group,ControlType.Pane,ControlType.Custom,ControlType.Image)
        .Where(e=>Regex.IsMatch(e.Current.LocalizedControlType??"",@"(?i)^(?:html5 )?v[ií]d[eé]o"));
    // Moves the mouse onto the picture for a moment, never clicks, and puts it back.
    static bool UncoverPlayer(nint h,AutomationElement page,CancellationToken ct,Action guard,Action? ownInput,Func<bool> look){
        if(ownInput==null)return false;
        var view=Whole(page.Current.BoundingRectangle);
        var film=Films(page)
            .Select(e=>Rectangle.Intersect(Whole(e.Current.BoundingRectangle),view)).Where(r=>r.Width>=120 && r.Height>=80).OrderByDescending(r=>(long)r.Width*r.Height).FirstOrDefault();
        if(film.IsEmpty)return false;
        var to=new Point(film.Left+film.Width/2,film.Top+film.Height/2);
        if(TopAt(to)!=h || !GetCursorPos(out var from))return false;
        guard();ct.ThrowIfCancellationRequested();RequireFocus(h);
        var mouse=new WindowsMouse(null);
        if(mouse.Others(null))return false;
        bool found=false;
        try{
            // A page notices a mouse that moves, not one that is simply there.
            mouse.Send(new Point(to.X-6,to.Y-4),null,false);Thread.Sleep(30);mouse.Send(to,null,false);ownInput();
            for(int i=0;i<8 && !found;i++){if(ct.WaitHandle.WaitOne(90))ct.ThrowIfCancellationRequested();found=look();}
        }finally{
            // Not when the person took the mouse in the meantime.
            if(GetCursorPos(out var now) && Math.Abs(now.X-to.X)<4 && Math.Abs(now.Y-to.Y)<4){mouse.Send(from,null,false);ownInput();}
        }
        return found;
    }
}
