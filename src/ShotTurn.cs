using System;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using F=System.Windows.Forms;

namespace DrewOrbit;

/// <summary>
/// "Put a picture of this chart in my reply." Takes it from the window that is meant, shows it, and asks once. Only a yes
/// writes it to the disk and attaches it. It never presses Send.
/// </summary>
public partial class Popup
{
    sealed record ShotAsk(ShotRequest Request,WindowCard From,Desktop.AttachPlace Into,ShotMedia Media)
    {
        internal string What=>Request.Seconds>0?"clip":"picture";
        internal string Question=>$"Attach this {What} of “{AttachWords.Place(From.Title)}” to “{AttachWords.Place(Into.Title)}”?";
    }
    ShotAsk? shotShown;ShotPreview? shotPreview;F.Timer? shotTimer;

    // Null means the words belong to another route.
    async Task<string?> ShotTurn(string q,string cmd,IntPtr target,WindowsOpen open,CancellationToken token)
    {
        if(open.Shot is {} ask && await ShotReply(q,cmd,ask,token,open.Click) is string reply)return reply;
        if(Intent.IsDiscussion(q) || WindowsControl.OnlyAsks(q) && !Regex.IsMatch(q,@"(?i)^\W*(?:can|could|would|will) you\b"))return null;
        if(ShotRequest.Read(cmd) is not {} request)return null;
        bool wasPrivate=windowsPrivate;windowsPrivate=true;
        if(request.Seconds>ShotRequest.Longest)return $"I can record up to {ShotRequest.Longest} seconds for a message. Ask for a shorter one.";
        // Where the person points, before anything else happens.
        Point? mouse=Desktop.CursorAt(out var at)?at:null;
        var (cards,under)=await Task.Run(()=>(Desktop.WindowCards(),mouse is {} p?Desktop.WindowUnder(p):0),token).WaitAsync(TimeSpan.FromSeconds(4),token);
        var plan=ShotWindows.Read(request,cards,target,under);
        string what=request.Seconds>0?"record":"take a picture of";
        switch(plan.Say){
            case ShotWindows.Say.Ready:return await OfferShot(request,plan.From!,plan.To!,mouse,token);
            case ShotWindows.Say.WhichSource:
                return AskWindow(plan.Choices,(card,next)=>(plan.To??(card.Handle==target?null:cards.FirstOrDefault(c=>c.Handle==target))) is {} to?
                    OfferShot(request,card,to,mouse,next):Task.FromResult("Click the message it belongs in first, then ask again."));
            case ShotWindows.Say.WhichTarget:return AskWindow(plan.Choices,(card,next)=>OfferShot(request,plan.From!,card,mouse,next));
            case ShotWindows.Say.NoTarget:return "I don’t see the message it belongs in. Open it, then ask again.";
            case ShotWindows.Say.Same:return $"That is one window. Tell me which other window to {what}.";
            // "A picture of the Eiffel Tower" is nothing that is open here. Someone else knows what to do with it.
            case ShotWindows.Say.NoSource when request.Source!="" && !request.Screen:windowsPrivate=wasPrivate;return null;
            default:return request.Source!=""?$"I don’t see “{AttachWords.Place(request.Source)}” among the open windows, so I took nothing.":
                $"I don’t see another open window to {what}. A minimized one has to be opened first.";
        }
    }
    async Task<string> OfferShot(ShotRequest request,WindowCard from,WindowCard to,Point? mouse,CancellationToken token)
    {
        windowsPrivate=true;
        // The same windows that are never read from behind are never photographed either.
        if(SourceReader.Refusal(from) is {} no)return no+" I took nothing.";
        if(PrivateWindow.Refusal(from.App,await Desktop.SourceEyes.Private(from,token)) is {} hidden)return hidden+" I took nothing.";
        var into=await Task.Run(()=>Desktop.PlaceOf(to.Handle),token).WaitAsync(TimeSpan.FromSeconds(4),token);
        await TaskCheckpoint(token);
        long nextPrivate=0;
        State(2,request.Seconds>0?$"Recording {request.Seconds} seconds":"Taking a picture");
        var media=request.Seconds>0?
            await Task.Run(()=>Desktop.TakeClip(from.Handle,request.Part,mouse,request.Seconds,Changed,token),token):
            await Task.Run(()=>Desktop.TakePicture(from.Handle,request.Part,mouse,token),token).WaitAsync(TimeSpan.FromSeconds(12),token);
        // Another page may have come up in the meantime. The person sees the picture, and its name must be right.
        if(await Task.Run(()=>Desktop.WindowCardOf(from.Handle),token) is not {} still || !from.Unchanged(still)){media.Dispose();return "That window changed while I looked, so I kept nothing. Ask again.";}
        return AskShot(new(request,from,into,media));

        // A clip is long enough for another page to come and go again.
        async Task<string?> Changed(CancellationToken stop)
        {
            if(Desktop.WindowCardOf(from.Handle) is not {} now || !from.Unchanged(now))return "That window changed while I recorded, so I kept nothing. Ask again.";
            if(Environment.TickCount64<nextPrivate)return null;
            var state=await Desktop.SourceEyes.Private(from,stop);nextPrivate=Environment.TickCount64+900;
            return PrivateWindow.Refusal(from.App,state) is {} hide?hide+" I kept nothing.":null;
        }
    }
    string AskShot(ShotAsk ask)
    {
        windowsPrivate=true;
        Ask(new(null,0,null,false,Shot:ask),90);
        ShowShot(ask);
        string part=ask.Request.Part!="" && ask.Media.Whole?$" I couldn’t tell which part is the {AttachWords.Place(ask.Request.Part)}, so it’s the whole window.":"";
        string send=ask.Request.Send?" I won’t send it.":"";
        return $"Here is the {ask.What} of “{AttachWords.Place(ask.From.Title)}”.{part} Should I attach it to “{AttachWords.Place(ask.Into.Title)}”?{send}";
    }
    void ShowShot(ShotAsk ask)
    {
        HideShot();
        if(shotShown!=null && shotShown.Media!=ask.Media)shotShown.Media.Dispose();
        shotShown=ask;
        try{
            var area=F.Screen.FromHandle(ask.Into.Window).WorkingArea;double scale=LabelSurface.ScaleAt(area);
            shotPreview=new(ask.Media.Look,(ask.Request.Seconds>0?$"{ask.Request.Seconds} second clip":"Picture")+" for “"+AttachWords.Place(ask.Into.Title)+"”",scale,ask.Request.Seconds>0);
            shotPreview.Present(area,90000,scale);
        }catch(Exception e)when(e is InvalidOperationException or ArgumentException or System.ComponentModel.Win32Exception or System.Runtime.InteropServices.ExternalException){shotPreview?.Dispose();shotPreview=null;}
        // It lives as long as its question. The picture itself goes too, once no turn can be using it.
        shotTimer=new F.Timer{Interval=200};
        shotTimer.Tick+=(_,_)=>{
            if(WindowsQuestionOpen && windowsOpen.Shot==ask)return;
            shotPreview?.Dispose();shotPreview=null;
            if(session==null)DropShot();
        };
        shotTimer.Start();
    }
    void HideShot(){shotTimer?.Dispose();shotTimer=null;shotPreview?.Dispose();shotPreview=null;}
    void DropShot(){HideShot();shotShown?.Media.Dispose();shotShown=null;}

    internal static bool ShotAgain(string words)=>Regex.IsMatch(words,@"^(?:(?:no|wait|please|ok|okay) )*(?:(?:take|do|try|make|record|get) (?:it|that|one|another|another one|a new one) ?(?:again|over|once more)?|(?:retake|redo) (?:it|that)|again|try again|once more)(?: please)?$");
    internal static bool ShotWhole(string words)=>Regex.IsMatch(words,@"^(?:(?:no|wait|please|i want|i meant|make it|take|use|attach) )*(?:the )?(?:whole|entire|full) (?:thing|window|page|picture|screen)(?: please)?$");
    async Task<string?> ShotReply(string q,string cmd,ShotAsk ask,CancellationToken token,bool click)
    {
        string words=WindowsSettings.Words(cmd);
        bool whole=ShotWhole(words);
        if(whole || ShotAgain(words)){
            var now=await Task.Run(()=>(Desktop.WindowCardOf(ask.From.Handle),Desktop.WindowCardOf(ask.Into.Window)),token);
            if(now.Item1 is not {} from || !ask.From.Same(from) || now.Item2 is not {} to)return "That window is closed. Ask again with another one.";
            return await OfferShot(whole?ask.Request with{Part=""}:ask.Request,from,to,Desktop.CursorAt(out var at)?at:null,token);
        }
        if(ShotRequest.Yes(cmd))return await AttachShot(q,ask,token,click);
        if(WindowsControl.Unclear(cmd))return AskShot(ask);
        DropShot();
        return WindowsControl.YesNo(cmd)==false?$"Okay. I attached nothing and kept no {ask.What}.":null;
    }
    async Task<string> AttachShot(string q,ShotAsk ask,CancellationToken token,bool click)
    {
        windowsPrivate=true;
        if(!await Task.Run(()=>Desktop.StillAt(ask.Into),token))return $"The window for it changed since I asked, so I attached nothing and kept no {ask.What}. Go back to it and ask again.";
        await AllowWindowsStep(q,ask.Question,"Attach",token,click);
        string path=await Task.Run(()=>Desktop.KeepShot(ask.Media),token);
        var made=new System.IO.FileInfo(path);
        var file=new FoundFile(path,made.CreationTime,made.LastWriteTime);
        var kind=new FileRequest(false,ask.Request.Seconds>0?"video":"picture",[],"",null,null,"",false,"",true);
        var list=new FileList(kind,new([file],"",true),0,false);
        string answer,kept=$" It’s in Pictures, in the {Edition.Pictures} folder.";attachHanded=false;
        try{answer=await AttachFile(q,new(list,new(kind,"",ask.Request.Send),ask.Into),token,false,true);}
        // A program may have taken its name already and still be reading it, so then it stays.
        catch(InvalidOperationException e) when(attachHanded && e.GetType()==typeof(InvalidOperationException)){throw new InvalidOperationException(e.Message+kept,e);}
        // Nothing got it, so it shouldn't stay behind either. It is this one file, made a moment ago.
        catch when(!attachHanded){try{System.IO.File.Delete(path);}catch(Exception e)when(e is System.IO.IOException or UnauthorizedAccessException){}throw;}
        return answer+$" It’s also in Pictures, in the {Edition.Pictures} folder.";
    }
}
