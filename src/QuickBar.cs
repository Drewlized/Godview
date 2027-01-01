using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;

namespace DrewOrbit;

public partial class Popup
{
    const int QuickStyle=3;
    bool QuickOrb=>Live || mode==1;
    bool InlineDraft=>mini && miniStyle==QuickStyle && boxOpen && !cardNote && !cardReview &&
        !newsOpen && !Live && mode==0 && session==null;

    void UpdateBarButton(){
        if(PillMic==null)return;
        bool busy=Live || mode!=0 || session!=null;
        string help=busy?"Stop task and voice · Esc":speechSetupNeeded?"Set up microphone speech models":hot?"Talk · "+combo:"Talk to Godview";
        PillMic.Content=busy?"\uE71A":speechSetupNeeded?"!":"\uE720";
        PillMic.Background=Brush(busy?"#E9FAFC":PillColor);
        PillMic.ToolTip=help;
        AutomationProperties.SetName(PillMic,help);
    }

    // Use the same task, microphone and editor in every layout. No preview text
    // from a private draft is ever copied onto the always-visible bar.
    void UpdateQuickBar(){
        if(TypeHere==null || PillMic==null)return;
        bool quick=miniStyle==QuickStyle;
        TypeHere.ToolTip=typeCombo==""?"Type to Godview":"Type to Godview · "+typeCombo;
        MiniArt.Visibility=VisibleIf(!quick || QuickOrb);
        TypeHere.MinWidth=quick && !QuickOrb && mode==0?206:0;
        PillTitle.TextAlignment=quick?TextAlignment.Left:TextAlignment.Center;
        TypeHere.HorizontalContentAlignment=quick?HorizontalAlignment.Left:HorizontalAlignment.Center;
        StopKeys.Visibility=VisibleIf(quick && (Live || mode!=0 || session!=null) && (cancelKey || IsActive));
        if(!quick)return;
        GlowMini.Visibility=Visibility.Collapsed;
        MiniArt.Width=SmallOrb.Width=104;
        MiniArt.Height=SmallOrb.Height=72;
        double art=QuickOrb?64:0;
        if(Pill.RowDefinitions[0].Height.Value!=art){
            Pill.RowDefinitions[0].Height=new GridLength(art);
            if(mini){Height=SmallHeight;if(!check && !fieldMode)PollDock();}
        }
        MiniBar.Margin=new Thickness(0,QuickOrb?-4:6,0,0);
        MiniBar.CornerRadius=new CornerRadius(22);
        MiniBar.Height=44;
        // Leave the stop button reachable even at the longest capture label.
        PillTitle.MaxWidth=CaptureLabel.Visibility==Visibility.Visible?124:250;
        if(!Live && mode==0 && session==null && PillTitle.Text is "Godview" or "Continue draft" or "Ask Godview")
            PillTitle.Text=Input.Text.Length>0?"Continue draft":"Ask Godview";
    }

    void TypeFromBar(object sender,RoutedEventArgs e){
        if(modal || Options.IsVisible || returning)return;
        if(boxOpen){Input.Focus();return;}
        AskToType();
    }

    bool ComposerEnter(ModifierKeys modifiers,bool repeat){
        // WPF inserts a line break at the selection and owns undo, IME and MaxLength.
        if(modifiers==ModifierKeys.Shift)return false;
        if(repeat || modifiers is not (ModifierKeys.None or ModifierKeys.Control))return true;
        string text=Input.Text.Trim();
        if(text.Length!=0)SubmitDraft(text,modifiers==ModifierKeys.Control);
        else if(Desktop.Typing.Open)_=FinishTyping();
        return true;
    }

    void SubmitDraft(string text,bool reopen){
        if(modal || !loaded || Options.IsVisible || returning)return;
        Input.Clear();
        if(session!=null && TakenBack(text,text,text,-(++typedId))){_=FinishTyping();return;}
        if(SteerTyped(text))return;
        ShowBox(false);
        Run(text,reopen:reopen);
    }
}
