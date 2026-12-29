using System;
using System.Drawing;
using Forms=System.Windows.Forms;
namespace DrewOrbit;
internal sealed class FollowCaption:LabelSurface{
    internal static Point FixedOrigin(Rectangle area,Size size,double scale)=>new(
        area.Left+(area.Width-size.Width)/2,Math.Max(area.Top,area.Bottom-size.Height-(int)Math.Round(32*scale)));
    internal static string Short(string words,int state){
        words=System.Text.RegularExpressions.Regex.Replace(words,@"\s+"," ").Trim();
        if(words.Length<=86)return words;
        if(state==1)return "…"+words[^82..];
        int i=words.LastIndexOf(' ',82);
        return words[..(i>=48?i:82)]+"…";
    }
    internal void Present(string words,int state){
        var area=Forms.Screen.PrimaryScreen?.WorkingArea??Rectangle.Empty;
        if(area.Width<150 || area.Height<110)throw new InvalidOperationException();
        string text=Short(words,state);
        double scale=ScaleAt(area);
        using var image=Render(text,(int)Math.Round(18*scale),Color.White,false,Math.Min((int)(510*scale),area.Width-20),state);
        if(image.Height>area.Height-24)return;
        area.Inflate(-10,-10);
        ShowLayer(image,FixedOrigin(area,image.Size,scale),5200,false,area);
    }
    internal static void Draw(Graphics g,int w,int mode,string text){
        using var image=Render(text,18,Color.White,false,w,mode);
        g.DrawImageUnscaled(image,0,0);
    }
}
public partial class Popup{
    FollowCaption? floatingWords;
    long lastWords;
    void FollowWords(string text){
        if(!mini || !Live || check || standby || mode==4 || !IsVisible || modal || text.Length==0)return;
        if(Now-lastWords<80 && text.Length>45)return;
        lastWords=Now;
        
        try{(floatingWords??=new FollowCaption()).Present(text,mode);}
        catch(Exception e)when(e is InvalidOperationException or System.ComponentModel.Win32Exception or System.Runtime.InteropServices.ExternalException){
            floatingWords?.Dispose();floatingWords=null;Flow(phrase,"floating caption unavailable");
        }
    }
}


