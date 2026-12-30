using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;
internal static partial class Spot{
    // Only a plain request to click one thing. Everything that changes something for good keeps its own way.
    internal static string Named(string goal){
        string named=Desktop.DirectLabel(goal);
        if(named.Length is <2 or >60 || Desktop.Sensitive(named) || Desktop.LastingEffect(named))return "";
        var said=Regex.Match(goal,@"(?i)\b(?:click|press|tap|hit|select|choose|pick)(?: on)?(?: the| that| this)? (.{2,70}?)(?: please| for me)?[.!?]*$");
        return said.Success && said.Groups[1].Value.Contains(named,StringComparison.OrdinalIgnoreCase)?said.Groups[1].Value:named;
    }
    static readonly Size Part=new(320,180),Icon=new(32,32);
    internal static async Task<Proposal?> Find(Brain brain,IntPtr h,string goal,string picture,SeenControls seen,CancellationToken token){
        string named=Named(goal);
        if(named=="" || brain.Online!=null)return null;
        try{
            using var limit=CancellationTokenSource.CreateLinkedTokenSource(token);limit.CancelAfter(TimeSpan.FromSeconds(45));
            // Icons need a picture. Everything with a name is settled without one, in a fraction of the time.
            var list=seen.Items.Where(c=>c.Kind!="Text" && c.Name.Trim().Length>0).ToArray();
            string names=string.Join("\n",list.Select((c,i)=>$"{i+1} {c.Kind} {c.Name.ReplaceLineEndings(" ")}"));
            if(list.Length is >0 and <=400 && names.Length<=9000 && int.TryParse(await brain.Short(Pick(names,named),null,PickGrammar,6,limit.Token,PickRules),out int n) && n<=list.Length)
                return new Proposal("click",list[n-1].Id.ToString(),0,0){View=seen.View,Seen=list[n-1].Name.Trim()};
            Proposal Missing()=>new("stop",$"I can’t see the {named} in this window.",0,0);
            if(await Look(brain,picture,named,limit.Token) is not {} at)return Missing();
            // A control under that spot that has the name after all needs no second look and no question.
            if(await Task.Run(()=>Desktop.GroundPoint(h,at.X,at.Y,goal),limit.Token) is {Length:>0} id)return new Proposal("click",id,0,0);
            // Neighbouring icons are easily mixed up in a picture of the whole window. Enlarged, they aren't.
            string full=await Task.Run(()=>Operator.Capture(h,true),limit.Token);
            var (part,near,size)=await Task.Run(()=>Enlarge(full,at,Part,2),limit.Token);
            if(await Look(brain,near,named,limit.Token) is not {} closer)return Missing();
            at=Whole(size,part,closer);
            var (shows,fits)=await Fits(brain,full,at,named,limit.Token);
            // Where the two didn't fit, the spot was wrong 35 of 40 times in the tests. A question about it would only waste a moment.
            if(!fits)return new("stop",Unsure(named,shows),0,0);
            bool sure=!Costly(named) && !Costly(shows);
            // A star on every row: with the first one painted over, does another one fit as well? Then the person decides.
            if(sure && await Look(brain,await Task.Run(()=>Without(picture,size,at),limit.Token),named,limit.Token) is {} other)
                sure=!(await Fits(brain,full,other,named,limit.Token)).Fits;
            // The picture that was judged goes along, so that the click can tell when the spot has changed since.
            return new Proposal("click","",at.X,at.Y){Image=full,Seen=named,Sure=sure};
        }catch(Exception)when(!token.IsCancellationRequested){return null;}
    }
    // Where in this picture is it? From 0 to 1000 both ways, or nothing when it isn't there.
    internal static async Task<(int X,int Y)?> Look(Brain brain,string picture,string named,CancellationToken token)=>
        Read(await brain.Short(Ask(named),picture,Grammar,40,token));
    // The icon alone is named without saying what was asked for. Only then are the two names compared.
    static async Task<(string Shows,bool Fits)> Fits(Brain brain,string full,(int X,int Y) at,string named,CancellationToken token){
        var (_,icon,_)=await Task.Run(()=>Enlarge(full,at,Icon,8),token);
        string shows=(await brain.Short(Shows,icon,"",12,token)).Trim();
        return (shows,shows.Length>0 && await brain.Short(Same(shows,named),null,YesNo,2,token)=="yes");
    }
    static string Without(string picture,Size window,(int X,int Y) at){
        using var bytes=new MemoryStream(Convert.FromBase64String(picture));
        using var all=new Bitmap(bytes);
        var part=Around(all.Size,at,new(Math.Max(8,Icon.Width*all.Width/window.Width),Math.Max(8,Icon.Height*all.Height/window.Height)));
        using(var g=Graphics.FromImage(all))
        using(var brush=new SolidBrush(all.GetPixel(part.X,part.Y)))g.FillRectangle(brush,part);
        using var stream=new MemoryStream();all.Save(stream,ImageFormat.Jpeg);
        return Convert.ToBase64String(stream.GetBuffer(),0,checked((int)stream.Length));
    }
    static (Rectangle Part,string Picture,Size Window) Enlarge(string picture,(int X,int Y) at,Size around,int times){
        using var bytes=new MemoryStream(Convert.FromBase64String(picture));
        using var all=new Bitmap(bytes);
        var part=Around(all.Size,at,around);
        using var big=new Bitmap(part.Width*times,part.Height*times,PixelFormat.Format24bppRgb);
        using(var g=Graphics.FromImage(big)){
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.Half;
            g.DrawImage(all,new Rectangle(Point.Empty,big.Size),part,GraphicsUnit.Pixel);
        }
        using var stream=new MemoryStream();big.Save(stream,ImageFormat.Jpeg);
        return (part,Convert.ToBase64String(stream.GetBuffer(),0,checked((int)stream.Length)),all.Size);
    }
}
