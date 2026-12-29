using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace DrewOrbit;

// Hardware probes never send the transcript to the assistant or desktop router.
internal static class AudioHardwareCheck
{
    internal const string Phrase="the sky is blue";
    internal const string Playback="Godview audio check. The sky is blue.";
    internal sealed record Evidence(int InputLevels,int OutputLevels,long FirstPacketMs,long TotalMs);

    // Output callbacks prove delivery to the player, not audibility.
    internal static async Task<bool> Confirm(Task<bool> answer,Action verifyEndpoints,CancellationToken token)
    {
        if(!await answer.WaitAsync(token).ConfigureAwait(false))return false;
        await Task.Run(verifyEndpoints,token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        return true;
    }

    internal static async Task<Evidence> Run(
        Func<Action<float>,CancellationToken,Task<string>> listen,
        Func<Action<float>,CancellationToken,Task> speak,
        Action verifyEndpoints,Action<string> report,CancellationToken token)
    {
        void Check(){token.ThrowIfCancellationRequested();verifyEndpoints();token.ThrowIfCancellationRequested();}
        Check();
        int packets=0,input=0,output=0,invalid=0;
        long first=-1;
        var watch=Stopwatch.StartNew();
        report("Opening microphone…");
        var decoded=await listen(level=>{
            // ListenAsync appends a zero reset. It must never count as signal.
            if(Interlocked.Increment(ref packets)==1){
                Interlocked.Exchange(ref first,watch.ElapsedMilliseconds);
                report("Listening · Say “The sky is blue” once, then pause.");
            }
            if(!float.IsFinite(level)||level<0)Interlocked.Increment(ref invalid);
            else if(level>0)Interlocked.Increment(ref input);
        },token).ConfigureAwait(false);
        Check();
        // ListenAsync sends one trailing reset even when capture produced no usable audio.
        if(packets<2)throw new IOException("No microphone packets arrived. Check the selected input and microphone access.");
        if(invalid>0)throw new IOException("The microphone returned invalid level readings. Reselect the input and retry.");
        if(input==0)throw new IOException($"Received {packets-1} microphone packets, first at {first} ms. All levels were below the meter threshold. Check the selected microphone and mute state.");
        if(AudioSetup.WordEdits(Phrase,decoded)!=0)
            throw new IOException("Microphone signal received. Phrase mismatch. Say “The sky is blue” once in English and pause.");
        report("Microphone and phrase passed · Playing the selected voice…");
        Check();
        await speak(level=>{
            if(float.IsFinite(level)&&level>0)Interlocked.Increment(ref output);
        },token).ConfigureAwait(false);
        Check();
        if(output==0)throw new IOException("No audio reached the output stream. Check the selected voice and speakers.");
        return new(input,output,first,watch.ElapsedMilliseconds);
    }
}

public sealed partial class AudioSetup
{
    readonly Button runHardware=Button("Test microphone, recognition and voice",true);
    readonly TextBlock hardwareHint=Text("",13,dim);
    readonly System.Windows.Controls.Primitives.UniformGrid answerRow=new(){Columns=2,Visibility=Visibility.Collapsed};
    CancellationTokenSource? hardwareRun;
    TaskCompletionSource<bool>? heard;
    string? stopReason;

    void AddHardwareCheck(StackPanel panel)
    {
        hardwareHint.TextWrapping=TextWrapping.Wrap;
        hardwareHint.Margin=new Thickness(0,6,0,4);
        hardwareHint.Text=$"Select named devices. Say “The sky is blue” when prompted. Voice: {voice.Selected}. Local only. No recording saved or commands run.";
        AutomationProperties.SetLiveSetting(hardwareHint,System.Windows.Automation.AutomationLiveSetting.Polite);
        runHardware.Margin=new Thickness(0,10,0,0);
        runHardware.Click+=async (_,_)=>await CheckHardware();
        var yes=Button("I heard it",true);
        var no=Button("No sound");
        yes.Click+=(_,_)=>heard?.TrySetResult(true);
        no.Click+=(_,_)=>heard?.TrySetResult(false);
        answerRow.Children.Add(yes);
        answerRow.Children.Add(no);
        panel.Children.Add(runHardware);
        panel.Children.Add(hardwareHint);
        panel.Children.Add(answerRow);
    }

    void StopHardwareCheck(string reason)
    {
        if(hardwareRun is not {} current)return;
        if(!closed){runHardware.IsEnabled=false;hardwareHint.Text="Stopping audio check…";}
        stopReason=reason;
        _=current.CancelAsync();
    }

    async Task CheckHardware()
    {
        if(hardwareRun!=null){StopHardwareCheck("Audio check cancelled.");return;}
        if(closed||processing||speaking!=null||capture!=null)return;
        var source=mic;
        var destination=speakers;
        string selected=voice.Selected,model=ChosenModel;
        void Message(string text,bool warning=false)
        {
            if(closed)return;
            hardwareHint.Foreground=warning?amber:cyan;
            hardwareHint.Text=text;
        }
        if(string.IsNullOrEmpty(source.Id)||string.IsNullOrEmpty(destination.Id)||
           source.Index<0||destination.Index<0){
            Message("Choose a named microphone and speakers above. Windows default cannot confirm which devices were tested.",true);
            return;
        }
        if(language.SelectedIndex!=Array.IndexOf(Voice.Languages,"en")){
            Message("Choose English under Speech language for this test.",true);return;
        }
        if(!ModelInstaller.ComponentPresent("vad")||
           (model=="default" ? !ModelInstaller.ComponentPresent("parakeet")||!ModelInstaller.WhisperPresent("tiny.en")
                             : !ModelInstaller.WhisperPresent(model))){
            Message("Open Speech setup below and install the selected recognition models.",true);return;
        }
        if(!Voice.IsVoiceAvailable(selected)){
            Message("Choose an installed voice in Settings or install its voice pack.",true);return;
        }
        using var run=hardwareRun=new CancellationTokenSource(TimeSpan.FromSeconds(90));
        var token=run.Token;
        stopReason=null;
        processing=true;
        State();
        runHardware.Content="Stop audio check";
        bool complete=false;
        try
        {
            void Verify()
            {
                if(RequireDevice(true,source.Id)!=source.Index||RequireDevice(false,destination.Id)!=destination.Index)
                    throw new IOException("Audio device changed. Reselect both devices and retry.");
                if(voice.Selected!=selected||!Voice.IsVoiceAvailable(selected))
                    throw new IOException("Voice changed or unavailable. Retry the check.");
            }
            void Progress(string message)=>Dispatcher.BeginInvoke(new Action(()=>{
                if(hardwareRun==run&&!token.IsCancellationRequested&&heard==null)Message(message);
            }));
            using var test=new Voice{Selected=selected,Speed=voice.Speed,Gain=(float)gain.Value,
                Language="en",WhisperModel=model,AcceptSpeaker=voice.AcceptSpeaker};
            test.BindDevices(source.Index,destination.Index,(isInput,index)=>{
                int current=RequireDevice(isInput,isInput?source.Id:destination.Id);
                if(index!=current)throw new IOException("Selected device moved. Reselect it and retry.");
                return index;
            });
            test.Transcribing+=()=>Progress("Microphone captured · Recognizing locally…");
            var evidence=await Task.Run(()=>AudioHardwareCheck.Run(test.ListenAsync,
                (level,ct)=>test.SpeakAsync(AudioHardwareCheck.Playback,level,ct),Verify,Progress,token),token);
            token.ThrowIfCancellationRequested();
            heard=new(TaskCreationOptions.RunContinuationsAsynchronously);
            answerRow.Visibility=Visibility.Visible;
            Message($"Mic and phrase passed. Did you hear {selected} through {destination.Name}?");
            answerRow.BringIntoView();
            bool audible=await AudioHardwareCheck.Confirm(heard.Task,Verify,token);
            token.ThrowIfCancellationRequested();
            if(!audible){Message("Playback unconfirmed. Check speaker volume and routing, then retry.",true);return;}
            Message($"Passed · {source.Name} · English ({model}) · {selected} heard on {destination.Name}. First packet {evidence.FirstPacketMs} ms · test {evidence.TotalMs/1000d:0.0} s.");
            complete=true;
        }
        catch(OperationCanceledException){Message(stopReason??"Audio check timed out or was interrupted. Retry.",true);}
        catch(Exception error){Message("Check failed · "+error.GetBaseException().Message,true);}
        finally
        {
            hardwareRun=null;
            heard=null;
            processing=false;
            if(!closed){
                answerRow.Visibility=Visibility.Collapsed;
                runHardware.Content=complete?"Test audio again":"Retry audio check";
                State();
            }
        }
    }
}
