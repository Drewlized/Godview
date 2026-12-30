using System;
using System.Linq;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;



using System.Windows.Automation;
namespace DrewOrbit;

internal static class ScreenText
{
    internal static async Task<(string text,int x,int y)> Read(string encoded,string label,CancellationToken token=default){
        token.ThrowIfCancellationRequested();
        using var bytes=new MemoryStream(Convert.FromBase64String(encoded));
        using var frame=new System.Drawing.Bitmap(bytes);
        var result=await DetailReader.Read(frame,label,token).ConfigureAwait(false);
        if(label.Length<2 && string.IsNullOrWhiteSpace(result.Text))
            result=await DetailReader.Read(frame,label,token,true).ConfigureAwait(false);
        return result.Normalized(frame.Size);
    }
    internal static async Task<Proposal?> Locate(IntPtr h,string goal,string image,CancellationToken token){
        var label=Desktop.DirectLabel(goal);
        if(label.Length<2)return null;
        try{
            image=Operator.Capture(h,true);
            using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);deadline.CancelAfter(3600);
            var result=await Read(image,label,deadline.Token).WaitAsync(deadline.Token);
            if(result.x==-2)return new Proposal("stop","I see more than one match. Say “show numbers” to choose.",0,0);
            if(result.x<0)return null;
            var id=Desktop.GroundPoint(h,result.x,result.y,goal);
            return id!=""?new Proposal("click",id,0,0):new Proposal("click","",result.x,result.y){Image=image};
        }catch(Exception)when(!token.IsCancellationRequested){return null;}
    }
    internal static readonly BoundedTextReader Selections=new(),VisibleText=new();
    internal static string Selection(IntPtr h,CancellationToken token){
        if(!Desktop.Viewable(h))return "";
        var root=AutomationElement.FromHandle(h);
        var field=AutomationElement.FocusedElement;
        if(field==null || field.Current.IsPassword || !Desktop.InWindow(h,field) ||
            !field.TryGetCurrentPattern(TextPattern.Pattern,out var p))return "";
        var ancestor=field;
        for(int depth=0;ancestor!=null && depth<80 && !ancestor.Equals(root);depth++){
            token.ThrowIfCancellationRequested();
            ancestor=TreeWalker.RawViewWalker.GetParent(ancestor);
        }
        if(ancestor==null || !ancestor.Equals(root))return "";
        return string.Join(" ",((TextPattern)p).GetSelection().Select(s=>{
            token.ThrowIfCancellationRequested();
            return s.GetText(6000);
        })).Trim();
    }
}
public partial class Popup
{
    internal static bool TextRequest(string cmd)=>Regex.IsMatch(cmd,@"^(?:read|copy)(?: out| aloud)? (?:the |my |all |all the )?(?:selected text|selection|highlighted text|what i selected|text on (?:the |this |my )?(?:screen|window|page)|screen text|visible text|text in this window)(?: aloud| to me| to the clipboard)?$");
    async Task<string> ReadVisible(string cmd,IntPtr h,CancellationToken token){
        bool selection=Regex.IsMatch(cmd,"select|highlight");
        var text=selection?await ScreenText.Selections.TryRead(ct=>ScreenText.Selection(h,ct),TimeSpan.FromSeconds(5),token):
            await ScreenText.VisibleText.TryReadAsync(async ct=>
                (await ScreenText.Read(Operator.Capture(h,true),"",ct)).text,TimeSpan.FromSeconds(5),token);
        token.ThrowIfCancellationRequested();
        if(text==null)return "The text reader is busy or timed out. Try again.";
        if(Desktop.Target(h)!=h)return "The window changed. Please try again.";
        if(string.IsNullOrWhiteSpace(text))return selection?"Select text in the active app first.":"I couldn’t read any text there.";
        if(cmd.StartsWith("copy")){
            await TaskCheckpoint(token);
            token.ThrowIfCancellationRequested();
            if(Desktop.Target(h)!=h)return "The window changed. Nothing copied.";
            return CopyText.Commit(text,"Copied the "+(selection?"selection.":"visible text."));
        }
        return text[..Math.Min(2400,text.Length)];
    }
}


