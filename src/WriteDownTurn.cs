using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

// Something is made, looked up or worked out, and then written into a new window or at the cursor. See WriteDown.
public partial class Popup
{
    static WriteDown? WriteJob(string q)=>WriteDown.On && !Sensitive(q)?WriteDown.Read(q):null;

    async Task<string> WriteDownTurn(WriteDown job,string q,IntPtr target,CancellationToken token)
    {
        cancelKey=cancelKey||RegisterHotKey(handle,2,0x4000,27);
        // Looked at first, so nobody waits for words that can't go anywhere.
        if(job.To==WriteTo.Here && await Task.Run(()=>Desktop.WriteSpot(target),token) is {} no)return no;
        string where=job.To switch{WriteTo.Here=>"at your cursor",WriteTo.Word=>"in a new document",_=>"in a new note"};
        if(Navigate.IsChecked!=true)await AllowWindowsStep(q,(job.From==WriteFrom.Look?$"Search Google for “{job.Search}”, and write the answer ":"Write that ")+where+"?","Write",token);
        State(2,job.From==WriteFrom.Made?"Writing":"Working it out");
        // A page or a document is in this. It stays out of the next request to a model.
        windowsPrivate=true;
        var made=await WriteDownWork.Make(job,(rules,prompt)=>brain.PlainSteps(rules,prompt,token,job.Ask),search=>FoundPage(search,q,token),DateTime.Now,token);
        if(made.Text=="")return made.Say;
        await TaskCheckpoint(token);
        void Gate(){
            token.ThrowIfCancellationRequested();
            Dispatcher.InvokeAsync(()=>TaskCheckpoint(token)).Task.Unwrap().WaitAsync(token).GetAwaiter().GetResult();
            RequireReadyToDispatch();
        }
        State(2,"Writing it down");
        string place="",aside="";
        try{
            if(job.To==WriteTo.Here){
                // In a chat, a new line would send what stands there.
                if(made.Text.Contains('\n') && !Desktop.WriteLines(target))aside="More than one line doesn’t fit there, so it’s in a new note. ";
                else{
                    if(await Task.Run(()=>Desktop.WriteHere(target,made.Text,Gate,token),token) is {} why)return Kept(why,made);
                    place="at your cursor";
                }
            }
            if(place=="" && job.To==WriteTo.Word){
                var (into,why)=await WriteDocument(made.Text,target,token);
                if(into=="" && why!="")return Kept(why,made);
                place=into;
                if(place=="")aside="I can’t start a Word document here, so it’s in Notepad. ";
            }
            if(place==""){
                if(await Task.Run(()=>Desktop.WriteNote(made.Text,Gate,token),token) is {} why)return Kept(why,made);
                place="in a new note";
            }
        }catch(InvalidOperationException e)when(!token.IsCancellationRequested){return Kept(e.Message,made);}
        string shown=made.Text.Split('\n')[0];
        return aside+(made.Text.Contains('\n') && job.From==WriteFrom.Made?$"I wrote it {place}":$"I wrote “{Short(shown)}” {place}")+(place=="at your cursor"?".":", not saved yet.")+(made.Say==""?"":" "+made.Say);
        static string Short(string s)=>s.Length>140?s[..137]+"…":s;
        // The words are not lost because a window did not open.
        static string Kept(string why,Written made)=>why.TrimEnd('.')+". This is what I wanted to write:\n"+made.Text;
    }
    /// <summary>The words of a search page. It types and presses nothing.</summary>
    async Task<string> FoundPage(string search,string q,CancellationToken token)
    {
        await TaskCheckpoint(token);RequireReadyToDispatch();
        State(2,"Looking it up");
        new Intent("search",search).Launch(q);
        string text="",before="";
        for(long end=Now+9000;Now<end;){
            await Task.Delay(250,token);
            text=await pageTexts.TryRead(ct=>Desktop.SearchPage(search,ct),TimeSpan.FromSeconds(3),token)??"";
            // The same long text twice means that the page is there.
            if(text.Length>600 && text==before)break;
            before=text;
        }
        return text.Replace('\r','\n');
    }
    /// <summary>A new document in Word or LibreOffice Writer, through their own jobs. Nothing at all means that neither can be used.</summary>
    async Task<(string Place,string Why)> WriteDocument(string text,IntPtr target,CancellationToken token)
    {
        if(!DrewOrbit.Office.On)return ("","");
        var start=await Safely(()=>office(FrontApp.Word,target) is var program && program.Missing() is {New:false}?DirectStep.Other:program.Prepare(new WordJob(WordVerb.New)),token);
        if(start.Run==null)return ("","");
        var opened=await DirectWork(start,token);
        if(!opened.Complete || opened.Changes.LastOrDefault() is not {} change)return ("",opened.Text);
        nint window=await DirectTurns.Sta(()=>office(FrontApp.Word,target).WindowOf(change.From),token);
        if(window==0)return ("","The new document is open, but I couldn’t find it to write in it.");
        // Two empty documents can be open. The one that was just made is meant, so its window goes along.
        var write=await Safely(()=>office(FrontApp.Word,window).Prepare(new WordJob(WordVerb.Paragraph){Items=text.Split('\n'),Place=new("end")}),token);
        if(write.Run==null)return ("",write.Reply??write.Question??"I couldn’t write in the new document.");
        var done=await DirectWork(write,token);
        return done.Complete?(Desktop.AppOf(window)=="winword"?"in a new Word document":"in a new LibreOffice document",""):("",done.Text);
    }
}

public static partial class Desktop
{
    /// <summary>Why nothing can be written at the cursor of this window, or null.</summary>
    internal static string? WriteSpot(IntPtr h)
    {
        try{return h!=0 && InsertFocused(h,"",CancellationToken.None,look:true)?null:"Click the spot where it should go, with nothing selected, and ask again. I wrote nothing.";}
        catch(Exception e)when(TextGone(e)){return "I can’t write in that window, so I wrote nothing.";}
    }
    static bool EditorWindow(IntPtr h)=>ProcessName(Check(h)) is "notepad" or "winword" or "wordpad";
    /// <summary>Whether a new line is only a new line there. In a chat it would send.</summary>
    internal static bool WriteLines(IntPtr h){try{return EditorWindow(h);}catch(Exception e)when(TextGone(e)){return false;}}
    internal static string? WriteHere(IntPtr h,string text,Action ready,CancellationToken token)
    {
        ready();Focus(h);RequireFocus(h);
        if(WriteSpot(h) is {} no)return no;
        // "Total:" and the answer need a space between them.
        try{
            if(AutomationElement.FocusedElement is {} box && box.TryGetCurrentPattern(TextPattern.Pattern,out var p) && ((TextPattern)p).GetSelection() is [var at,..]){
                var left=at.Clone();left.MoveEndpointByUnit(System.Windows.Automation.Text.TextPatternRangeEndpoint.Start,System.Windows.Automation.Text.TextUnit.Character,-1);
                if(left.GetText(2) is {Length:>0} one && !char.IsWhiteSpace(one[^1]) && one[^1]!='\ufeff')text=" "+text;
            }
        }catch(Exception e)when(TextGone(e)){}
        ready();string seen="";
        return InsertFocused(h,text,token,tell:s=>seen=s)?null:"The cursor moved, so I wrote nothing";
    }

    /// <summary>
    /// Writes into a new, empty Notepad page and reads it back. Null when it stands there. An open note is never touched:
    /// the page has to be empty and without a file right before the words go in.
    /// </summary>
    internal static string? WriteNote(string text,Action ready,CancellationToken token)
    {
        ready();
        using(Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"notepad.exe")){UseShellExecute=true})){}
        const string late="Notepad didn’t come to the front with an empty page, so I wrote nothing";
        IntPtr h=0,box=0;string kind="";bool asked=false;long since=0;
        for(long end=Environment.TickCount64+9000;;){
            if(token.WaitHandle.WaitOne(100))token.ThrowIfCancellationRequested();
            if(Environment.TickCount64>end)return late;
            var front=GetForegroundWindow();
            if(!NoteBox(front,out var now,out kind)){since=0;continue;}
            if(front!=h || now!=box){h=front;box=now;since=Environment.TickCount64;continue;}
            // An old note can come first, and the new page a moment later.
            if(Environment.TickCount64-since<500)continue;
            if(EmptyNote(h,box))break;
            // The new Notepad may show the notes from last time. Ctrl+N gives it a page of its own, and changes no other.
            // The classic one would ask about saving, so it is left alone.
            if(asked || kind!="RichEditD2DPT")return late;
            asked=true;since=0;ready();RequireFocus(h);Send(Key(17),Key(78),Key(78,2),Key(17,2));
        }
        ready();RequireFocus(h);
        if(!NoteBox(h,out var still,out _) || still!=box || !EmptyNote(h,box))return "The new note changed before I could write, so I wrote nothing";
        token.ThrowIfCancellationRequested();
        Actions.ReplaceSelection(box,text.Replace("\n","\r\n"));
        string Bare(string s)=>Regex.Replace(s.Replace("\r\n","\n").Replace('\r','\n'),@"[ \t]+(?=\n)|\s+$","");
        for(int i=0;i<15;i++){
            if(NoteText(box) is {} there && Bare(there)==Bare(text))return null;
            if(token.WaitHandle.WaitOne(100))token.ThrowIfCancellationRequested();
        }
        throw Error("I wrote it in a new note, but couldn’t check that it’s all there. Please look at it.");
    }
    static bool NoteBox(IntPtr h,out IntPtr box,out string kind)
    {
        box=0;kind="";
        try{
            if(h==0 || ProcessName(Check(h))!="notepad")return false;
            var gui=new FocusInfo{Size=Marshal.SizeOf<FocusInfo>()};
            if(!GetGUIThreadInfo(GetWindowThreadProcessId(h,out _),ref gui) || gui.Focus==0 || GetAncestor(gui.Focus,2)!=h)return false;
            var name=new StringBuilder(64);GetClassName(gui.Focus,name,name.Capacity);kind=name.ToString();box=gui.Focus;
            return kind is "Edit" or "RichEditD2DPT";
        }catch(Exception e)when(TextGone(e) || e is System.ComponentModel.Win32Exception){return false;}
    }
    // Without an answer it does not count as empty.
    static bool EmptyNote(IntPtr h,IntPtr box)=>NoteText(box) is "" && !Regex.IsMatch(Name(h),@"^\*|\.\w{1,5}(?:\s|$)");
    static string? NoteText(IntPtr box)
    {
        try{
            var e=AutomationElement.FromHandle(box);
            if(e.TryGetCurrentPattern(TextPattern.Pattern,out var t))return ((TextPattern)t).DocumentRange.GetText(20000).TrimEnd('\r','\n','\0');
            if(e.TryGetCurrentPattern(ValuePattern.Pattern,out var v))return ((ValuePattern)v).Current.Value??"";
        }catch(Exception e)when(TextGone(e)){}
        // The box itself knows, too. Without an answer in time there is none.
        if(BoxText(box,14,0,null,2,500,out nint length)==0 || length is <0 or >20000)return null;
        var words=new StringBuilder((int)length+1);
        return BoxText(box,13,words.Capacity,words,2,500,out _)==0 && length>0?null:words.ToString();
    }
    [DllImport("user32.dll",EntryPoint="SendMessageTimeoutW",CharSet=CharSet.Unicode)] static extern nint BoxText(IntPtr h,uint message,nint size,StringBuilder? text,uint how,uint limit,out nint result);
}
