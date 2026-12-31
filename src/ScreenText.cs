using System;
using System.Linq;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Text.Json;



using System.Windows.Automation;
namespace DrewOrbit;

internal static class ScreenText
{
    // Word locations are evidence in the same image coordinate system as the planner.
    internal const int MostWords=300;
    // A long page keeps the words of the request and their neighbors, wherever they are, then fills up from the top.
    static DetailReader.Word[] Relevant(DetailReader.Word[] words,string goal){
        if(words.Length<=MostWords)return words;
        static string Plain(string s)=>new(s.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
        var wanted=goal.Split(' ').Select(Plain).Where(w=>w.Length>2 && w is not ("the" or "and" or "for" or "click" or "open" or "select" or "with" or "this" or "that")).ToHashSet();
        var keep=new SortedSet<int>();
        for(int i=0;i<words.Length && keep.Count<MostWords/2;i++)if(wanted.Contains(Plain(words[i].Text)))
            for(int k=Math.Max(0,i-3);k<=Math.Min(words.Length-1,i+3);k++)keep.Add(k);
        for(int i=0;i<words.Length && keep.Count<MostWords;i++)keep.Add(i);
        return keep.Take(MostWords).Select(i=>words[i]).ToArray();
    }
    internal static object[] SceneWords(IEnumerable<DetailReader.Word> seen,int width,int height,string goal=""){
        if(width<=0 || height<=0)return [];
        var words=Relevant(seen.ToArray(),goal);
        int X(float x,int extent)=>Math.Clamp((int)Math.Round(1000d*x/extent),0,1000);
        return words.Select(w=>(object)new{
            text=w.Text.Length>64?w.Text[..64]:w.Text,
            left=X(w.Bounds.Left,width),top=X(w.Bounds.Top,height),
            right=X(w.Bounds.Right,width),bottom=X(w.Bounds.Bottom,height)
        }).ToArray();
    }
    internal static async Task<string> Observe(string encoded,CancellationToken token,string goal="",bool shapes=false){
        using var bytes=new MemoryStream(Convert.FromBase64String(encoded));
        using var frame=new System.Drawing.Bitmap(bytes);
        var words=new List<DetailReader.Word>();
        await DetailReader.Read(frame,"",token,observations:words).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        var scene=JsonSerializer.Serialize(SceneWords(words,frame.Width,frame.Height,goal));
        if(words.Count>MostWords)scene+=$" Only {MostWords} of {words.Count} words are listed. The rest are in the picture.";
        return shapes?scene+Shapes(frame,words):scene;
    }
    // Drawn buttons and boxes that the app does not describe. The words are only what stands nearest.
    static string Shapes(System.Drawing.Bitmap frame,List<DetailReader.Word> words){
        var (gray,w,h)=Desktop.Gray(frame);
        var found=PictureShapes.Find(gray,w,h,words.Select(o=>(o.Text,o.Bounds)).ToArray());
        if(found.Icons.Count+found.Boxes.Count==0)return "";
        object Place(PictureShapes.Shape s)=>new{x=(s.Box.Left+s.Box.Width/2)*1000/w,y=(s.Box.Top+s.Box.Height/2)*1000/h,nearestWords=s.Words.Length>48?s.Words[..48]:s.Words};
        return " Drawn shapes without a name, by center: "+JsonSerializer.Serialize(new{icons=found.Icons.Select(Place),textBoxes=found.Boxes.Select(Place)});
    }
    internal static async Task<(string text,int x,int y)> Read(string encoded,string label,CancellationToken token=default)=>
        (await ReadAll(encoded,label,token).ConfigureAwait(false)).Found;
    static async Task<((string text,int x,int y) Found,System.Drawing.RectangleF[]? Twins)> ReadAll(string encoded,string label,CancellationToken token,List<DetailReader.Word>? all=null){
        token.ThrowIfCancellationRequested();
        using var bytes=new MemoryStream(Convert.FromBase64String(encoded));
        using var frame=new System.Drawing.Bitmap(bytes);
        var result=await DetailReader.Read(frame,label,token,false,all).ConfigureAwait(false);
        if(label.Length<2 && string.IsNullOrWhiteSpace(result.Text))
            result=await DetailReader.Read(frame,label,token,true).ConfigureAwait(false);
        return (result.Normalized(frame.Size),result.Twins);
    }
    internal static async Task<Proposal?> Locate(IntPtr h,string goal,string image,CancellationToken token){
        var label=Desktop.DirectLabel(goal);
        if(label.Length<2)return null;
        try{
            image=Operator.Capture(h,true);
            using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);deadline.CancelAfter(3600);
            var all=new List<DetailReader.Word>();
            var (result,twins)=await ReadAll(image,label,deadline.Token,all).WaitAsync(deadline.Token);
            if(result.x==-2){
                if(twins==null || Desktop.SettleText(h,goal,label,twins) is not {} spot)return new Proposal("stop","I see “"+label+"” in more than one place. Point at the one you want and say “click this”.",0,0);
                result=(result.text,spot.X,spot.Y);
            }
            if(result.x<0)return null;
            var id=Desktop.GroundPoint(h,result.x,result.y,goal);
            // The press reads the same picture again when nothing has changed. A second place ends the reading early.
            if(id=="" && twins==null)Desktop.WordsOfWindow=(image,all);
            return id!=""?new Proposal("click",id,0,0):new Proposal("click","",result.x,result.y){Image=image};
        }catch(Exception)when(!token.IsCancellationRequested){return null;}
    }
    internal static readonly BoundedReader Selections=new();
    internal static string Selection(IntPtr h,CancellationToken token){
        if(!Desktop.Viewable(h))return "";
        var root=AutomationElement.FromHandle(h);
        var field=AutomationElement.FocusedElement;
        if(field==null || field.Current.IsPassword || !Desktop.InWindow(h,field) ||
            !field.TryGetCurrentPattern(TextPattern.Pattern,out var p) && Desktop.ClassicSelection(field) is not {Length:>0})return "";
        var ancestor=field;
        for(int depth=0;ancestor!=null && depth<80 && !ancestor.Equals(root);depth++){
            token.ThrowIfCancellationRequested();
            ancestor=TreeWalker.RawViewWalker.GetParent(ancestor);
        }
        if(ancestor==null || !ancestor.Equals(root))return "";
        if(p==null)return Desktop.ClassicSelection(field) is {} marked?marked[..Math.Min(marked.Length,6000)].Trim():"";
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
            (await Task.Run(async()=>await ScreenText.Read(Operator.Capture(h,true),"",token),token).WaitAsync(TimeSpan.FromSeconds(5),token)).text;
        token.ThrowIfCancellationRequested();
        if(text==null)return "That app didn’t return the selected text in time. Please try again.";
        if(string.IsNullOrWhiteSpace(text))return selection?"Select text in the active app first.":"I couldn’t read any text there.";
        if(cmd.StartsWith("copy")){
            if(Desktop.Target(h)!=h) return "The window changed. Nothing copied.";
            await TaskCheckpoint(token);
            // A spoken hold can last seconds. Check the window again before copying.
            if(Desktop.Target(h)!=h) return "The window changed. Nothing copied.";
            return CopyText.Commit(text,"Copied the "+(selection?"selection.":"visible text."));
        }
        return text[..Math.Min(2400,text.Length)];
    }
}


