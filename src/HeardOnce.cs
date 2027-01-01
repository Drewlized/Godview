using System;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
namespace DrewOrbit;

// What happens to words that only one of the two speech readers caught, and to words that
// resemble GODVIEW's own voice. Nothing here ends without either the request or a reason.
public partial class Popup
{
    /// <summary>Sounds that a reader turns into words when nobody asked anything.</summary>
    internal static bool SmallTalk(string text)=>Regex.IsMatch(HeardWords(text),
        @"^(?:(?:uh|um|erm|hmm|mm|mhm|ah|oh|huh|ha|hey|the|a|and|i|you|to|it|so|with|of|like|okay|ok|yeah|yes|yep|no|nope|right|well|bye|hi|hello|wow|thank you|thanks|alright|all right)(?: |$))*$");
    static string HeardWords(string text)=>Regex.Replace(text.ToLowerInvariant().Replace("'","").Replace("’",""),@"[^\p{L}\p{N}]+"," ").Trim();

    void SubmitOnce(string text,Desktop.Pointing? point,int id){
        if(TakenBack(text,"","",id) || AnswerHeard(text,id))return;
        if(HeardRequest.Refuses(text)){HoldNegatedSpeech(text,true);Flow(id,"negative instruction held");Caption("No action taken.");return;}
        if(NeedsCompleteSpeech(text) || Regex.IsMatch(HeardWords(text),@"^(?:please )?(?:quit|exit|shut|end)\b")){
            if(HeardRequest.Negative(text)){HoldNegatedSpeech(text,true);Flow(id,"negative instruction held");Caption("No action taken.");return;}
            AskHeard(text,point,id);return; // Closing and deleting need two readings or a yes.
        }
        SubmitSpeech(AppKnowledge.SpeechName(text),point,id);
    }
    async Task<string> FirstReading(float[] samples,CancellationToken token){
        try{
            await decodeLock.WaitAsync(token);
            try{return await voice.FirstReading(samples,token);}finally{decodeLock.Release();}
        }catch(Exception)when(token.IsCancellationRequested){return "";}
        catch(Exception e){Flow(phrase,"first reading "+e.GetType().Name);return "";}
    }
    /// <summary>The small Whisper reader hears the same words. It shares nothing with the other two, so its mistakes differ.</summary>
    async Task<bool> Witness(float[] samples,string words,CancellationToken token){
        if(voice.Language!="en" || samples.Length>96000)return false;
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(token);limit.CancelAfter(1500);
        try{
            bool same=HeardRequest.Same(words,await voice.Whisper(samples,limit.Token).WaitAsync(limit.Token));
            Flow(phrase,same?"third reader agrees":"third reader differs");return same;
        }catch(OperationCanceledException){return false;}
        catch(Exception e){Flow(phrase,"third reader "+e.GetType().Name);return false;}
    }
    /// <summary>How many samples are clearly louder than the quiet parts of the same sound.</summary>
    internal static int Voiced(float[] samples){
        int loud=0;double least=double.MaxValue;
        var levels=new double[samples.Length/512];
        for(int i=0;i<levels.Length;i++){double s=0;for(int j=i*512;j<(i+1)*512;j++)s+=samples[j]*samples[j];levels[i]=Math.Sqrt(s/512);least=Math.Min(least,Math.Max(levels[i],.0003));}
        foreach(double l in levels)if(l>Math.Max(.0015,least*3))loud+=512;
        return loud;
    }
    // Capture the playback clock before dispatch or a slower second reading.
    // The weak key is the endpoint's existing array. No copy of the sound is kept.
    sealed record PlaybackTiming(long End,long Played);
    readonly System.Runtime.CompilerServices.ConditionalWeakTable<float[],PlaybackTiming> playbackTimes=new();
    const int PlaybackTailMs=2500;
    readonly object playbackGate=new();
    long playbackBegin,playbackLast=long.MinValue/2;
    // Meter callbacks continue while a sentence waits for recognition. Track
    // the interval even if the player clears its reference on cancellation.
    void ObservePlayback(){
        long played=voice.OutputReference.LastSound;
        lock(playbackGate){
            if(played<=playbackLast)return;
            if(played-playbackLast>PlaybackTailMs)playbackBegin=played;
            playbackLast=played;
        }
    }
    long PlaybackAt(long end){
        ObservePlayback();
        lock(playbackGate){
            // A newer output packet can precede delivery of an older endpoint.
            // Only include packets within playback, with one callback of jitter.
            return end>=playbackBegin-64?Math.Min(end,playbackLast):long.MinValue/2;
        }
    }
    void NotePlayback(float[] samples,long end){
        if(samples.Length==0)return;
        if(end<=0)end=Now;
        playbackTimes.AddOrUpdate(samples,new(end,PlaybackAt(end)));
    }
    bool PlaybackWindow(){
        long now=Now;
        return now-PlaybackAt(now) is >=0 and <=PlaybackTailMs;
    }
    bool SafetyWords(string words)=>StopWords(words) || HeardRequest.Refuses(words) || HeardRequest.RefusesInput(words) ||
        Regex.IsMatch(HeardWords(words),@"^(?:(?:please|hey|godview|okay) )*(?:no|nope|nah|dont|do not|wait|hold on|never mind|nevermind|quiet|be quiet)(?: please)?$") ||
        mode==4 && OnlyRefuses(words);
    // An empty partial carries no acoustic evidence. Let the next packet or
    // endpoint decide whether to interrupt the reply. Never defer a stop.
    bool WaitForEchoAudio(string words,float[]? samples)=>
        (samples==null || samples.Length<512) && PlaybackWindow() && !SafetyWords(words);
    bool LowPlaybackEcho(string words,float[]? samples){
        if(samples==null || samples.Length<512)return false;
        long end=Now,played;
        if(playbackTimes.TryGetValue(samples,out var timing)){end=timing.End;played=timing.Played;}
        else played=PlaybackAt(end);
        if(end<played || end-played>PlaybackTailMs+samples.Length/16 || SafetyWords(words))return false;

        // Compare actual 16 kHz packets with the time of the last audible
        // playback, not the caption, OBS activity, or the recognizer's text.
        // Limit outliers only in this estimate, never in the recognizer's PCM.
        // A sub-millisecond transient straddling a packet boundary can otherwise
        // put both packets over the nearby-voice threshold. Sustained syllables
        // still protect short commands even with long silence on either side.
        const double limitPower=.018*.018;
        double energy=0;
        int first=-1,strong=0;
        for(int i=0;i<samples.Length;i+=512){
            int limit=Math.Min(samples.Length,i+512);
            double square=0;
            for(int j=i;j<limit;j++)square+=Math.Min(limitPower,samples[j]*samples[j]);
            energy+=square;
            if(square>.001*.001*(limit-i) && first<0)first=i;
            if(square>.011*.011*512 && ++strong>=2)return false;
        }
        if(first<0 || energy>.0056*.0056*samples.Length || end-(samples.Length-first)/16>played+PlaybackTailMs)return false;
        // Keep a quiet microphone's established near voice, too.
        return Loudness is not {Sure:true} known || known.Loudness(samples)<known.Usual*.50f;
    }
    // Keep the text check for louder, recognizable playback. Somebody who
    // answers "Chrome or Edge?" with "Chrome" starts after the question.
    bool IsMine(string words,float[]? samples)=>LowPlaybackEcho(words,samples) ||
        IsEcho(words) && !SafetyWords(words) && !StartedAfterSpeech(samples);
    bool StartedAfterSpeech(float[]? samples){
        if(samples==null || samples.Length<4800 || mode==3 || voice.RecentOutput)return false;
        long end=voice.OutputReference.LastSound;
        int first=0;double least=double.MaxValue;
        for(int i=0;i+512<=samples.Length;i+=512){double s=0;for(int j=i;j<i+512;j++)s+=samples[j]*samples[j];least=Math.Min(least,Math.Max(Math.Sqrt(s/512),.0003));}
        for(int i=0;i+512<=samples.Length;i+=512){double s=0;for(int j=i;j<i+512;j++)s+=samples[j]*samples[j];if(Math.Sqrt(s/512)>Math.Max(.0015,least*3)){first=i;break;}}
        // The last sound also has to leave the speakers and the room.
        return Now-(samples.Length-first)/16>end+450;
    }
    // Hearing itself while it talks is normal and needs no message.
    void EchoNote(string words,int id){
        if(mode==3 || voice.RecentOutput || session!=null || !words.Trim().Contains(' '))return;
        NotHeard(HearReason.SoundedLikeMe,words);
    }
    AutoLevel? Loudness=>recognizer is {IsCompletedSuccessfully:true} loaded?loaded.Result.Level:null;
    bool KnowsVoice=>Loudness is {Sure:true};
    // A TV or a call across the room is much softer than the person at the microphone.
    bool FarVoice(float[] samples)=>Loudness is {Sure:true} known && known.Loudness(samples)<known.Usual*.32f;
    // With a video playing, or a voice from across the room, only words that make sense for an assistant count.
    bool ForMe(string words,float[] samples){
        bool playing=OtherSoundDuring(samples),far=FarVoice(samples);
        bool answers=AnswerExpected,named=AssistantAddress.SaysName(words);
        if(MeantForMe.Decide(words,answers,named,playing,far,session!=null)){meantAt=Now;return true;}
        // "The other one" counts for a while after a request or GODVIEW's own answer. Only words like that: a video
        // that GODVIEW just started talks in the same seconds. What gets in here never makes the while longer.
        if(meantAt>0 && !far && Now-Math.Max(meantAt,voice.OutputReference.LastSound)<20000 &&
            MeantForMe.Decide(words,answers,named,playing,far,session!=null,soonAfter:true))return true;
        // A yes that comes after its question ran out does nothing. The rest of that sentence is over with it.
        if(session==null && mode!=4 && !answers)DropWaitingParts();
        return false;
    }
    long meantAt;
    // Half a sentence from a video or from across the room needs no message.
    void HalfHeard(HearReason why,string words,float[] samples){
        if(OtherSoundDuring(samples) || FarVoice(samples)){Flow(phrase,"half heard, not shown");return;}
        NotHeard(why,words);
    }
    // Learns only from a short, clear request, and never from a voice that may come from another app. A TV that is
    // louder than the person must not become the person's loudness.
    void LearnLevel(string words,float[] samples){
        if(!ShortRequest(VideoGoal.Clean(words)))return;
        if(voice.RecentOutput || recognizer is not {IsCompletedSuccessfully:true} loaded || loaded.Result.Level is not {} level)return;
        level.Understood(samples,!OtherSoundDuring(samples) || NearVoice.StoodOut(samples));Flow(phrase,FormattableString.Invariant($"loudness request={level.Loudness(samples):F4} usual={level.Usual:F4} sure={level.Sure}"));_=Task.Run(level.Save);
    }
}
