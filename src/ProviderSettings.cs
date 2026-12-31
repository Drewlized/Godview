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
    string chosen=Remote.OpenAI;
    List<(string Id,bool Vision)> choices=new();
    CancellationTokenSource? network;
    void LeaveProvider(){network?.Cancel();network=null;CloudKey.Clear();}
    void OnlineSettings(object? s,RoutedEventArgs e)=>ProviderPage(brain.Online?.Provider??Remote.OpenAI);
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
        CatalogTitle.Text=paid?chosen+" · costs money, billed to your key":chosen+" · free models";
        RefreshModels.Visibility=VisibleIf(router); BillingOff.Visibility=VisibleIf(chosen==Remote.Google);
        BillingOff.IsChecked=false;ShareScreen.IsChecked=false;TalkOnline.IsChecked=true;
        LimitRow.Visibility=VisibleIf(paid);
        if(paid){var spent=check?new("",0,OnlineBudget.Usual):OnlineBudget.Read();SpendLimit.Text=spent.Limit.ToString("0.##",System.Globalization.CultureInfo.InvariantCulture);SpendSoFar.Text=System.FormattableString.Invariant($"about ${spent.Spent:0.00} used so far");if(!check && OnlineBudget.Lost){SpendLimit.Clear();SpendSoFar.Text="I can’t read what was used. Type your limit again.";}}
        Disclosure.Text="The AI on this PC does everything first. Your questions go to "+chosen+" as text, never your sound. When it is stuck on a step, a picture of the window in front and its texts go there, at most three times for one request. Private browser windows and windows with a password box never do.";
        ForgetKey.Visibility=VisibleIf(!check && Remote.Restore(chosen)!=null);
        CloudStatus.Text=(brain.Online is {} on?"On: "+on+(brain.OnlineVision?", with windows.":", words only."):"Off. The AI on this PC answers.")+
            (ForgetKey.Visibility==Visibility.Visible?" A key is saved, so the field can stay empty.":"");
        ConnectCloud.IsEnabled=true;
        SetChoices(router?Remote.Bundled().ToList():chosen switch {
            Remote.OpenAI=>new(){("gpt-6.1-terra",true),("gpt-6-luna",true)},
            Remote.Claude=>new(){("claude-sonnet-4-6",true),("claude-opus-4-6",true),("claude-haiku-4-5",true)},
            _=>new(){(Remote.Flash,true)}});
        ConnectCloud.Content=paid?"Switch on · costs money per request":"Switch on";
        if(brain.Online is Remote r && r.Provider==provider){
            if(paid && !choices.Any(x=>x.Id==r.Model))CustomModel.Text=r.Model;
            TalkOnline.IsChecked=r.Talks;ShareScreen.IsChecked=r.AllowWindow && ShareScreen.IsEnabled;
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
        if(!ShareScreen.IsEnabled)ShareScreen.IsChecked=false;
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
        LeaveProvider();brain.Use(null);recent="";UpdateIdle();ProviderPage(chosen);
    }
    static bool paid(string provider)=>provider is Remote.OpenAI or Remote.Claude;
    void KeepLimit(){
        if(!check && paid(chosen) && double.TryParse(SpendLimit.Text.Trim().TrimStart('$').Replace(',','.'),System.Globalization.NumberStyles.AllowDecimalPoint,System.Globalization.CultureInfo.InvariantCulture,out double dollars))OnlineBudget.SetLimit(dollars);
    }
    void LimitTyped(object s,RoutedEventArgs e)=>KeepLimit();
    void RemoveKey(object s,RoutedEventArgs e){
        LeaveProvider();
        if(brain.Online?.Provider==chosen){brain.Use(null);recent="";UpdateIdle();}
        try{if(!check)Remote.Forget(chosen);ProviderPage(chosen);CloudStatus.Text="The key is deleted from this PC. To make it useless everywhere, delete it at "+chosen+" too.";}
        catch{CloudStatus.Text="I couldn’t delete the saved key.";}
    }
    async void TryConnection(object s,RoutedEventArgs e){
        if(network!=null || CloudList.SelectedIndex<0)return;
        if(chosen==Remote.Google && BillingOff.IsChecked!=true){CloudStatus.Text="Use a free-tier project with billing disabled. Godview cannot verify billing.";return;}
        string key=CloudKey.Password.Trim();
        if(key.Length==0 && !check)key=Remote.Restore(chosen)?.Secret??"";
        if(!Remote.KeyReads(key)){CloudStatus.Text="Enter the provider key here. Keep it out of chat.";return;}
        var item=choices[CloudList.SelectedIndex];
        var id=CustomModel.IsVisible && !string.IsNullOrWhiteSpace(CustomModel.Text)?CustomModel.Text.Trim():item.Id;
        if(ShareScreen.IsChecked!=true && TalkOnline.IsChecked!=true){CloudStatus.Text="Pick at least one: answer my questions, or help when stuck.";return;}
        if(paid(chosen) && !double.TryParse(SpendLimit.Text.Trim().TrimStart('$').Replace(',','.'),System.Globalization.NumberStyles.AllowDecimalPoint,System.Globalization.CultureInfo.InvariantCulture,out _)){CloudStatus.Text="Type the most it may cost in a month, such as 5.";return;}
        KeepLimit();
        bool sees=id==item.Id?item.Vision:Remote.Sees(id);
        if(ShareScreen.IsChecked==true && !sees){CloudStatus.Text="I don’t know whether that model reads pictures. Switch the windows off, or pick one from the list.";return;}
        var r=new Remote(chosen,id,sees,ShareScreen.IsChecked==true,key,TalkOnline.IsChecked==true);
        if(!r.Valid){CloudStatus.Text="Enter an ID for this provider.";return;}
        using var cancel=new CancellationTokenSource();network=cancel;
        CloudStatus.Text="Testing with a short greeting only…";ConnectCloud.IsEnabled=false;
        try{
            await r.Send(new(){new {role="user",content="Reply with OK."}},false,null,cancel.Token);
            if(cancel.IsCancellationRequested)return;
            if(!check)Remote.Save(r);
            brain.Use(r);recent="";UpdateIdle();ProviderPage(chosen); // Clears the field, too.
        }catch(Exception ex){if(!cancel.IsCancellationRequested)CloudStatus.Text=ex is System.IO.IOException && ex.Message.StartsWith(chosen)?ex.Message:"Connection failed. Check key, model or quota. No change.";}
        finally{if(network==cancel)network=null;ConnectCloud.IsEnabled=true;}
    }
}
