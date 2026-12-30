using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using Moment=DrewOrbit.OpeningScore.MenuMoment;
using Pixels=System.Drawing.Rectangle;

namespace DrewOrbit;

// The opening while Godview starts, the way the menu opens, and both choices in Settings and by voice.
public partial class Popup{
    static OpeningStage? opening;            // The one that plays now.
    static TaskCompletionSource? barMayShow; // Completes when the opening has reached the small bar.
    static string openedWith="";
    static string OpeningCache=>Path.Combine(Folder,"Openings");
    OpeningChoice openingChoice=new();
    MenuOverlay? menuLight;
    string lastMenu="";

    // --- At the start, before the window is made
    static void OpenWithOpening(){
        try{
            Pref p=new();
            try{using var stream=new FileStream(PrefFile,FileMode.Open,FileAccess.Read,FileShare.Read);p=JsonSerializer.Deserialize<Pref>(stream)??p;}
            catch(Exception e) when(e is IOException or UnauthorizedAccessException or JsonException or NotSupportedException){} // The window reports it.
            var choice=OpeningChoice.Checked(p.Opening);
            if(Openings.Next(choice.Start,choice.Last,Random.Shared.Next()) is not {} next)return;
            if(OpeningStage.Hindered(MotionPolicy.Reduced(p.Slow,MotionPolicy.Follow(p.FollowWindowsMotion),OpeningStage.WindowsMotion)) is {} why){System.Diagnostics.Trace.WriteLine("Opening: "+why);return;}
            openedWith=next.Id;PlayOpening(next,choice.Sound);
        }catch(Exception e){System.Diagnostics.Trace.WriteLine("Opening: "+e.GetType().Name);opening=null;} // Never in the way of the start.
    }
    static OpeningStage PlayOpening(Opening next,bool sound){
        var show=barMayShow=new(TaskCreationOptions.RunContinuationsAsynchronously);
        return opening=OpeningStage.Begin(next,sound,OpeningCache,()=>show.TrySetResult());
    }
    // The bar stays clear until the opening has arrived at it.
    async void ShowWithOpening(OpeningStage? stage){
        if(stage==null || barMayShow is not {} show){Opacity=1;return;}
        try{
            Opacity=0;
            // The bar can still move to another display.
            for(int n=0;n<150 && !show.Task.IsCompleted;n++){stage.Bar=BarCircle();await Task.WhenAny(show.Task,Task.Delay(80));}
        }catch(Exception e) when(e is InvalidOperationException){}
        Opacity=1;
        if(IsVisible)BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(300)){FillBehavior=FillBehavior.Stop});
        await stage.Over;if(opening==stage)opening=null;
    }
    OpeningStage.Circle? BarCircle(){
        if(!mini || !SmallOrb.IsVisible || SmallOrb.ActualWidth<1)return null;
        var r=OnScreen(SmallOrb);return new(r.X+r.Width/2d,r.Y+r.Height/2d,r.Width*49/238d);
    }
    // A new request, a hotkey or the menu is more important.
    void EndOpening()=>opening?.End();

    // --- Choices
    void RestoreOpening(Pref p){
        openingChoice=OpeningChoice.Checked(p.Opening);
        if(openedWith!="")openingChoice=openingChoice with{Last=openedWith};
        Fill(OpeningStyles,Openings.Offered,o=>(o.Id,o.Title),"Opening",ChooseOpening);
        Fill(MenuStyles,Openings.OfferedMenus,m=>(m.Id,m.Title),"Menu style",ChooseMenuStyle);
        ShowOpeningChoice();
    }
    static void Fill<T>(Panel grid,IEnumerable<T> all,Func<T,(string,string)> name,string about,RoutedEventHandler chosen){
        if(grid.Children.Count>0)return;
        void Add(string id,string title,string says){
            var b=new Button{Content=title,Tag=id,FontSize=13,Margin=new(1),Padding=new(3),Height=30,ToolTip=says};
            AutomationProperties.SetName(b,about+" "+title);b.Click+=chosen;grid.Children.Add(b);
        }
        foreach(var one in all){var (id,title)=name(one);Add(id,title,about+" "+title);}
        Add(Openings.Mix,"Different each time","A different one each time");Add(Openings.None,"None","Nothing plays");
    }
    // Made while nothing happens, so the first click on the menu doesn't wait for it.
    void PrepareMenuLight()=>Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,()=>{
        try{if(openingChoice.Menu!=Openings.None && !ReducedMotion && !Dispatcher.HasShutdownStarted)menuLight??=NewMenuLight();}
        catch(Exception e) when(e is InvalidOperationException or System.ComponentModel.Win32Exception){}
    });
    void ShowOpeningChoice(){
        foreach(Button b in OpeningStyles.Children)Mark(b,(string)b.Tag==openingChoice.Start);
        foreach(Button b in MenuStyles.Children)Mark(b,(string)b.Tag==openingChoice.Menu);
        OpeningSounds.IsChecked=openingChoice.Sound;
    }
    bool SaveOpening(OpeningChoice choice){
        openingChoice=OpeningChoice.Checked(choice);ShowOpeningChoice();
        MarkPreferenceRecoveryAuthorized();
        return Save();
    }
    void ChooseOpening(object sender,RoutedEventArgs e)=>SaveOpening(openingChoice with{Start=(string)((Button)sender).Tag});
    void ChooseMenuStyle(object sender,RoutedEventArgs e){
        SaveOpening(openingChoice with{Menu=(string)((Button)sender).Tag});
        if(Openings.FindMenu(openingChoice.Menu) is {} style)MenuSound(style,Moment.Open);
    }
    void OpeningSoundsChanged(object sender,RoutedEventArgs e)=>SaveOpening(openingChoice with{Sound=OpeningSounds.IsChecked==true});
    void PlayOpeningClick(object sender,RoutedEventArgs e){if(ShowOpening(null) is {Length:>0} problem)SettingsStatus.Text=problem;}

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
            if(Options.IsVisible)SettingsStatus.Text=sorry;else Caption(sorry);
        }
    }

    // Null: not about openings or menu styles. Empty: done and visible.
    string? OpeningTurn(string q){
        if(OpeningRequest.Read(q) is not {} ask)return null;
        bool saved=true;
        switch(ask.Kind){
            case OpeningRequest.Kind.Play:return ShowOpening(ask.Value==""?null:ask.Value);
            case OpeningRequest.Kind.Start:saved=SaveOpening(openingChoice with{Start=ask.Value});break;
            case OpeningRequest.Kind.Menu:saved=SaveOpening(openingChoice with{Menu=ask.Value});break;
            case OpeningRequest.Kind.Sound:saved=SaveOpening(openingChoice with{Sound=ask.Value=="on"});break;
        }
        return OpeningRequest.Reply(ask,openingChoice)+(saved?"":" I couldn’t save it, so it lasts until Godview closes.");
    }

    // --- The menu
    static Pixels OnScreen(FrameworkElement e){
        var a=e.PointToScreen(new(0,0));var z=e.PointToScreen(new(e.ActualWidth,e.ActualHeight));
        return Pixels.FromLTRB((int)Math.Round(a.X),(int)Math.Round(a.Y),(int)Math.Round(z.X),(int)Math.Round(z.Y));
    }
    (Pixels Bar,Pixels Orb,Pixels Whole)? barSpot;Pixels? menuSpot;
    // Where the bar and the menu are, or would be on this display.
    void SeeSpots(){
        if(!IsVisible || PanelRoot.ActualWidth<1)return;
        if(!mini){menuSpot=OnScreen(PanelRoot);return;}
        if(MiniBar.ActualWidth<1 || MiniArt.ActualWidth<1)return;
        var bar=OnScreen(MiniBar);var orb=OnScreen(MiniArt);barSpot=(bar,orb,Pixels.Union(bar,orb));
    }
    MenuOverlay.Spots? Spots(){
        if(!IsVisible)return null;
        UpdateLayout();SeeSpots();
        double k=VisualTreeHelper.GetDpi(this).DpiScaleX;var here=OnScreen(PanelRoot);
        var area=System.Windows.Forms.Screen.FromRectangle(here).WorkingArea;
        Pixels At(double x,double y,double w,double h)=>new((int)(area.X+area.Width/2d+x*k),(int)(area.Y+y*k),(int)(w*k),(int)(h*k));
        // A place from another display is of no use.
        var bar=barSpot is {} b && area.Contains(b.Whole)?b:(At(-100,159,200,36),At(-119,14,238,153),At(-119,14,238,181));
        var menu=menuSpot is {} m && area.IntersectsWith(m)?m:here;
        return new(menu,bar.Item1,bar.Item2,bar.Item3);
    }
    MenuStyle? MenuStyleNow(){
        if(check || fieldMode || !loaded || ReducedMotion || Opacity<1)return null;
        var style=Openings.NextMenu(openingChoice.Menu,lastMenu,Random.Shared.Next());
        if(style!=null)lastMenu=style.Id;
        return style;
    }
    // The window is already there and works. Only its look comes in.
    bool MenuArrives(Moment moment,bool quiet=false){
        if(!IsVisible || MenuStyleNow() is not {} style)return false;
        try{
            var light=menuLight??=NewMenuLight();
            light.Play(new(style,moment,Spots,(look,toPixels)=>{
                PanelRoot.Opacity=look.Opacity;
                if(look.Shape==null){PanelRoot.Clip=null;return;}
                var origin=PanelRoot.PointFromScreen(new(toPixels.OffsetX,toPixels.OffsetY));var unit=PanelRoot.PointFromScreen(new(toPixels.OffsetX+1000,toPixels.OffsetY));
                double k=(unit.X-origin.X)/1000*toPixels.M11;
                var shape=look.Shape.CloneCurrentValue();shape.Transform=new MatrixTransform(k,0,0,k,origin.X,origin.Y);PanelRoot.Clip=shape;
            },ShowAllOfMenu));
            if(!quiet)MenuSound(style,moment);
            return true;
        }catch(Exception e) when(e is InvalidOperationException or ArgumentException or System.ComponentModel.Win32Exception){ShowAllOfMenu();return false;}
    }
    void ShowAllOfMenu(){PanelRoot.Clip=null;PanelRoot.Opacity=1;}
    // A picture of the menu or the bar goes away. The window itself is already changed or hidden.
    readonly record struct Before(ImageSource Picture,Pixels Where);
    Before? SeeBefore(){
        if(!IsVisible || Opacity<1 || check || fieldMode || !loaded || ReducedMotion || openingChoice.Menu==Openings.None)return null;
        try{
            menuLight?.Stop();SeeSpots();
            var where=OnScreen(PanelRoot);if(where.Width<1 || where.Height<1)return null;
            double k=VisualTreeHelper.GetDpi(this).DpiScaleX;
            var picture=new RenderTargetBitmap(where.Width,where.Height,96*k,96*k,PixelFormats.Pbgra32);picture.Render(PanelRoot);picture.Freeze();
            return new(picture,where);
        }catch(Exception e) when(e is InvalidOperationException or ArgumentException or System.Runtime.InteropServices.COMException or OutOfMemoryException){return null;}
    }
    bool MenuLeaves(Before? before,Moment moment){
        if(before is not {} was || MenuStyleNow() is not {} style)return false;
        try{
            // The window can be hidden by now, so the places are the ones it had.
            var area=System.Windows.Forms.Screen.FromRectangle(was.Where).WorkingArea;double k=VisualTreeHelper.GetDpi(this).DpiScaleX;
            MenuOverlay.Spots? Find(){
                if(IsVisible && mini)return Spots() is {} s?s with{Panel=was.Where}:null;
                Pixels At(double x,double y,double w,double h)=>new((int)(area.X+area.Width/2d+x*k),(int)(area.Y+y*k),(int)(w*k),(int)(h*k));
                var b=barSpot is {} seen && area.Contains(seen.Whole)?seen:(At(-100,159,200,36),At(-119,14,238,153),At(-119,14,238,181));
                return new(was.Where,b.Item1,b.Item2,b.Item3);
            }
            (menuLight??=NewMenuLight()).Play(new(style,moment,Find,null,()=>{},was.Picture,was.Where));
            MenuSound(style,moment);return true;
        }catch(Exception e) when(e is InvalidOperationException or ArgumentException or System.ComponentModel.Win32Exception){return false;}
    }
    MenuOverlay NewMenuLight(){var light=new MenuOverlay();Closed+=(_,_)=>light.Dispose();return light;}
    static readonly Dictionary<(string,Moment),short[]?> menuSounds=new();
    void MenuSound(MenuStyle style,Moment moment){
        // Not into an open microphone.
        if(!openingChoice.Sound || Live || mode is 1 or 3)return;
        if(!menuSounds.TryGetValue((style.Id,moment),out var pcm))menuSounds[(style.Id,moment)]=pcm=OpeningScore.Render(style,moment);
        if(pcm!=null)OpeningSound.Play(pcm);
    }
}
