using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace DrewOrbit;

// The floating answer's style and speed in Settings. A change shows a short sample.
public partial class Popup{
    ReplyChoice replyChoice=new();
    bool restoringReply;
    DispatcherTimer? replySample;

    void RestoreReply(Pref p){replyChoice=ReplyChoice.Checked(p.Floating);ShowReplyChoice();}
    void ShowReplyChoice(){
        restoringReply=true;
        try{FloatSpeed.Value=replyChoice.Speed;}finally{restoringReply=false;}
        FloatSpeedLabel.Text="Writing speed   "+replyChoice.Speed.ToString("0.00")+"×";
        foreach(Button button in FloatStyles.Children)Mark(button,(string)button.Tag==replyChoice.Look);
    }
    bool SaveReply(ReplyChoice choice){
        replyChoice=ReplyChoice.Checked(choice);ShowReplyChoice();
        MarkPreferenceRecoveryAuthorized();
        return Save();
    }
    void ChooseFloatStyle(object sender,RoutedEventArgs e){
        SaveReply(replyChoice with{Look=(string)((Button)sender).Tag});SampleSoon();
    }
    void FloatSpeedChanged(object sender,RoutedEventArgs e){
        // The window sets the slider while it is being built. Only a change by the person counts.
        if(!loaded || restoringReply)return;
        // The sample and the file wait until the slider rests.
        replyChoice=ReplyChoice.Checked(replyChoice with{Speed=Math.Round(FloatSpeed.Value,2)});
        FloatSpeedLabel.Text="Writing speed   "+replyChoice.Speed.ToString("0.00")+"×";
        SampleSoon();
    }
    void SampleSoon(){
        if(replySample==null){
            replySample=new(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(350)};
            replySample.Tick+=(_,_)=>{
                replySample.Stop();SaveReply(replyChoice);
                if(!check && !standby && mode==0 && IsVisible)FloatReply("This is how answers look now.",true);
            };
        }
        replySample.Stop();replySample.Start();
    }
}
