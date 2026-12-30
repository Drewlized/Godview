using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// Speech is read twice: live while the person talks, and again at the end. When the two
// readings of a close or delete request disagree, one short question names what was heard.
internal static class HeardRequest
{
    static readonly Dictionary<string,string> numbers="one two three four five six seven eight nine ten".Split(' ').Select((w,i)=>(w,i)).ToDictionary(p=>p.w,p=>(p.i+1).ToString());
    static string Key(string text){
        string key=Regex.Replace(text.Trim().TrimEnd('.','!',',','?').ToLowerInvariant().Replace('’','\''),@"[\s,]+"," ").Trim();
        key=Regex.Replace(key,@"^(?:(?:please|hey|godview|orbit|um|uh|er|okay|ok|just|(?:can|could|would|will) you) )+","");
        key=Regex.Replace(key,@"(?: (?:please|for me))+$","");
        key=Regex.Replace(key,@"^(close|delete|remove|erase|discard|uninstall|empty) (?:the|a|an) (?=\S)","$1 ");
        // Keep word boundaries, signs and internal punctuation. “Tab 1 2” is not “tab 12”.
        key=Regex.Replace(key,@"\b(chat gpt|you tube|note pad)\b",m=>m.Value.Replace(" ",""));
        return string.Join(" ",key.Split(' ',StringSplitOptions.RemoveEmptyEntries).Select(w=>numbers.GetValueOrDefault(w,w)));
    }
    internal static bool Same(string first,string final)=>Key(first) is {Length:>0} key && key==Key(final);
    internal static bool Negative(string text)=>Regex.IsMatch(text,
        @"^(?:\W*(?:hey|orbit|godview|please|um|uh|no|actually|just|okay)\b)*\W*(?:i\s+)?(?:do\s+not|don\s*['’]?\s*t|do\s+n['’]?t|never|not)\b",RegexOptions.IgnoreCase);
    internal static string Question(string text){
        string cmd=Regex.Replace(Actions.CommandText(text).Trim(),@"^(?:(?:please|just|okay|(?:can|could|would|will) you)[\s,]+)+","",RegexOptions.IgnoreCase);
        cmd=Regex.Replace(cmd.TrimEnd('.','!','?',',',' '),@"[\s,]+please$","",RegexOptions.IgnoreCase);
        if(cmd.Length==0)cmd=text.Trim();
        if(cmd.Length>120)cmd=cmd[..119].TrimEnd()+"…";
        return char.ToUpperInvariant(cmd[0])+cmd[1..]+"?";
    }
}

public partial class Popup
{
    sealed record HeardOpen(string Words,Desktop.Pointing? Point,long Asked,int Turn);
    const int HeardMs=45000;
    HeardOpen? heardOpen;
    void AskHeard(string words,Desktop.Pointing? point,int id){
        if(mode==4)return; // Another question is already waiting.
        predictions.Reset();
        words=AppKnowledge.SpeechName(words);
        var open=heardOpen=new(words,point,Now,id);
        string question=HeardRequest.Question(words);
        Notice(question,"I wasn’t sure I heard that right. Say yes or no.","Yes",()=>{
            if(ReferenceEquals(heardOpen,open) && Now-open.Asked<=HeardMs)AcceptHeard();
        });
        Caption(question);
        Flow(id,"asked what was heard");
    }
    void AcceptHeard(){
        if(heardOpen is not {} open)return;
        heardOpen=null;negativeUntil=0;ClearCard();
        SubmitSpeech(open.Words,open.Point,open.Turn);
    }
    static bool Approves(HeardOpen question,string words)=>
        WindowsControl.YesNo(words)==true || HeardRequest.Same(words,question.Words);

    // A reply belongs to the question at arrival, even if a later one has identical text.
    bool StaleApproval(HeardOpen? original,string words)=>heardOpen is {} current &&
        !ReferenceEquals(original,current) && Approves(current,words);

    // Any reply closes the question, so a later "yes" to something else can never approve it.
    bool AnswerHeard(string words,int id){
        if(heardOpen is not {} open)return false;
        bool current=Now-open.Asked<=HeardMs;
        if(current && WindowsControl.Heard(Actions.CommandText(words)) && WindowsControl.YesNo(words)==null){Caption(HeardRequest.Question(open.Words));return true;}
        if(current && Approves(open,words)){
            Flow(id,"heard request confirmed");AcceptHeard();return true;
        }
        heardOpen=null;ClearCard();
        if(!current || WindowsControl.YesNo(words)!=false)return false;
        Flow(id,"heard request declined");priorSpeech="";Caption("Okay. Nothing was changed.");return true;
    }
}
