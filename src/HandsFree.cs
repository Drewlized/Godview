using System;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Forms=System.Windows.Forms;

namespace DrewOrbit;

public partial class Popup
{
    Desktop.Board? numberBoard;
    NumberBoard? overlay;
    int numberPage;
    bool standby;
    int reviewCode;
    int nextReview;
    bool MatchesReview(string q,int expected)=>expected==reviewCode && CodeMatches(q,expected,Now,expires);
    long expires;
    static bool Wake(string q)=>Regex.IsMatch(Actions.CommandText(q).ToLowerInvariant().Replace("i'm","i m").Replace("i\u2019m","i m"),@"^(?:(?:hey |okay )?(?:drew )?orbit[ ,]*)?(?:wake up|resume listening|start listening|i m back)$");
    static bool SleepMic(string q)=>Regex.IsMatch(q,@"^(?:go on standby|pause listening|take a break|stand by|standby|pause (?:orbit|god ?view))$");
    static bool CodeMatches(string q,int code,long now,long until){
        return code!=0 && now<until && q=="approve this step";
    }
    bool ReviewWords(string words,bool final,bool verified=false){
        if(mode!=4 || reviewCode==0)return false;
        string q=Actions.CommandText(words).ToLowerInvariant();
        if(!Regex.IsMatch(q,@"^(confirm|approve)\b"))return false;
        if(final && verified && MatchesReview(q,reviewCode)){
            reviewCode=0;phrase++;heard="";DropDraft();predictions.Reset();consent?.TrySetResult();
        }else if(final && Now>=expires){
            EndTurn();State(1,"Listening");Caption("Review expired. Please ask again.");
        }
        return true;
    }
    async Task CheckWake(Task<string> decode,int id,CancellationToken token){
        int epoch=speechEpoch;
        var words=await decode;
        if(standby && id==phrase && StillOwned(null,epoch,token) && Wake(Actions.CommandText(words).ToLowerInvariant()))Park(false);
    }
    async Task CheckReview(string partial,Task<string> decode,int expected,CancellationToken token){
        int epoch=speechEpoch;
        var pending=consent;
        var refined=await decode;
        if(!StillOwned(null,epoch,token) || mode!=4 || reviewCode!=expected || !ReferenceEquals(pending,consent))return;
        var first=Actions.CommandText(partial).ToLowerInvariant();
        var final=Actions.CommandText(refined).ToLowerInvariant();
        if(MatchesReview(first,expected) && MatchesReview(final,expected))
            ReviewWords(refined,true,true);
        else CodeHint.Text=secondLook || plainReview?"Say “yes” or “no”":"Say “approve this step”";
    }
    void Park(bool value){
        ResetTurns();ForgetReplies();Desktop.DropPanels();HideGuide();floatingWords?.Hide();CutReply();DropReplyAsk();
        EndTurn();ClearNumbers();standby=value;earlyDone="";phrase++;
        liveCapture.Invalidate();moments.Clear();frameTarget=0;spokenPoint=null;ClearVideo();liveControls=null;
        CaptureLabel.Text=value?"Mic only":"";
        State(1,value?"Standby":"Listening");
        var note=value?"Mic on · screen paused · say “Godview, wake up”":"Listening again";
        Caption(note);if(!mini)Thread(value?"Standby":"Live voice",note);
    }
    long shownAt;
    void ClearNumbers(){
        teachTarget=null;numberBoard=null;overlay?.Dispose();overlay=null;numberPage=0;
    }
    void DrawNumbers(){
        if(numberBoard==null)return;
        overlay?.Dispose();
        overlay=new NumberBoard(numberBoard,numberPage);
        overlay.Show();shownAt=Now;
    }
    void CheckNumbers(){
        if(mode==4 && Live && Now>=expires){
            EndTurn();Caption("Review expired. Ask again.");return;
        }
        CloseStaleNumbers();
    }
    // Labels cover other apps, so they expire with the microphone off too.
    void CloseStaleNumbers(){
        if(numberBoard!=null && (Now-shownAt>60000 || !Desktop.BoardValid(numberBoard))){
            ClearNumbers();Caption("Numbers closed · ask to show them again");
        }
    }
    internal static int? ChoiceIndex(string words){
        string q=Actions.CommandText(words).ToLowerInvariant();
        q=Regex.Replace(q,@"^(?:(?:click|select|tap|choose|pick|press|go to|use|open)(?: on)? )?(?:(?:the )?(?:number|option|button) |#)?","");
        if(q.Contains("percent") || string.IsNullOrWhiteSpace(q))return null;
        int? n=Actions.SpokenNumber(q);
        return n is >=1 and <=24?n-1:null;
    }
    /// <summary>Words that belong to the numbers on the screen while they are shown.</summary>
    internal static bool BoardCommand(string cmd)=>ChoiceIndex(cmd)!=null || cmd is "more numbers" or "next numbers" or "previous numbers" or "previous page" or "next page" or
        "hide numbers" or "clear numbers" or "remove numbers" or "dismiss numbers";
    internal static bool NumberRequest(string q)=>Regex.IsMatch(q,@"^(?:(?:show|display|put up|give me|show me|turn on|bring up) (?:the |some |all )?)?(?:numbers|number labels|numbered controls|numbered buttons)(?: on (?:the |my )?screen)?$|^number (?:the |all |these )?(?:buttons|controls|options|links|everything|screen)$");
    async Task<string> Numbers(string cmd,IntPtr target,CancellationToken token){
        if(NumberRequest(cmd)){
            ClearNumbers();
            var board=await Desktop.ReadNumbers(target,token);
            token.ThrowIfCancellationRequested();
            if(board==null)return "I couldn’t list the controls in time. Please try again.";
            if(!Desktop.BoardValid(board))return "The window changed. Ask again.";
            liveCapture.Invalidate();
            numberBoard=board;
            // Numbers asked for right after a name wasn't found: the choice teaches that name.
            if(missedName!=null && Now-missedAt<60000)teachTarget=missedName;
            missedName=null;
        }else if(cmd is "hide numbers" or "clear numbers" or "remove numbers" or "dismiss numbers"){
            ClearNumbers();return "Numbers hidden.";
        }else if(numberBoard!=null && cmd is ("next numbers" or "more numbers" or "previous numbers" or "next page" or "previous page")){
            numberPage=Math.Clamp(numberPage+(cmd.StartsWith("previous")?-1:1),0,numberBoard.Pages-1);
        }else if(numberBoard is {} board && ChoiceIndex(cmd) is int index){
            var page=board.Page(numberPage);
            if(index>=page.Length)return "Choose a visible number.";
            var item=page[index];var learnFrom=teachTarget;ClearNumbers();
            await HandOver(board.Window,token);
            var idle=await Desktop.ReadyForRequest(token);
            bool ordinary=await Task.Run(()=>Desktop.Choose(board,item),token);
            token.ThrowIfCancellationRequested();
            idle.RequireUnchanged();
            string id=item.Id.ToString();
            string desc=Desktop.Describe(board.Window,"click",id,0,0);
            if(!ordinary && !check && Navigate.IsChecked==true && await Task.Run(()=>Desktop.AskPress(board.Window,id,"click "+item.Label,true),token) is {} risky)
                return AskToPress(risky,"click "+item.Label,new(),new(),null);
            if(!ordinary || Navigate.IsChecked!=true){
                await Review(cmd,desc,"Allow step",token);
                await HandOver(board.Window,token);
                idle=await Desktop.ReadyForRequest(token);
            }
            else {Thread(cmd,desc);idle.RequireUnchanged();}
            token.ThrowIfCancellationRequested();
            try{
                Opacity=0;
                await Task.Delay(65,token);
                idle.RequireUnchanged();
                await Task.Run(()=>{
                    if(!Desktop.BoardValid(board))throw new InvalidOperationException("The window changed. Ask for numbers again.");
                    Desktop.Execute(board.Window,"click",id,0,0,token,true,expectedView:board.State,checkInput:after=>{
                        if(after)idle.RequireInput(Desktop.Measure(),true);
                        else idle.RequireUnchanged();
                    });
                },token);
            }finally{Opacity=1;}
            if(!check && ordinary && learnFrom!=null && !Desktop.KeepsNothing(board.Window))try{Lessons.Mine.Observe(learnFrom,item.Label);}catch(System.IO.IOException){}catch(UnauthorizedAccessException){}
            return "Selected "+(index+1)+".";
        }else{
            ClearNumbers();return "Numbers hidden.";
        }
        DrawNumbers();
        return "Say a number or “hide numbers”."+(numberBoard!.Pages>1?$" Page {numberPage+1} of {numberBoard.Pages}. Say “more numbers” for more.":"");
    }
}
