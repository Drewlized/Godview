using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;

namespace DrewOrbit;
public partial class Popup
{
    string chosen=Remote.Router;
    List<(string Id,bool Vision)> choices=new();
    CancellationTokenSource? network;
    void LeaveProvider(){network?.Cancel();network=null;CloudKey.Clear();}
    void OnlineSettings(object? s,RoutedEventArgs e)=>Switch(3);
    void RouterPage(object s,RoutedEventArgs e)=>ProviderPage(Remote.Router);
    void GooglePage(object s,RoutedEventArgs e)=>ProviderPage(Remote.Google);
    void OpenPage(object s,RoutedEventArgs e)=>ProviderPage(Remote.OpenAI);
    void ClaudePage(object s,RoutedEventArgs e)=>ProviderPage(Remote.Claude);
    void ProviderPage(string provider){
        Switch(4);chosen=provider;
        bool router=chosen==Remote.Router;
        Mark(RouterTab,router);Mark(GoogleTab,chosen==Remote.Google);Mark(OpenTab,chosen==Remote.OpenAI);Mark(ClaudeTab,chosen==Remote.Claude);
        bool paid=chosen is Remote.OpenAI or Remote.Claude;
        CustomModel.Visibility=VisibleIf(paid);CustomModel.Clear();
        CatalogTitle.Text=paid?"Cloud · may cost money · optional ID below":"Cloud · free routes";
        RefreshModels.Visibility=VisibleIf(router); BillingOff.Visibility=VisibleIf(chosen==Remote.Google);
        BillingOff.IsChecked=false;ShareScreen.IsChecked=false;pictureChoice=null;
        Disclosure.Text="Chat and transcripts go online. Audio stays here. Screen access adds images and controls. If undecided, you’ll be asked on first use.";
        CloudStatus.Text=brain.Online==null?"Local active. Windows protects a saved key for this user.":"Active • "+brain.Online;
        ConnectCloud.IsEnabled=true;
        SetChoices(router?Remote.Bundled().ToList():chosen switch {
            Remote.OpenAI=>new(){("gpt-4.1-mini",true),("gpt-4.1",true),("gpt-5-mini",true)},
            Remote.Claude=>new(){("claude-sonnet-4-6",true),("claude-opus-4-6",true),("claude-haiku-4-5",true)},
            _=>new(){(Remote.Flash,true)}});
        ConnectCloud.Content=paid?"Test and use · API charges may apply":"Test and use";
        if(brain.Online is Remote r && r.Provider==provider){
            if(paid && !choices.Any(x=>x.Id==r.Model))CustomModel.Text=r.Model;
            CloudKey.Password=r.Secret;ShareScreen.IsChecked=r.AllowWindow && ShareScreen.IsEnabled;
        }
    }
    void SetChoices(List<(string Id,bool Vision)> items){
        choices=items;
        CloudList.ItemsSource=choices.Select(x=>x.Id==Remote.Auto?"Auto  ·  Free router":x.Id.Replace(":free","")+(x.Vision?"  ·  Vision":"")).ToArray();
        CloudList.SelectedIndex=Math.Max(0,choices.FindIndex(x=>x.Id==brain.Online?.Model));
        ModelSelected(this,null);
    }
    void ModelSelected(object s,SelectionChangedEventArgs? e){
        int i=CloudList.SelectedIndex;
        if(i<0 || i>=choices.Count || ShareScreen==null)return;
        ShareScreen.IsEnabled=choices[i].Vision;
        ShareScreen.IsChecked=ShareScreen.IsEnabled && (pictureChoice ??
            (brain.Online is {} current && current.Provider==chosen && current.AllowWindow));
    }
    void GetKey(object s,RoutedEventArgs e){
        try{Process.Start(new ProcessStartInfo(chosen==Remote.OpenAI?"https://platform.openai.com/api-keys":chosen==Remote.Claude?"https://platform.claude.com/settings/keys":chosen==Remote.Router?"https://openrouter.ai/settings/keys":"https://aistudio.google.com/apikey"){UseShellExecute=true})?.Dispose();}
        catch{CloudStatus.Text="Could not open the browser.";}
    }
    async void ReloadModels(object s,RoutedEventArgs e){
        network?.Cancel();using var cancel=new CancellationTokenSource();network=cancel;
        CloudStatus.Text="Checking current free models…";
        try{
            var list=await Remote.Catalog(cancel.Token);
            if(!cancel.IsCancellationRequested){SetChoices(list);CloudStatus.Text=$"{list.Count-1} free entries plus automatic routing.";}
        }catch{if(!cancel.IsCancellationRequested)CloudStatus.Text="Catalog unavailable. Kept the built-in list.";}
        finally{if(network==cancel)network=null;}
    }
    void Disconnect(object s,RoutedEventArgs e){
        LeaveProvider();brain.Use(null);recent="";
        try{if(!check)Remote.Save(null);ProviderPage(chosen);CloudStatus.Text="Local active. Saved connection removed.";}
        catch{CloudStatus.Text="Local active. Could not remove saved connection.";}
    }
    async void TryConnection(object s,RoutedEventArgs e){
        if(network!=null || CloudList.SelectedIndex<0)return;
        if(chosen==Remote.Google && BillingOff.IsChecked!=true){CloudStatus.Text="Use a free-tier project with billing disabled. Godview cannot verify billing.";return;}
        string key=CloudKey.Password.Trim();
        if(key.Length<12 || key.Any(char.IsWhiteSpace)){CloudStatus.Text="Enter the provider key here. Keep it out of chat.";return;}
        var item=choices[CloudList.SelectedIndex];
        var id=CustomModel.IsVisible && !string.IsNullOrWhiteSpace(CustomModel.Text)?CustomModel.Text.Trim():item.Id;
        var current=brain.Online;
        bool pending=pictureChoice==null && (current==null || current.Provider!=chosen || current.WindowChoicePending);
        var r=new Remote(chosen,id,item.Vision,ShareScreen.IsChecked==true,key){WindowChoicePending=pending};
        if(!r.Valid){CloudStatus.Text="Enter an ID for this provider.";return;}
        using var cancel=new CancellationTokenSource();network=cancel;
        CloudStatus.Text="Testing with a short greeting only…";ConnectCloud.IsEnabled=false;
        try{
            await r.Send(new(){new {role="user",content="Reply with OK."}},false,null,cancel.Token);
            if(cancel.IsCancellationRequested)return;
            if(!check)Remote.Save(r);
            brain.Use(r);recent="";CloudStatus.Text="Connected • "+r;
        }catch(Exception ex){if(!cancel.IsCancellationRequested)CloudStatus.Text=ex is System.IO.IOException && ex.Message.StartsWith(chosen)?ex.Message:"Connection failed. Check key, model or quota. No change.";}
        finally{if(network==cancel)network=null;ConnectCloud.IsEnabled=true;}
    }
}
