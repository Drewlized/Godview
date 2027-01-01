using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace DrewOrbit;

public partial class Popup
{
    // Click distinguishes an explicit choice from the unchecked default of a new connection.
    bool? pictureChoice;
    void ChangeOnlinePicture(object sender,RoutedEventArgs e){
        // Never let an in-flight connection test restore an older choice.
        if(!ConnectCloud.IsEnabled && network!=null){
            network.Cancel();
            CloudStatus.Text="Screen choice changed. Test the connection again.";
        }
        bool allow=ShareScreen.IsChecked==true;
        pictureChoice=allow;
        if(brain.Online is not {} current || current.Provider!=chosen || !current.Vision)return;
        try{
            SetOnlinePicture(current,allow);
            CloudStatus.Text=allow?"Screen access is on for "+chosen+".":"Screen access is off for "+chosen+".";
        }catch{
            pictureChoice=null;
            ShareScreen.IsChecked=current.AllowWindow;
            CloudStatus.Text="Could not save screen access. The previous choice still applies.";
        }
    }

    void SetOnlinePicture(Remote current,bool allow){
        var next=current with{AllowWindow=allow,WindowChoicePending=false};
        if(!check && !fieldMode)Remote.Save(next);
        brain.Use(next);
        if(chosen==current.Provider && CloudPane.IsVisible){
            pictureChoice=allow;
            ShareScreen.IsChecked=allow && ShareScreen.IsEnabled;
        }
    }

    // Call for an explicit request before capturing either the provider selection or a frame.
    Task<bool> AllowOnlinePicture(CancellationToken token)=>Dispatcher.InvokeAsync(()=>{
        token.ThrowIfCancellationRequested();
        var selection=brain.Selection;
        var provider=selection.Provider;
        if(provider==null)return true;
        if(!provider.Vision)return false;
        if(!provider.WindowChoicePending)return provider.AllowWindow;
        if(modal || check || fieldMode || network!=null)return false;
        modal=true;
        try{
            string text="Allow "+provider.Provider+" to see your screen when needed for your requests?\n\n"+
                "Screen images and controls can include personal information. Your choice is saved for this provider. "+
                "Change it in Settings under “Online AI can see my screen”.";
            var answer=MessageBox.Show(this,text,"Screen access",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No);
            token.ThrowIfCancellationRequested();
            if(!ReferenceEquals(selection,brain.Selection))return false;
            bool allow=answer==MessageBoxResult.Yes;
            SetOnlinePicture(provider,allow);
            return allow;
        }finally{modal=false;}
    },System.Windows.Threading.DispatcherPriority.Normal,token).Task;

    int pictureSends;
    IDisposable? OnlinePictureIndicator(){
        if(!Dispatcher.CheckAccess())return Dispatcher.Invoke(OnlinePictureIndicator);
        if(!brain.OnlineVision)return null;
        pictureSends++;
        OnlinePictureBadge.Visibility=Visibility.Visible;
        return new PictureSend(this);
    }
    sealed class PictureSend(Popup popup):IDisposable{
        Popup? owner=popup;
        public void Dispose(){
            var window=Interlocked.Exchange(ref owner,null);
            if(window==null)return;
            void End(){
                if(--window.pictureSends==0)window.OnlinePictureBadge.Visibility=Visibility.Collapsed;
            }
            if(window.Dispatcher.CheckAccess())End();
            else window.Dispatcher.InvokeAsync(End);
        }
    }
}
