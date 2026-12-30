using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;

namespace DrewOrbit;

// Dispatcher-owned, apart from Known. Nothing here is saved unless the person asks in this
// turn. Only typed words and the person's own voice reach this method: replies from the
// model, text read from the screen and resumed tasks never do.
public partial class Popup{
    // A property, because static fields of a class in several files start in no fixed order.
    static string MemoryFile=>Path.Combine(Folder,"memory-v2.bin");
    readonly MemoryStore memory=new(MemoryFile,true);
    (Guid Id,long At)? lastMemory;
    const string MemoryTrouble="I couldn’t read or change my memory. Open Settings, Memory and rules, to see why. Nothing was changed.";

    // The decrypted list stays in this process. An edit in Settings changes the file, which reloads it.
    readonly object knownGate=new();
    IReadOnlyList<MemoryItem> known=[];
    (DateTime Time,long Size) knownStamp;
    IReadOnlyList<MemoryItem> Known(){
        lock(knownGate){
            if(memoryOff)return [];
            try{
                var file=new FileInfo(MemoryFile);
                if(!file.Exists){known=[];knownStamp=default;return known;}
                var stamp=(file.LastWriteTimeUtc,file.Length);
                if(stamp!=knownStamp){known=memory.List();knownStamp=stamp;}
                return known;
            }
            // Going on without it is safer than using an old copy.
            catch(Exception ex) when(StorageProblem(ex)){known=[];knownStamp=default;return known;}
        }
    }
    void ReadyMemory(){
        Brain.Memories=(request,planning)=>PersonalMemory.Context(Known(),request,planning,!strangerAsked);
        Intent.OpenSite=OpenInChosenBrowser;
        Closed+=(_,_)=>DropWindowsQuestion();
    }

    // Turned off in the settings panel: nothing is saved or used, and the lines stay.
    bool memoryOff;
    const string MemoryIsOff="Memory is off. You can turn it on in my settings, under Memory.";
    // An untrained voice can be a video. It gets no saved facts unless someone at the PC clicks.
    volatile bool strangerAsked;

    // The waiting question is a WindowsOpen, like every other question. Taking, replacing or
    // dropping it closes the card, so a card on screen always belongs to the open question.
    string? MemoryTurn(ref string request,bool byVoice,ref WindowsOpen open){
        // Without a trained voice, anyone in the room or in a video could be speaking.
        bool sure=!byVoice || SpeakerFilter.Enabled;
        strangerAsked=!sure;
        var card=open.Card;
        // Any other reply is a new request, not an answer to look for further on.
        open=open with{Card=null};
        // "Don't ..." with a pause before the rest. The usual guard answers it.
        if(byVoice && Now<negativeUntil && ReferenceEquals(live,negativeSession))return null;
        string words=Actions.CommandText(request);
        if(card!=null){
            if(WindowsControl.YesNo(words)==false)return "Okay. Nothing was changed.";
            if(WindowsControl.YesNo(words)==true || WindowsControl.Heard(words)){
                AskCard(card);
                return "Please click the button on the card. I can’t take a yes in words for this.";
            }
        }
        var command=PersonalMemory.Parse(request);
        // After any other request, "undo that" is about the other request.
        if(command==null){lastMemory=null;return null;}
        // The off switch covers saving and using. Seeing the list and forgetting still work.
        if(memoryOff && command.Op==MemoryOp.Ask)return null;
        if(memoryOff && command.Op==MemoryOp.Remember)return MemoryIsOff+" Nothing was saved.";
        try{
            switch(command.Op){
                case MemoryOp.Refuse:
                    // Do not keep showing a password that was just said.
                    if(command.Text==PersonalMemory.NoSecrets)request="Remember something private";
                    return command.Text;
                case MemoryOp.Clarify:return command.Text;
                case MemoryOp.Remember:
                    if(sure)return SaveMemory(command);
                    AskMemory("Remember this?",command.Text,"Remember",()=>SaveMemory(command));
                    return "Click Remember to save it. Train your voice in Settings and I won’t need the click.";
                case MemoryOp.List:{
                    var items=memory.List().Where(i=>i.Kind is PersonalMemory.Fact or PersonalMemory.Rule).ToArray();
                    if(command.Text!=""){
                        items=PersonalMemory.Find(items,command.Text);
                        if(items.Length==0)return "I don’t remember anything about that.";
                    }
                    return Tell("Show what I remember?",PersonalMemory.Describe(items),items.Length==0 || sure);
                }
                case MemoryOp.Ask:
                    return PersonalMemory.Value(memory.List(),command.Text) is string value?Tell($"Show your {PersonalMemory.Key(command.Text)}?",$"Your {PersonalMemory.Key(command.Text)}: {value}",sure):
                        command.Kind=="sure"?"I don’t remember that. Say “remember that my "+command.Text+" is …”.":null;
                case MemoryOp.ForgetLast:{
                    var last=lastMemory is {} recentOne && Now-recentOne.At<120000?memory.List().FirstOrDefault(i=>i.Id==recentOne.Id):null;
                    if(last!=null)return ForgetMemory([last],sure);
                    // "Forget it" usually just means never mind.
                    return command.Text=="sure"?"Which one? Say “forget” and its words, or “what do you remember?”.":null;
                }
                case MemoryOp.Forget:{
                    var found=PersonalMemory.Find(memory.List(),command.Text);
                    if(found.Length==0)return command.Kind=="sure"?"I don’t remember anything like that.":null;
                    if(found.Length>1)return Tell("Show which entries fit?","Which one should I forget?\n"+string.Join("\n",found.Take(5).Select(i=>PersonalMemory.Shown(i.Text))),sure);
                    // "Forget the files" often just means never mind. One shared word is not enough to delete.
                    return ForgetMemory(found,sure && (command.Kind=="sure" || PersonalMemory.Exact(found[0],command.Text)));
                }
                case MemoryOp.Clear:{
                    var all=memory.List().Where(i=>i.Kind is PersonalMemory.Fact or PersonalMemory.Rule).ToArray();
                    if(all.Length==0)return "There is nothing to forget.";
                    // This can't be undone, so it always takes a click.
                    string count=all.Length==1?"1 fact or rule":all.Length+" facts and rules";
                    AskMemory("Forget everything?",count+" will be deleted. Private notes and reply preferences stay.","Forget all",()=>ForgetAll(all)??"I forgot all of it.");
                    return "Click Forget all to delete "+count+".";
                }
            }
        }catch(Exception ex) when(StorageProblem(ex)){return MemoryTrouble;}
        catch(InvalidOperationException ex){return ex.Message;}
        return null;
    }

    string Tell(string title,string answer,bool sure){
        if(sure)return answer;
        AskMemory(title,"Someone asked for this by voice.","Show",()=>answer);
        return "Click Show to see it. Train your voice in Settings and I won’t need the click.";
    }
    string? ForgetAll(IReadOnlyList<MemoryItem> all){
        int left=all.Count(i=>!memory.Delete(i.Id,i));
        lastMemory=null;
        return left==0?null:"Some entries had changed, so I left them. Ask again to see them.";
    }
    string SaveMemory(MemoryCommand command){
        // The same gate again, right before writing.
        if(PersonalMemory.Problem(command.Text,command.Kind) is string why)return why;
        var items=memory.List();
        var same=PersonalMemory.Same(items,command.Text,command.Kind);
        if(same?.Text==command.Text){lastMemory=(same.Id,Now);return "I already remember that.";}
        if(same!=null){
            if(!memory.Replace(same.Id,command.Text,false,same,command.Kind))return MemoryTrouble;
            lastMemory=(same.Id,Now);
        }else lastMemory=(memory.Add(command.Text,false,command.Kind).Id,Now);
        string saved=(same==null?"Saved: “":"Updated: “")+PersonalMemory.Shown(command.Text)+"”.";
        if(command.Kind==PersonalMemory.Fact)return saved+" Say “forget that” to remove it.";
        if(PersonalMemory.BrowserRule(command.Text) is {} browser)
            return saved+(BrowserPath(browser)!=null?$" New websites and searches open in {browser.Name}.":$" I can’t find {browser.Name} on this PC, so websites still open in your default browser.");
        return saved+" I’ll use it as a hint when I work out what you mean, so I may not follow it every time.";
    }
    string ForgetMemory(MemoryItem[] items,bool sure){
        var item=items[0];
        string Do(){
            if(!memory.Delete(item.Id,item))return "That entry had already changed. Nothing was deleted.";
            lastMemory=null;return "I forgot “"+PersonalMemory.Shown(item.Text)+"”.";
        }
        if(sure)return Do();
        AskMemory("Forget this?",item.Text,"Forget",Do);
        return "Click Forget to remove it.";
    }

    void AskMemory(string title,string text,string button,Func<string> run){
        MemoryCard? card=null;
        void Show(bool show){
            var old=card;card=null;old?.Close();
            if(!show)return;
            MemoryCard? next=null;
            next=card=new MemoryCard(title,text,button,CardSeconds,()=>{if(card==next)Accept();});
            // Declined, or the time is up: the question goes with its card.
            next.Closed+=(_,_)=>{if(card==next){card=null;windowsOpen=nothingOpen;}};
            next.Show();
        }
        void Accept(){
            DropWindowsQuestion();
            string reply;
            try{reply=run();}
            catch(Exception ex) when(StorageProblem(ex)){reply=MemoryTrouble;}
            catch(InvalidOperationException ex){reply=ex.Message;}
            // A running task keeps its own words on screen.
            if(session==null)Thread(title.TrimEnd('?'),reply);else Caption(reply);
        }
        AskCard(Show);
    }
    const int CardSeconds=60;
    void AskCard(Action<bool> card){Ask(nothingOpen with{Card=card},CardSeconds);card(true);}

    // "Open my editor" becomes "open Notepad", which then passes every normal check.
    string KnownName(string q){
        if(PersonalMemory.Rename(Known(),Actions.CommandText(q)) is not string named)return q;
        // With an online provider, only what opens on this PC without asking the model. Anything
        // else goes on in the person's own words, and the saved value stays here.
        if(brain.Online!=null && !OpensHere(named["open ".Length..]))return q;
        // Keep the saved value out of the next model request.
        windowsPrivate=true;
        return named;
    }
    static bool OpensHere(string name)=>Intent.DirectApp(name) || Apps.Has(name) || Intent.Sites.ContainsKey(name);
    async Task<string?> OpenKnownFolder(string q,CancellationToken token){
        if(PersonalMemory.FolderRequest(Known(),Actions.CommandText(q)) is not {} wanted)return null;
        string? path;
        try{path=await Task.Run(()=>PersonalMemory.FindFolder(wanted.Value,UserPlaces()) is string found && LocalDrive(found)?found:null,token).WaitAsync(TimeSpan.FromSeconds(3),token);}
        catch(TimeoutException){path=null;}
        token.ThrowIfCancellationRequested();
        if(path==null)return $"I couldn’t find one folder on this PC for your {wanted.Name}. Add its full path in Settings, Memory and rules.";
        if(Navigate.IsChecked!=true)await Review(q,"Open the folder “"+PersonalMemory.Shown(path)+"”?","Open",token);
        await TaskCheckpoint(token);
        var explorer=new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe")){UseShellExecute=false};
        explorer.ArgumentList.Add(path);
        using(Process.Start(explorer)){}
        return "Opening your "+wanted.Name+".";
    }
    static bool LocalDrive(string path)=>Path.GetPathRoot(path) is {Length:>0} root && new DriveInfo(root).DriveType is DriveType.Fixed or DriveType.Removable;
    static Dictionary<string,string> UserPlaces(){
        static string At(Environment.SpecialFolder folder)=>Environment.GetFolderPath(folder);
        string home=At(Environment.SpecialFolder.UserProfile);
        string downloads=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders","{374DE290-123F-4565-9164-39C4925E467B}",null) as string??"";
        var places=new Dictionary<string,string>{["desktop"]=At(Environment.SpecialFolder.DesktopDirectory),["documents"]=At(Environment.SpecialFolder.MyDocuments),
            ["downloads"]=downloads==""?Path.Combine(home,"Downloads"):Environment.ExpandEnvironmentVariables(downloads),["pictures"]=At(Environment.SpecialFolder.MyPictures),
            ["videos"]=At(Environment.SpecialFolder.MyVideos),["music"]=At(Environment.SpecialFolder.MyMusic),["home"]=home};
        return places.Where(p=>p.Value!="").ToDictionary(p=>p.Key,p=>p.Value);
    }

    static string? BrowserPath(PersonalMemory.Browser browser){
        foreach(string root in new[]{"HKEY_CURRENT_USER","HKEY_LOCAL_MACHINE"})
            if((Registry.GetValue(root+@"\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\"+browser.Exe,"",null) as string)?.Trim('"') is {Length:>0} path && File.Exists(path))return path;
        return null;
    }
    // Only for a website the person asked for. False leaves it to the default browser.
    bool OpenInChosenBrowser(string url,string request){
        if(!Uri.TryCreate(url,UriKind.Absolute,out var address) || address.Scheme!="https")return false;
        try{
            if(PersonalMemory.BrowserFor(Known(),request) is not {} browser || BrowserPath(browser) is not string path)return false;
            var start=new ProcessStartInfo(path){UseShellExecute=false};
            start.ArgumentList.Add(address.AbsoluteUri);
            using(Process.Start(start)){}
            return true;
        }catch(Exception ex) when(ex is System.ComponentModel.Win32Exception or IOException or UnauthorizedAccessException or System.Security.SecurityException){return false;}
    }
}

// A click is the one answer that a voice in the room or in a video can't give.
sealed class MemoryCard : Window{
    internal MemoryCard(string title,string text,string button,int seconds,Action accept){
        Title=title;Width=360;SizeToContent=SizeToContent.Height;ResizeMode=ResizeMode.NoResize;
        WindowStyle=WindowStyle.ToolWindow;Topmost=true;ShowActivated=false;ShowInTaskbar=false;
        var yes=new Button{Content=button,Padding=new Thickness(14,6,14,6),Margin=new Thickness(0,0,8,0)};
        var no=new Button{Content="Don’t",Padding=new Thickness(14,6,14,6)};
        yes.Click+=(_,_)=>accept();no.Click+=(_,_)=>Close();
        var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,12,0,0)};
        row.Children.Add(yes);row.Children.Add(no);
        var panel=new StackPanel{Margin=new Thickness(16)};
        panel.Children.Add(new TextBlock{Text=title,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,6)});
        panel.Children.Add(new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap});
        panel.Children.Add(row);
        Content=panel;
        Loaded+=(_,_)=>{var area=SystemParameters.WorkArea;Left=area.Right-ActualWidth-16;Top=area.Bottom-ActualHeight-16;};
        var limit=new DispatcherTimer{Interval=TimeSpan.FromSeconds(seconds)};
        limit.Tick+=(_,_)=>Close();Closed+=(_,_)=>limit.Stop();limit.Start();
    }
}
