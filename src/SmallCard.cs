using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace DrewOrbit;

// The full menu opens only when the person chooses it. Reviews, questions and
// errors use a small card under the bar.
public partial class Popup
{
    const double CardRoom=360;
    readonly DispatcherTimer cardTimer=new();
    bool cardNote,cardReview,cardReady,boxPlaced;
    Action? cardAction;
    bool CardOpen=>mini && (cardNote || cardReview || boxOpen || newsOpen);
    double SmallHeight=>(miniStyle==2?135:miniStyle==0?249:259)+(CardOpen?CardRoom+(boxOpen?64:0):0);

    // A running task reports its steps. They never take away a question that still waits for yes or no.
    bool HeardWaits=>heardOpen is {} open && cardNote && cardAction!=null && Now-open.Asked<=HeardMs;
    void CardFor(string question,string answer){
        if(HeardWaits && mode!=4)return;
        heardOpen=null;cardAction=null;
        cardReview=mode==4;
        bool spoken=Speak.IsChecked==true && !Quiet;
        shown=(question,answer,spoken);
        cardNote=!cardReview && SmallBar.NeedsCard(answer,spoken);
        // The answer floats. A question keeps its card, so that it can be read in peace.
        if(cardNote && !SmallBar.Asks(answer) && FloatReply(answer))cardNote=false;
        else if(!Live && !cardNote && !cardReview)FloatReply(answer);
        if(cardReview || cardNote)FillCard(question,answer,SmallBar.Lifetime(answer,spoken));
        SyncCard();
    }
    void FillCard(string title,string text,int lifetime){
        heardOpen=null;cardAction=null;yesCard=false; // Another card ends the question.
        CloseNews();
        startCard=null;
        CardTitle.Text=title;CardTitle.ToolTip=title;
        CardText.Text=text.Trim();CardScroll.ScrollToTop();
        CardAction.Visibility=Visibility.Collapsed;
        if(!cardReady){cardReady=true;cardTimer.Tick+=(_,_)=>CardTick();Closed+=(_,_)=>cardTimer.Stop();}
        cardTimer.Stop();
        // A review has its own time limit.
        if(!cardReview){cardTimer.Interval=TimeSpan.FromMilliseconds(lifetime);cardTimer.Start();}
    }
    void CardTick(){
        if(cardNote && SmallCard.IsMouseOver){cardTimer.Interval=TimeSpan.FromSeconds(3);return;}
        ClearCard();
    }
    // One message with one button, for a problem that needs a settings page.
    void Notice(string title,string text,string button,Action action){
        if(mode==4){Caption("Answer the question first.");return;} // Never replace the words beside an Approve button.
        cardReview=false;cardNote=true;ownShown=false;
        FillCard(title,text,45000);
        cardAction=action;CardAction.Content=button;CardAction.Visibility=Visibility.Visible;
        Caption(text);SyncCard();
    }
    void ClearCard(bool invoking=false){if(!invoking)heardOpen=null;cardTimer.Stop();cardNote=ownShown=false;cardAction=null;startCard=null;SyncCard();}
    void CloseCard(object s,RoutedEventArgs e){
        if(newsOpen){CloseNews();return;}
        if(cardNote || !boxOpen){DropWindowsQuestion();StartDeclined();ClearCard();return;} // Closing the card is a no.
        Input.Clear();
        if(Desktop.Typing.Open)_=FinishTyping();else ShowBox(false);
    }
    void CardActionClick(object s,RoutedEventArgs e){var action=cardAction;ClearCard(invoking:true);
        // The click brought this card to the front. The window from before is the one the answer is about.
        previous=Desktop.TargetOrSeen(previous);GiveBackFront(previous);
        action?.Invoke();}
    void CaptionClick(object s,MouseButtonEventArgs e){
        if(HideSetupLine())return;
        if(mode==4 || PillText.ToolTip is not string {Length:>SmallBar.Caption} full)return;
        if(cardReview || HeardWaits)return;
        cardNote=true;
        FillCard("",full,SmallBar.Lifetime(full,false));SyncCard();
    }
    void SyncCard(){
        if(SmallCard==null)return;
        if(mode!=4)cardReview=false;
        bool open=CardOpen;
        CardClose.Visibility=VisibleIf(!cardReview);
        CardScroll.Visibility=VisibleIf(cardNote || cardReview);
        if(newsPane!=null)newsPane.Visibility=VisibleIf(newsOpen);
        // With only the text box open, the title line carries the caption.
        if(boxOpen && !cardNote && !cardReview && !newsOpen){
            CardAction.Visibility=Visibility.Collapsed;
            CardTitle.Text=Now<quietUntil?PillText.Text:"Type to Godview";
        }
        if(open){CaptionPill.Visibility=Visibility.Collapsed;ShowNewsLine(false);}
        bool shown=SmallCard.Visibility==VisibleIf(open);
        if(shown && boxPlaced==boxOpen)return;
        boxPlaced=boxOpen;
        SmallCard.Visibility=VisibleIf(open);
        if(open && !shown)Fade(SmallCard);
        if(mini){
            Height=SmallHeight;
            if(!check && !fieldMode)PollDock();
        }
    }
    // The same buttons and picture serve the menu and the card, so there is
    // only ever one Approve button.
    void PlaceReview(bool small){
        if(small==(ConfirmRow.Parent==CardStack))return;
        if(small){
            ThreadPane.Children.Remove(ConfirmRow);CardStack.Children.Add(ConfirmRow);
            Art.Children.Remove(ReviewTarget);CardStack.Children.Insert(1,ReviewTarget);
            ReviewTarget.MaxHeight=120;ReviewTarget.Margin=new(0,6,0,2);
        }else{
            CardStack.Children.Remove(ConfirmRow);ThreadPane.Children.Add(ConfirmRow);
            CardStack.Children.Remove(ReviewTarget);Art.Children.Add(ReviewTarget);
            ReviewTarget.MaxHeight=double.PositiveInfinity;ReviewTarget.Margin=new(16,0,16,0);
        }
    }
    void ShowBar(){
        if(modal)return;
        EndOpening();
        previous=Desktop.Target(previous);
        if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
        if(!IsVisible){
            SetMini(true);
            bool activate=ShowActivated;
            try{ShowActivated=false;Show();}finally{ShowActivated=activate;}
            MenuArrives(OpeningScore.MenuMoment.Show);
        }
        if(!Live && session==null)Caption("Right-click for settings.");
    }
    void AskForVoiceSetup(){
        if(mode==4){Caption("Answer the question first.");return;}
        if(!mini && IsVisible){ShowAudio(true);return;} // Pressed inside the open menu.
        ShowBar();
        if(startFilesOn){setupHidden=false;NoteCard("My speech files are still coming. You can type to me now.");return;}
        Notice("Voice","Voice isn’t set up yet. It needs the speech models.","Set up voice",()=>GetFiles(false,false));
    }
    // Going back to another app folds the menu away. Unsent text and open
    // settings stay where they are.
    void FoldMenu(){
        if(boxOpen && !IsActive && session==null && Input.Text.Trim().Length==0){ShowBox(false);return;}
        if(mini || modal || check || fieldMode || !loaded || !IsVisible || IsActive || Options.IsVisible || Input.Text.Trim().Length>0)return;
        // Windows may refuse to bring the menu to the front, for example when it was opened by voice while the
        // person works in another app. That is not the person leaving it. A press elsewhere is.
        if(Now-menuOpened<1500){WatchMenu();return;}
        SetMini(true);
    }
    long menuOpened=-10000;
    System.Windows.Threading.DispatcherTimer? menuWatch;
    uint menuFront;long menuWatched;
    // The lowest bit is a press since the last look. A tap on a touchpad can be shorter than the time between two looks.
    static bool PressedSince(){bool any=false;foreach(int key in new[]{1,2,4})any|=GetAsyncKeyState(key)!=0;return any;}
    void WatchMenu(){
        if(menuWatch==null){
            menuWatch=new(){Interval=TimeSpan.FromMilliseconds(50)};
            menuWatch.Tick+=(_,_)=>{
                if(mini || !IsVisible || IsActive){menuWatch.Stop();return;}
                // Every key is asked, so an old press never counts later.
                bool pressed=PressedSince();
                WindowOwner(GetForegroundWindow(),out uint front);
                uint under=0;if(pressed && DockArea.GetCursorPos(out var p))WindowOwner(WindowUnder(p),out under);
                // Nobody came to it: after half a minute without work and without the mouse on it, it goes by itself.
                if(mode is 2 or 4 || IsMouseOver)menuWatched=Now;
                if(!SmallBar.LeftMenu(menuFront,front,pressed,under,(uint)Environment.ProcessId) && Now-menuWatched<30_000)return;
                menuOpened=-10000;FoldMenu();
                if(front!=0)menuFront=front;menuWatched=Now;
            };
            Closed+=(_,_)=>menuWatch.Stop();
        }
        WindowOwner(GetForegroundWindow(),out menuFront);menuWatched=Now;
        menuWatch.Start();
    }
}
