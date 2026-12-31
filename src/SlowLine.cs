using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// One short line when a job takes long, such as "Looking at your screen." It only
// says what is being done right now, taken from what the job itself reports. It never
// says how the job will end, and a job that is quick enough never gets one.
internal static class SlowLine{
    internal const int After=1500;  // Milliseconds of real work before the line.
    internal const int Finish=400;  // What the line may still say once the answer is there.
    internal const int Echo=1200;   // How long the microphone may still hear it afterwards.

    // stage: the label of the current step. note: the last "…" text of this job, or empty.
    internal static string Words(string stage,string note,string request,bool mayName){
        string? step=stage switch{
            "Selecting tab"=>"Finding the tab.",
            "Navigating"=>"Working on the page.",
            "Drawing"=>"Drawing it.",
            "Recovering tab"=>"Bringing the tab back.",
            "Adjusting window"=>"Moving the window.",
            "Refreshing page"=>"Refreshing the page.",
            "Reading visible links" or "Checking visible links"=>"Looking at the links on the page.",
            "Checking video thumbnails locally"=>"Looking at the videos.",
            "Checking previous page"=>"Checking the previous page.",
            "Checking"=>"Checking this PC.",
            "Capturing"=>"Taking a screenshot.",
            "Observing"=>note.StartsWith("Checking")?"Checking the result.":"Looking at the window.",
            "Adjusting browser zoom" or "Checking Windows Update" or "Going back" or "Going forward" or "Looking for the file" or
                "Scrolling" or "Switching tabs" or "Waiting for the window"=>stage+".",
            _=>null};
        if(step!=null)return step;
        string said=note.Split('\n')[0].Trim().TrimEnd('…').Trim();
        bool thinking=said is "" or "Thinking";
        if(!thinking){
            if(said.StartsWith("Loading local AI"))return "Starting the AI model.";
            if(Regex.IsMatch(said,"^(?:Reading the (?:window|marked|requested)|Sharing the )"))return "Looking at your screen.";
            if(said.StartsWith("Creating an image"))return "Making the picture.";
            // A title or a name can be long, and it can be private.
            if(Regex.IsMatch(said,"^(?:Opening|Using) ") && !said.StartsWith("Using the "))return "Working in YouTube.";
            if(said.Length<=48 && Regex.IsMatch(said,@"^[A-Z][a-z]+ing [\w ’']+$"))return said+".";
        }
        // Only a step that has begun may be named after the request. Before that nobody knows what it will be.
        if(stage is "Acting" or "Opening")return Named(request,mayName)??"Working on it.";
        return said=="Thinking"?"Thinking about it.":"Working on it.";
    }
    static string? Named(string request,bool mayName){
        var m=Regex.Match(request.Trim().TrimEnd('.','?','!'),
            @"^(?:(?:please|now|then|okay|can you|could you|would you|will you) )*(?<do>open|launch|start|visit|go to|close|search|google|find|look for|look up|click|press|tap|select|choose|type|write)\b(?: (?:up|on|for))?(?: (?<what>.+))?$",RegexOptions.IgnoreCase);
        if(!m.Success)return null;
        string what=Regex.Split(m.Groups["what"].Value,@",| (?:and|then|on|in|at|with|to|from|for me|please)\b",RegexOptions.IgnoreCase)[0].Trim();
        what=Regex.Replace(Regex.Replace(what,"^(?:my|our) ","your ",RegexOptions.IgnoreCase),"^(?:a|an|up) ","",RegexOptions.IgnoreCase);
        bool named=mayName && what.Length is >1 and <=32 && what.Split(' ').Length<=4 && Regex.IsMatch(what,@"^[\p{L}\p{N}][\p{L}\p{N} .'’&+-]*$") &&
            !Tokens(what).Any(Halts) && !Regex.IsMatch(what,@"^(?:it|this|that|these|those|here|there|one|something)\b",RegexOptions.IgnoreCase);
        return m.Groups["do"].Value.ToLowerInvariant() switch{
            "open" or "launch" or "start" or "visit" or "go to"=>named?"Opening "+what+".":"Opening it.",
            "close"=>named?"Closing "+what+".":"Closing it.",
            "type" or "write"=>"Writing it.",
            "click" or "press" or "tap" or "select" or "choose"=>named?"Looking for "+what+".":"Looking for it.",
            _=>named?"Searching for "+what+".":"Searching."};
    }
    static bool Halts(string t)=>t is "stop" or "cancel" or "wait" or "hold" or "no" or "not" or "never" or "don't" or "quiet" or "pause" or "actually" or "instead" or "wrong";
    static string[] Tokens(string s)=>Regex.Split(s.ToLowerInvariant().Replace('’','\''),@"[^\p{L}\p{N}']+").Where(t=>t.Length>0).ToArray();
    // True when the microphone only heard the line itself. A word that could stop the job always counts as the person's.
    internal static bool IsLine(string line,string heard){
        var own=Tokens(line);var got=Tokens(heard);
        if(got.Length==0 || got.Length>own.Length+1)return false;
        if(got.Any(Halts))return false;
        // The words must come in the order of the line. In a short sentence one other word can be the
        // whole request, such as "close the window" during "Moving the window.", so there none may be.
        int next=0,other=0;
        foreach(string t in got){
            int at=Array.IndexOf(own,t,next);
            if(at<0)other++;else next=at+1;
        }
        return other<=(got.Length>=5?1:0);
    }
    // The answer begins with the words that were just spoken, such as "Opening Chrome. Verified on display 1."
    internal static string Rest(string line,string answer)=>
        line.Length>0 && answer.StartsWith(line,StringComparison.OrdinalIgnoreCase)?answer[line.Length..].Trim():answer;
}

// Dispatcher-owned. The job doesn't know about the line, and the line changes nothing about the job.
public partial class Popup{
    string slowSpoken="";              // The line that is being spoken or was spoken last.
    long slowUntil;                    // Until then the microphone may hear it. Long.MaxValue while it sounds.
    CancellationTokenSource? slowVoice,slowJob;
    int slowSounds;                    // 1 once the loudspeaker plays the line.
    bool slowWhole;

    async Task SlowLineFor(CancellationTokenSource job,string request,int traceId){
        try{
            string before=Answer.Text;
            // What is on the card is this job's own answer, no longer an older one or a "…" note.
            bool Answered()=>Answer.Text!=before && Answer.Text.Length>0 && !SmallBar.Progress(Answer.Text);
            bool Over()=>session!=job || job.IsCancellationRequested || mode is not (2 or 4) || Answered();
            long worked=0,last=Now;
            while(true){
                await Task.Delay(100);
                if(Over())return;
                bool working=mode==2 && pausedTask==null && possibleStop==null && !Desktop.Typing.Holding && !modal;
                // Waiting for the person isn't work. A busy window can make one round long, so it counts as it was.
                if(working)worked+=Now-last;
                last=Now;
                if(worked>=SlowLine.After && working && heard=="" && speakerPending==0 && pendingTurns.Count==0)break;
            }
            string note=Answer.Text!=before?Answer.Text:"";
            string line=SlowLine.Words(stage,note,request,!windowsPrivate && !Sensitive(request));
            Flow(traceId,"slow job line");
            Caption(line);
            if(Speak.IsChecked==true && voice.Language=="en" && !voice.RecentOutput && !await InCallNow() && QuietTime.Fills(Occasion))await SayLine(line,job,Over);
        }catch(Exception e){System.Diagnostics.Trace.WriteLine("Slow line: "+e.GetType().Name);}
    }
    async Task SayLine(string line,CancellationTokenSource job,Func<bool> over){
        using var speech=CancellationTokenSource.CreateLinkedTokenSource(job.Token);
        slowVoice=speech;slowJob=job;slowSpoken=line;slowUntil=long.MaxValue;slowSounds=0;slowWhole=false;
        try{
            var playing=voice.SpeakAsync(line,v=>{if(v>0 && slowVoice==speech)Volatile.Write(ref slowSounds,1);},speech.Token);
            bool ending=false;
            while(!playing.IsCompleted){
                await Task.WhenAny(playing,Task.Delay(40));
                if(mode==4 || Speak.IsChecked!=true)speech.Cancel();
                else if(!ending && over()){
                    ending=true;
                    // A line that nobody heard yet is not needed any more. One that has begun may end its word,
                    // and one that the answer begins with stays, so that it isn't said twice.
                    if(Volatile.Read(ref slowSounds)==0)speech.Cancel();
                    else if(SlowLine.Rest(line,Answer.Text)==Answer.Text)speech.CancelAfter(SlowLine.Finish);
                }
            }
            await playing;slowWhole=true;
        }catch(OperationCanceledException){}
        finally{
            if(slowVoice==speech)slowVoice=null;
            slowUntil=Now+SlowLine.Echo;
        }
    }
    // The part of the answer that is not spoken yet.
    string StillToSay(string answer){
        if(slowJob==null || slowJob!=session)return answer;
        if(slowVoice is {} speech){
            if(Volatile.Read(ref slowSounds)==0){speech.Cancel();return answer;}
        }else if(!slowWhole)return answer;
        return SlowLine.Rest(slowSpoken,answer);
    }
    // Called for all words from the microphone before anything else sees them. True: only GODVIEW's own line.
    bool OwnLine(string words,bool final,float[] samples,CancellationToken token){
        if(slowSpoken=="" || Now>slowUntil)return false;
        if(string.IsNullOrWhiteSpace(words)){
            // Something was heard, but no words. Holding the job for that would let the line stop it. A short "stop" still counts.
            if(!final || mode!=2 || session==null || samples.Length is <4800 or >64000)return false;
            Hearing(words,true);_=MissedStop(session,samples,token);return true;
        }
        if(!SlowLine.IsLine(slowSpoken,words)){slowVoice?.Cancel();return false;}
        if(final)Hearing(words,true);
        return true;
    }
    partial void DropOwnLine(string words,bool final,float[] samples,CancellationToken token,ref bool taken)=>taken=taken || OwnLine(words,final,samples,token);
    async Task MissedStop(CancellationTokenSource job,float[] samples,CancellationToken token){
        string text=await Refine(samples,token);
        if(session==job && mode==2 && CurrentStream(token) && LivePlanner.Key(text) is "stop" or "cancel" or "stop it" or "cancel that")Cancel(this,new());
    }
}
