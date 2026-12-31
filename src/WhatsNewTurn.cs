using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
namespace DrewOrbit;

// After an update the small bar shows one line, once. A click opens two or three things to say, each with a short
// preview. No window of its own, nothing while the person talks, and nothing over a full-screen program.
public partial class Popup{
    static string NewsFile=>Path.Combine(Folder,"whats-new-seen.txt");
    NewThing[] news=[];                 // Not told yet.
    readonly NewsMoment newsMoment=new();
    Border? newsLine;StackPanel? newsPane;StackPanel? newsRows;WhatsNewPreview? newsPreview;Button? newsPlaying;
    bool newsReady,newsOpen,newsSaved;
    /// <summary>The page with the full list. Without one there is no button for it.</summary>
    partial void NewsPage(ref Action? open);

    void BeginNews(){
        WhatsNew.AbilityOn??=name=>NewAbilities.All.Any(a=>a.Name==name && a.Get());
        if(newsReady || check || fieldMode)return;
        newsReady=true;
        string? seen=null;
        try{if(File.Exists(NewsFile))seen=File.ReadAllText(NewsFile).Trim();}
        catch(Exception e) when(e is IOException or UnauthorizedAccessException){newsSaved=true;return;} // Better silent than every time.
        news=WhatsNew.Since(WhatsNew.All(),seen);
    }
    // Every quarter of a second while the app runs.
    void PollNews(){
        if(news.Length==0 || newsOpen)return;
        bool show=newsMoment.Look(NewsCalm,Now);
        if(newsMoment.Seen){
            NewsSeen();
            // Read, and then something else came up or its time is over: it doesn't come back.
            if(!show)news=[];
        }
        ShowNewsLine(show);
    }
    // Nobody talks, nothing runs, nothing waits for an answer and nothing else is written there.
    bool NewsCalm=>mini && loaded && IsVisible && !modal && !standby && session==null && mode is 0 or 1 && heard=="" && lastHeard=="" &&
        !newsOpen && !CardOpen && setupTitle==null && !startSaid.Contains(StartNeed.Files) && !waitsForAi && pausedTask==null && pendingTurns.Count==0 && Now>=quietUntil && floating?.Visible!=true &&
        floatingWords?.Visible!=true && CaptionPill.Visibility!=Visibility.Visible && Mouse.LeftButton!=MouseButtonState.Pressed &&
        quietDisplays.Length==0 && films.Now.Length==0;
    void NewsSeen(){
        if(newsSaved)return;
        newsSaved=true;
        try{File.WriteAllText(NewsFile,WhatsNew.Newest(WhatsNew.All()));}
        catch(Exception e) when(e is IOException or UnauthorizedAccessException){Flow(phrase,"what's new not saved: "+e.GetType().Name);}
    }
    void ShowNewsLine(bool on){
        if(!on){if(newsLine!=null)newsLine.Visibility=Visibility.Collapsed;return;}
        if(newsLine==null){
            var words=new TextBlock{FontSize=13,Foreground=Brush("#E2EBFA"),Text=WhatsNew.Line(news.Length)};
            newsLine=new Border{Background=Brush("#F2000000"),BorderBrush=Brush("#33FFFFFF"),BorderThickness=new(1),CornerRadius=new(14),Padding=new(13,5,13,6),
                Margin=new(0,5,0,0),HorizontalAlignment=HorizontalAlignment.Center,Cursor=Cursors.Hand,Child=words,Visibility=Visibility.Collapsed,ToolTip="Show them"};
            AutomationProperties.SetName(newsLine,words.Text);
            newsLine.MouseLeftButtonUp+=(_,e)=>{e.Handled=true;OpenNews(news);};
            Grid.SetRow(newsLine,2);Pill.Children.Add(newsLine);
        }
        if(newsLine.Visibility==Visibility.Visible)return;
        newsLine.Visibility=Visibility.Visible;Fade(newsLine);
    }
    /// <summary>Opens the things to try inside the card under the bar.</summary>
    void OpenNews(NewThing[] things){
        if(things.Length==0 || mode==4 || check || fieldMode)return;
        if(!mini)SetMini(true);
        NewsSeen();ShowNewsLine(false);
        if(newsPane==null)BuildNews();
        cardTimer.Stop();cardNote=false;cardAction=null;newsOpen=true;
        CardTitle.Text="New things you can say";CardTitle.ToolTip=null;
        CardAction.Visibility=Visibility.Collapsed;
        newsRows!.Children.Clear();newsPlaying=null;
        var tries=WhatsNew.Tries(things);
        foreach(var thing in tries)newsRows.Children.Add(NewsRow(thing));
        Action? page=null;NewsPage(ref page);
        if(page!=null && things.Length>tries.Length){
            var more=new Button{Content="Show all",FontSize=12,Padding=new(12,4,12,4),HorizontalAlignment=HorizontalAlignment.Right,Margin=new(0,6,4,0),Focusable=false};
            more.Click+=(_,_)=>{CloseNews();page();};newsRows.Children.Add(more);
        }
        newsPreview!.Accent=PillMic.Background is System.Windows.Media.SolidColorBrush b?b.Color:newsPreview.Accent;
        SyncCard();
        PlayNews(tries[0],(Button)((DockPanel)newsRows.Children[0]).Tag);
    }
    void BuildNews(){
        newsPreview=new(){Margin=new(0,4,4,6),HorizontalAlignment=HorizontalAlignment.Center};
        newsPreview.Ended+=()=>{if(newsPlaying!=null)newsPlaying.Content="\uE768";};
        newsRows=new();newsPane=new(){Visibility=Visibility.Collapsed};
        newsPane.Children.Add(newsPreview);newsPane.Children.Add(newsRows);
        CardStack.Children.Insert(1,newsPane);
    }
    DockPanel NewsRow(NewThing thing){
        var play=new Button{Style=(Style)FindResource("Symbol"),Content="\uE768",FontSize=12,Width=30,Height=30,Padding=new(0),Focusable=false,ToolTip="Play the example",Margin=new(6,0,2,0)};
        AutomationProperties.SetName(play,"Play the example for “"+thing.Say+"”");
        var words=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        words.Children.Add(new TextBlock{Text="“"+thing.Say+"”",FontSize=14,FontWeight=FontWeights.SemiBold,Foreground=Brush("#F1F7FF"),TextTrimming=TextTrimming.CharacterEllipsis});
        words.Children.Add(new TextBlock{Text=thing.Does,FontSize=12,Foreground=Brush("#9FB0C0"),TextWrapping=TextWrapping.Wrap});
        var row=new DockPanel{Margin=new(0,3,0,3),Background=System.Windows.Media.Brushes.Transparent,Cursor=Cursors.Hand,Tag=play};
        DockPanel.SetDock(play,Dock.Right);row.Children.Add(play);row.Children.Add(words);
        play.Click+=(_,_)=>PlayNews(thing,play);
        row.MouseLeftButtonUp+=(_,e)=>{e.Handled=true;PlayNews(thing,play);};
        return row;
    }
    void PlayNews(NewThing thing,Button play){
        if(newsPlaying==play && newsPreview!.Playing){newsPreview.Stop();return;}
        if(newsPlaying!=null)newsPlaying.Content="\uE768";
        newsPlaying=play;play.Content="\uE71A";
        newsPreview!.Play(thing,ReducedMotion);
    }
    // Also when a request begins or a question needs the place.
    void CloseNews(){
        if(!newsOpen)return;
        newsOpen=false;news=[];newsPreview?.Stop();SyncCard();
    }
    /// <summary>"What's new?" shows the newest ones again at any time. Null when the words ask for something else.</summary>
    string? NewsRequest(string q){
        if(!WhatsNew.Asks(q))return null;
        var things=WhatsNew.Latest(WhatsNew.All());
        if(things.Length==0)return "Nothing new since the last update.";
        // The answer has its place first. The card opens right after it.
        _=Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background,()=>{ClearCard();OpenNews(things);});
        return "Here is what you can say now.";
    }
}
