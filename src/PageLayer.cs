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
            bool unseen=Contains(hit,link,page);
            if(!unseen && !OnPage(hit,page))return false;
            bool same=!unseen && SameAddressLink(hit,url);
            if(!same && !unseen && !PlainLayer(hit,page,p))return false;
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
            if(!unseen && layerPass is {} pass && Environment.TickCount64-pass.At<4000 && pass.Link.SequenceEqual(linkId) &&
               pass.Layer.SequenceEqual(layerId) && pass.Box==box && pass.Url==url && pass.Page==address &&
               pass.Picture.SequenceEqual(picture.Value.Digest))return OpenAt(h,p);
            bool words=LayerRule.WordsShown(name,ReadLink(image,token));
            if(!words)return false;

            double share=1;bool followed=true;int spots=0;
            if(unseen){
                var around=LookAround(h,link,hit,page,visible,p,token);
                if(around==null || !LayerRule.OneCard(around.Value) &&
                   !(LayerRule.WholePage(around.Value) && SpotsAnswering(h,hit,visible,token)==LayerRule.SpotCount))return false;
            }else if(!same){
                var layer=Rectangle.Intersect(Pixels(hit.Current.BoundingRectangle),visible);
                share=(double)layer.Width*layer.Height/Math.Max(1,(double)visible.Width*visible.Height);
                followed=LayerRule.NeedsSpots(share) && Followed(hit,page,visible,token);
                if(!followed && LayerRule.NeedsSpots(share))spots=SpotsAnswering(h,hit,visible,token);
            }
            if(!unseen && !LayerRule.Allow(new(true,dialog,words,same,!same,share,followed,spots)))return false;
            // The spots can take over a second. Nothing may have moved meanwhile.
            if(link.Current.BoundingRectangle!=box || link.Current.Name!=name || Val(link)!=url || Val(WebPage(h))!=address ||
               !OpenAt(h,p) || SettledHit(p,token) is not {} last || !Automation.Compare(last,hit))return false;
            // An unseen layer answers the same before and after a pop-up arrives, so it is looked at every time.
            if(!unseen)layerPass=new(linkId,layerId,box,url,address,picture.Value.Digest,Environment.TickCount64);
            return true;
        }catch(Exception e)when(e is InvalidOperationException or ElementNotAvailableException or COMException or ArgumentException or
            System.ComponentModel.Win32Exception or TimeoutException){return false;}
    }

    static int SpotsAnswering(IntPtr h,AutomationElement hit,Rectangle visible,CancellationToken token){
        int spots=0;
        foreach(var spot in LayerRule.Spots(visible)){
            if(!OpenAt(h,spot) || SettledHit(spot,token,1) is not {} there || !Automation.Compare(there,hit))break;
            spots++;
        }
        return spots;
    }
    // The browser named only something around the link: the page, or a part of it.
    static bool Contains(AutomationElement hit,AutomationElement link,AutomationElement page)=>
        Above(link,page).Any(up=>Automation.Compare(up,hit));
    // Everything around an element, up to and including its page. Empty for another page or a frame.
    static System.Collections.Generic.List<AutomationElement> Above(AutomationElement node,AutomationElement page){
        var found=new System.Collections.Generic.List<AutomationElement>();
        for(var at=TreeWalker.RawViewWalker.GetParent(node);at!=null && found.Count<64;at=TreeWalker.RawViewWalker.GetParent(at)){
            found.Add(at);
            if(at.Current.ControlType==ControlType.Document)return Automation.Compare(at,page)?found:new();
        }
        return new();
    }
    static AutomationElement[] ShownItems(AutomationElement page)=>
        page.FindAll(TreeScope.Descendants,new AndCondition(new PropertyCondition(AutomationElement.IsOffscreenProperty,false),
                new OrCondition(new[]{ControlType.Hyperlink,ControlType.Button,ControlType.Edit,ControlType.CheckBox,ControlType.ComboBox,ControlType.MenuItem,ControlType.TabItem}
                    .Append(ControlType.Text).Select(t=>(Condition)new PropertyCondition(AutomationElement.ControlTypeProperty,t)).ToArray())))
            .Cast<AutomationElement>().Take(1500).ToArray();
    // The next link of the same list has the same kinds of parts between it and what holds them both.
    static bool Peer(System.Collections.Generic.List<AutomationElement> own,AutomationElement other,AutomationElement page){
        var its=Above(other,page);
        int at=its.FindIndex(a=>own.Any(o=>Automation.Compare(a,o)));
        if(at<0 || own.Count<=at || !Automation.Compare(own[at],its[at]))return false;
        return Enumerable.Range(0,at).All(i=>own[i].Current.ControlType==its[i].Current.ControlType);
    }
    static LayerRule.Around? LookAround(IntPtr h,AutomationElement link,AutomationElement hit,AutomationElement page,Rectangle visible,Point p,CancellationToken token){
        var own=Pixels(link.Current.BoundingRectangle);
        var all=ShownItems(page);
        int place=Array.FindIndex(all,e=>Automation.Compare(e,link));
        if(place<0)return null;
        var near=new System.Collections.Generic.List<(int Place,AutomationElement Element,Rectangle Box)>();
        for(int i=0;i<all.Length;i++){
            var box=Pixels(all[i].Current.BoundingRectangle);
            if(i==place || box.Width<3 || box.Height<3 || !visible.Contains(Middle(box)))continue;
            if(Within(all[i],link))continue;
            near.Add((i,all[i],box));
        }
        AutomationElement? Answer(Rectangle box)=>OpenAt(h,Middle(box))?SettledHit(Middle(box),token,1):null;
        var items=near.Where(e=>e.Element.Current.ControlType!=ControlType.Text).ToArray();
        int blocked=0,above=0;
        var covered=own;
        var open=new System.Collections.Generic.Dictionary<int,Point>();
        var asked=new System.Collections.Generic.HashSet<int>();
        foreach(int i in LayerRule.Sample(items.Select(e=>e.Box).ToArray(),p)){
            var (at,_,box)=items[i];
            if(Answer(box) is not {} there)return null;
            asked.Add(at);
            if(Automation.Compare(there,hit)){blocked++;covered=Rectangle.Union(covered,box);}
            else{above++;open[at]=Middle(box);}
        }
        covered=Rectangle.Intersect(covered,visible);
        double share=(double)covered.Width*covered.Height/Math.Max(1,(double)visible.Width*visible.Height);
        bool peers=false,whole=above==0 && near.Count<=LayerRule.MostItems;
        if(above>0){
            var parts=Above(link,page);
            var alike=items.Where(e=>e.Element.Current.ControlType==ControlType.Hyperlink && LayerRule.SamePlace(own,e.Box,visible.Height) && Peer(parts,e.Element,page)).ToArray();
            var next=alike.Where(e=>e.Place<place).TakeLast(1).Concat(alike.Where(e=>e.Place>place).Take(1)).ToArray();
            // The list itself may surround the covered part. Only something else in there lies above it.
            foreach(var e in alike)open.Remove(e.Place);
            peers=next.Length>0 && next.All(e=>Answer(e.Box) is {} there && !Automation.Compare(there,hit) && Within(there,e.Element));
        }
        if(whole)foreach(var (at,_,box) in near)
            if(asked.Add(at)){
                if(Answer(box) is not {} there)return null;
                if(!Automation.Compare(there,hit)){above++;break;}
            }
        // Asking takes a while. A box that was added meanwhile was not asked.
        var now=ShownItems(page);
        if(now.Length!=all.Length || !Automation.Compare(now[^1],all[^1]))return null;
        return new(blocked,above,share,open.Values.Any(covered.Contains),peers,whole);
    }
    static bool Within(AutomationElement? node,AutomationElement owner){
        for(int up=0;node!=null && up<12;up++,node=TreeWalker.RawViewWalker.GetParent(node))if(Automation.Compare(node,owner))return true;
        return false;
    }
    static Point Middle(Rectangle r)=>new(r.Left+r.Width/2,r.Top+r.Height/2);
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
