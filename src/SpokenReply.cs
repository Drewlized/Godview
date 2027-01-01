using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// One reply that is read aloud, and how far the person heard it. Kept in memory only.
// A reply that was cut off can go on at the sentence where it stopped.
public sealed class SpokenReply{
    internal const int GoOnMs=60000,BackMs=120000,AgainMs=60000;
    // Sound still in the device, and the words the person already talked over.
    const double Lag=.7;
    // Only used while the length of a part isn't known yet. Too slow repeats a few words, too fast loses them.
    const double LettersPerSecond=11;
    internal enum Ask{None,GoOn,Back,Again,Repeat}

    readonly object gate=new();
    readonly List<(long Start,long End,int Letters)> parts=new();
    long added,played,over;
    int second=48000;
    internal string Text="";
    // False while the AI is still writing. A stop then leaves an unfinished text.
    internal bool Whole;
    // Another request was made since. A bare "go on" may then be about that one.
    internal bool Passed;
    internal bool Finished{get;private set;}

    // Called by the voice, on its own threads.
    internal void Format(int bytesPerSecond){lock(gate)second=bytesPerSecond;}
    internal void Part(string spoken){lock(gate)parts.Add((added,-1,Letters(spoken)));}
    internal void PartDone(){lock(gate)if(parts.Count>0)parts[^1]=parts[^1] with{End=added};}
    internal void Added(int bytes){lock(gate)added+=bytes;}
    // Ask for the total before looking at what is left. Sound that is added in between then counts as not heard.
    internal long Total(){lock(gate)return added;}
    internal void Played(long bytes){lock(gate)played=Math.Max(played,bytes);}
    internal void Over(bool finished,long now){Finished=finished;over=now;}

    static int Letters(string text)=>text.Count(c=>!char.IsWhiteSpace(c));
    int Heard(){
        lock(gate){
            double at=played-Lag*second,letters=0;
            for(int i=0;i<parts.Count;i++){
                var (start,end,count)=parts[i];
                if(end<0 && i+1<parts.Count)end=parts[i+1].Start;
                if(at<=start)break;
                letters+=end>start?count*Math.Min(1,(at-start)/(end-start)):Math.Min(count,(at-start)/second*LettersPerSecond);
            }
            return (int)letters;
        }
    }
    // From the sentence that wasn't heard to its end. Empty when nothing is left.
    internal string Rest(){
        // Code is one remark when spoken, so its lines can't be counted.
        string text=Text.Contains("```",StringComparison.Ordinal)?Voice.PrepareSpeech(Text):Text;
        int heard=Heard(),from=-1,start=0,sum=0,complete=0;
        foreach(Match stop in Voice.SentenceBreaks.Matches(text)){
            if(from<0 && (sum+=Letters(Voice.PrepareSpeech(text[start..stop.Index])))>heard)from=start;
            start=complete=stop.Index+stop.Length;
        }
        if(from<0 && sum+Letters(Voice.PrepareSpeech(text[start..]))>heard)from=start;
        if(Whole)return from<0?"":text[from..].Trim();
        string rest=from<0 || from>=complete?"":text[from..complete].Trim();
        return (rest+" That’s as far as I got. Ask me again for the rest.").Trim();
    }

    const RegexOptions Opt=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    const string Open=@"(?:(?:yes|yeah|yep|ok|okay|sorry|no|so|and|alright|all right|oh|hey|wait)[, ]+)*(?:please )?(?:(?:can|could|would|will) you (?:please )?)?";
    const string Close=@"(?:,? (?:please|now|then|again|god ?view))*";
    // "Go ahead" is left out, because it also means yes.
    static readonly Regex GoOnWords=new("^"+Open+@"(?:go on|carry on|continue|keep going|keep talking|keep reading|i'?m listening)"+Close+"$",Opt);
    static readonly Regex BackWords=new("^"+Open+@"(?:(?:go on|carry on|continue|keep going)(?: with| from)? (?:your answer|the answer|your sentence|what you were saying|talking|speaking|reading|where you (?:left off|stopped|were))|(?:finish|go back to|get back to|back to) (?:your answer|the answer|your sentence|what you were saying)|(?:as )?you were saying|what were you saying|where were (?:you|we)|pick up where you (?:left off|stopped))"+Close+"$",Opt);
    static readonly Regex AgainWords=new("^"+Open+@"(?:say (?:that|it) again|(?:repeat|say again) (?:what you (?:just )?said|your answer|the answer|the last (?:part|bit|sentence))|what did you (?:just )?say|i (?:didn'?t|did not|couldn'?t) (?:hear|catch|understand) (?:that|you|it)|i missed (?:that|it)|come again|pardon(?: me)?)"+Close+"$",Opt);
    // "Repeat that" can also mean the last action, so it counts only right after a cut.
    static readonly Regex RepeatWords=new("^"+Open+@"repeat (?:that|it)"+Close+"$",Opt);
    internal static Ask Read(string request){
        string q=Regex.Replace(request.Replace('\u2019','\'').Trim(),@"[.!?…]+$","");
        q=Regex.Replace(q,@"[.!?…]+\s+",", ");
        if(q.Length is 0 or >80)return Ask.None;
        return BackWords.IsMatch(q)?Ask.Back:GoOnWords.IsMatch(q)?Ask.GoOn:AgainWords.IsMatch(q)?Ask.Again:RepeatWords.IsMatch(q)?Ask.Repeat:Ask.None;
    }
    bool Within(long now,int limit)=>over==0 || now-over<=limit;
    // A short "Opening Chrome." isn't worth going on with, and "continue" may be for the video.
    bool Cut=>!Finished && Text.Length>=60;
    // What to say, or null when these words are not about a spoken reply.
    internal static string? Answer(Ask ask,SpokenReply? last,SpokenReply? earlier,long now){
        var reply=ask switch{
            Ask.GoOn when last is {Cut:true,Passed:false} && last.Within(now,GoOnMs)=>last,
            Ask.Repeat when last is {Cut:true,Passed:false} && last.Within(now,GoOnMs)=>last,
            Ask.Back when last is {Cut:true} && last.Within(now,BackMs)=>last,
            Ask.Back when earlier is {Cut:true} && earlier.Within(now,BackMs)=>earlier,
            Ask.Again when last is {Text.Length:>0} && last.Within(now,AgainMs)=>last,
            _=>null
        };
        if(reply==null)return null;
        string rest=reply.Finished?reply.Text:reply.Rest();
        // Only its closing question is left, so "continue" is the answer to it.
        if(ask==Ask.GoOn && rest.EndsWith('?') && Voice.SentenceBreaks.Count(rest)==0)return null;
        return rest.Length>0?rest:reply.Text;
    }
}

public partial class Popup{
    SpokenReply? lastReply,cutReply;
    object? replyScope;
    void CheckReplyScope(){
        var current=brain.Selection.ReplyScope;
        if(ReferenceEquals(current,replyScope))return;
        ForgetReplies();
        replyScope=current;
    }
    SpokenReply StartReply(string text,bool whole){
        CheckReplyScope();
        if(lastReply is {Finished:false})cutReply=lastReply;
        return lastReply=new SpokenReply{Text=CredentialText.Redact(text),Whole=whole};
    }
    void ForgetReplies()=>lastReply=cutReply=null;
    string? ReplyAgain(string request){
        CheckReplyScope();
        return SpokenReply.Answer(SpokenReply.Read(request),lastReply,cutReply,Now);
    }
    // Playback often outlives the HTTP request. Keep its own binding until
    // the player has actually stopped, even while waiting for the next sentence.
    async Task PlayReply(Brain.ProviderChoice choice,string text,SpokenReply reply,CancellationToken token,
        System.Threading.Channels.ChannelReader<string>? chunks=null){
        bool done=false;
        try{
            brain.RequireSelection(choice);
            using var binding=choice.Bind(token);
            var active=binding.Token;
            await voice.SpeakAsync(text,v=>{
                if(!active.IsCancellationRequested && ReferenceEquals(choice,brain.Selection))Orb.Input=SmallOrb.Input=v;
            },active,chunks,reply);
            token.ThrowIfCancellationRequested();
            brain.RequireSelection(choice);
            done=true;
        }catch(OperationCanceledException)when(!token.IsCancellationRequested && !ReferenceEquals(choice,brain.Selection)){
            throw new Brain.ProviderChangedException();
        }finally{reply.Over(done,Now);}
    }
    async Task ReadAloud(string text,CancellationToken token){
        if(CredentialText.Contains(text))return;
        State(3,"Speaking");FollowWords(text);
        echo=text;echoEnd=Now+1300;
        var choice=brain.Selection;
        try{await PlayReply(choice,text,StartReply(text,true),token);}
        finally{if(echo==text)echoEnd=Now+1200;}
    }
}
