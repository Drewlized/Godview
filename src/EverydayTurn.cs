using System;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>Small everyday requests with one fixed meaning. A null answer means another route may know it.</summary>
public partial class Popup
{
    /// <summary>One step that waits for a clear yes on the next turn.</summary>
    /// <param name="No">What a plain "no" leads to when the question itself was a guess. Null: it is left alone.</param>
    /// <param name="Back">A change on trial: every "no" takes it back at once, and "keep it" is a yes.</param>
    sealed record EverydayAsk(string Question,Func<CancellationToken,Task<string>> Run,bool OnlyWords=false,Func<CancellationToken,Task<string>>? No=null,bool Once=false,string Name="",Func<string>? Back=null,bool Harmless=false,string? Closes=null); // Harmless: a near voice may say yes while another app plays.
    // A page change this app made a moment ago. "Undo that" still means that page first.
    Desktop.PageStep? undoPage;

    async Task<string?> EverydayTurn(string q,IntPtr target,CancellationToken token)
    {
        if(await CancelTurn(q,target,token) is string cancelled)return cancelled;
        if(await CodeTurn(q,target,token) is string inCode)return inCode;
        if(CommonAction.Read(q) is {} common && await CommonTurn(q,common,target,token) is {} said)return said;
        if(await ArrangeTurn(q,target,token) is {} placed)return placed;
        if(await BarTurn(q,target,token) is {} barred)return barred;
        if(await SystemTurn(q,target,token) is {} system)return system;
        if(await ScreenJobTurn(q,target,token) is {} arranged)return arranged;
        if(await QuickAnswerTurn(q,target,token) is string quick)return quick;
        if(KeyRequest.Read(q) is {} key){
            if(undoPage is {} page && page.Window==target && Environment.TickCount64-page.Time is >=0 and <=45000 && Desktop.RecoveryRequest(q))return null;
            if(key.Key is {} plain && Desktop.OtherMeaning(target,plain,q) is string other)return other;
            return key.Key is {} wanted?await KeyTurn(q,wanted,target,token):key.Reply;
        }
        if(VolumeRequest.Read(q) is {} volume && !(Intent.MicCheck(q) || Intent.IsDiscussion(q))){
            int now=Actions.Volume.Current(),level=volume.Target(now);
            return await Everyday(q,volume.Question(now),$"Set the volume to {level}%?","Set volume",async ct=>{
                await TaskCheckpoint(ct);RequireReadyToDispatch();
                Actions.Volume.Apply(null,level);
                return Actions.Volume.Read().Text;
            },token);
        }
        if(DesktopRequest.Read(q) is bool show && !Intent.IsDiscussion(q))
            return await Everyday(q,null,show?"Minimize all windows?":"Bring the windows back?","Continue",async ct=>{
                await TaskCheckpoint(ct);RequireReadyToDispatch();
                return await windows.ShowDesktop(show,ct);
            },token);
        if(BrowserCommand.Read(q) is {} command && await BrowserTurn(q,command,target,token) is string browsed)return browsed;
        if(WindowsVersion.Asked(q) && WindowsVersion.Here() is string version)return version;
        // Only inside Windows Settings. In an editor or on a page the same words mean its own text.
        if(WindowsSettings.TextSize(q) && Desktop.InSettings(target) && WindowsSettings.Parse("open text size settings",false) is {} size){
            await AllowWindowsStep(q,"Open "+size.Page.Title+" in Settings?","Open",token);
            windows.OpenPage(size.Page.Uri);
            return WindowsSettings.Opening(size with{Changes=true});
        }
        if(await SearchProgramTurn(q,target,token) is string inside)return inside;
        if(TypeRequest.Read(q) is {} typing && Navigate.IsChecked==true && await TypeTurn(q,typing,target,token) is string typed)return typed;
        return await CloseTurn(q,target,token) ?? await ProgramTurn(q,target,token);
    }
    // Automatic actions off always waits for the button. Otherwise a question waits for a spoken or typed yes.
    async Task<string> Everyday(string q,string? question,string summary,string button,Func<CancellationToken,Task<string>> run,CancellationToken token,Func<CancellationToken,Task<string>>? no=null)
    {
        if(Navigate.IsChecked!=true)await Review(q,question??summary,button,token);
        else if(question!=null){Ask(new(null,0,null,false,Each:new(question,run,No:no)),45);return question;}
        return await run(token);
    }
    // Null when the cursor is not in a text box, so another route can look for one.
    async Task<string?> TypeTurn(string q,TypeRequest typing,IntPtr target,CancellationToken token)
    {
        if(typing.Unclear){
            if(!await Task.Run(()=>Desktop.InsertFocused(target,typing.Text,token,look:true),token))return null;
            var seen=await Task.Run(()=>Desktop.ReadKeyTarget(target),token).WaitAsync(TimeSpan.FromSeconds(4),token);
            Ask(new(null,0,null,false,Each:new(typing.Question,async ct=>{
                // The answer may be typed, so go back to the text box first. It has to be the same one.
                var now=await Task.Run(()=>Desktop.ReadKeyTarget(target),ct).WaitAsync(TimeSpan.FromSeconds(4),ct);
                return now.Process==seen.Process && now.Element==seen.Element && await TypeTurn(q,typing with{Unclear=false},target,ct) is string typed?typed:
                    "The cursor is no longer in that text box, so I typed nothing.";
            },Harmless:true)),45);
            return typing.Question;
        }
        await TaskCheckpoint(token);RequireReadyToDispatch();
        string said="Typed.";
        if(!await Task.Run(()=>Desktop.InsertFocused(target,typing.Text,token,tell:s=>said=s),token)){
            // A page such as Google Docs draws its text and takes the keys in a hidden box.
            if(await Task.Run(()=>Desktop.TypeHidden(target,typing.Text,token,RequireReadyToDispatch),token) is not {} shown)return null;
            replyActed=true;
            return typing.Send && shown=="Typed."?shown+" "+await KeyTurn(q,new("Enter",13),target,token):shown;
        }
        replyActed=true; // "Make the text bigger" is about this text now, not about the answer.
        // Sending is a separate step with its own question, and never for text that isn't there.
        return typing.Send && said.StartsWith("Typed",StringComparison.Ordinal)?said+" "+await KeyTurn(q,new("Enter",13),target,token):said;
    }
    async Task<string> KeyTurn(string q,KeyRequest key,IntPtr target,CancellationToken token)
    {
        if(target==0)return "Click where you want it first, then ask again.";
        var seen=await Task.Run(()=>Desktop.ReadKeyTarget(target),token).WaitAsync(TimeSpan.FromSeconds(4),token);
        string? question=key.Question(seen.App,seen.Field,seen.Selection,seen.Explorer,seen.Button);
        return await Everyday(q,question,$"Press {key.Said} in {seen.App}?","Press",async ct=>{
            await TaskCheckpoint(ct);State(2,"Acting");
            return await Task.Run(()=>Desktop.PressKey(key,seen,question!=null,ct,RequireReadyToDispatch,send=>PressEscape(send,ct)),ct);
        },token);
    }
}
