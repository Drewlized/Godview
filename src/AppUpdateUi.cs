using System;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Controls;

namespace DrewOrbit;

public partial class Popup
{
    CancellationTokenSource? appUpdateCheck;
    async void CheckGodviewUpdates(object sender,RoutedEventArgs e)
    {
        if(check || fieldMode || appUpdateCheck!=null || sender is not Button button)return;
        using var request=new CancellationTokenSource();
        appUpdateCheck=request;
        EventHandler closed=(_,_)=>request.Cancel();
        Closed+=closed;
        string previous=button.Content?.ToString()??"Check Godview updates";
        button.IsEnabled=false;button.Content="Checking Godview updates…";
        try
        {
            var result=await AppUpdates.CheckAsync(request.Token);
            if(request.IsCancellationRequested)return;
            string title="Godview · "+AppUpdates.InstalledVersion;
            if(result.ReleasePage!=null)
            {
                if(MessageBox.Show(this,result.Message+"\n\nOpen official release page?",title,MessageBoxButton.YesNo,MessageBoxImage.Information)==MessageBoxResult.Yes)
                {
                    using var browser=Process.Start(new ProcessStartInfo(result.ReleasePage.AbsoluteUri){UseShellExecute=true});
                }
            }
            else MessageBox.Show(this,result.Message,title,MessageBoxButton.OK,MessageBoxImage.Information);
        }
        catch(OperationCanceledException) when(request.IsCancellationRequested){}
        catch(Exception)
        {
            if(!request.IsCancellationRequested)
                MessageBox.Show(this,"Godview could not complete the update check. No installation changes were made.","Godview updates",MessageBoxButton.OK,MessageBoxImage.Warning);
        }
        finally
        {
            Closed-=closed;
            if(appUpdateCheck==request)appUpdateCheck=null;
            button.IsEnabled=true;button.Content=previous;
        }
    }
}
