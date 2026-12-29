using System;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
namespace DrewOrbit;

public static partial class Desktop
{
    internal sealed record BrowserPair(TabTask First,PageRequest? Link,string? Toolbar);
    internal static BrowserPair? ContinueOnTab(string speech){
        if(speech.Length>350 || Intent.IsDiscussion(speech))return null;
        var m=Regex.Match(Actions.CommandText(speech),@"(?i)^(.{2,98}?\btabs?\b.{0,65}?)\s*[,;.]*\s+(?:and then|then|and|after that)\s+(.+)$");
        if(!m.Success)return null;
        string lead=Words(m.Groups[1].Value), rest=m.Groups[2].Value;
        if(Regex.IsMatch(lead,@"\b(?:new|another|not|never|close|remove|delete|cancel|explorer|folder|notepad|if|unless|or|and|then|instead|without|avoid|stop|why)\b"))return null;
        int n=TabPosition(lead);if(n==0)n=RelativeTab(lead);
        string title=n==0?TabGoal(lead)??"":"";
        if(n==0 && title=="")return null;
        var link=PageIntent(rest);
        string? tool=ToolbarIntent(rest);
        // There is no pointer anchor on a page we haven't visited yet.
        if(tool==null && (link==null || link.Point || link.Copies))return null;
        return new(new(title,n,null,false),link,tool);
    }
}
public partial class Popup
{
    async Task<string> FollowInTab(Desktop.BrowserPair plan,nint h,CancellationToken token,int traceId){
        predictions.Reset();
        var owner=session;
        cancelKey=cancelKey||RegisterHotKey(handle,2,0x4000,27);
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(16000);
        var ct=timeout.Token;
        State(2,"Selecting tab");
        await TaskCheckpoint(ct);
        Flow(traceId,"tab selection");
        var result=await Uncovered(h,ct,()=>{
            Desktop.LinkOutcome? click=null;
            string? navigation=null;
            var first=Desktop.RunTabWork(h,plan.First,ct,RequireReadyToDispatch,recheck=>{
                Flow(traceId,"tab verified");
                Dispatcher.InvokeAsync(()=>TaskCheckpoint(ct)).Task.Unwrap().WaitAsync(ct).GetAwaiter().GetResult();
                void Commit(){recheck();RequireReadyToDispatch();ct.ThrowIfCancellationRequested();}
                Commit();
                if(plan.Link!=null)click=Desktop.UsePage(h,plan.Link,null,ct,null,Commit);
                else navigation=Desktop.ToolbarAction(h,plan.Toolbar!,ct,Commit,s=>Flow(traceId,s));
            });
            return (first,click,navigation);
        });
        token.ThrowIfCancellationRequested();
        if(session!=owner)throw new OperationCanceledException(token);
        if(result.click is {} outcome){
            recentPage=outcome.Step;
            pendingChoice=outcome.Choices;
            if(pendingChoice!=null)_=ForgetChoice(pendingChoice);
            Flow(traceId,outcome.Step!=null?"verified page":"link response");
            return outcome.Message;
        }
        return result.navigation??result.first;
    }
}
