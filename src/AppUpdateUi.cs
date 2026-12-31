using System;
using System.Diagnostics;
using System.IO;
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
        if(Edition.Test){MessageBox.Show(this,"This is a separate test copy. It never updates itself or your installed Godview.",Edition.Name,MessageBoxButton.OK,MessageBoxImage.Information);return;}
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
                string prompt=result.Asset is null?result.Message:
                    result.Message+"\n\nDownload the Windows x64 package and verify its SHA-256 in a private staging folder? This will not install it or change your current application.";
                if(result.Asset is null)prompt+="\n\nOpen the official release page?";
                if(MessageBox.Show(this,prompt,title,MessageBoxButton.YesNo,MessageBoxImage.Information)==MessageBoxResult.Yes)
                {
                    if(result.Asset is { } package)
                    {
                        string local=AppPaths.LocalDataRoot;
                        if(string.IsNullOrWhiteSpace(local)||!Path.IsPathFullyQualified(local))
                            throw new IOException("Windows did not provide an absolute local application data directory.");
                        string staging=Path.Combine(Path.GetFullPath(local),"Drew Orbit","Updates","staging");
                        string staged=await AppUpdates.DownloadVerifiedAsync(package,staging,request.Token);
                        if(request.IsCancellationRequested)return;
                        var open=MessageBox.Show(this,"The package was downloaded and its size and SHA-256 were verified. It is staged at:\n"+staged+"\n\nIt has not been installed. Open the official release page?",title,MessageBoxButton.YesNo,MessageBoxImage.Information);
                        if(open==MessageBoxResult.Yes)
                        {
                            using var browser=Process.Start(new ProcessStartInfo(result.ReleasePage.AbsoluteUri){UseShellExecute=true});
                        }
                    }
                    else
                    {
                        using var browser=Process.Start(new ProcessStartInfo(result.ReleasePage.AbsoluteUri){UseShellExecute=true});
                    }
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
