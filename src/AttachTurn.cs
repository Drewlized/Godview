using System;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>
/// Finds a file from a description and attaches it in the window in front. One question names the file and the window,
/// because a web page has the file as soon as it is chosen. It never presses Send.
/// </summary>
public partial class Popup
{
    sealed record AttachAsk(FileList List,AttachRequest Request,Desktop.AttachPlace Into)
    {
        internal FoundFile File=>List.Matches.Files[List.Start];
        internal string Question=>$"Attach “{File.Name}” to “{AttachWords.Place(Into.Title)}”?";
    }
    // Null means the words belong to another route.
    async Task<string?> AttachTurn(string q,string cmd,IntPtr target,WindowsOpen open,CancellationToken token)
    {
        if(open.Attach is {} ask && await AttachReply(q,cmd,ask,target,token,open.Click) is string reply)return reply;
        if(Intent.IsDiscussion(q) || WindowsControl.OnlyAsks(q) && !Regex.IsMatch(q,@"(?i)^\W*(?:can|could|would|will) you\b"))return null;
        bool waiting=target!=0 && await Task.Run(()=>Desktop.FileWindow(target)!=0,token);
        if(AttachRequest.Read(cmd,DateTime.Now,waiting) is not {} request)return null;
        // "Attach it" needs a file that was just named.
        FileList? last=request.File==null?open.Files:null;
        if(request.File==null && last==null)return null;
        windowsPrivate=true;
        if(target==0)return "Click the window where the file belongs first, then ask again.";
        if(last==null){
            State(2,"Looking for the file");
            var (found,partial)=await files.Find(request.File!,token);
            token.ThrowIfCancellationRequested();
            last=new(request.File!,await Task.Run(()=>FileMatches.Rank(request.File!,found),token).WaitAsync(token),0,partial);
            if(last.Matches.Files.Length==0)return last.Text(DateTime.Now)+" Nothing was attached.";
        }
        var into=await Task.Run(()=>Desktop.PlaceOf(target),token).WaitAsync(TimeSpan.FromSeconds(4),token);
        return OfferAttach(new(last,request,into));
    }
    string OfferAttach(AttachAsk ask)
    {
        windowsPrivate=true;
        Ask(new(null,0,null,false,Attach:ask),90);
        string said=ask.List.Text(DateTime.Now);
        const string open=" Should I open it?";
        return (said.EndsWith(open,StringComparison.Ordinal)?said[..^open.Length]:said)+$" Should I attach it to “{AttachWords.Place(ask.Into.Title)}”?";
    }
    async Task<string?> AttachReply(string q,string cmd,AttachAsk ask,IntPtr target,CancellationToken token,bool click)
    {
        if(AttachRequest.Yes(cmd))return await AttachFile(q,ask,token,click);
        // "Open it" looks at the file first. The question about attaching is over then.
        if(Regex.IsMatch(WindowsSettings.Words(cmd),"^(?:(?:no|wait|first) )*open (?:it|that|that one|the file)(?: first)?$"))return await OpenFile(q,ask.File,token,click);
        var (kind,file)=ask.List.Choose(cmd);
        switch(kind){
            case FileList.Reply.Open:
                // "The second one" names a file that was not shown yet, so it gets its own question.
                return file==ask.File?await AttachFile(q,ask,token,click):OfferAttach(ask with{List=ask.List.At(file!)});
            case FileList.Reply.No:return "Okay. I attached nothing.";
            case FileList.Reply.Repeat:return OfferAttach(ask);
            case FileList.Reply.More:return ask.List.Next?OfferAttach(ask with{List=ask.List.Later()}):"There are no others. "+OfferAttach(ask);
            case FileList.Reply.Named or FileList.Reply.Maybe:
                if(await NamesSomethingElse(q,cmd,token)==true && Regex.IsMatch(cmd,@"^\W*(?:open|play|show)\b",RegexOptions.IgnoreCase))return null;
                return OfferAttach(ask with{List=ask.List.At(file!)});
            default:return null;
        }
    }
    // From here on a program may be reading the file.
    bool attachHanded;
    async Task<string> AttachFile(string q,AttachAsk ask,CancellationToken token,bool click,bool allowed=false)
    {
        windowsPrivate=true;
        var file=ask.File;IntPtr h=ask.Into.Window;
        string place=AttachWords.Place(ask.Into.Title),name=file.Name;
        if(files.Problem(file) is {} problem)return problem+" Nothing was attached.";
        if(!allowed)await AllowWindowsStep(q,ask.Question,"Attach",token,click);
        if(!await Task.Run(()=>Desktop.StillAt(ask.Into),token))return "That window changed since I asked, so I attached nothing. Go back to it and ask again.";
        await HandOver(h,token);
        IntPtr chooser=Desktop.FileWindow(h);
        // The window behind the one for choosing a file shows the result.
        IntPtr shows=chooser==h?Desktop.Behind(h):h;
        int before=await Task.Run(()=>shows==0?-1:Desktop.ShowsFile(shows,file.FileName,chooser),token);
        if(chooser==0){
            var (window,why)=await OpenFileWindow(q,ask,token);
            if(window==0)return why;
            chooser=window;
        }
        State(2,"Attaching");
        await TaskCheckpoint(token);
        // Right before it goes in: still the same file.
        if(files.Problem(file) is {} moved)return moved+" Nothing was attached. The window for choosing a file is open.";
        attachHanded=true;
        string? wrong=await Task.Run(()=>Desktop.ChooseFile(chooser,file.Path,RequireReadyToDispatch,token),token);
        if(wrong!=null)return wrong;
        string sent=ask.Request.Send?" I haven’t sent it. Look it over, then say “send it”.":" Nothing was sent.";
        // A large file takes a while. After eight seconds it only says what it did.
        for(int i=0;i<16 && shows!=0;i++){
            await Task.Delay(500,token);
            if(await Task.Run(()=>Desktop.ShowsFile(shows,file.FileName),token)>Math.Max(before,0))return $"I attached “{name}” to “{place}”.{sent}";
        }
        return $"I chose “{name}” in “{place}”, but I can’t see it there yet. Please check it.{sent}";
    }
    // Presses the button for a file, and one entry of the menu that it may open. Looks for the window after each.
    async Task<(IntPtr Window,string Why)> OpenFileWindow(string q,AttachAsk ask,CancellationToken token)
    {
        IntPtr h=ask.Into.Window;var request=ask.Request;var wanted=ask.List.Request;
        string[]? before=null;string pressed="",agreed="";bool scrolled=false;
        for(int step=0;step<3;step++){
            State(2,"Looking");
            var idle=await Desktop.ReadyForRequest(token);
            if(idle.Window!=h && !Desktop.FrontIsMenuOf(h))return (0,"Another window is in front, so I attached nothing.");
            var look=await Task.Run(()=>Desktop.LookForAttach(h,wanted.Kind,request.Field,wanted.Terms,before,token),token);
            if(look.Same.Length>0){
                string names=string.Join(" and ",System.Linq.Enumerable.Take(System.Linq.Enumerable.Distinct(System.Linq.Enumerable.Select(look.Same,s=>"“"+AttachWords.Place(s)+"”")),3));
                return (0,$"I see more than one place for a file: {names}. Click the right one, then ask me again while its window is open. Nothing was attached.");
            }
            if(look.Pick<0){
                if(pressed!="")return (0,$"I pressed “{pressed}”, but no window for choosing a file opened. Nothing was attached.");
                if(!scrolled && await Task.Run(()=>Desktop.ShowAttach(h,wanted.Kind,request.Field,wanted.Terms,token),token)){scrolled=true;step--;await Task.Delay(300,token);continue;}
                return (0,"I can’t find a button for files in this window. Open its window for choosing a file, then ask me again. Nothing was attached.");
            }
            string label=AttachWords.Place(look.Labels[look.Pick]);
            // The yes was about the file. A button that only says "Upload" may send one that was chosen earlier, so it gets its own click.
            if(look.Asks && label!=agreed){
                var asked=Review(q,$"Press “{label}” in “{AttachWords.Place(ask.Into.Title)}”? It doesn’t say what it does.","Press",token,true);
                if(mode==4)CodeHint.Text="This one needs a click.";
                await asked;
                if(!await Task.Run(()=>Desktop.StillAt(ask.Into),token))return (0,"That window changed since I asked, so I attached nothing. Go back to it and ask again.");
                await HandOver(h,token);
                agreed=label;step--;continue; // The window is read again before the press.
            }
            using(var view=await ClearView.Begin(this,h,token)){
                await TaskCheckpoint(token);RequireReadyToDispatch();State(2,"Acting");
                void Gate(bool done){idle.RequireInput(Desktop.Measure(),done);if(!done)RequireReadyToDispatch();}
                try{await Task.Run(()=>Desktop.PressAttach(h,look,Gate,token),token);}
                // The press may have worked and only its answer is missing. The window says so.
                catch(InvalidOperationException) when(!token.IsCancellationRequested && Desktop.DialogOver(h)){}
            }
            pressed=label;before=look.Labels;
            // The first file window of a program can take seconds. Until it is ready, the window behind it takes nothing.
            for(int i=0,late=0;i<60;i++){
                if(Desktop.FileWindow(h) is var window && window!=0){await Task.Delay(150,token);return (window,"");}
                // A menu shows sooner than the window does.
                if(i>=15 && late<160 && Desktop.DialogOver(h)){i=15;late++;await Task.Delay(50,token);continue;}
                if(i==16 && step<2 && (await Task.Run(()=>Desktop.LookForAttach(h,wanted.Kind,"",wanted.Terms,before,token),token)).Pick>=0)break;
                await Task.Delay(50,token);
            }
        }
        return (0,$"I pressed “{pressed}”, but no window for choosing a file opened. Nothing was attached.");
    }
}
public static partial class Desktop
{
    /// <summary>Something that opened over this window keeps it from taking clicks.</summary>
    internal static bool DialogOver(IntPtr h)=>FileWindow(h)!=0 || !IsWindowEnabled(h);
    /// <summary>The window that a dialog belongs to.</summary>
    internal static IntPtr Behind(IntPtr dialog)=>GetWindow(dialog,4) is var owner && owner!=0?GetAncestor(owner,2):0;
}
