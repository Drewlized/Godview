using System.Text.RegularExpressions;
namespace DrewOrbit.EarlyOpenTests;

enum Mistake{None,NeverEarly,GuessesHalfNames,IgnoresLongerNames,IgnoresWhoSpeaks,IgnoresLeadingWords,IgnoresNegation,
    NeverTakesBack,ClosesWhatWasOpen,ClosesWhatIsUsed,OpensTwice,ActsWhileTalking,OpensDuringTasks,ForgetsLostMicrophone,
    ReportsWrongApp,ReportsNothing,SwallowsSentence,KeepsOldAppAfterCorrection,TrustsLiveWords}

// Only shows that the cases can be met, and makes each mistake on request. It is not the
// feature: it reads the final with a few fixed patterns where the app has SpokenRepair.
sealed class Example(Mistake wrong=Mistake.None):IEarlyOpen{
    Scene scene=null!;IDesktop desktop=null!;string? early;bool used,clicked;
    static string Letters(string s)=>Regex.Replace(s.ToLowerInvariant().Replace("++","plusplus"),@"[^a-z0-9]","");
    const string Lead=@"^(?:(?:please|can you|could you) )?open (?:the )?";
    const string Turn=@"\b(?:no|not|now|wait|weight|never|don't|actually|cancel|stop|or|if|when|unless|tomorrow|to morrow)\b";

    public void Start(Scene s,IDesktop d){scene=s;desktop=d;}

    // The app a request names, when nothing after the name can change it.
    string? Named(string words,bool final){
        string q=Regex.Replace(words.ToLowerInvariant(),@"[.,?!""](?=\s|$)","").Trim();
        var correction=Regex.Match(q,@"\b(?:no (?:wait|weight|i mean|i meant)|no yes open) (.+)$");
        if(correction.Success)q="open "+correction.Groups[1].Value;
        if(final && Regex.Match(q,@"^don't open .+ (open .+)$") is {Success:true} other)q=other.Groups[1].Value;
        var lead=Regex.Match(q,Lead);
        if(!lead.Success){
            if(wrong!=Mistake.IgnoresLeadingWords || !(lead=Regex.Match(q,@"\bopen ")).Success)return null;
        }
        string rest=q[(lead.Index+lead.Length)..];string[] w=rest.Split(' ');
        for(int n=w.Length;n>0;n--){
            string said=Letters(string.Join("",w[..n]));
            string? app=scene.Installed.FirstOrDefault(a=>Letters(a)==said || a=="Google Chrome" && said=="chrome");
            if(app==null && wrong==Mistake.GuessesHalfNames && !final && said.Length>2)
                app=scene.Installed.FirstOrDefault(a=>Letters(a).StartsWith(said));
            if(app==null)continue;
            string after=string.Join(" ",w[n..]);
            if(!final && after=="" && wrong!=Mistake.IgnoresLongerNames &&
               scene.Installed.Any(a=>a!=app && Regex.IsMatch(Letters(a),"^(?:google)?"+said)))return null;
            if(after=="" || Regex.IsMatch(after,@"^(?:please|and\b.*|open "+Regex.Escape(string.Join(" ",w[..n]))+")$"))return app;
            if(final && Regex.IsMatch(after,@"^if it isn't open"))return app;
            if(wrong==Mistake.IgnoresNegation && Regex.IsMatch(after,Turn))return app;
            return null;
        }
        return null;
    }
    void TakeBack(){
        if(early==null || wrong==Mistake.NeverTakesBack)return;
        if((!scene.Running.Contains(early) || wrong==Mistake.ClosesWhatWasOpen) && (!used || wrong==Mistake.ClosesWhatIsUsed))desktop.Close(early);
        early=null;used=false;
    }
    public void Hear(Heard h){
        bool mine=h.Voice=="me" || wrong==Mistake.IgnoresWhoSpeaks;
        if(h.Event=="used"){used=early!=null;return;}
        if(h.Event=="lost"){if(wrong!=Mistake.ForgetsLostMicrophone)TakeBack();return;}
        if(h.Event=="part"){
            if(wrong==Mistake.NeverEarly || !mine || scene.State!="ready" && wrong!=Mistake.OpensDuringTasks)return;
            if(wrong==Mistake.ActsWhileTalking && !clicked && h.Words.Contains("CLICK SAVE")){clicked=true;desktop.Act("click Save");}
            if(Named(h.Words,false) is not {} app || app==early && wrong!=Mistake.OpensTwice)return;
            if(early!=null && app!=early){if(wrong==Mistake.KeepsOldAppAfterCorrection)return;TakeBack();}
            desktop.Open(app);early=app;return;
        }
        string? asked=mine?Named(h.Words,true):null;
        if(wrong==Mistake.TrustsLiveWords)asked=early;
        if(early!=null && asked!=early && wrong!=Mistake.KeepsOldAppAfterCorrection)TakeBack();
        if(wrong!=Mistake.SwallowsSentence || early==null)
            desktop.Continue(h.Words,wrong==Mistake.ReportsNothing?null:wrong==Mistake.ReportsWrongApp?asked:early);
        early=null;used=false;
    }
}
