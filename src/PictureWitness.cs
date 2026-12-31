using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

public static partial class Desktop
{
    // Pictures stay in memory for this one check. They are never saved, logged or sent.
    internal sealed record Witness(byte[] First,byte[] Second,string Title,Rectangle Bounds);
    internal static (byte[] Gray,int Width,int Height) Gray(Bitmap picture){
        int w=picture.Width,h=picture.Height;
        var gray=new byte[w*h];
        var bits=picture.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format24bppRgb);
        try{
            var row=new byte[w*3];
            for(int y=0;y<h;y++){
                Marshal.Copy(bits.Scan0+y*bits.Stride,row,0,row.Length);
                for(int x=0;x<w;x++)gray[y*w+x]=(byte)((row[x*3+2]*3+row[x*3+1]*6+row[x*3])/10);
            }
        }finally{picture.UnlockBits(bits);}
        return (gray,w,h);
    }
    static byte[] GridOf(string image){
        using var bytes=new MemoryStream(Convert.FromBase64String(image));
        using var picture=new Bitmap(bytes);
        var (gray,w,h)=Gray(picture);
        return PictureProof.Grid(gray,w,h);
    }
    // Two pictures a moment apart show what moves by itself. An earlier picture of the same window saves the wait.
    internal static Witness Watch(IntPtr h,CancellationToken token,string? earlier=null){
        var first=GridOf(earlier??Operator.Capture(h,true));
        if(earlier==null && token.WaitHandle.WaitOne(120))token.ThrowIfCancellationRequested();
        return new(first,GridOf(Operator.Capture(h,true)),Name(h),Bounds(h));
    }
    /// <summary>Waits up to 1.6 seconds for something to change. Another window or title counts too.</summary>
    internal static PictureProof.Change SeeChange(IntPtr h,Witness before,int x,int y,CancellationToken token){
        var best=PictureProof.Change.None;
        for(long end=Environment.TickCount64+1600;;){
            if(token.WaitHandle.WaitOne(160))token.ThrowIfCancellationRequested();
            // A notification or another app that comes forward says nothing about the click.
            if(Target(0) is var front && front!=0 && front!=h && Candidate(h) && !SameProgram(front,h))return PictureProof.Change.OtherWindow;
            if(!Candidate(h) || Target(0)!=h && Target(0)!=0 || Name(h)!=before.Title || Bounds(h)!=before.Bounds)return PictureProof.Change.Elsewhere;
            var now=PictureProof.Compare(before.First,before.Second,GridOf(Operator.Capture(h,true)),x,y);
            if(now==PictureProof.Change.Elsewhere)return now;
            if(now>best)best=now;
            if(Environment.TickCount64>=end)return best;
        }
    }

    static bool SameProgram(IntPtr a,IntPtr b){
        GetWindowThreadProcessId(a,out uint first);GetWindowThreadProcessId(b,out uint second);
        return first==second || ProcessName(first)==ProcessName(second);
    }
    static async Task<string> WordsOf(string image,CancellationToken token){
        using var bytes=new MemoryStream(Convert.FromBase64String(image));
        using var picture=new Bitmap(bytes);
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(3000);
        try{return (await DetailReader.Read(picture,"",limit.Token).ConfigureAwait(false)).Text;}
        catch(Exception)when(!token.IsCancellationRequested){return "";}
    }
    // Notepad++ and LibreOffice show their text as a plain area without a text box. Windows still knows that the
    // keyboard is in it.
    static bool InEditor(IntPtr h,AutomationElement a){
        var c=a.Current;
        if(!InWindow(h,a) || c.IsPassword || !c.IsEnabled || c.ControlType!=ControlType.Pane && c.ControlType!=ControlType.Custom && c.ControlType!=ControlType.Window && c.ControlType!=ControlType.Document)return false;
        if(PrivateBox(c.Name+" "+c.HelpText+" "+c.AutomationId) || OwnerWindow(h,4)!=0 || AutomationClass(h)=="#32770")return false;
        uint thread=GetWindowThreadProcessId(h,out _);
        var gui=new EditorFocus{Size=Marshal.SizeOf<EditorFocus>()};
        if(!GetGUIThreadInfo(thread,ref gui) || gui.Focus==0 || gui.MenuOwner!=0 || GetAncestor(gui.Focus,2)!=h || !PictureProof.EditorWindow(AutomationClass(gui.Focus),Name(h)))return false;
        // Typing replaces what is selected, so it has to be certain that nothing is.
        if(AutomationClass(gui.Focus)=="Scintilla")return SendMessageTimeout(gui.Focus,2650,0,0,2,300,out nint empty)!=0 && empty==1;
        // Writer greys out Cut while nothing is selected.
        var cut=Controls(AutomationElement.FromHandle(h),ControlType.Button).Where(b=>Regex.IsMatch(b.Current.Name??"",@"^Cut\b")).Take(2).ToArray();
        return cut.Length==1 && !cut[0].Current.IsEnabled;
    }
    [DllImport("user32.dll",EntryPoint="SendMessageTimeoutW")] static extern nint SendMessageTimeout(IntPtr h,uint message,nint w,nint l,uint how,uint limit,out nint result);
    [StructLayout(LayoutKind.Sequential)] struct EditorFocus{public int Size,Flags;public IntPtr Active,Focus,Capture,MenuOwner,MoveSize,Caret;public int Left,Top,Right,Bottom;}
    [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint thread,ref EditorFocus gui);
    static bool InHiddenBox(IntPtr h,AutomationElement a){
        if(InEditor(h,a))return true;
        var c=a.Current;
        bool? readOnly=a.TryGetCurrentPattern(ValuePattern.Pattern,out var v)?((ValuePattern)v).Current.IsReadOnly:
            // A page part without a role offers no value, but its text says whether it can be edited.
            a.TryGetCurrentPattern(TextPattern.Pattern,out var own) && ((TextPattern)own).DocumentRange.GetAttributeValue(TextPattern.IsReadOnlyAttribute) is bool fixedText?fixedText:null;
        var box=c.BoundingRectangle;
        return InWindow(h,a) && !PrivateBox(c.Name+" "+c.HelpText+" "+c.AutomationId) &&
            PictureProof.HiddenBox(c.ControlType.ProgrammaticName.Replace("ControlType.",""),c.IsOffscreen,box.IsEmpty?0:box.Width,box.IsEmpty?0:box.Height,c.IsPassword,c.IsEnabled,readOnly) &&
            !(a.TryGetCurrentPattern(TextPattern.Pattern,out var words) && ((TextPattern)words).GetSelection().Any(r=>r.GetText(1).Length>0));
    }
    /// <summary>Types into a page that draws its own text. Null when the cursor is not in such a page.</summary>
    internal static async Task<string?> TypeHidden(IntPtr h,string text,CancellationToken token,Action ready){
        if(h==0 || GetForegroundWindow()!=h || text.Length is <1 or >800)return null;
        var pid=Check(h);
        if(ProcessName(pid) is "explorer" or "searchhost" or "searchapp" or "startmenuexperiencehost")return null;
        var a=AutomationElement.FocusedElement;
        if(a==null || !InHiddenBox(h,a))return null;
        bool editor=InEditor(h,a);
        var start=Measure();
        string before=await WordsOf(Operator.Capture(h,true),token).ConfigureAwait(false);
        var witness=Watch(h,token);
        void Write(string part){
            ready();token.ThrowIfCancellationRequested();RequireFocus(h);
            // Writer makes a new part for its paragraph now and then. The keyboard is still in the same document, and nothing in it is selected.
            bool there=false;
            for(int i=0;i<4 && !there;i++){
                if(i>0 && token.WaitHandle.WaitOne(80))token.ThrowIfCancellationRequested();
                var now=AutomationElement.FocusedElement;
                try{there=now!=null && (Automation.Compare(a,now)?InHiddenBox(h,a):editor && InEditor(h,now));}catch(ElementNotAvailableException){}
            }
            ready();RequireFocus(h);
            if(!there)throw Error("Focus changed before typing.");
            Send(part.SelectMany(ch=>new[]{Key(0,4,ch),Key(0,6,ch)}).ToArray());
        }
        start.RequireUnchanged();
        var (first,rest)=PictureProof.Start(text);
        Write(first);
        var typed=Measure();
        // The word itself, or more change than a blinking cursor makes.
        bool arrived=false;
        for(long end=Environment.TickCount64+1800;!arrived && Environment.TickCount64<end;){
            if(token.WaitHandle.WaitOne(160))token.ThrowIfCancellationRequested();
            string image=Operator.Capture(h,true);
            arrived=PictureProof.Compare(witness.First,witness.Second,GridOf(image),-1000,-1000)==PictureProof.Change.Elsewhere ||
                PictureProof.Shows(first,before,await WordsOf(image,token).ConfigureAwait(false));
        }
        if(!arrived)return PictureProof.Said(PictureProof.Typed.Nothing,first);
        if(rest.Length>0){
            if(InputHeld() || !typed.SameInput(Measure()))throw new InputTakeoverException("You started typing or moved the mouse, so I stopped after “"+first+"”.");
            Write(rest);
        }
        for(int i=0;i<3;i++){
            if(token.WaitHandle.WaitOne(250))token.ThrowIfCancellationRequested();
            if(PictureProof.Shows(text,before,await WordsOf(Operator.Capture(h,true),token).ConfigureAwait(false)))return PictureProof.Said(PictureProof.Typed.Seen,first);
        }
        return PictureProof.Said(PictureProof.Typed.Unread,first);
    }
}
