using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

// Reads one window for a question: its controls and, beside them, the words in its picture.
// Both run on the processor, so they may run while the person is still talking.
internal sealed record ScreenReading(Desktop.Snapshot View,ScreenNotes Notes,byte[] Digest,IReadOnlyList<ScreenNotes.Word> Words,Rectangle[] Secrets)
{
    internal bool Shows(IntPtr window)=>View.Window==window && Desktop.Current(View);
    // A small picture of the part that a question is about.
    internal string Picture(Rectangle part){
        using var bytes=new MemoryStream(Convert.FromBase64String(View.Image));
        using var all=new Bitmap(bytes);
        if(Secrets.Length>0)using(var hide=Graphics.FromImage(all))foreach(var box in Secrets)
            hide.FillRectangle(Brushes.Black,box.Left-View.Area.Left,box.Top-View.Area.Top,box.Width,box.Height);
        part.Offset(-View.Area.Left,-View.Area.Top);
        part=Rectangle.Intersect(part,new Rectangle(Point.Empty,all.Size));
        if(part.Width<8 || part.Height<8)part=new Rectangle(Point.Empty,all.Size);
        int longest=Math.Max(part.Width,part.Height);
        double scale=longest<480?2:Math.Min(1,1920d/longest);
        using var small=new Bitmap(Math.Max(1,(int)(part.Width*scale)),Math.Max(1,(int)(part.Height*scale)),PixelFormat.Format24bppRgb);
        using(var g=Graphics.FromImage(small)){
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.Half;
            g.DrawImage(all,new Rectangle(Point.Empty,small.Size),part,GraphicsUnit.Pixel);
        }
        using var stream=new MemoryStream();small.Save(stream,ImageFormat.Jpeg);
        return Convert.ToBase64String(stream.GetBuffer(),0,checked((int)stream.Length));
    }
}
internal static class ScreenReader
{
    // A window that answers slowly must not hold up the answer. The words in the picture are then enough.
    static readonly BoundedReader controls=new();
    static readonly TimeSpan ControlTime=TimeSpan.FromMilliseconds(900);
    internal static async Task<ScreenReading> Read(IntPtr window,ScreenReading? prior,CancellationToken token){
        // Before anything is read. The question then goes the ordinary way.
        if(await Desktop.MayBePrivate(window,token).ConfigureAwait(false))throw new InvalidOperationException("That window may be private.");
        var parts=controls.TryRead(ct=>Controls(window,ct),ControlTime,token);
        var view=await Task.Run(()=>Desktop.CaptureMoment(window,true),token).ConfigureAwait(false);
        var digest=SHA256.HashData(System.Text.Encoding.ASCII.GetBytes(view.Image));
        // The same picture has the same words.
        IReadOnlyList<ScreenNotes.Word> words=prior!=null && prior.View.Window==window && prior.View.Area==view.Area && prior.Digest.AsSpan().SequenceEqual(digest)?prior.Words:
            await Words(view,token).ConfigureAwait(false);
        ScreenNotes.Control[]? seen=null;
        try{seen=await parts.ConfigureAwait(false);}
        catch(Exception e)when(!token.IsCancellationRequested && e is ElementNotAvailableException or InvalidOperationException or System.Runtime.InteropServices.COMException or ArgumentException or UnauthorizedAccessException){}
        token.ThrowIfCancellationRequested();
        // Without the controls nobody knows which words belong to a password.
        if(seen==null)throw new InvalidOperationException("The controls could not be read.");
        (seen,var secrets)=ScreenSecrets.Hide(seen,words);
        words=words.Where(w=>!secrets.Any(s=>s.IntersectsWith(w.Box))).ToArray();
        if(!Desktop.Current(view))throw new InvalidOperationException("The active window changed.");
        return new(view,ScreenNotes.Build(view.Title,view.Area,seen,words),digest,words,secrets);
    }
    static async Task<IReadOnlyList<ScreenNotes.Word>> Words(Desktop.Snapshot view,CancellationToken token){
        try{
            using var bytes=new MemoryStream(Convert.FromBase64String(view.Image));
            using var image=new Bitmap(bytes);
            var found=new List<DetailReader.Word>();
            await DetailReader.Read(image,"",token,observations:found).ConfigureAwait(false);
            return found.Select(w=>{var r=Rectangle.Round(w.Bounds);r.Offset(view.Area.Location);return new ScreenNotes.Word(w.Text,r);}).ToArray();
        }catch(Exception)when(!token.IsCancellationRequested){return [];}
    }
    static readonly ControlType[] kinds=[ControlType.Text,ControlType.Button,ControlType.SplitButton,ControlType.Hyperlink,ControlType.CheckBox,ControlType.RadioButton,ControlType.TabItem,ControlType.ListItem,
        ControlType.TreeItem,ControlType.MenuItem,ControlType.Edit,ControlType.ComboBox,ControlType.Image,ControlType.ProgressBar,ControlType.Slider,ControlType.DataItem,ControlType.HeaderItem,ControlType.Window];
    static ScreenNotes.Control[] Controls(IntPtr window,CancellationToken token){
        var cache=new CacheRequest{AutomationElementMode=AutomationElementMode.None};
        foreach(var p in new[]{AutomationElement.NameProperty,AutomationElement.ControlTypeProperty,AutomationElement.BoundingRectangleProperty,AutomationElement.IsPasswordProperty,AutomationElement.HelpTextProperty,
            AutomationElement.IsDialogProperty,TogglePattern.ToggleStateProperty,SelectionItemPattern.IsSelectedProperty,ValuePattern.ValueProperty})cache.Add(p);
        var wanted=new AndCondition(new PropertyCondition(AutomationElement.IsOffscreenProperty,false),
            new OrCondition(kinds.Select(k=>(Condition)new PropertyCondition(AutomationElement.ControlTypeProperty,k)).Append(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document)).Append(new PropertyCondition(AutomationElement.IsPasswordProperty,true)).Append(new PropertyCondition(AutomationElement.IsDialogProperty,true)).ToArray()));
        var root=AutomationElement.FromHandle(window);
        // The first answer of a browser is empty, and then nobody knows which words belong to a password. Out of time counts as not read.
        // Until the page is there it has no address.
        var found=Desktop.ReadWithPage(window,token,()=>{using(cache.Activate())return root.FindAll(TreeScope.Descendants,wanted);},
            all=>all.Cast<AutomationElement>().Where(e=>e.Cached.ControlType==ControlType.Document).Select(e=>{
                var r=e.Cached.BoundingRectangle;
                return new PageControls.Doc("",e.GetCachedPropertyValue(ValuePattern.ValueProperty,true) as string??"",true,
                    r.IsEmpty || double.IsInfinity(r.Width)?Rectangle.Empty:new((int)r.Left,(int)r.Top,(int)r.Width,(int)r.Height));
            }).ToArray());
        var list=new List<ScreenNotes.Control>();
        foreach(AutomationElement e in found){
            token.ThrowIfCancellationRequested();
            var c=e.Cached;
            if(list.Count>=3000 && !c.IsPassword || c.ControlType==ControlType.Document && !c.IsPassword)continue;
            var box=c.BoundingRectangle;
            if(box.IsEmpty || double.IsInfinity(box.Width) || box.Width<2 || box.Height<2)continue;
            string kind=c.ControlType.ProgrammaticName.Replace("ControlType.","");
            // Never even hold what a password box contains. "Show password" can turn it into an ordinary box.
            bool secret=c.IsPassword || kind=="Edit" && ScreenSecrets.Name.IsMatch(c.Name??"");
            string value=secret?"":e.GetCachedPropertyValue(ValuePattern.ValueProperty,true) as string??"";
            // A whole document as one value has no rows. The picture's words have them.
            if(value.Length>200 || value.Contains('\n')){value="";if(kind=="Edit")kind="Document";}
            if(kind is "Hyperlink" or "Text" or "Image")value=""; // An address is not what a link says.
            bool? on=kind is "Button" or "CheckBox" or "MenuItem" or "ListItem" && e.GetCachedPropertyValue(TogglePattern.ToggleStateProperty,true) is ToggleState t && t!=ToggleState.Indeterminate?t==ToggleState.On:null;
            list.Add(new(kind=="HeaderItem"?"Text":kind,Cut(c.Name),value,Cut(c.HelpText),secret,on,e.GetCachedPropertyValue(SelectionItemPattern.IsSelectedProperty,true) is true,
                Rectangle.FromLTRB((int)box.Left,(int)box.Top,(int)box.Right,(int)box.Bottom),
                kind=="Window" || e.GetCachedPropertyValue(AutomationElement.IsDialogProperty,true) is true));
        }
        return list.ToArray();
    }
    static string Cut(string? s)=>s==null?"":s.Length>1500?s[..1500]+"…":s;
}
