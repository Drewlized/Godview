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
    static readonly HashSet<string> play=Set("play|resume|play video|play audio|play track|play song|play trailer|play clip|play movie|play episode|play podcast|resume playback|resume video|watch video|watch trailer|"+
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

    static readonly HashSet<string> full=Set("full screen|fullscreen|enter full screen|enter fullscreen|go full screen|go fullscreen|view full screen|view fullscreen|open full screen|full screen mode|fullscreen mode|toggle full screen|toggle fullscreen|"+
        "vollbild|vollbildmodus|vollbildmodus aktivieren|pantalla completa|plein écran|schermo intero|tela cheia|tela inteira|ecrã inteiro|volledig scherm|pełny ekran|во весь экран|полноэкранный режим|tam ekran|全画面|全画面表示|전체 화면|전체화면|全屏|全螢幕|helskärm|fuld skærm|fullskjerm|koko näyttö|celá obrazovka|teljes képernyő|ecran complet|πλήρης οθόνη|повний екран|ملء الشاشة|מסך מלא|layar penuh|toàn màn hình|เต็มหน้าจอ|पूर्ण स्क्रीन");
    static readonly HashSet<string> leave=Set("exit full screen|exit fullscreen|leave full screen|leave fullscreen|close full screen|exit full screen mode|exit fullscreen mode|vollbildmodus beenden|vollbild beenden|salir de pantalla completa|salir de la pantalla completa|quitter le plein écran|quitter le mode plein écran|esci da schermo intero|sair da tela cheia|sair do ecrã inteiro|volledig scherm sluiten|выход из полноэкранного режима|全画面表示を終了|전체 화면 종료|退出全屏");
    /// <summary>"full" for a button that fills the screen, "leave" for the one that ends it, or "".</summary>
    internal static string Fills(string? label)
    {
        if(string.IsNullOrWhiteSpace(label) || label.Length>80)return "";
        string name=Regex.Replace(Desktop.Words(Regex.Replace(label.Trim(),@"\s*[\(（][^()（）]{1,14}[\)）]\s*$","")),@" (?:(?:keyboard )?shortcut )?f$","");
        return full.Contains(name)?"full":leave.Contains(name)?"leave":"";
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
    /// <summary>The picture of the video that the person means, empty when the page shows none, and how many videos it shows.</summary>
    internal static (Rectangle Film,int Players) Meant(IReadOnlyList<Found> all,IReadOnlyList<Rectangle> films,Point? mouse,Rectangle last)
    {
        var (film,players,_)=Look(all,films,mouse,last);
        return (film,players);
    }
    /// <summary>The button that shows how the video stands that the person means, as a place in the list. -1 when the page doesn't make it clear.</summary>
    /// <param name="films">The pictures of videos that can be seen, with or without a button.</param>
    internal static int Shown(IReadOnlyList<Found> all,IReadOnlyList<Rectangle> films,Point? mouse,Rectangle last)
    {
        static long Area(Rectangle r)=>(long)r.Width*r.Height;
        var (meant,_,its)=Look(all,films,mouse,last);
        // One that says both, or two that disagree, show nothing. Nor do several without a picture, such as an album above the bar of a music player.
        return its==null || its.Count==0 || its.Count>1 && !films.Contains(meant) || its.Any(x=>all[x].Says=="both") || its.Select(x=>all[x].Says).Distinct().Count()>1?-1:its.MaxBy(x=>Area(all[x].Box));
    }
    static (Rectangle Film,int Players,List<int>? Buttons) Look(IReadOnlyList<Found> all,IReadOnlyList<Rectangle> films,Point? mouse,Rectangle last)
    {
        static long Area(Rectangle r)=>(long)r.Width*r.Height;
        // Buttons stand on the picture or right next to it.
        static int Apart(Rectangle a,Rectangle b)=>Math.Max(Math.Max(a.Left-b.Right,b.Left-a.Right),Math.Max(Math.Max(a.Top-b.Bottom,b.Top-a.Bottom),0));
        Rectangle Of(Found f)
        {
            var near=films.Where(r=>Apart(r,f.Box)<=90).OrderBy(r=>Apart(r,f.Box)).ThenBy(Area).ToList();
            if(near.Count>0)return near[0];
            var inside=films.Where(r=>f.Player.Contains(r)).ToList();
            return inside.Count==0?f.Player:inside.Count==1?inside[0]:f.Box;
        }
        var seen=Enumerable.Range(0,all.Count).Where(i=>all[i].Seen).Select(i=>(At:i,Film:Of(all[i]))).ToList();
        if(seen.Count==0 && films.Count==0)return default;
        // A video without a button counts too: the largest one can play while only a small one beside it says "Play".
        var players=seen.Select(x=>x.Film).Concat(films).Distinct().ToList();int count=players.Count;
        if(mouse is {} m && players.Where(r=>r.Contains(m)).ToList() is {Count:>0} under)players=under;
        else if(!last.IsEmpty && players.Where(r=>r.IntersectsWith(last)).ToList() is {Count:>0} used)players=used;
        // Under the mouse the inner one of two, otherwise the largest.
        var meant=mouse is {} at && players.All(r=>r.Contains(at))?players.MinBy(Area):players.MaxBy(Area);
        return (meant,count,seen.Where(x=>x.Film==meant).Select(x=>x.At).ToList());
    }
}

public static partial class Desktop
{
    internal static string PlayerApp(nint h){try{return h==0?"":WindowsHardware.AppName(ProcessName(Check(h)));}catch(Exception e)when(e is InvalidOperationException or ArgumentException or System.ComponentModel.Win32Exception){return "";}}
    internal const string AlreadyPaused="It’s already paused.",AlreadyPlaying="It’s already playing.";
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
    static List<(AutomationElement Node,PlayerNames.Found Seen)> PlayerButtons(AutomationElement page,Func<string?,string>? read=null){
        var cache=new CacheRequest();
        foreach(var p in new[]{AutomationElement.NameProperty,AutomationElement.IsEnabledProperty,AutomationElement.IsOffscreenProperty,AutomationElement.BoundingRectangleProperty})cache.Add(p);
        AutomationElement[] all;
        // A page can hold hundreds of buttons. Their names come in one answer.
        using(cache.Activate())all=Controls(page,ControlType.Button);
        var view=Whole(page.Current.BoundingRectangle);var list=new List<(AutomationElement,PlayerNames.Found)>();
        bool? video=null;
        foreach(var b in all){
            string says=(read??PlayerNames.Read)(b.Cached.Name);var box=Whole(b.Cached.BoundingRectangle);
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
            if(one<0 && all.Any(x=>x.Seen.Says==other && x.Seen.Seen))return action=="play"?AlreadyPlaying:AlreadyPaused;
            // Some players show their buttons only while the mouse is over the picture.
            if(one<0 && UncoverPlayer(h,page,ct,guard,ownInput,()=>{all=PlayerButtons(page);one=Pick();return one>=0;})==false)return null;
            if(one<0 || !all[one].Node.TryGetCurrentPattern(InvokePattern.Pattern,out _))return null;
            return TurnOver(h,page,all,one,action,ct,()=>{guard();ct.ThrowIfCancellationRequested();RequireFocus(h);});
        }catch(Exception e)when(e is ElementNotAvailableException or COMException){return null;}
    }
    // Presses the button once and waits until the page shows the change.
    static string? TurnOver(nint h,AutomationElement page,List<(AutomationElement Node,PlayerNames.Found Seen)> all,int one,string action,CancellationToken ct,Action ready){
        var (node,seen)=all[one];string other=action=="play"?"pause":"play";
        int Count(string says)=>PlayerButtons(page).Count(x=>x.Seen.Says==says);
        int had=all.Count(x=>x.Seen.Says==other);
        ready();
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
    }
    /// <summary>Presses the button of the video in front when the page shows clearly that it stands the other way. No mouse and no focus are needed.
    /// "Shows" is that button, "play" for a video that stands still, or "" when the page doesn't make it clear.</summary>
    internal static (string? Done,string Shows) PressShown(nint h,string action,CancellationToken ct,Action guard){
        if(!Browser(h))return (null,"");
        AutomationElement page;List<(AutomationElement Node,PlayerNames.Found Seen)> all;int one;
        try{
            page=WebPage(h);all=PlayerButtons(page);
            // Most pages have no player at all. Then nothing else is read.
            if(!all.Any(x=>x.Seen.Seen))return (null,"");
            Point? mouse=GetCursorPos(out var at) && TopAt(at)==h?at:null;
            var last=lastPlayer.Window==h && Environment.TickCount64-lastPlayer.At<600000?lastPlayer.Player:Rectangle.Empty;
            one=PlayerNames.Shown(all.Select(x=>x.Seen).ToArray(),Pictures(page),mouse,last);
            if(one<0)return (null,"");
            if(all[one].Seen.Says!=action || !all[one].Node.TryGetCurrentPattern(InvokePattern.Pattern,out _))return (null,all[one].Seen.Says);
        }catch(Exception e)when(e is ElementNotAvailableException or COMException or InvalidOperationException){return (null,"");}
        try{return (TurnOver(h,page,all,one,action,ct,()=>{guard();ct.ThrowIfCancellationRequested();}),action);}
        catch(Exception e)when(e is ElementNotAvailableException or COMException){return (null,"");}
    }
    /// <summary>Presses the full screen button of the video that was played, once. True only when a video fills the screen afterwards. Null when the page has no such button.</summary>
    internal static bool? FillWithPlayer(nint h,CancellationToken ct,Action guard){
        try{
            Focus(h);
            var page=WebPage(h);bool before=FillsScreen(h);
            // F11 fills the screen with the page, not with the video. The button or the picture tells which it is.
            bool Filled(){
                if(!FillsScreen(h))return false;
                if(!before)return true;
                var now=WebPage(h);var screen=System.Windows.Forms.Screen.FromHandle(h).Bounds;
                return PlayerButtons(now,PlayerNames.Fills).Any(x=>x.Seen.Says=="leave" && x.Seen.Seen) || Pictures(now).Any(r=>r.Width>=screen.Width*0.95 && r.Height>=screen.Height*0.5 || r.Height>=screen.Height*0.95);
            }
            if(before && Filled())return true;
            var all=PlayerButtons(page,PlayerNames.Fills);
            Point? mouse=GetCursorPos(out var at) && TopAt(at)==h?at:null;
            var last=lastPlayer.Window==h && Environment.TickCount64-lastPlayer.At<600000?lastPlayer.Player:Rectangle.Empty;
            int one=PlayerNames.Choose(all.Select(x=>x.Seen).ToArray(),"full",mouse,last);
            if(one<0 || !all[one].Node.TryGetCurrentPattern(InvokePattern.Pattern,out _))return null;
            guard();ct.ThrowIfCancellationRequested();RequireFocus(h);
            if(PlayerNames.Fills(all[one].Node.Current.Name)!="full")return null;
            Press(all[one].Node);
            return Until(()=>{try{return Filled();}catch(Exception e)when(e is ElementNotAvailableException or COMException or InvalidOperationException){return false;}},3000,ct);
        }catch(Exception e)when(e is ElementNotAvailableException or COMException){return null;}
    }
    // Chrome and Edge call a video only "group". Without the browser's own buttons it has no name and nothing inside, so its shape tells it.
    static List<Rectangle> Pictures(AutomationElement page){
        var cache=new CacheRequest{TreeScope=TreeScope.Element|TreeScope.Children};
        foreach(var p in new[]{AutomationElement.NameProperty,AutomationElement.LocalizedControlTypeProperty,AutomationElement.IsOffscreenProperty,AutomationElement.BoundingRectangleProperty})cache.Add(p);
        AutomationElement[] groups;
        using(cache.Activate())groups=Controls(page,ControlType.Group);
        var view=Whole(page.Current.BoundingRectangle);var films=new List<Rectangle>();
        foreach(var g in groups){
            if(g.Cached.IsOffscreen)continue;
            var r=Rectangle.Intersect(Whole(g.Cached.BoundingRectangle),view);
            if(r.Width<200 || r.Height<112)continue;
            bool named=Regex.IsMatch(g.Cached.LocalizedControlType??"",@"(?i)^(?:html5 )?v[ií]d[eé]o");
            if(named || string.IsNullOrEmpty(g.Cached.Name) && r.Width<r.Height*3 && g.CachedChildren.Count==0)films.Add(r);
        }
        return films;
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
