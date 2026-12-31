using System;
using System.Threading;
using System.Threading.Tasks;
namespace DrewOrbit;

// "Start dictating", "write this down" and "answer him that I'm coming at six": what is said goes into the
// text box with the cursor until "stop writing". Nothing said in between is run, shown, logged or kept.
public partial class Popup
{
    const string WritingNow="Writing · say “stop writing” to end";
    const int QuietEnd=120000,BoxWait=30000,FixTime=30000;
    sealed class Writing(Dictation text,CancellationTokenSource mic,bool once)
    {
        internal readonly Dictation Text=text;internal readonly CancellationTokenSource Mic=mic,End=new();internal readonly bool Once=once;
        internal readonly SemaphoreSlim Changed=new(0);
        internal Desktop.DictationField? Field;internal Task Tail=Task.CompletedTask,Typing=Task.CompletedTask;
        internal CancellationTokenSource? Reading;internal long Last,Began;internal bool Talking;internal long HeardAt;internal string[] Heard=[];internal volatile bool Finish;internal int Letters;
    }
    Writing? writingNow;bool dropRest;
    Writing? writing{get=>writingNow;set{writingNow=value;ExactWords.Often=Streaming.Dictating=value is {Once:false};}}
    bool Dictating=>writing is {Once:false};

    /// <summary>What to say when this began a dictation, otherwise null.</summary>
    async Task<string?> DictationTurn(string q,CancellationToken token){
        if(live is not {} mic || standby || DictationStart.Of(q) is not {} ask)return null;
        string? refuse=null;
        var field=await Task.Run(()=>Desktop.DictationField.FindSoon(out refuse,token),token);
        string before=field==null?"":await Task.Run(()=>field.Before(300)??"",token);
        token.ThrowIfCancellationRequested();
        if(live!=mic)return null;
        // "Tell him …" without a box is a message for somebody. That goes the usual way. So does "text him …" while a
        // document is open: nobody means the document.
        if(ask.Once && (field==null || ask.Sends && field.Document))return null;
        if(refuse!=null)return refuse;
        DropDictation();
        var w=new Writing(new Dictation(before,voice.Dictated,q=>AssistantAddress.Named(q) || ForMicrophone(q),q=>StopWords(q)),mic,ask.Once){Field=field,Last=Now,Began=Now};
        writing=w;lastLive="";priorSpeech="";
        if(ask.Text!="")w.Text.Add(ask.Text);
        w.Text.OnlyCorrections=ask.Once;
        w.Typing=Task.Run(()=>TypeAlong(w));w.Changed.Release();
        Flow(phrase,"dictated writing began, box "+(field!=null));
        return field==null?"Click in the box where it should go. I’m listening.":ask.Once?"Written. I didn’t send it.":WritingNow;
    }
    // One at a time, off the window's thread. It types the newest text and watches the box in between.
    async Task TypeAlong(Writing w){
        DictationTypist? typist=null;long looked=0;int fixes=0,kept=0,fresh=0;string? why=null;
        try{
            while(!w.End.IsCancellationRequested){
                await w.Changed.WaitAsync(250,w.End.Token);
                while(w.Changed.Wait(0)){}
                bool last=w.Finish;
                if(w.Field==null){
                    if(Now-w.Began>BoxWait && !last){why="I didn’t find a box to write in.";break;}
                    if((w.Field=Desktop.DictationField.Find(out why))==null){if(last || why!=null)break;continue;}
                    w.Text.Place(w.Field.Before(300)??"");
                    _=Dispatcher.InvokeAsync(()=>{if(writing==w)Caption(WritingNow);});
                }
                if(typist==null){typist=new(w.Field);w.Field.Listen();}
                bool all=Now-looked>900;if(all)looked=Now;
                w.Field.Require(all);
                // A box that doesn't tell its text gets only finished sentences, and nothing is taken back there.
                bool blind=typist.Blind();
                typist.Update(blind?w.Text.Finished:w.Text.Text);w.Letters=typist.Typed;
                if(w.Text.Fixes is var now && now!=fixes){
                    fixes=now;blind=typist.Blind();if(blind)_=Dispatcher.InvokeAsync(()=>{if(live==w.Mic)Caption("I can’t see the text in this box, so please correct that there.");});
                    fresh=2;
                }
                // Said only for something the person asked for. A later reading of a word is not worth a sentence.
                if(fresh-->0 && typist.Kept!=kept && !blind){fresh=0;bool far=typist.Far;_=Dispatcher.InvokeAsync(()=>{if(live==w.Mic)Caption(far?"That is too far back for me to change in this app.":"You changed something there, so I left that text as it is.");});}
                kept=typist.Kept;
                if(last)break;
                if(Now-w.Last>(w.Once?FixTime:QuietEnd)){why=w.Once?null:"It was quiet for two minutes, so I stopped writing.";break;}
            }
        }catch(OperationCanceledException){}
        catch(DictationLeft e){why=e.Message;}
        catch(Exception e){why="I couldn’t go on writing there.";_=Dispatcher.InvokeAsync(()=>Flow(phrase,"dictated writing failed "+e.GetType().Name));}
        finally{w.Field?.Dispose();}
        _=Dispatcher.InvokeAsync(()=>Ended(w,why));
    }
    void Ended(Writing w,string? why){
        Flow(phrase,$"dictated writing ended, {w.Letters} letters");
        w.End.Cancel();
        if(writing!=w)return;
        writing=null;
        // The rest of this sentence was meant for the box. It must not run as a request.
        dropRest=w.Talking && !w.Once;
        if(why!=null && !w.Once && live==w.Mic)Caption(why);
    }
    void DropDictation(){dropRest=false;if(writing is not {} w)return;writing=null;w.Reading?.Cancel();w.End.Cancel();}
    // What was said before "stop writing" is still read and written.
    async void FinishDictation(Writing w,string? say=null){
        if(writing==w)writing=null;
        try{await w.Tail;}catch(Exception){}
        w.Finish=true;w.Changed.Release();
        if(say!=null && live==w.Mic)Caption(say);
    }
    bool DictationHears(string words){
        if(writing is not {} w)return false;
        if(w.Once)return false;
        if(!IsEcho(words)){if(words.Contains(' '))w.Reading?.Cancel();w.Last=w.HeardAt=Now;w.Heard=words.Split(' ',StringSplitOptions.RemoveEmptyEntries);w.Text.Hear(words);w.Changed.Release();}
        return true;
    }
    const int QuickAfter=2000;
    // The careful reader is slow on a busy PC. Until it comes back, the quick reader's words go on from where it was.
    // They are put right when it has read the whole sentence.
    void QuickWords(Writing w,string words){
        if(w.HeardAt==0)w.HeardAt=Now;
        if(Now-w.HeardAt<QuickAfter || IsEcho(words))return;
        if(Dictation.GoOn(w.Heard,Tidy(words)) is not {} all)return;
        w.Text.Hear(all);w.Changed.Release();
    }
    // These are about the microphone and not about the writing. They do what they always do.
    static bool ForMicrophone(string words)=>Actions.CommandText(words).ToLowerInvariant() is var q &&
        (SleepMic(q) || Steering.MicrophoneOff(q) || System.Text.RegularExpressions.Regex.IsMatch(q,@"^(?:stop listening|go to sleep|end (?:the )?(?:conversation|voice|session))$"));
    /// <summary>True when these words are for the box.</summary>
    bool DictationWords(string words,bool final,float[] samples,CancellationToken token){
        if(dropRest){
            if(final)dropRest=false;
            if(!StopWords(words) && !ForMicrophone(words))return true;
        }
        if(writing is not {} w)return false;
        if(w.Once){
            if(!final)return false;
            // "No" and "wait" alone are for GODVIEW at once. The correction may still follow.
            if(!StopWords(words) && !ForMicrophone(words) && (Halts(words) || words.Trim().Split(' ').Length==1))return false;
            if(StopWords(words) || ForMicrophone(words) || !Dictation.MayCorrect(words)){if(words.Trim()!="")DropDictation();return false;}
        }
        if(!final){if(!string.IsNullOrWhiteSpace(words)){w.Talking=true;w.Last=Now;QuickWords(w,words);}return true;}
        w.Talking=false;w.HeardAt=0;w.Heard=[];
        // A whole sentence that is a stop always wins, however long it is.
        if(ForMicrophone(words)){Flow(phrase,"dictated writing left");w.Text.Drop();FinishDictation(w);return false;}
        if(StopWords(words)){w.Reading?.Cancel();Flow(phrase,"dictated writing stopped");w.Text.Drop();FinishDictation(w,"Done writing.");return true;}
        if(samples.Length==0)return true;
        w.Last=Now;w.Text.Ended();
        bool mine=IsMine(words,samples);
        w.Tail=ReadDictation(w,w.Tail,words,samples,mine,halfWords,token);
        return true;
    }
    async Task ReadDictation(Writing w,Task prior,string words,float[] samples,bool mine,bool half,CancellationToken token){
        await prior;
        if(w.End.IsCancellationRequested)return;
        try{
            if(mine || SpeakerFilter.Enabled && !await Task.Run(()=>SpeakerFilter.Allow(samples),token)){w.Text.Skip();return;}
            long began=Now;
            var end=await Task.Run(()=>w.Text.Finish(samples,words),token);
            Flow(phrase,$"dictated part read in {Now-began}ms");
            if(w.End.IsCancellationRequested)return;
            w.Changed.Release();
            if(w.Text.ReadBack() is {} aloud)_=ReadBack(w,aloud,token);
            else if(w.Text.Asks && live==w.Mic)Caption("What should it say?");
            if(end==DictationEnd.None || half && end==DictationEnd.Request)return;
            FinishAfter(w,end==DictationEnd.Stop?"Done writing.":null);
            // "Send it" and "Godview, …" are requests like any other, with the same questions.
            if(end==DictationEnd.Request && live==w.Mic && !token.IsCancellationRequested){
                try{await w.Typing.WaitAsync(TimeSpan.FromSeconds(3),token);}catch(TimeoutException){}
                if(live!=w.Mic || token.IsCancellationRequested)return;
                if(SpeakerFilter.Enabled)QueueSpeakerFinal(words,samples,token,true,false);
                else{matching++;HandleWords(words,true,samples,token);}
            }
        }catch(OperationCanceledException){}
        catch(Exception e){w.Text.Skip();Flow(phrase,"dictated part failed "+e.GetType().Name);if(writing==w)Caption("I couldn’t read that sentence.");}
    }
    // "Read it back to me." The person asked for the voice, so it speaks even when spoken replies are off. Talking or
    // "stop" ends it, and what the microphone hears of it is not written.
    async Task ReadBack(Writing w,string text,CancellationToken token){
        if(live!=w.Mic || token.IsCancellationRequested)return;
        if(text==""){Caption("Nothing is written yet.");return;}
        w.Reading?.Cancel();
        using var mine=CancellationTokenSource.CreateLinkedTokenSource(token,w.End.Token);w.Reading=mine;
        echo=text;echoEnd=Now+1300;
        try{
            await voice.SpeakAsync(text,v=>{if(!mine.IsCancellationRequested)Orb.Input=SmallOrb.Input=v;w.Last=Now;},mine.Token);
        }catch(Exception) when(mine.IsCancellationRequested){}
        catch(Exception e){Flow(phrase,"dictated reading failed "+e.GetType().Name);if(live==w.Mic)Caption("I can’t play sound right now.");}
        finally{if(echo==text)echoEnd=Now+1200;if(w.Reading==mine)w.Reading=null;}
    }
    void FinishAfter(Writing w,string? say){
        if(writing==w)writing=null;
        w.Finish=true;w.Changed.Release();
        if(say!=null && live==w.Mic)Caption(say);
    }
}
