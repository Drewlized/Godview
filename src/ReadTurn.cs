using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

// "Summarize this", "read it to me", "translate this page", "explain this error": the text in front, also below the window.
// Nothing is pressed, scrolled, saved or sent. The text stays in memory for "read on", for a few minutes.
public partial class Popup
{
    sealed record ReadRest(ReadKind Kind,string Rest,string Language,long Until,int Turn);
    ReadRest? readRest;
    /// <summary>Null leaves the request to the rest of GODVIEW.</summary>
    async Task<PageReading.Reply?> ReadTurn(string q,string? asked,IntPtr target,Desktop.Pointing? point,CancellationToken token)
    {
        var wish=ReadRequest.Read(q)??(asked!=null?ReadRequest.Read(asked):null);
        var rest=readRest;readRest=null;
        if(wish==null)return null;
        PageReading.Reply Keep(PageReading.Reply reply,ReadKind kind){
            if(reply.Rest!="")readRest=new(kind,reply.Rest,reply.Language,Now+300000,ownTurns);
            screenTopic=null;return reply;
        }
        void Progress(string words)=>Thread(q,words+"…");
        if(wish.Kind==ReadKind.More){
            if(rest==null || Now>rest.Until)return null;
            if(!ReadRequest.ReadsOn(q,ownTurns==rest.Turn+1)){readRest=rest;return null;}
            windowsPrivate=true;
            return Keep(rest.Kind==ReadKind.Aloud?PageReading.Read(new(""),rest.Rest):await PageReading.Translate(new(""),rest.Language,Ask,Progress,token,rest.Rest),rest.Kind);
        }
        if(target==0 || !Desktop.Viewable(target) || Desktop.Target(target)!=target)return null;
        string process=Desktop.ProcessOf(target);
        if(SecretWords.Vault(process,Desktop.TitleOf(target)))return new("That window can show passwords, so I don’t read it.");
        if(await Desktop.MayBePrivate(target,token))return wish.Sure?new("That may be a private window, so I don’t read it. Open the page in a normal window and ask again."):null;
        windowsPrivate=true;
        if(!wish.Sure || wish.What!=ReadWhat.Whole || wish.Kind==ReadKind.Error){
            var marked=await ScreenText.Selections.TryRead(ct=>ScreenText.Selection(target,ct),TimeSpan.FromSeconds(2),token);
            if(marked is {Length:>=6000})marked=marked[..6000];
            if(!string.IsNullOrWhiteSpace(marked) && (wish.What!=ReadWhat.This || wish.Kind!=ReadKind.Sum || marked.Split(' ').Length>=8))return await Do(new(PageReading.Clean(marked),Cut:marked.Length==6000,Marked:true));
        }
        if(wish.What==ReadWhat.Marked)return new("I don’t see any marked text there. Mark it first, then ask again.");
        // A message box in front, or the words at the mouse, are nearer than the page behind them.
        if(wish.What!=ReadWhat.Whole){
            var notes=(await Reading(target,token))?.Notes;
            string box=notes?.Dialog==null?"":string.Join('\n',notes.Pieces.Where(p=>p.Front && p.Kind is "Text" or "Edit" && p.Text.Length>1).Select(p=>p.Text));
            if(box!="" && wish.Kind is ReadKind.Error or ReadKind.Translate)return await Do(new(PageReading.Clean(box),Marked:true));
            if(box!="" && wish.Kind!=ReadKind.Sum)return null; // Read and explained as before.
            var mouse=point is {} p && p.Window==target?p.Cursor:Desktop.PointNow() is {} now && now.Window==target?now.Cursor:(Point?)null;
            string under=mouse is {} m && notes?.At(m) is {Kind:"Text" or "ListItem" or "Edit" or "Hyperlink"} at?at.Text:"";
            if(under.Split(' ').Length<3)under="";
            if(wish.What==ReadWhat.Piece)return under!="" && wish.Kind is ReadKind.Translate or ReadKind.Sum?await Do(new(PageReading.Clean(under),Marked:true)):null;
            if(wish.Kind==ReadKind.Aloud && wish.Sure && under!="" || wish.Kind==ReadKind.Explain || !wish.Sure && wish.Kind==ReadKind.Sum)return null;
        }
        State(2,"Reading");Progress("Reading the page");
        var page=await Desktop.WholeText(target,token);
        token.ThrowIfCancellationRequested();
        if(wish.Kind==ReadKind.Error){
            string trouble=page.Text.Length<=700?page.Text:PageReading.Trouble(page.Text);
            return trouble==""?null:await Do(page with{Text=trouble});
        }
        // Too little for this. The window itself, with its buttons and pictures, tells more.
        if(!wish.Sure && page.Text.Length<(wish.Kind==ReadKind.Find?2500:240))return null;
        return await Do(page);

        async Task<PageReading.Reply?> Do(PageText text){
            State(2,"Reading");
            return wish.Kind switch{
                ReadKind.Aloud=>Keep(PageReading.Read(text),ReadKind.Aloud),
                ReadKind.Translate=>Keep(await PageReading.Translate(text,wish.Language,Ask,Progress,token),ReadKind.Translate),
                ReadKind.Error=>Keep(await PageReading.Error(text.Text,Desktop.Browser(target)?"":process,wish.Style,Ask,token),wish.Kind),
                ReadKind.Find=>Keep(await PageReading.Find(text,wish.About,Ask,token),wish.Kind),
                _=>Keep(await PageReading.Sum(text,wish.Style,wish.Language,wish.Kind==ReadKind.Explain,Ask,Progress,token),wish.Kind)
            };
        }
        // Only the AI on this PC gets the text, whatever else is chosen.
        Task<string> Ask(string rules,string prompt,int tokens,CancellationToken stop)=>brain.Short(prompt,null,"",tokens,stop,rules);
    }
}

public static partial class Desktop
{
    static readonly BoundedReader wholeTexts=new();
    /// <summary>All of the text of a window as the program hands it over. Without that, the words that show in it.</summary>
    internal static async Task<PageText> WholeText(IntPtr h,CancellationToken token)
    {
        PageText? found=null;
        try{found=await wholeTexts.TryRead(stop=>WholeText(h,stop,0),TimeSpan.FromSeconds(8),token);}
        catch(Exception e)when(!token.IsCancellationRequested && e is ElementNotAvailableException or InvalidOperationException or COMException or ArgumentException or TimeoutException or UnauthorizedAccessException){}
        if(found is {Text.Length:>=40})return found;
        // A scanned PDF or a program that draws its own words.
        try{
            string image=await Task.Run(()=>Operator.Capture(h,true),token).WaitAsync(TimeSpan.FromSeconds(3),token);
            string words=PageReading.Clean((await ScreenText.Read(image,"",token).WaitAsync(TimeSpan.FromSeconds(8),token)).text);
            if(words.Length>(found?.Text.Length??0))return new(words,Seen:true);
        }catch(Exception e)when(!token.IsCancellationRequested && e is TimeoutException or InvalidOperationException or ExternalException){}
        return found??new("");
    }
    static PageText? WholeText(IntPtr h,CancellationToken token,int depth)
    {
        Check(h,true);
        var root=AutomationElement.FromHandle(h);
        string best="";
        void Take(AutomationElement? a){
            if(a==null)return;
            token.ThrowIfCancellationRequested();
            try{
                if(a.Current.IsPassword)return;
                string text=a.TryGetCurrentPattern(TextPattern.Pattern,out var t)?((TextPattern)t).DocumentRange.GetText(PageReading.Most+1):
                    a.Current.ControlType==ControlType.Edit && a.TryGetCurrentPattern(ValuePattern.Pattern,out var v)?((ValuePattern)v).Current.Value:"";
                if(text.Length>best.Length)best=text;
            }catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException){}
        }
        if(Browser(h)){
            var page=ReadyPage(h,root,token);
            if(page==null || AddressOf(page) is {Length:>0} address && !ReadablePage(address) && !address.StartsWith("chrome-extension://mhjfbmdgcfjbbpaeojofohoefgiehjai",StringComparison.Ordinal))return new("");
            Take(page);
            // Chrome shows a PDF as a page inside the page.
            if(best.Trim('\ufffc',' ','\n','\r').Length<200)foreach(var part in Inner(page,ControlType.Document).Take(8))Take(part);
        }else{
            // The largest text area in the window. A search box or a list of messages beside it is smaller.
            var areas=Inner(root,ControlType.Document).Concat(Inner(root,ControlType.Edit)).Select(a=>{
                try{var r=a.Current.BoundingRectangle;return (a,Size:r.IsEmpty || a.Current.IsPassword?0:r.Width*r.Height);}catch(ElementNotAvailableException){return (a,Size:0d);}
            }).Where(x=>x.Size>0).OrderByDescending(x=>x.Size).Take(6).ToArray();
            foreach(var (area,size) in areas)if(size>=areas[0].Size/4)Take(area);
        }
        int pictures=best.Count(c=>c=='\ufffc');
        string clean=PageReading.Clean(best.Length>PageReading.Most?best[..PageReading.Most]:best);
        if(clean.Length>=40)return new(clean,best.Length>PageReading.Most,false,pictures);
        // No document: the texts and labels that show.
        string seen=Browser(h)?"":PageReading.Clean(SourceText(h,false,token).Text);
        return seen.Length>clean.Length?new(seen,Seen:seen.Length>700):new(clean,Pictures:pictures);
    }
    static IEnumerable<AutomationElement> Inner(AutomationElement root,ControlType kind)=>root.FindAll(TreeScope.Descendants,new AndCondition(
        new PropertyCondition(AutomationElement.ControlTypeProperty,kind),new PropertyCondition(AutomationElement.IsOffscreenProperty,false))).Cast<AutomationElement>();
}
