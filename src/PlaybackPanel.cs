using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace DrewOrbit;

public partial class Popup
{
    // Only questions about already captured speech. No spoken request may start capture.
    static bool AboutPlayback(string command)=>PlaybackPanel.RepeatCaption(command) || Regex.IsMatch(command,@"(?ix)^
        (?:(?:hey|please|can\s+you|could\s+you|would\s+you|tell\s+me)[,\s]+)*
        (?:
           (?:what|why|how|when|where|who|which|did|does|was|were|is|are|explain|translate|summari[sz]e|repeat|recap)\b
           .{0,140}\b(?:computer\s+audio|desktop\s+audio|system\s+audio|audio\s+captions|the\s+(?:speaker|presenter|narrator)|(?:in|from|on)\s+(?:the|this|that)\s+(?:video|recording|podcast|meeting|call|audio))\b |
           (?:what|why|how|when|where|who|which|did|does|can\s+you\s+repeat|repeat|explain|translate|summari[sz]e)\b
           .{0,100}\b(?:they|he|she)\s+(?:just\s+)?(?:say|said|mention|explain|mean|talking\s+about)\b
        )");
    PlaybackPanel? playbackPanel;
    void OpenPlayback(object sender,RoutedEventArgs args){
        if(playbackPanel!=null){playbackPanel.Activate();return;}
        CloseOptions();
        if(Options.IsVisible)return;
        var panel=new PlaybackPanel(voice,brain,()=>!standby && mode!=4 && IsVisible);
        panel.Owner=this;
        playbackPanel=panel;
        panel.Closed+=(_,_)=>playbackPanel=null;
        panel.Show();
    }
}

internal sealed class PlaybackPanel : Window
{
    internal readonly record struct Segment(long At,string Text,bool Gap);
    readonly Queue<Segment> recent=new();
    bool captionsChanged;
    internal static bool RepeatCaption(string question)=>Regex.IsMatch(Actions.CommandText(question),
        @"(?i)\A(?:repeat|read|show me|what was) (?:the )?(?:last|latest|most recent) (?:audio |desktop |computer audio )?caption\z");
    internal static (string Evidence,string? Direct) CaptionContext(string prompt,IEnumerable<Segment> history,long now){
        var duration=Regex.Match(prompt,@"(?i)\b(?:last|past|previous) (?:(?<n>[a-z0-9-]+(?: [a-z]+)?) )?(?<unit>seconds?|minutes?|hours?)\b");
        int seconds=45;
        if(duration.Success){
            int? n=duration.Groups["n"].Success?Actions.SpokenNumber(duration.Groups["n"].Value.ToLowerInvariant()):1;
            if(n is not (>=1 and <=45) || !duration.Groups["unit"].Value.StartsWith("sec",StringComparison.OrdinalIgnoreCase))
                return ("","I can use up to 45 seconds of recent captions. Please specify a number of seconds from 1 to 45.");
            seconds=n.Value;
        }
        var selected=history.Where(s=>now>=s.At && now-s.At<=seconds*1000 && !string.IsNullOrWhiteSpace(s.Text)).ToArray();
        if(selected.Length==0)return ("",$"I don’t have a caption ending in the last {seconds} seconds.");
        if(RepeatCaption(prompt)){
            var last=selected[^1];
            return ("",$"Latest caption, about {(now-last.At)/1000} seconds ago. “{last.Text}”");
        }
        string evidence=string.Join("\n",selected.Select(s=>
            $"{(s.Gap?"[Gap before this segment] ":"")}[ended {(now-s.At)/1000}s ago] {s.Text}"));
        return (evidence,null);
    }
    readonly TextBlock state=new(){Text="Off",TextWrapping=TextWrapping.Wrap,Foreground=Brushes.PaleTurquoise};
    readonly TextBlock captions=new(){TextWrapping=TextWrapping.Wrap,FontSize=16};
    readonly TextBlock answer=new(){TextWrapping=TextWrapping.Wrap,Foreground=Brushes.PaleTurquoise};
    readonly Button toggle=new(){Content="Start listening",Padding=new Thickness(14,7,14,7)};
    readonly Button ask=new(){Content="Ask locally",IsEnabled=false,Padding=new Thickness(12,6,12,6)};
    readonly TextBox question=new(){MaxLength=500,VerticalContentAlignment=VerticalAlignment.Center,Padding=new Thickness(7),Margin=new Thickness(0,0,8,0)};
    readonly DispatcherTimer clock=new(){Interval=TimeSpan.FromMilliseconds(500)};
    readonly ScrollViewer feed=new(){VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    readonly Voice voice;
    readonly Brain brain;
    readonly Func<bool> allowed;
    PlaybackListener? listener;
    CancellationTokenSource? listening;
    CancellationTokenSource? inquiry;

    public PlaybackPanel(Voice voice,Brain brain,Func<bool> allowed){
        this.voice=voice;this.brain=brain;this.allowed=allowed;
        Title="Godview · Computer audio";
        Width=510;Height=470;MinHeight=370;MinWidth=420;
        WindowStartupLocation=WindowStartupLocation.CenterOwner;
        Background=new SolidColorBrush(Color.FromRgb(11,20,32));
        Foreground=Brushes.WhiteSmoke;FontSize=14;
        var body=new DockPanel{Margin=new Thickness(18)};
        Content=body;
        void Add(UIElement element,Dock side){DockPanel.SetDock(element,side);body.Children.Add(element);}
        var header=new DockPanel();
        DockPanel.SetDock(toggle,Dock.Right);header.Children.Add(toggle);
        header.Children.Add(new TextBlock{Text="Computer audio",FontSize=21,VerticalAlignment=VerticalAlignment.Center});
        Add(header,Dock.Top);
        Add(new TextBlock{Text="Includes all apps and calls on the default output. Captions use local speech recognition and show the last 45 seconds. Stop to clear this panel.",TextWrapping=TextWrapping.Wrap,Foreground=Brushes.LightSteelBlue,Margin=new Thickness(0,10,0,8)},Dock.Top);
        Add(state,Dock.Top);
        var row=new DockPanel{Margin=new Thickness(0,10,0,0)};
        DockPanel.SetDock(ask,Dock.Right);row.Children.Add(ask);row.Children.Add(question);
        System.Windows.Automation.AutomationProperties.SetName(question,"Question about recent computer audio. Leave blank to summarize.");
        Add(row,Dock.Bottom);
        Add(new TextBlock{Text="Ask about recent speech or leave blank for a summary",FontSize=12,Foreground=Brushes.LightSteelBlue},Dock.Bottom);
        Add(new ScrollViewer{Content=answer,MaxHeight=100,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Margin=new Thickness(0,4,0,10)},Dock.Bottom);
        feed.Content=captions;feed.Margin=new Thickness(0,10,0,6);body.Children.Add(feed);
        toggle.Click+=(_,_)=>{if(listening==null)Start();else Stop();};
        ask.Click+=(_,_)=>Ask();
        question.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){e.Handled=true;Ask();}};
        PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){e.Handled=true;Close();}};
        StateChanged+=(_,_)=>{if(WindowState==WindowState.Minimized)Stop();};
        IsVisibleChanged+=(_,_)=>{if(!IsVisible)Stop();};
        Closed+=(_,_)=>Stop();
        clock.Tick+=(_,_)=>{if(!allowed())Stop();else Refresh();};
    }

    void Refresh(){
        while(recent.Count>0 && Environment.TickCount64-recent.Peek().At>45000){
            recent.Dequeue();captionsChanged=true;
        }
        if(captionsChanged){
            captions.Text=string.Join("\n",recent.Select(x=>x.Gap?"[Gap in captions] "+x.Text:x.Text));
            captionsChanged=false;
            feed.ScrollToEnd();
        }
        ask.IsEnabled=listening!=null && inquiry==null && brain.Online==null;
        ask.ToolTip=brain.Online!=null?"Select a local model to ask about playback.":"Only the visible transcript is used.";
    }

    public void Stop(string message="Off"){
        var active=listening;
        listening=null;listener=null;
        active?.Cancel();
        inquiry?.Cancel();inquiry=null;
        clock.Stop();recent.Clear();
        captions.Text=answer.Text=question.Text="";
        ask.IsEnabled=false;
        toggle.Content="Start listening";
        state.Text=message;
        Title="Godview · Computer audio";
    }

    async void Start(){
        if(!allowed()){state.Text="Leave standby or finish the current review first.";return;}
        var model=voice.WhisperModel=="default"?(voice.Language=="en"?"tiny.en":"large-v3-turbo"):voice.WhisperModel;
        if(!ModelInstaller.WhisperPresent(model)){
            state.Text="Install "+model+" in speech settings first.";return;
        }
        using var session=new CancellationTokenSource();
        listening=session;
        toggle.Content="Stop and clear";state.Text="Starting local captions…";
        Title="● Listening · Computer audio";
        clock.Start();
        try{
            Task Publish(long at,string status,string words,bool gap){
                if(session.IsCancellationRequested)return Task.CompletedTask;
                return Dispatcher.InvokeAsync(()=>{
                    if(listening!=session || session.IsCancellationRequested)return;
                    state.Text=status;
                    if(!string.IsNullOrWhiteSpace(words)){
                        recent.Enqueue(new(at,words[..Math.Min(800,words.Length)],gap));
                        captionsChanged=true;
                    }
                    Refresh();
                }).Task;
            }
            var receiver=listener=new PlaybackListener(voice);
            await Task.Run(()=>receiver.Listen(Publish,session.Token),session.Token);
        }catch(OperationCanceledException)when(session.IsCancellationRequested){}
        catch(Exception){
            if(listening==session)Stop("Stopped. Check the default audio output and local speech model, then restart.");
        }finally{if(listening==session)Stop();}
    }

    internal CancellationToken? Session=>listening?.Token;
    internal async Task<string> Explain(string prompt,Action<string> progress,CancellationToken token){
        if(listening==null || listener==null)return "Computer audio is off.";
        if(brain.Online!=null)return "Choose a local model to ask about computer audio.";
        if(inquiry!=null)return "I’m still answering the previous audio question.";
        using var work=CancellationTokenSource.CreateLinkedTokenSource(listening.Token,token);
        inquiry=work;ask.IsEnabled=false;
        answer.Text="Reading recent captions locally…";
        try{
            bool current;
            try{current=await listener.Flush().WaitAsync(TimeSpan.FromMilliseconds(1400),work.Token);}
            catch(TimeoutException){return answer.Text="The latest speech is still being transcribed. Please ask again shortly.";}
            work.Token.ThrowIfCancellationRequested();
            if(!current)return answer.Text="I missed the latest audio. Please replay that part and ask again.";
            Refresh();
            var context=CaptionContext(prompt,recent,Environment.TickCount64);
            if(context.Direct!=null)return answer.Text=context.Direct;
            var result=await brain.ExplainPlayback(prompt.Length==0?"Summarize the recent speech.":prompt,context.Evidence,
                text=>{if(inquiry==work){answer.Text=text;progress(text);}},work.Token);
            work.Token.ThrowIfCancellationRequested();
            return answer.Text=result;
        }catch(Exception)when(!work.IsCancellationRequested){
            return answer.Text="Local explanation unavailable. Check your local model.";
        }finally{if(inquiry==work){inquiry=null;Refresh();}}
    }
    async void Ask(){
        Refresh();
        if(!ask.IsEnabled || listening==null)return;
        try{await Explain(question.Text.Trim(),_=>{},listening.Token);}
        catch(OperationCanceledException){}
    }
}
