using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;

namespace DrewOrbit;

// Asked only after Receives has said no. It never clicks and never moves the pointer.
// The caller must open the link through accessibility, so the layer receives nothing.
public static partial class Desktop{
    // Chromium answers a hit test from its last result first and corrects itself later.
    const int HitSettleMs=60;
    sealed record LayerPass(int[] Link,int[] Layer,System.Windows.Rect Box,string Url,string Page,byte[] Picture,long At);
    static volatile LayerPass? layerPass;

    internal static bool LinkUnderLayer(IntPtr h,AutomationElement link,Point p,bool dialogKnown,CancellationToken token){
        try{
            var c=link.Current;
            var box=c.BoundingRectangle;
            if(dialogKnown || c.ControlType!=ControlType.Hyperlink || !c.IsEnabled || c.IsOffscreen || c.IsPassword ||
               box.IsEmpty || !box.Contains(p.X,p.Y) || !Browser(h) || !InWindow(h,link))return false;
            string name=c.Name??"",url=Val(link);
            if(name.Trim().Length==0 || LastingEffect(name) || UnclearCommand("Hyperlink",name))return false;
            var page=WebPage(h);
            string address=Val(page);
            if(!LayerRule.OrdinaryAddress(url,address) || Sensitive(Uri.UnescapeDataString(new Uri(url).AbsolutePath)) || !OnPage(link,page))return false;
            if(!link.TryGetCurrentPattern(InvokePattern.Pattern,out _) || !OpenAt(h,p))return false;

            var hit=SettledHit(p,token);
            if(hit==null)return false;
            if(Receives(link,p))return true; // Only the first answer was wrong.
            if(!OnPage(hit,page))return false;
            bool same=SameAddressLink(hit,url);
            if(!same && !PlainLayer(hit,page,p))return false;
            bool dialog=page.FindFirst(TreeScope.Descendants,new AndCondition(
                new PropertyCondition(AutomationElement.IsDialogProperty,true),
                new PropertyCondition(AutomationElement.IsOffscreenProperty,false)))!=null;
            if(dialog)return false;

            var visible=Rectangle.Intersect(Pixels(page.Current.BoundingRectangle),Bounds(h));
            var area=Rectangle.Intersect(Pixels(box),visible);
            var picture=LinkPicture(h,area);
            if(picture==null)return false;
            using var image=picture.Value.Image;
            int[] linkId=link.GetRuntimeId(),layerId=hit.GetRuntimeId();
            // The slow parts were just done for this very link, layer and picture. A cover
            // that arrives later changes the hit or the picture. Both were read again above.
            if(layerPass is {} pass && Environment.TickCount64-pass.At<4000 && pass.Link.SequenceEqual(linkId) &&
               pass.Layer.SequenceEqual(layerId) && pass.Box==box && pass.Url==url && pass.Page==address &&
               pass.Picture.SequenceEqual(picture.Value.Digest))return OpenAt(h,p);
            bool words=LayerRule.WordsShown(name,ReadLink(image,token));
            if(!words)return false;

            double share=1;bool followed=true;int spots=0;
            if(!same){
                var layer=Rectangle.Intersect(Pixels(hit.Current.BoundingRectangle),visible);
                share=(double)layer.Width*layer.Height/Math.Max(1,(double)visible.Width*visible.Height);
                followed=LayerRule.NeedsSpots(share) && Followed(hit,page,visible,token);
                if(!followed && LayerRule.NeedsSpots(share))foreach(var spot in LayerRule.Spots(visible)){
                    if(!OpenAt(h,spot) || SettledHit(spot,token,1) is not {} there || !Automation.Compare(there,hit))break;
                    spots++;
                }
            }
            if(!LayerRule.Allow(new(true,dialog,words,same,!same,share,followed,spots)))return false;
            // The spots can take over a second. Nothing may have moved meanwhile.
            if(link.Current.BoundingRectangle!=box || link.Current.Name!=name || Val(link)!=url || Val(WebPage(h))!=address ||
               !OpenAt(h,p) || SettledHit(p,token) is not {} last || !Automation.Compare(last,hit))return false;
            layerPass=new(linkId,layerId,box,url,address,picture.Value.Digest,Environment.TickCount64);
            return true;
        }catch(Exception e)when(e is InvalidOperationException or ElementNotAvailableException or COMException or ArgumentException or
            System.ComponentModel.Win32Exception or TimeoutException){return false;}
    }

    static bool OpenAt(IntPtr h,Point p)=>TopAt(p)==h;
    static Rectangle Pixels(System.Windows.Rect r)=>r.IsEmpty?Rectangle.Empty:
        Rectangle.FromLTRB((int)Math.Ceiling(r.Left),(int)Math.Ceiling(r.Top),(int)Math.Floor(r.Right),(int)Math.Floor(r.Bottom));
    // Equal answers in a row, after the first one had time to be corrected.
    static AutomationElement? SettledHit(Point p,CancellationToken token,int answers=2){
        var at=new System.Windows.Point(p.X,p.Y);
        AutomationElement.FromPoint(at);
        AutomationElement? last=null;
        for(int i=0;i<answers;i++){
            if(token.WaitHandle.WaitOne(HitSettleMs))token.ThrowIfCancellationRequested();
            var hit=AutomationElement.FromPoint(at);
            if(hit==null || last!=null && !Automation.Compare(last,hit))return null;
            last=hit;
        }
        return last;
    }
    // A frame has its own document, so its contents never count as this page.
    static bool OnPage(AutomationElement node,AutomationElement page){
        var at=TreeWalker.RawViewWalker.GetParent(node);
        for(int i=0;at!=null && i<64;i++){
            if(at.Current.ControlType==ControlType.Document)return Automation.Compare(at,page);
            at=TreeWalker.RawViewWalker.GetParent(at);
        }
        return false;
    }
    static bool SameAddressLink(AutomationElement hit,string url){
        for(int i=0;hit!=null && i<12;i++){
            var type=hit.Current.ControlType;
            if(type==ControlType.Hyperlink)return hit.Current.IsEnabled && Val(hit)==url;
            if(type==ControlType.Button || type==ControlType.Document)return false;
            hit=TreeWalker.RawViewWalker.GetParent(hit);
        }
        return false;
    }
    static bool PlainLayer(AutomationElement hit,AutomationElement page,Point p){
        var c=hit.Current;
        return c.ControlType==ControlType.Group && string.IsNullOrWhiteSpace(c.Name) && string.IsNullOrWhiteSpace(c.HelpText) &&
            !c.IsKeyboardFocusable && !c.IsOffscreen && c.BoundingRectangle.Contains(p.X,p.Y) &&
            !Automation.Compare(hit,page) && TreeWalker.RawViewWalker.GetFirstChild(hit)==null;
    }
    // Later parts of a page are drawn on top unless its style says otherwise. Anything
    // visible after the layer may be the box of a pop-up. Too much to check counts too.
    static bool Followed(AutomationElement layer,AutomationElement page,Rectangle visible,CancellationToken token){
        int seen=0;
        for(var at=layer;at!=null && !Automation.Compare(at,page);at=TreeWalker.RawViewWalker.GetParent(at))
            for(var next=TreeWalker.RawViewWalker.GetNextSibling(at);next!=null;next=TreeWalker.RawViewWalker.GetNextSibling(next)){
                token.ThrowIfCancellationRequested();
                if(++seen>40)return true;
                if(!next.Current.IsOffscreen && Rectangle.Intersect(Pixels(next.Current.BoundingRectangle),visible) is {Width:>1,Height:>1})return true;
            }
        return false;
    }
    // The pixels stay in memory for this one check. They are never saved, logged or sent.
    static (Bitmap Image,byte[] Digest)? LinkPicture(IntPtr h,Rectangle area){
        if(area.Width<8 || area.Height<8 || (long)area.Width*area.Height>2000000)return null;
        foreach(var corner in new Point[]{new(area.Left,area.Top),new(area.Right-1,area.Top),new(area.Left,area.Bottom-1),
            new(area.Right-1,area.Bottom-1),new(area.Left+area.Width/2,area.Top+area.Height/2)})
            if(!OpenAt(h,corner))return null;
        var image=new Bitmap(area.Width,area.Height,PixelFormat.Format24bppRgb);
        try{
            HiddenCover.Settle();
            using(var g=Graphics.FromImage(image))g.CopyFromScreen(area.Location,Point.Empty,area.Size);
            var bits=image.LockBits(new(Point.Empty,image.Size),ImageLockMode.ReadOnly,PixelFormat.Format24bppRgb);
            var rows=new byte[image.Width*3*image.Height];
            try{for(int y=0;y<image.Height;y++)Marshal.Copy(bits.Scan0+y*bits.Stride,rows,y*image.Width*3,image.Width*3);}
            finally{image.UnlockBits(bits);}
            return (image,System.Security.Cryptography.SHA256.HashData(rows));
        }catch{image.Dispose();throw;}
    }
    static string ReadLink(Bitmap image,CancellationToken token){
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(1500);
        try{return DetailReader.Read(image,"",limit.Token,true).GetAwaiter().GetResult().Text;}
        catch(OperationCanceledException)when(!token.IsCancellationRequested){return "";}
    }
}
