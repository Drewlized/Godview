using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;
namespace DrewOrbit;
public static partial class Desktop{
    internal static (string label,int percent)? SliderGoal(string cmd){
        var m=Regex.Match(cmd,@"^(?:move|set|put|adjust|drag|change|lower|raise) (?:the |my )?(?<name>[a-z0-9 -]{1,42}) slider (?:to |at )?(?<level>[a-z0-9 -]+?)(?: ?%| percent)?$");
        if(!m.Success)return null;
        var label=m.Groups["name"].Value.Trim();
        int? level=Actions.Volume.Percent(m.Groups["level"].Value);
        return level is >=0 and <=100?(label,level.Value):null;
    }
    internal static double SliderValue(double min,double max,int percent,double step){
        if(!double.IsFinite(min)||!double.IsFinite(max)||max<=min||percent<0||percent>100)throw Error("Invalid slider limits.");
        if(percent is 0 or 100)return percent==0?min:max; // The end can lie between two steps.
        double target=min+(max-min)*percent/100.0;
        return Math.Clamp(double.IsFinite(step)&&step>=1 && step<(max-min)/2 ? min+Math.Round((target-min)/step)*step:target,min,max);
    }
    internal static string SetSlider(IntPtr h,string label,int percent,CancellationToken ct){
        if(!Regex.IsMatch(label,@"^(?:this|that|volume|media volume|playback|progress|seek|zoom|opacity|transparency|size|text size|brightness|speed|playback speed|width|height|saturation|contrast|exposure|scale|font size|balance|position)$"))
            return "I can’t verify that slider’s purpose.";
        RequireFocus(h);Check(h);
        var root=AutomationElement.FromHandle(h);
        var sliders=Controls(root,ControlType.Slider).Where(s=>s.Current.IsEnabled && !s.Current.IsOffscreen &&
            s.TryGetCurrentPattern(RangeValuePattern.Pattern,out _) && !s.Current.IsPassword).ToArray();
        bool pointing=label is "this" or "that";
        GetCursorPos(out var cursor);
        var matches=sliders.Where(s=>pointing?s.Current.BoundingRectangle.Contains(cursor.X,cursor.Y):
            (" "+Words(s.Current.Name)+" ").Contains(" "+label+" ")).ToArray();
        if(matches.Length!=1)return "I need a single visible slider. Point at one and say how far to move it.";
        var a=matches[0];var name=Words(a.Current.Name);
        if(Sensitive(name) || pointing && !Regex.IsMatch(name,@"\b(?:zoom|volume|opacity|size|brightness|seek|position|contrast|speed|progress|scale)\b"))return "I couldn’t verify the slider label.";
        if(name.Contains("volume") && percent>=80)return "I left the volume unchanged at that high setting.";
        if(name.Contains("brightness") && percent<10)return "I left the brightness unchanged. The screen could be too dark to read.";
        var r=(RangeValuePattern)a.GetCurrentPattern(RangeValuePattern.Pattern);var range=r.Current;
        if(range.IsReadOnly)return "That slider is read-only.";
        double target=SliderValue(range.Minimum,range.Maximum,percent,range.SmallChange);
        ct.ThrowIfCancellationRequested();RequireFocus(h);
        if(a.Current.IsOffscreen || name!=Words(a.Current.Name) || range.Minimum!=r.Current.Minimum || range.Maximum!=r.Current.Maximum)return "The slider changed.";
        r.SetValue(target);
        return Math.Abs(r.Current.Value-target)<=Math.Max(.00001,(range.Maximum-range.Minimum)*.01)?$"Moved {name} to {percent}% of its range.":"I couldn’t verify the slider position.";
    }
}
internal static class SoundRequest{
    // "Fifteen" and "fifty" sound alike. When both recognizers heard an exact
    // level or a direction, they must agree. One missing reading is no conflict.
    internal static bool Disagree(string streaming,string decoded){
        static string? Meaning(string words)=>VolumeRequest.Read(words)?.ToString()??Level(words);
        static string? Level(string words)=>
            Actions.Volume.DirectLevel(Actions.CommandText(words).ToLowerInvariant()) is int n?"set volume to "+n+"%":Resolve(words);
        return Meaning(streaming) is {} first && Meaning(decoded) is {} last && first!=last;
    }
    internal static string? Resolve(string text){
        string cmd=Actions.CommandText(text).ToLowerInvariant();
        if(Intent.MicCheck(text)||Intent.IsDiscussion(text)||Regex.IsMatch(cmd,@"\b(?:never|not|no|don.t|without|why|what|how|if|but|then|instead|mic|microphone|brightness|speed|zoom|youtube|browser|video|tab|spotify|phone|iphone|tablet|tv|television|radio|car|slider|game|screen|search|type|write|copy|play|music|song|read|pause|settings|open)\b"))return null;
        var m=Regex.Match(cmd,@"^(?:(?:turn|bring|put|make|set|keep|hold|leave|lower|raise|reduce|drop|decrease|increase|adjust|change) )?(?:down |up )?(?:the |my )?(?:(?:computer|windows|system|pc|speaker|master) )?(?:volume|sound|audio)(?: down| up)? (?:to |at )(?<n>[a-z0-9 -]+?)(?: ?%| percent)?$");
        if(m.Success && Actions.Volume.Percent(m.Groups["n"].Value) is int n)return "set volume to "+n+"%";
        // "A bit quieter" starts with the amount.
        if(HowMuch.Way(HowMuch.Take(WindowsSettings.RequestWords(text,true)).Left,VolumeRequest.Noun,"louder","quieter|softer",true) is not 0 and int way)return way>0?"volume up":"volume down";
        if(Regex.IsMatch(cmd,@"\d|\b(?:by|percent|to|and|or|than|twice|half|zero|one|two|three|four|five|ten|twenty|thirty|forty|fifty)\b"))return null;
        if(!Regex.IsMatch(cmd,@"^(?:turn|make|bring|bump|drop|lower|raise|increase|decrease|reduce|crank|keep|cut|volume|quieter|louder|mute|unmute|silence|it.s too loud|that.s too loud|too loud|too quiet)\b"))return null;
        foreach(var op in new[]{"unmute","mute","volume down","volume up"})if(Intent.SupportsAudio(text,op))return op;
        return null;
    }
}
