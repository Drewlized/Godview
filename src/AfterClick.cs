using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;

namespace DrewOrbit;

/// <summary>A program often answers a click with a small message. Saying only "Clicked" hides that nothing happened.</summary>
internal static class AfterClick
{
    /// <summary>"" when the window is more than a short message, such as a form or a list.</summary>
    internal static string Line(string title,string[] texts,string[] buttons,bool fields)
    {
        string said=Regex.Replace(string.Join(" ",texts.Select(t=>t.Trim()).Where(t=>t.Length>0 && t!=title).Distinct()),@"\s+"," ");
        var choices=buttons.Select(b=>b.Replace("&","").Trim()).Where(b=>b.Length is >0 and <40 && !Regex.IsMatch(b,"(?i)^(?:close|minimi[sz]e|maximi[sz]e|restore|help)$")).Distinct().ToArray();
        if(fields || said.Length==0 || choices.Length is 0 or >4)return "";
        // Codes and keys stay on the screen. This line may be read aloud.
        if(PrivateText.Mentions(said) || Regex.IsMatch(said,@"(?i)\b(?:code|key|pin|token|secret|serial|recovery|password|passcode)\b|\d[\d -]{2,}\d|\b(?=\w*\d)[a-z0-9]{8,}\b|\b[a-z0-9]{4,}(?:-[a-z0-9]{4,}){2,}\b"))return "A message came up. Please read it on the screen.";
        if(said.Length>220)said=said[..219].TrimEnd()+"…";
        return "A message came up: “"+said+"”"+(choices.Length>1?" You can choose "+string.Join(", ",choices[..^1])+" or "+choices[^1]+".":"");
    }
}
public static partial class Desktop
{
    /// <summary>The message that a click on this window brought up, or "".</summary>
    internal static string MessageAfter(IntPtr h,CancellationToken token)
    {
        if(h==0 || Browser(h))return "";
        try{
            GetWindowThreadProcessId(h,out uint pid);
            for(int i=0;i<5;i++){
                var front=GetForegroundWindow();
                if(front!=h && front!=0){
                    GetWindowThreadProcessId(front,out uint owner);
                    if(owner!=pid || OwnerWindow(front,4)!=h && AutomationClass(front)!="#32770")return "";
                    var parts=AutomationElement.FromHandle(front).FindAll(TreeScope.Descendants,Condition.TrueCondition).Cast<AutomationElement>().Take(40).ToArray();
                    if(parts.Length>=40)return "";
                    string[] Of(ControlType kind)=>parts.Where(a=>a.Current.ControlType==kind).Select(a=>a.Current.Name??"").ToArray();
                    return AfterClick.Line(Name(front),Of(ControlType.Text),Of(ControlType.Button),
                        parts.Any(a=>a.Current.ControlType==ControlType.Edit || a.Current.ControlType==ControlType.ComboBox || a.Current.ControlType==ControlType.List || a.Current.ControlType==ControlType.Tab));
                }
                if(token.WaitHandle.WaitOne(40))return "";
            }
        }catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or System.Runtime.InteropServices.COMException or System.ComponentModel.Win32Exception){}
        return "";
    }
}
