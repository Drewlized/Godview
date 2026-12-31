using System;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>"Select the second paragraph", "make the title bold", "fix the spelling here". Null means "not mine, carry on".</summary>
public partial class Popup
{
    async Task<string?> EditTurn(string q,bool heard,IntPtr target,CancellationToken token,bool part=false)
    {
        if(EditRequest.Read(Actions.CommandText(q)) is not {} ask)return null;
        // "Don't" and a pause came right before this. The rule for that comes later and must see these words.
        if(heard && Now<negativeUntil && ReferenceEquals(live,negativeSession))return null;
        // "Make it bold" and "put this at the top" can mean the floating answer that is on the screen or just was.
        if(ask.Selection && !Regex.IsMatch(q,@"\bselect(?:ed|ion)\b|\btext\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant) &&
            ReadReplyChange(q,FloatsNow || lastFloat is {} l && Now-l.At<30000)!=null)return null;
        async Task<Desktop.TextSpot?> Look(IntPtr h){
            if(h==0)return null;
            try{return await Task.Run(()=>Desktop.ReadTextSpot(h),token).WaitAsync(TimeSpan.FromSeconds(4),token);}
            // Not every app shows its text, and some are never touched.
            catch(Exception e)when(e is TimeoutException or System.Windows.Automation.ElementNotAvailableException or System.Runtime.InteropServices.COMException or InvalidOperationException && e is not OperationCanceledException){return null;}
        }
        Task<EditPlan?> Work(Desktop.TextSpot at)=>Task.Run(()=>TextEdit.Plan(ask,at.Text,at.Start,at.Length,Spelling.Check),token);
        var spot=await Look(target);
        if(spot==null && !(ask.Part.Unit is "sentence" or "paragraph" or "word" && ask.Act!=EditAct.Style || ask.Part.Unit is "sentence" or "paragraph"))return null;
        if(spot?.Refuse!=null)return ask.Selection?null:spot.Refuse;
        var plan=spot==null?null:await Work(spot);
        if(spot!=null && plan==null)return null;
        // A click answers this, so nobody has to say it twice. It waits a moment and then does it.
        if(plan==null || plan.Point){
            string ask1=plan==null?"Click in the text, and I’ll do it.":plan.Refuse!.StartsWith("The cursor")?"Click in the one you mean, and I’ll do it.":Regex.Replace(plan.Refuse!,@"Click on (it|the one you mean)\.$","Click on $1, and I’ll do it.");
            State(2,"Waiting for your click");Thread(q,ask1);if(Live)Caption(ask1);
            string seen=spot==null?"":spot.Text;int cursor=spot?.Start??-1;
            for(long end=Now+15000;Now<end;){
                if(!await Desktop.Clicked(end,token))break;
                await Task.Delay(120,token); // The app moves its cursor first.
                var front=Desktop.Target(0);
                if(front==0 || Desktop.InputHeld() || await Look(front) is not {} there)continue;
                if(there.Refuse!=null)return there.Refuse;
                if(spot!=null && there.Text==seen && there.Start==cursor && there.Length==spot.Length)continue;
                if(await Work(there) is {} better && !better.Point){spot=there;plan=better;break;}
            }
            if(plan==null || plan.Point || spot==null)return "I saw no click there, so I changed nothing.";
        }
        if(plan.Refuse!=null)return plan.Refuse;
        async Task<string> Run(CancellationToken ct){
            await TaskCheckpoint(ct);RequireReadyToDispatch();State(2,"Acting");
            if(!part)UndoLog.Begin(TaskHistoryRules.Keep(q).Text); // All parts of one job go back together.
            for(bool again=false;;again=true){
                var (at,now)=(spot!,plan!);
                string done=await Task.Run(()=>ask.Act==EditAct.Style?Desktop.StyleText(at,now,ask,ct,RequireReadyToDispatch):Desktop.EditText(at,now,ct,RequireReadyToDispatch),ct);
                // The text was changed between reading and typing, for example while a question was open. Then work it out once more.
                if(done==Desktop.TextMoved && !again && plan.Question==null && await Look(at.Window) is {Refuse:null} fresh && await Work(fresh) is {Refuse:null,Question:null} next &&
                    // It must still be the same part. A sentence that they just wrote is not "the last sentence" that they meant.
                    next.Before.Substring(next.Start,next.Length)==now.Before.Substring(now.Start,now.Length)){spot=fresh;plan=next;continue;}
                // Only when all of it was done.
                return done==now.Done && ask.Act is not (EditAct.Style or EditAct.Select)?done+BeforeAfter.Of(now.Before,now.Changes):done;
            }
        }
        if(ask.Act==EditAct.Select)return await Run(token);
        windowsRequest=q; // "Yes, make it uppercase" answers this question. "Yes, open Word" does not.
        return await Everyday(q,plan.Question,plan.Say,"Change it",Run,token);
    }
}
