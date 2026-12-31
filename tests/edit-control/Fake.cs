using System.Windows.Automation;using System.Windows.Automation.Text;using System.Text.RegularExpressions;
namespace System.Windows.Automation{
 public class ElementNotAvailableException:Exception{}
 public class ControlType{public static readonly ControlType Edit=new(),Document=new();}
 public class AutomationPattern{} public class AutomationTextAttribute{}
 public static class Automation{public static bool Compare(AutomationElement a,AutomationElement b)=>ReferenceEquals(a,b);}
 public class Info{public ControlType ControlType=ControlType.Edit;public bool IsEnabled=true,IsPassword;public string ClassName="RichEdit",Name="Body",HelpText="",AutomationId="";public int NativeWindowHandle;}
 public class AutomationElement{public static readonly object NotSupported=new();public static AutomationElement? FocusedElement;public Info Current=new();public Doc D=null!;
  public bool TryGetCurrentPattern(AutomationPattern p,out object o){o=null!;if(p==ValuePattern.Pattern)return false;o=GetCurrentPattern(p);return true;}
  public object GetCurrentPattern(AutomationPattern p)=>new TextPattern(D);public void SetFocus()=>FocusedElement=this;}
 public class ValuePattern{public static readonly AutomationPattern Pattern=new();public class V{public bool IsReadOnly;public string Value="";}public V Current=new();}
 public class TextPattern(Doc d){public static readonly AutomationPattern Pattern=new();public static readonly object MixedAttributeValue=new();
  public static readonly AutomationTextAttribute FontNameAttribute=new(),FontSizeAttribute=new(),FontWeightAttribute=new(),IsItalicAttribute=new(),UnderlineStyleAttribute=new(),ForegroundColorAttribute=new();
  public TextPatternRange DocumentRange=>new(d,0,d.T.Length);public TextPatternRange[] GetSelection()=>[new(d,d.S,d.E)];}
}
namespace System.Windows.Automation.Text{
 public enum TextUnit{Character} public enum TextPatternRangeEndpoint{Start,End} public enum TextDecorationLineStyle{None,Single}
 public class TextPatternRange(Doc d,int s,int e){public int S=s,E=e;
  public TextPatternRange Clone()=>new(d,S,E);
  public void MoveEndpointByRange(TextPatternRangeEndpoint me,TextPatternRange o,TextPatternRangeEndpoint his){int v=his==TextPatternRangeEndpoint.Start?o.S:o.E;if(me==TextPatternRangeEndpoint.Start){S=v;if(E<S)E=S;}else{E=v;if(S>E)S=E;}}
  public string GetText(int n){int a=Math.Min(S,d.T.Length),b=Math.Min(E,d.T.Length);var t=d.T[a..b];return n<0||n>=t.Length?t:t[..n];}
  public int Move(TextUnit u,int n){int m=0;while(n>0&&S<d.T.Length){S+=S+1<d.T.Length&&(d.T[S]=='\r'&&d.T[S+1]=='\n'||char.IsHighSurrogate(d.T[S]))?2:1;n--;m++;}while(n<0&&S>0){S-=S>1&&(d.T[S-1]=='\n'&&d.T[S-2]=='\r'||char.IsLowSurrogate(d.T[S-1]))?2:1;n++;m--;}E=S;return m;}
  public TextPatternRange? FindText(string w,bool b,bool i){int k=GetText(-1).IndexOf(w,StringComparison.Ordinal);return k<0?null:new(d,S+k,S+k+w.Length);}
  public int CompareEndpoints(TextPatternRangeEndpoint a,TextPatternRange o,TextPatternRangeEndpoint b)=>(a==TextPatternRangeEndpoint.Start?S:E)-(b==TextPatternRangeEndpoint.Start?o.S:o.E);
  public void Select(){d.Selects++;if(d.IgnoreSelectFrom>0&&d.Selects>=d.IgnoreSelectFrom)return;d.S=S;d.E=E;} public void ScrollIntoView(bool x){} public AutomationElement[] GetChildren()=>[];
  public object GetAttributeValue(AutomationTextAttribute a){if(a!=TextPattern.FontWeightAttribute)return "x";var w=d.B.Skip(S).Take(E-S).Distinct().ToArray();return w.Length>1?TextPattern.MixedAttributeValue:w.Length==1&&w[0]?700:400;}
 }}
public class Doc{public string T="";public List<bool> B=[];public int S,E,Selects,IgnoreSelectFrom,Sends,Zs;public string Nl="\n";public uint Hand;public bool EnterSends;public string Title="Notes",Merge="";public List<string> Sent=[];
 public Func<string,string>? Auto;public Action<Doc>? AfterSend;Stack<(string,List<bool>)> U=new(),R=new();
 public Doc(string t,string nl="\n"){Nl=nl;T=t.Replace("\n",nl);B=T.Select(_=>false).ToList();}
 public void Save(){U.Push((T,[..B]));R.Clear();}
 public void Put(int s,int e,string w,bool bold=false){Save();T=T[..s]+w+T[e..];B.RemoveRange(s,e-s);B.InsertRange(s,w.Select(_=>bold));S=E=s+w.Length;}
 public void PersonTypes(string w){Hand++;Put(S,E,w);}
 public void PersonClicks(int at){Hand++;S=E=at;}
 public void PersonBold(string w){Hand++;Save();int i=T.IndexOf(w);for(int k=i;k<i+w.Length;k++)B[k]=true;}
 public void Undo2(){}
 public void Redo(){if(R.Count>0){U.Push((T,[..B]));(T,B)=R.Pop();S=E=Math.Min(S,T.Length);}}
 public void Undo(){Zs++;if(U.Count>0){R.Push((T,[..B]));(T,B)=U.Pop();if(Merge!=""){int m=T.IndexOf(Merge);if(m>=0){T=T.Remove(m,Merge.Length);B.RemoveRange(m,Merge.Length);}}S=E=Math.Min(S,T.Length);}}
 public string Flat=>T.Replace("\r\n","\n").Replace('\r','\n');public string Bold=>string.Concat(T.Where((_,i)=>B[i]));}
namespace DrewOrbit{
 internal enum StopReason{X,NotInFront} internal sealed class InputTakeoverException(string s):Exception(s){}
 internal sealed record UndoStep(string Kind,string Say,string? Before=null,string? After=null){internal Func<CancellationToken,Task<string?>>? Back{get;init;}}
 internal static class UndoLog{internal static List<UndoStep> All=[];internal static void Add(UndoStep s)=>All.Add(s);}
 internal static class ReplyStyle{internal record C(string Name);internal static C[] Colors=[new("red"),new("blue"),new("green")];}
 internal static class ReplyDisplay{internal static string? Display(string s)=>null;}
 public static partial class Desktop{
  internal struct Input{public int Vk,F;public ushort Scan;}
  static readonly Regex Hosts=new("^mstsc$"),Protected=new(@"\b(?:pin|card)\b");internal static string Proc="wordpad";internal static Doc D=null!;
  internal readonly record struct Activity(uint At){internal void RequireInput(Activity next,bool dispatched){if(next.At!=At)throw new InputTakeoverException("You used the keyboard or mouse.");}}
  internal static Activity Measure()=>new(D.Hand);static bool InputHeld()=>false;static IntPtr GetForegroundWindow()=>1;static string Name(IntPtr h)=>D.Title;static uint GetWindowThreadProcessId(IntPtr h,out uint pid)=>pid=1;
  static uint Check(IntPtr h)=>1;static string ProcessName(uint p)=>Proc;static void Focus(IntPtr h){}static bool InWindow(IntPtr h,AutomationElement e)=>true;static Exception Error(string s)=>new InvalidOperationException(s);static void RequireFocus(IntPtr h){}
  static Input Key(int vk,int f=0,ushort sc=0)=>new(){Vk=vk,F=f,Scan=sc};
  static void Send(params Input[] k){var d=D;d.Sends++;d.Hand++;
   if(k.Any(x=>x.Vk==17)){if(k.Any(x=>x.Vk=='Z'))d.Undo();else if(k.Any(x=>x.Vk=='Y'))d.Redo();else{d.Save();bool on=d.B.Skip(d.S).Take(d.E-d.S).All(b=>b);for(int i=d.S;i<d.E;i++)d.B[i]=!on;}}
   else if(k.Any(x=>x.Vk==46)){if(d.S<d.E)d.Put(d.S,d.E,"");else if(d.S<d.T.Length)d.Put(d.S,d.S+1,"");}
   else{string w="";bool shift=false;foreach(var x in k)if(x.Vk==16)shift=(x.F&2)==0;else if((x.F&2)==0){if(x.Vk==13){if(d.EnterSends&&!shift){d.Put(d.S,d.E,w);w="";d.Sent.Add(d.T);d.T="";d.B.Clear();d.S=d.E=0;}else w+=d.Nl;}else if(x.Vk==0)w+=(char)x.Scan;}
    bool b=d.S<d.E&&d.B[d.S];d.Put(d.S,d.E,d.Auto?.Invoke(w)??w,b);}
   d.AfterSend?.Invoke(d);}
 }}
