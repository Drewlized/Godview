using System;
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
    bool cardNote,cardReview,cardReady,boxPlaced,inlinePlaced;
    Action? cardAction;
    bool CardOpen=>mini && (cardNote || cardReview || boxOpen || newsOpen);
    double SmallHeight=>(miniStyle==QuickStyle?(QuickOrb?176:112):miniStyle==2?135:miniStyle==0?249:259)+(CardOpen && !InlineDraft?CardRoom+(boxOpen?64:0):0);

    // A running task reports its steps. They never take away a question that still waits for yes or no.
    bool HeardWaits=>heardOpen is {} open && cardNote && cardAction!=null && Now-open.Asked<=HeardMs;
    partial void UpdateHeardHint(string hint){
        if(HeardWaits && mode!=4)CardText.Text=hint;
    }
    void CardFor(string question,string answer){
        if(HeardWaits && mode!=4)return;
        heardOpen=null;cardAction=null;
        cardReview=mode==4;
        bool spoken=Speak.IsChecked==true;
        cardNote=!cardReview && SmallBar.NeedsCard(answer,spoken);
        // The answer floats. A question keeps its card, so that it can be read in peace.
        if(cardNote && !SmallBar.Asks(answer) && FloatReply(answer))cardNote=false;
        else if(!Live && !cardNote && !cardReview)FloatReply(answer);
        if(cardReview || cardNote)FillCard(question,answer,SmallBar.Lifetime(answer,spoken));
        SyncCard();
    }
    void FillCard(string title,string text,int lifetime){
        heardOpen=null;cardAction=null; // Another card ends the question.
        CloseNews();
        CardTitle.Text=title;CardTitle.ToolTip=title;
        CardText.Text=text.Trim();CardScroll.ScrollToTop();
        if(CardAction.IsKeyboardFocusWithin)ReturnCardFocus();
        CardAction.Visibility=Visibility.Collapsed;
        if(!cardReady){cardReady=true;cardTimer.Tick+=(_,_)=>CardTick();Closed+=(_,_)=>cardTimer.Stop();}
        cardTimer.Stop();
        // A review has its own time limit.
        if(!cardReview){cardTimer.Interval=TimeSpan.FromMilliseconds(lifetime);cardTimer.Start();}
    }
    void ReturnCardFocus(){
        if(boxOpen && Input.IsVisible && Input.Focus())return;
        if(!TypeHere.Focus())Keyboard.ClearFocus();
    }
    void CardTick(){
        if(cardNote && (SmallCard.IsMouseOver || (!cardReview && mode!=4 && heardOpen==null &&
            (CardAction.IsKeyboardFocusWithin || CardClose.IsKeyboardFocusWithin)))){cardTimer.Interval=TimeSpan.FromSeconds(3);return;}
        ClearCard();
    }
    // One message with one button, for a problem that needs a settings page.
    void Notice(string title,string text,string button,Action action){
        if(mode==4){Caption("Answer the question first.");return;} // Never replace the words beside an Approve button.
        cardReview=false;cardNote=true;
        FillCard(title,text,45000);
        cardAction=action;CardAction.Content=button;CardAction.Visibility=Visibility.Visible;
        Caption(text);SyncCard();
    }
    void ClearCard(bool invoking=false){if(!invoking)heardOpen=null;cardTimer.Stop();cardNote=false;cardAction=null;SyncCard();}
    void CloseCard(object s,RoutedEventArgs e){
        if(newsOpen){CloseNews();return;}
        if(cardNote || !boxOpen){DropWindowsQuestion();ClearCard();return;} // Closing the card is a no.
        Input.Clear();
        if(Desktop.Typing.Open)_=FinishTyping();else ShowBox(false);
    }
    void CardActionClick(object s,RoutedEventArgs e){var action=cardAction;ClearCard(invoking:true);action?.Invoke();}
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
        if((CardClose.IsKeyboardFocusWithin && (!open || cardReview || InlineDraft)) ||
           (CardAction.IsKeyboardFocusWithin && (!open || !cardNote)))ReturnCardFocus();
        CardClose.Visibility=VisibleIf(!cardReview);
        CardScroll.Visibility=VisibleIf(cardNote || cardReview);
        if(newsPane!=null)newsPane.Visibility=VisibleIf(newsOpen);
        // With only the text box open, the title line carries the caption.
        if(boxOpen && !cardNote && !cardReview && !newsOpen){
            CardAction.Visibility=Visibility.Collapsed;
            CardTitle.ToolTip=null;
            CardTitle.Text=Now<quietUntil?PillText.Text:"Type to Godview";
        }
        if(open){CaptionPill.Visibility=Visibility.Collapsed;ShowNewsLine(false);}
        bool shown=SmallCard.Visibility==VisibleIf(open);
        bool inline=InlineDraft;
        if(shown && boxPlaced==boxOpen && inlinePlaced==inline)return;
        if(inlinePlaced!=inline){
            // Edit in place while idle. Bring status and the stop control back
            // immediately for tasks, questions and microphone sessions.
            inlinePlaced=inline;
            MiniBar.Visibility=CardHeader.Visibility=VisibleIf(!inline);
            SmallCard.Padding=inline?new Thickness(0):new Thickness(14,8,10,12);
            SmallCard.BorderThickness=new(inline?0:1);
            SmallCard.Background=inline?System.Windows.Media.Brushes.Transparent:System.Windows.Media.Brushes.Black;
            if(boxOpen)Composer.Margin=inline?new Thickness(0):new Thickness(0,8,4,0);
        }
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
        Notice("Voice","Voice isn’t set up yet. It needs the speech models.","Set up voice",()=>ShowAudio(true));
    }
    // Going back to another app folds the menu away. Unsent text and open
    // settings stay where they are.
    void FoldMenu(){
        if(boxOpen && !IsActive && session==null && Input.Text.Trim().Length==0){ShowBox(false);return;}
        if(mini || modal || check || fieldMode || !loaded || !IsVisible || IsActive || Options.IsVisible || Input.Text.Trim().Length>0)return;
        SetMini(true);
    }
}
