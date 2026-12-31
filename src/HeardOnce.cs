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
        if(AnswerExpected)text=SpokenYes.Answer(text);
        if(TakenBack(text,"","",id) || SettleYes(ref text,id) || AnswerHeard(text,id))return;
        if(HeardRequest.Refuses(text)){HoldNegatedSpeech(text,true);Flow(id,"negative instruction held");Caption("Okay, I did nothing.");return;}
        if(NeedsCompleteSpeech(text) || Regex.IsMatch(HeardWords(text),@"^(?:please )?(?:quit|exit|shut|end)\b")){
            if(HeardRequest.Negative(text)){HoldNegatedSpeech(text,true);Flow(id,"negative instruction held");Caption("Okay, I did nothing.");return;}
            AskHeard(text,point,id);return; // Closing and deleting need two readings or a yes.
        }
        SubmitSpeech(AppKnowledge.SpeechName(text),point,id);
    }
    async Task<string> FirstReading(float[] samples,CancellationToken token){
        try{
            await decodeLock.WaitAsync(token);
            try{string first=await voice.FirstReading(samples,token);Said(phrase,"first reader",first,samples);return first;}finally{decodeLock.Release();}
        }catch(Exception)when(token.IsCancellationRequested){return "";}
        catch(Exception e){Flow(phrase,"first reading "+e.GetType().Name);return "";}
    }
    string softSaid="";long softAt;float[]? saidTwice;
    /// <summary>Very soft or far away, a person sounds like a quiet TV. But a person says it again when nothing happens, and a
    /// TV hardly ever says the same request twice in half a minute. Never for an answer or for a running task.</summary>
    bool SaidAgain(string words,float[] samples){
        if(session!=null || AnswerExpected || !KnowsVoice || !Softer(samples) || OtherSoundDuring(samples) || voice.RecentOutput)return false;
        bool again=softAt>0 && Now-softAt is >1500 and <30000 && HeardRequest.Same(softSaid,words);
        softSaid=again?"":words;softAt=Now;
        if(again){Flow(phrase,"said twice");saidTwice=samples;}
        return again;
    }
    /// <summary>The small Whisper reader hears the same words. It shares nothing with the other two, so its mistakes differ.</summary>
    async Task<bool> Witness(float[] samples,string words,CancellationToken token){
        if(voice.Language!="en")return false;
        // Soft speech is too hard for the small reader and for the live one. The two careful readers get it right, and they
        // share nothing either. But a soft TV would get in more often as well, so that counts only for a sentence that names GODVIEW.
        if(AssistantAddress.SaysName(words) && Voice.OtherReaderCanWitness(words) &&
           HeardRequest.Same(words,await FirstReading(samples,token))){Flow(phrase,"both careful readers agree");return true;}
        if(samples.Length>96000 || FarVoice(samples))return false;
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(token);limit.CancelAfter(1500);
        try{
            string third=await voice.Whisper(samples,limit.Token).WaitAsync(limit.Token);Said(phrase,"third reader",third,samples);
            bool same=HeardRequest.Same(words,third);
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
    // Words that GODVIEW just said are its own echo only if the sound began while it was still speaking.
    // Somebody who answers "Chrome or Edge?" with "Chrome" starts after it.
    bool IsMine(string words,float[]? samples)=>IsEcho(words) && !StartedAfterSpeech(samples) && !OverOwnVoice(words,samples);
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
    // Half as loud as usual, or as the only request so far, which may have been a shout. That can be a loud TV as well as
    // the person, so nothing is left out for its loudness. The words must make sense for an assistant.
    bool Softer(float[] samples)=>Loudness is {Sure:true} or {Rough:true} && Loudness is {} known && known.Loudness(samples)<known.Usual*.5f;
    // With a video playing, or a voice from across the room, only words that make sense for an assistant count.
    bool ForMe(string words,float[] samples){
        bool playing=OtherSoundDuring(samples),far=FarVoice(samples),soft=far || Softer(samples),own=KnowsVoice && !soft;
        // The video was taken out of the microphone, and this is the person's own loudness. Nothing is left to doubt.
        // But a sentence with a "stop" in it that already counted is loud because of that stop. Its other words can be the video's.
        if(playing && own && NearVoice.Freed(samples) && Now-roomStopped>=2500)playing=false;
        // A sentence with a stop that already counted is no proof here either.
        bool apart=playing && Now-roomStopped>=2500 && NearVoice.StoodOut(samples),person=own && apart,
            // Headphones look the same as a loud film with quiet between its sentences, so that is only likely.
            likely=apart && !KnowsVoice || playing && own && NearVoice.Unheard(samples);
        // One clear request so far. A voice in front of the video at the same loudness is most likely the same person.
        bool again=apart && !KnowsVoice && Loudness is {Rough:true} first && first.Loudness(samples) is var now && now>=first.Usual*.6f && now<=first.Usual*1.7f;
        if(playing && !own && Loudness is {} heardAt && MeantForMe.Talks(words))videoVoice.Note(Now,heardAt.Loudness(samples));
        bool answers=AnswerExpected,named=AssistantAddress.SaysName(words);
        if(MeantForMe.Decide(words,answers,named,playing,soft,session!=null,ownLoudness:own,person:person,likely:likely,again:again)){meantAt=Now;return true;}
        // "The other one" counts for a while after a request or GODVIEW's own answer. Only words like that: a video
        // that GODVIEW just started talks in the same seconds. What gets in here never makes the while longer.
        if(meantAt>0 && !far && Now-Math.Max(meantAt,voice.OutputReference.LastSound)<20000 &&
            MeantForMe.Decide(words,answers,named,playing,soft,session!=null,soonAfter:true,ownLoudness:own,person:person,likely:likely,again:again))return true;
        // A yes that comes after its question ran out does nothing. The rest of that sentence is over with it.
        if(session==null && mode!=4 && !answers)DropWaitingParts();
        return false;
    }
    long meantAt;
    // Half a sentence from a video or from across the room needs no message.
    void HalfHeard(HearReason why,string words,float[] samples){
        if(!OtherSoundDuring(samples) && !voice.RecentOutput && FarVoice(samples) && (ShortRequest(VideoGoal.Clean(words)) || MeantForMe.Decide(words,false,false,false,true,false)))Loudness?.LeftOut(samples);
        if(OtherSoundDuring(samples) || FarVoice(samples)){Flow(phrase,"half heard, not shown");return;}
        NotHeard(why,words);
    }
    readonly VideoVoice videoVoice=new();
    // Learns only from a short, clear request, and never from a voice that may come from another app. A TV that is
    // louder than the person must not become the person's loudness.
    void LearnLevel(string words,float[] samples){
        // It may still have been a TV. Five of those would make the TV's loudness the person's, and then one line is enough.
        if(ReferenceEquals(saidTwice,samples))return;
        // Over a video a longer sentence counts too, when it stood out clearly and its words are clearly a request. Most people
        // rarely say only "scroll down", and then their loudness was never known and never saved.
        bool other=OtherSoundDuring(samples),front=other && NearVoice.StoodOut(samples);
        if(!ShortRequest(VideoGoal.Clean(words)) && !(front && voice.Language=="en" && MeantForMe.Clearly(words)))return;
        if(voice.RecentOutput || recognizer is not {IsCompletedSuccessfully:true} loaded || loaded.Result.Level is not {} level)return;
        // A how-to video says "open the settings menu" too, over its own music. At that loudness somebody has just been telling something.
        if(other && !level.Sure && videoVoice.Same(Now,level.Loudness(samples))){Flow(phrase,"loudness of a voice in the video, not learned");return;}
        level.Understood(samples,!other || front);Flow(phrase,FormattableString.Invariant($"loudness request={level.Loudness(samples):F4} usual={level.Usual:F4} sure={level.Sure}"));_=Task.Run(level.Save);
    }
}
