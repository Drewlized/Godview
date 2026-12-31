using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// A spoken yes while another app plays sound. For a harmless question it counts when the voice is near, or when it is
// said twice. Everything that deletes, sends, buys or changes an account keeps its click, and its card asks for a click.
internal static class SpokenYes
{
    internal enum Voice{Near,Unclear,Far}
    /// <summary>Something was asked before anything happened, and these words only answer it. "Say yes" reads the card aloud.</summary>
    internal static string Answer(string words)
    {
        string said=Regex.Replace(words.ToLowerInvariant().Replace('’','\''),@"[^\p{L}']+"," ").Trim();
        said=Regex.Replace(said,@"^(?:(?:okay|ok|hey|oh|so|well|please|godview|orbit) )+(?=\S)","");
        if(Regex.IsMatch(said,@"^(?:i (?:just |already )?(?:said|say|am saying)|i'm saying|say|saying|my answer is|the answer is) (?:yes|yeah|yep|yup)(?: (?:yes|yeah|please|already|again|to (?:it|that|you)))*$"))return "yes";
        if(Regex.IsMatch(said,@"^(?:i (?:just |already )?(?:said|say|am saying)|i'm saying|say|saying|my answer is|the answer is) (?:no|nope)(?: (?:no|please|already|again|to (?:it|that|you)))*$"))return "no";
        return words;
    }
    // Nothing is lost by these. A close asks about unsaved work itself, and a window can be opened again.
    static readonly Regex light=new(@"^(?:minimi[sz]e|maximi[sz]e|restore|open|launch|start|show|go|switch|scroll|zoom|move|put|bring|play|pause|mute|unmute|turn (?:the )?(?:volume|sound|brightness|music)|volume|louder|quieter|make it (?:louder|quieter|bigger|smaller))\b",RegexOptions.IgnoreCase);
    /// <summary>Is a misheard "do this?" about something that can be taken back? Closing a window can, "close my account" can't.</summary>
    internal static bool Harmless(string request)
    {
        string cmd=Actions.CommandText(request).Trim().TrimEnd('.','!','?').ToLowerInvariant();
        if(cmd.Length is 0 or >90 || TaskHistoryRules.Command(cmd) is "off" or "clear")return false;
        if(ClosesWindow(cmd))return true;
        return light.IsMatch(cmd) && !Desktop.Sensitive(cmd) && !Desktop.LastingEffect(cmd) && !PhraseGuard.Lasting(cmd);
    }
    /// <summary>"Close window settings", "close the Word window", "close this". Never a thing inside an app.</summary>
    internal static bool ClosesWindow(string cmd)
    {
        if(Desktop.CloseGoal(cmd)!=null)return true;
        if(Desktop.NamedWindowGoal(cmd) is not {Kind:"close"} named)return false;
        return !Regex.IsMatch(named.App,@"\b(?:account|accounts|file|files|folder|document|order|deal|position|ticket|issue|case|project|poll|bank|subscription|shop|store|business|call|meeting|stream)\b") &&
            (AppWindows.Programs.ContainsKey(named.App) || Apps.Has(named.App) || Regex.IsMatch(cmd,@"\b(?:window|app|application|program)\b"));
    }
}

public partial class Popup
{
    // Who said each spoken turn, as far as the loudness rules know. Only kept while another app plays sound.
    readonly Dictionary<int,SpokenYes.Voice> voices=[];
    SpokenYes.Voice Speaker(float[] samples)
    {
        if(FarVoice(samples) || Now-roomStopped<2500)return SpokenYes.Voice.Far;
        return NearVoice.StoodOut(samples) || NearVoice.Unheard(samples) || NearVoice.Freed(samples) && KnowsVoice && !Softer(samples)?SpokenYes.Voice.Near:SpokenYes.Voice.Unclear;
    }
    void NoteSpeaker(int id,float[] samples)
    {
        foreach(int old in voices.Keys.Where(k=>k<id-32).ToArray())voices.Remove(old);
        if(clickTurns.Contains(id))voices[id]=Speaker(samples);
    }
    /// <summary>The open question is about something that nobody loses anything by.</summary>
    bool HarmlessOpen=>heardOpen!=null?SpokenYes.Harmless(heardOpen.Words):
        PickOpen?!Desktop.LastingEffect(pick!.Things[pick.Order[pick.At]].Name) && !pick.Things[pick.Order[pick.At]].Lasting:
        WindowsQuestionOpen && HarmlessQuestion(windowsOpen);
    // A new kind of question is not in this list, so it keeps its click.
    static bool HarmlessQuestion(WindowsOpen open)=>open.Named!=null || open.CloseWhat || open.Pages!=null || open.Files!=null || open.Each is {Harmless:true} or {OnlyWords:true} ||
        open.Ask is {Page:null} plan && plan.Controls.All(c=>c.Kind is "media" or "brightness");
    // Do these words settle the open question, and not with a no? A new request does not.
    bool AnswersOpen(string words)
    {
        string cmd=Actions.CommandText(words);
        if(heardOpen is {} heard)return WindowsControl.YesNo(cmd)!=false && Approves(heard,words) || SameWish(heard.Words,words);
        if(PickOpen)return ReadPick(pick!,words) is var (reply,named) && (reply is BestChoice.Reply.Yes or BestChoice.Reply.Other || named!=null);
        if(!WindowsQuestionOpen)return false;
        if(windowsOpen.Pages is {} pages && WindowsSettings.Choose(cmd,pages)!=null)return true;
        if(windowsOpen.Files is {} files && files.Choose(cmd).Kind>FileList.Reply.None)return true;
        if(windowsOpen.CloseWhat)return CloseRequest.Answer(words)!=null && WindowsControl.YesNo(cmd)!=false && SpokenYes.ClosesWindow("close "+CloseRequest.Answer(words));
        string reply2=ReplyTo(windowsOpen,cmd);
        return WindowsControl.YesNo(reply2)==true && !WindowsControl.Unclear(reply2) || SameWish(askedAbout,words);
    }
    // The same request again, also when one reader wrote it differently. For a close the window counts, not the words.
    static bool SameWish(string first,string again)
    {
        if(first.Length==0 || HeardRequest.Negative(again) || HeardRequest.Refuses(again))return false;
        if(HeardRequest.Same(first,again))return true;
        string a=Actions.CommandText(first).TrimEnd('.','!','?').ToLowerInvariant(),b=Actions.CommandText(again).TrimEnd('.','!','?').ToLowerInvariant();
        return Desktop.CloseGoal(a) is {} goal && goal==Desktop.CloseGoal(b) || Desktop.NamedWindowGoal(a) is {Kind:"close"} one && Desktop.NamedWindowGoal(b) is {Kind:"close"} two && one.App==two.App;
    }
    // Closing this program could end a recording, a call or a running job, and it doesn't ask about that itself.
    bool LosesOpen=>heardOpen==null && !PickOpen && WindowsQuestionOpen && (windowsOpen.Named is {Loses:true} || windowsOpen.Each is {Closes:{} program} && !CloseRequest.LosesNothing(program));
    // What was asked, and when an unclear yes came. A second one to the same question counts.
    (object? Question,long At) halfYes;
    object? OpenQuestion=>heardOpen!=null?heardOpen:PickOpen?pick:WindowsQuestionOpen?windowsOpen:null;
    void KeepAsking()
    {
        // The answer was heard, so the time to answer starts again.
        if(heardOpen is {} heard)heard.Asked=Now;
        else if(PickOpen)pick!.Until=Now+40000;
        else if(WindowsQuestionOpen)windowsOpenUntil=Math.Max(windowsOpenUntil,Now+45000);
    }
    // The two that are changed in place are compared by themselves, the others by what they ask.
    static bool Same(object? one,object? two)=>ReferenceEquals(one,two) || one is WindowsOpen && one.Equals(two);
    const string SayAgain="Was that you? Say yes once more, or click Yes.";
    // Said by one reader only, or over another app's sound. Null: not an answer to the question, so carry on. True: it counts now.
    // False: the question stays open, and the person sees what to do.
    bool? WeighYes(string words,int id,SpokenYes.Voice voice,bool sound=true)
    {
        if(OpenQuestion is not {} question || !AnswersOpen(words))return null;
        if(!HarmlessOpen)return null; // Its click rule decides.
        // A suggestion that only says something back needs no second yes.
        bool onlyWords=WindowsQuestionOpen && heardOpen==null && !PickOpen && windowsOpen.Each is {OnlyWords:true};
        if(voice==SpokenYes.Voice.Near || onlyWords && voice!=SpokenYes.Voice.Far){halfYes=default;return true;}
        // Two yeses from a video, or its "close this" twice, must never end a recording or a call.
        if(LosesOpen){halfYes=default;KeepAsking();Flow(id,"unclear yes, and something could be lost");predictions.Reset();AskOnCard(sound?ClickYes:"I only half heard that. Say yes once more, or click Yes.");return false;}
        bool twice=halfYes.Question!=null && Same(halfYes.Question,question) && Now-halfYes.At is >600 and <45000;
        // The same request a second time is a yes. Only a voice from across the room is not.
        bool again=heardOpen is {} heard?SameWish(heard.Words,words):WindowsQuestionOpen && SameWish(askedAbout,words);
        if(voice==SpokenYes.Voice.Unclear && (twice || again)){Flow(id,again?"asked for a second time":"yes said twice");halfYes=default;unclearYes=id;return true;}
        if(voice==SpokenYes.Voice.Unclear)halfYes=(question,Now);
        KeepAsking();
        Flow(id,"yes not clear yet");predictions.Reset();
        AskOnCard(voice==SpokenYes.Voice.Far?ClickYes:WindowsControl.YesNo(Actions.CommandText(words))==true?SayAgain:"Was that you? Say it once more.");
        return false;
    }
    int settledYes=int.MinValue; // The spoken turn whose yes counted, although another app played.
    /// <summary>Weighs a yes over another app's sound. True when the question stays open and nothing more is to be done with these words.</summary>
    bool SettleYes(ref string words,int id)
    {
        // The whole request once more, because nothing seemed to happen, is a yes to "Close Chrome?".
        bool repeats=heardOpen==null && WindowsQuestionOpen && HarmlessOpen && Now-windowsAskedAt>1000 && SameWish(askedAbout,words);
        if(!clickTurns.Contains(id)){if(repeats && windowsOpen.Named!=null)words="yes";return false;}
        if(WeighYes(words,id,voices.GetValueOrDefault(id,SpokenYes.Voice.Unclear)) is not {} counts)return false;
        if(!counts)return true;
        if(repeats)words="yes";
        clickTurns.Remove(id);settledYes=id;Flow(id,"yes from the person");
        return false;
    }
    /// <summary>Only one of the two speech readers heard the yes. It never ends silently.</summary>
    bool OneReaderYes(string words,float[] samples,Desktop.Pointing? point,int id)
    {
        if(OpenQuestion==null || standby)return false;
        words=SpokenYes.Answer(words);
        if(WindowsControl.YesNo(Actions.CommandText(words))!=true || !AnswersOpen(words))return false;
        predictions.Reset();Flow(id,"yes heard by one reader");
        bool sound=!SpeakerFilter.Enabled && OtherSoundDuring(samples);
        if(!HarmlessOpen){KeepAsking();AskOnCard(sound?ClickYes:"I only half heard that. Say yes once more, or click Yes.");return true;}
        var voice=sound || FarVoice(samples)?Speaker(samples):SpokenYes.Voice.Near;
        // From across the room, in a quiet place, a second one is enough.
        if(!sound && voice==SpokenYes.Voice.Far)voice=SpokenYes.Voice.Unclear;
        if(WeighYes(words,id,voice,sound)!=true)return true;
        clickTurns.Remove(id);settledYes=id;
        if(!AnswerHeard("yes",id))SubmitSpeech(words,point,id);
        return true;
    }
    // GODVIEW's own voice was taken out of the microphone, and this is as loud as the person usually is. "Say yes or no"
    // read aloud must not eat the yes.
    bool OverOwnVoice(string words,float[]? samples)=>samples!=null && AnswerExpected && WindowsControl.YesNo(Actions.CommandText(words)) is {} answer && (!answer || HarmlessOpen) &&
        NearVoice.Freed(samples) && KnowsVoice && !Softer(samples);
    bool plainReview; // A step that changes nothing for good takes a plain yes, heard by both readers.
    bool NeedsButton=>!check && !SpeakerFilter.Enabled && SoundWithin([]);
    string YesHint()=>NeedsButton?ClickHint:"Say “yes” or “no”";
    string StepHint()=>NeedsButton?ClickHint:"Say “approve this step”";
    const string ClickYes="Another app is playing sound, so click Yes.";
    // The question of a heard request has its own card. Any other question gets one with a button that works.
    void AskOnCard(string text)
    {
        if(cardNote && cardAction!=null && (heardOpen!=null || yesCard)){CardText.Text=text;cardTimer.Stop();cardTimer.Start();Caption(text);return;}
        if(heardOpen!=null){Caption(text);return;}
        ShowYesCard(text);
    }
    bool yesCard;
    void ShowYesCard(string text)
    {
        if(OpenQuestion is not {} question || heardOpen!=null || mode==4 || windowsOpen.Job!=null || windowsOpen.Own!=null || windowsOpen.Fix || windowsOpen.Pages!=null || windowsOpen.Files!=null || windowsOpen.CloseWhat){
            // These have their own card or list. A spoken yes that is not enough brings up its button.
            if(text!=ClickYes)Caption(text);
            return;
        }
        string title=PickOpen?BestChoice.Question(pick!.Order[pick.At],pick.Order[pick.At..],pick.Things,pick.Clues):shownQuestion;
        Notice(title,text,"Yes",()=>{if(Same(OpenQuestion,question))Run("yes");});
        yesCard=true;
    }
    // "Close Discord?" and a yes: the close itself doesn't ask the same thing once more.
    // After an unclear yes that only holds for a program that loses nothing. Any other one asks itself, and that needs the click.
    (string Words,long At,bool Unclear) agreedTo=("",long.MinValue/2,false);
    int unclearYes=int.MinValue; // The spoken turn whose yes only counted because it came twice.
    bool AgreedTo(string q,string program)
    {
        bool same=agreedTo.Words.Length>0 && Now-agreedTo.At<8000 && HeardRequest.Same(agreedTo.Words,q);
        bool unclear=agreedTo.Unclear;
        if(same)agreedTo=("",0,false); // For this one close.
        return same && (!unclear || CloseRequest.LosesNothing(program));
    }
    string shownQuestion="";
    /// <summary>After a turn that ends with a question. While another app plays, one that a spoken yes can't settle says so at once.</summary>
    void OfferClick(string answer)
    {
        shownQuestion=answer;
        if(!Live || check || fieldMode || SpeakerFilter.Enabled || OpenQuestion==null || heardOpen!=null || HarmlessOpen || !NeedsButton)return;
        // Nothing here changes who may answer. It only says beforehand what the answer has to be.
        ShowYesCard(ClickYes);
    }
}
