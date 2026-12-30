using System;
using System.Drawing;
using System.Linq;

namespace DrewOrbit;

// How the person wants floating answers to look. Saved with the other settings.
public sealed record ReplyChoice(string Look="Trail",double Speed=1,double Size=1,string Color=""){
    // Unknown or broken values from a file fall back to the normal look.
    internal static ReplyChoice Checked(ReplyChoice? saved)=>saved==null?new():new(
        ReplyStyle.Looks.FirstOrDefault(l=>l.Name.Equals(saved.Look,StringComparison.OrdinalIgnoreCase))?.Name??"Trail",
        double.IsFinite(saved.Speed) && saved.Speed>0?Math.Clamp(saved.Speed,ReplyStyle.Slowest,ReplyStyle.Fastest):1,
        ReplyStyle.Sizes.Contains(saved.Size)?saved.Size:1,
        ReplyStyle.Colors.Any(c=>c.Name==saved.Color)?saved.Color:"");
    // The circle takes the color of the words.
    internal ReplyLook Style{get{
        var look=ReplyStyle.Looks.FirstOrDefault(l=>l.Name==Look)??ReplyStyle.Trail;
        var color=ReplyStyle.Colors.FirstOrDefault(c=>c.Name==Color);
        if(color.Name==null)return look;
        if(look.Plate.A>0){
            // White on black stays readable in any color, except for black itself.
            var light=color.Name is "black"?System.Drawing.Color.White:color.Light;
            return look with{Text=light,Center=light};
        }
        bool pale=color.Dark.GetBrightness()>.6;
        return look with{Text=color.Dark,Dot=pale?look.Dot:color.Dark,Halo=pale?System.Drawing.Color.Black:look.Halo};
    }}
    internal static double Step(double size,int by)=>ReplyStyle.Sizes[Math.Clamp(Array.IndexOf(ReplyStyle.Sizes,size)+by,0,ReplyStyle.Sizes.Length-1)];
}
