using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Moment=DrewOrbit.OpeningScore.MenuMoment;
using PixelBox=System.Drawing.Rectangle;

namespace DrewOrbit;

// The opening while Godview starts, the way the menu opens, and both choices in the settings and by voice.
public partial class Popup{
    static OpeningStage? opening;            // The one that plays now.
    static TaskCompletionSource? barMayShow; // Completes when the opening has reached the small bar.
    static string OpeningCache=>Path.Combine(Folder,"Openings");
    OpeningChoice openingChoice=new();
    MenuOverlay? menuLight;
    string lastMenu="";

    // --- At the start
    static bool openingWaits; // Godview was started in the normal way, with nothing in front that fills a display.
    // Before the window is made: it can take the place of the program in front.
    static void MayOpenWithOpening(){try{openingWaits=!OpeningStage.Filled();}catch(Exception e) when(e is EntryPointNotFoundException or DllNotFoundException){}}
    // The small bar is there and works. The opening begins when nothing else is left to do, and nothing waits for it:
    // its shapes, shaders and sounds are made on its own thread.
    void PlayOpeningSoon(){
        if(!openingWaits)return;
        Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle,OpenWithOpening);
    }
    async void OpenWithOpening(){
        try{
            // Whether the graphics driver failed today is known a moment after the start, and the first picture waits for it.
            await GraphicsGuard.Started;
            bool quiet=openingWaits && openingChoice.Sound && await InCallNow(); // In a call only the picture plays.
            if(!openingWaits)return;openingWaits=false; // A request came first.
            // Something was asked in the meantime.
            if(Dispatcher.HasShutdownStarted || opening!=null || !IsVisible || !mini || modal || Live || session!=null || mode!=0)return;
            if(Openings.Next(openingChoice.Start,openingChoice.Last,Random.Shared.Next()) is not {} next)return;
            if((OpeningStage.OnBattery?"on battery":OpeningStage.Hindered(ReducedMotion)) is {} why){System.Diagnostics.Trace.WriteLine("Opening: "+why);return;}
            openingChoice=openingChoice with{Last=next.Id};
            ShowWithOpening(PlayOpening(next,openingChoice.Sound && !quiet));
            // So the next start brings another one, also after a crash. The opening plays by now, so a problem here must not reach the catch below.
            if(openingChoice.Start==Openings.Mix)try{Save();}catch(Exception e){System.Diagnostics.Trace.WriteLine("Opening not saved: "+e.GetType().Name);}
        }catch(Exception e){System.Diagnostics.Trace.WriteLine("Opening: "+e.GetType().Name);opening=null;} // Never in the way of the start.
    }
    static OpeningStage PlayOpening(Opening next,bool sound){
        var show=barMayShow=new(TaskCreationOptions.RunContinuationsAsynchronously);
        return opening=OpeningStage.Begin(next,sound,OpeningCache,()=>show.TrySetResult());
    }
    // The bar stays until the picture covers it, and comes back when the opening has arrived at its place.
    async void ShowWithOpening(OpeningStage stage){
        if(barMayShow is not {} show)return;
        try{
            // The bar can still move to another display.
            for(int n=0;n<250 && !show.Task.IsCompleted;n++){stage.Bar=BarCircle();if(stage.Covers)Opacity=0;await Task.WhenAny(show.Task,Task.Delay(80));}
        }catch(Exception e) when(e is InvalidOperationException){}
        if(Opacity<1){
            Opacity=1;
            if(IsVisible)BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(300)){FillBehavior=FillBehavior.Stop});
        }
        await stage.Over;if(opening==stage)opening=null;
    }
    OpeningStage.Circle? BarCircle(){
        if(!mini || !SmallOrb.IsVisible || SmallOrb.ActualWidth<1)return null;
        var r=OnScreen(SmallOrb);double k=r.Width/238d;var tone=(Color)ColorConverter.ConvertFromString(OrbLooks.Of(design).Accent);
        // The newer circles are a little larger and lower.
        bool own=OrbLooks.Own(design);return new(r.X+r.Width/2d,r.Y+r.Height/2d+(own?8.5*k:0),(own?55:49)*k,tone.R<<16|tone.G<<8|tone.B);
    }
    // A new request, a hotkey or the menu is more important.
    void EndOpening(){openingWaits=false;opening?.End();}
    // The first word that is heard is like a click: the picture goes away, and what was said counts.
    static void WordDuringOpening(string words){if(!string.IsNullOrWhiteSpace(words))opening?.Finish();}

    // --- Choices
    void RestoreOpening(Pref p)=>openingChoice=OpeningChoice.Checked(p.Opening);
    // The settings show both as looks. The spoken requests stay here.
    void SetupOpenings(){
        SettingRow[] sound=[new SwitchRow("Opening and window sounds",()=>openingChoice.Sound,v=>SaveOpening(openingChoice with{Sound=v}))];
        LookChoices.Opening??=new("Opening","openings?|intros?",OpeningLooks.Starts,()=>openingChoice.Start,v=>SaveOpening(openingChoice with{Start=v})){
            OwnVoice=true,More=sound,Play=_=>{if(ShowOpening(null) is {Length:>0} problem)Caption(problem);}};
        LookChoices.Menu??=new("Menu style","menu styles?|menu animations?",OpeningLooks.Menus,()=>openingChoice.Menu,v=>{
            SaveOpening(openingChoice with{Menu=v});if(Openings.FindMenu(v) is {} style)MenuSound(style,Moment.Open);}){OwnVoice=true,More=sound,Move=MenuTile.Move};
    }
    // Made while nothing happens, so the first click on the menu doesn't wait for it.
    void PrepareMenuLight()=>Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,()=>{
        try{if(openingChoice.Menu!=Openings.None && !ReducedMotion && !Dispatcher.HasShutdownStarted)menuLight??=NewMenuLight();}
        catch(Exception e) when(e is InvalidOperationException or System.ComponentModel.Win32Exception){}
    });
    bool SaveOpening(OpeningChoice choice){
        openingChoice=OpeningChoice.Checked(choice);
        MarkPreferenceRecoveryAuthorized();
        return Save();
    }

    // Empty when it plays.
    string ShowOpening(string? id){
        if(check || fieldMode)return "";
        // "Play the opening" with none chosen still shows one.
        var next=Openings.Next(id??openingChoice.Start,openingChoice.Last,Random.Shared.Next())??Openings.All[0];
        switch(OpeningStage.Hindered(false)){
            case null:break;
            case "graphics card resting":return "The graphics card is resting, so I can’t play it now.";
            case "remote desktop":return "The opening doesn’t play over a remote connection.";
            default:return "I don’t play it over a full-screen app.";
        }
        _=Preview(next);return "";
    }
    async Task Preview(Opening next){
        if(opening is {} before){before.End();await before.Over;}
        openingChoice=openingChoice with{Last=next.Id};
        var stage=PlayOpening(next,openingChoice.Sound);
        if(mini && IsVisible)ShowWithOpening(stage);
        await stage.Over;if(opening==stage)opening=null;
        if(stage.Note.StartsWith("failed",StringComparison.Ordinal) || stage.Note.StartsWith("too slow",StringComparison.Ordinal)){
            const string sorry="This graphics card couldn’t play the opening.";
            Caption(sorry);
        }
    }

    // Null: not about openings or menu styles. Empty: done and visible.
    string? OpeningTurn(string q){
        if(OpeningRequest.Read(q) is not {} ask)return null;
        if(ask is {Kind:OpeningRequest.Kind.Menu,Value:Openings.Following})ask=ask with{Value=Openings.MenuAfter(openingChoice.Menu)};
        bool saved=true;
        switch(ask.Kind){
            case OpeningRequest.Kind.Play:return ShowOpening(ask.Value==""?null:ask.Value);
            case OpeningRequest.Kind.Next:
                saved=SaveOpening(openingChoice with{Start=Openings.After(openingChoice).Id});
                if(ShowOpening(null) is {Length:>0} problem)return OpeningRequest.Reply(ask,openingChoice)+" "+problem;
                break;
            case OpeningRequest.Kind.Start:saved=SaveOpening(openingChoice with{Start=ask.Value});break;
            case OpeningRequest.Kind.Menu:saved=SaveOpening(openingChoice with{Menu=ask.Value});break;
            case OpeningRequest.Kind.Sound:saved=SaveOpening(openingChoice with{Sound=ask.Value=="on"});break;
        }
        return OpeningRequest.Reply(ask,openingChoice)+(saved?"":" I couldn’t save it, so it lasts until Godview closes.");
    }

    // --- The window and the small bar
    static PixelBox OnScreen(FrameworkElement e){
        var a=e.PointToScreen(new(0,0));var z=e.PointToScreen(new(e.ActualWidth,e.ActualHeight));
        return PixelBox.FromLTRB((int)Math.Round(a.X),(int)Math.Round(a.Y),(int)Math.Round(z.X),(int)Math.Round(z.Y));
    }
    (PixelBox Bar,PixelBox Orb,PixelBox Whole)? barSpot;PixelBox? menuSpot;
    // Where the bar and the menu are, or would be on this display.
    void SeeSpots(){
        if(!IsVisible || PanelRoot.ActualWidth<1)return;
        if(!mini){menuSpot=OnScreen(PanelRoot);return;}
        if(MiniBar.ActualWidth<1 || MiniArt.ActualWidth<1)return;
        var bar=OnScreen(MiniBar);var orb=OnScreen(MiniArt);barSpot=(bar,orb,PixelBox.Union(bar,orb));
    }
    // Without a bar on the screen the light comes from the nearest corner of the display.
    static PixelBox Corner(PixelBox window,PixelBox area){
        int x=window.X+window.Width/2<area.X+area.Width/2?area.Left:area.Right,y=window.Y+window.Height/2<area.Y+area.Height/2?area.Top:area.Bottom;
        return new(x-20,y-20,40,40);
    }
    MenuOverlay.Spots? Spots(bool corner=false){
        if(!IsVisible)return null;
        UpdateLayout();SeeSpots();
        double k=VisualTreeHelper.GetDpi(this).DpiScaleX;var here=OnScreen(PanelRoot);
        var area=System.Windows.Forms.Screen.FromRectangle(here).WorkingArea;
        PixelBox At(double x,double y,double w,double h)=>new((int)(area.X+area.Width/2d+x*k),(int)(area.Y+y*k),(int)(w*k),(int)(h*k));
        // A place from another display is of no use.
        var bar=barSpot is {} b && area.Contains(b.Whole)?b:(At(-100,159,200,36),At(-119,14,238,153),At(-119,14,238,181));
        // The window can be larger than when it was last seen, for example on another display.
        var menu=!mini?here:menuSpot is {} m && area.IntersectsWith(m)?m:here;
        if(corner){var from=Corner(menu,area);return new(menu,from,from,from);}
        return new(menu,bar.Item1,bar.Item2,bar.Item3);
    }
    MenuStyle? MenuStyleNow(){
        if(check || fieldMode || !loaded || ReducedMotion || Opacity<1)return null;
        var style=Openings.NextMenu(openingChoice.Menu,lastMenu,Random.Shared.Next());
        if(style!=null){lastMenu=style.Id;var orb=OrbLooks.Of(design);MenuDrawing.Tones(orb.Accent,orb.Accent2);}
        return style;
    }
    // The window is already there and works: it has the focus, and every click reaches it. Only its look comes in.
    /// <param name="corner">There was no bar before, so the light comes from the corner of the display.</param>
    bool MenuArrives(Moment moment,bool quiet=false,bool corner=false){
        if(!IsVisible || MenuStyleNow() is not {} style)return false;
        try{
            var light=menuLight??=NewMenuLight();
            // Windows gives a click on a clear place to the program behind. The bar has clear places of its own, the window doesn't.
            if(moment==Moment.Open)Background=barely;
            light.Play(new(style,moment,()=>Spots(corner),(look,toPixels)=>{
                PanelRoot.Opacity=look.Opacity;
                if(look.Shape==null){PanelRoot.OpacityMask=null;return;}
                var origin=PanelRoot.PointFromScreen(new(toPixels.OffsetX,toPixels.OffsetY));var unit=PanelRoot.PointFromScreen(new(toPixels.OffsetX+1000,toPixels.OffsetY));
                double k=(unit.X-origin.X)/1000*toPixels.M11;
                var shape=look.Shape.CloneCurrentValue();shape.Transform=new MatrixTransform(k,0,0,k,origin.X,origin.Y);
                // A mask and not a clip: what is still hidden can already be clicked.
                var all=new Rect(0,0,Math.Max(1,PanelRoot.ActualWidth),Math.Max(1,PanelRoot.ActualHeight));
                PanelRoot.OpacityMask=new DrawingBrush(new GeometryDrawing(Brushes.Black,null,shape)){Viewbox=all,ViewboxUnits=BrushMappingMode.Absolute,Viewport=all,ViewportUnits=BrushMappingMode.Absolute};
            },ShowAllOfMenu,Take:()=>{
                // Drawn whole, and out of sight again before Windows shows anything.
                double seen=PanelRoot.Opacity;try{ShowAllOfMenu();return PictureOfMenu(OnScreen(PanelRoot));}finally{PanelRoot.Opacity=seen;}
            }));
            if(!quiet)MenuSound(style,moment);
            return true;
        }catch(Exception e) when(e is InvalidOperationException or ArgumentException or System.ComponentModel.Win32Exception){ShowAllOfMenu();return false;}
    }
    static readonly Brush barely=Barely();
    static Brush Barely(){var b=new SolidColorBrush(Color.FromArgb(2,0,0,0));b.Freeze();return b;}
    void ShowAllOfMenu(){PanelRoot.OpacityMask=null;PanelRoot.Opacity=1;Background=null;}
    // A picture of the menu or the bar goes away. The window itself is already changed or hidden.
    readonly record struct Before(ImageSource Picture,PixelBox Where);
    BitmapSource PictureOfMenu(PixelBox where){
        double k=VisualTreeHelper.GetDpi(this).DpiScaleX;
        var picture=new RenderTargetBitmap(where.Width,where.Height,96*k,96*k,PixelFormats.Pbgra32);picture.Render(PanelRoot);picture.Freeze();return picture;
    }
    Before? SeeBefore(){
        menuLight?.Stop();
        if(!IsVisible || Opacity<1 || check || fieldMode || !loaded || ReducedMotion || openingChoice.Menu==Openings.None)return null;
        try{
            SeeSpots();
            var where=OnScreen(PanelRoot);if(where.Width<1 || where.Height<1)return null;
            return new(PictureOfMenu(where),where);
        }catch(Exception e) when(e is InvalidOperationException or ArgumentException or System.Runtime.InteropServices.COMException or OutOfMemoryException){return null;}
    }
    bool MenuLeaves(Before? before,Moment moment,bool corner=false){
        if(before is not {} was || MenuStyleNow() is not {} style)return false;
        try{
            // The window can be hidden by now, so the places are the ones it had.
            var area=System.Windows.Forms.Screen.FromRectangle(was.Where).WorkingArea;double k=VisualTreeHelper.GetDpi(this).DpiScaleX;
            MenuOverlay.Spots? Find(){
                if(IsVisible && mini)return Spots() is {} s?s with{Panel=was.Where}:null;
                if(corner){var to=Corner(was.Where,area);return new(was.Where,to,to,to);}
                PixelBox At(double x,double y,double w,double h)=>new((int)(area.X+area.Width/2d+x*k),(int)(area.Y+y*k),(int)(w*k),(int)(h*k));
                var b=barSpot is {} seen && area.Contains(seen.Whole)?seen:(At(-100,159,200,36),At(-119,14,238,153),At(-119,14,238,181));
                return new(was.Where,b.Item1,b.Item2,b.Item3);
            }
            (menuLight??=NewMenuLight()).Play(new(style,moment,Find,null,()=>{},was.Picture,was.Where));
            MenuSound(style,moment);return true;
        }catch(Exception e) when(e is InvalidOperationException or ArgumentException or System.ComponentModel.Win32Exception){return false;}
    }
    MenuOverlay NewMenuLight(){var light=new MenuOverlay();Closed+=(_,_)=>light.Dispose();return light;}
    static readonly Dictionary<(string,Moment),short[]?> menuSounds=new();
    async void MenuSound(MenuStyle style,Moment moment){
        // Not into an open microphone.
        if(!openingChoice.Sound || Live || mode is 1 or 3)return;
        if(!menuSounds.TryGetValue((style.Id,moment),out var pcm))menuSounds[(style.Id,moment)]=pcm=OpeningScore.Render(style,moment);
        if(pcm==null || await InCallNow())return;
        // The microphone may have opened during that look.
        if(openingChoice.Sound && !Live && mode is not (1 or 3))OpeningSound.Play(pcm);
    }
}
