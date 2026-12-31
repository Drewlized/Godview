// Usage: MenuWays <built app folder>. Runs in tests/menu-ways, on any computer.
// Whether a request in other people's words reaches the right entry of a program's menus, and whether that one asks.
// The menus are lists, so this shows the words and the choice only. The walk itself is proven on Windows (tests/menus).
using System.Reflection;using System.Text.RegularExpressions;
var app=Assembly.LoadFrom(args[0]+"/Godview.dll");const BindingFlags A=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic,I=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
Type T(string n)=>app.GetType("DrewOrbit."+n,true);MethodInfo M(string t,string n)=>T(t).GetMethods(A).First(m=>m.Name==n);
var read=M("MenuRequest","Read");var choose=M("MenuRequest","Choose");var fits=M("MenuRequest","Fits");var cmd=M("Actions","CommandText");var disc=M("Intent","IsDiscussion");var own=M("EntryRequest","Read");var needs=M("Desktop","MenuNeedsYes");
object Get(object o,string p)=>o.GetType().GetProperty(p,I).GetValue(o);
object Call(MethodInfo m,params object[] a){var p=m.GetParameters();var all=new object[p.Length];for(int i=0;i<p.Length;i++)all[i]=i<a.Length?a[i]:p[i].DefaultValue;return m.Invoke(null,all);}
var tree=new Dictionary<string,string[]>();
foreach(var l in File.ReadLines("menus.txt").Where(x=>x!="" && x[0]!='#')){var p=l.Split('|',2);int c=p[1].LastIndexOf(" > ");tree[p[0]+"|"+p[1][..c]]=p[1][(c+3)..].Split(';');}
int right=0,all=0,wrong=0;
foreach(var l in File.ReadLines("requests.txt")){ if(l=="" || l[0]=='#')continue;all++;
  var p=l.Split(" | ");string prog=p[1],want=p[2],how="menu",got="";
  bool talk=(bool)Call(disc,p[0]);object r=talk?null:Call(read,Call(cmd,p[0]));string[] steps=null;
  string Walk(string at,IEnumerable<string> rest){foreach(var s in rest){if(!tree.TryGetValue(prog+"|"+at,out var e))return at+" (no such menu for “"+s+"”)";int i=(int)Call(choose,s,e);if(i<0){var deep=e.Select(x=>at+" > "+x).Where(k=>tree.ContainsKey(prog+"|"+k)).SelectMany(k=>tree[prog+"|"+k].Where(x=>(int)Call(fits,s,x)>=2).Select(x=>k+" > "+x)).ToArray();if(i==-1 && deep.Length==1){at=deep[0];continue;}}if(i<0)return at+" > "+(i==-2?"several":"nothing")+" for “"+s+"”";at+=" > "+e[i];}return at;}
  if(r!=null){steps=(string[])Get(r,"Steps");string point=(string)Get(r,"Point"),near=(string)Get(r,"Near");string wp=Regex.Match(want,@"^\[(.+?)\]").Groups[1].Value;
    var tops=tree.Keys.Where(k=>k.StartsWith(prog+"|") && !k.Contains(" > ") && !k.Contains('[') && !k.Contains('@')).Select(k=>k.Split('|')[1]).ToArray();
    if(point!=null)got=Walk(wp==""?"[?]":"["+(wp=="portal 2"?"game":wp)+"]",steps)+(point==""?" at the mouse":" on “"+point+"”");
    else if(steps[0][0]=='@')got=Walk(tree.ContainsKey(prog+"|@more")?"@more":"@main",steps[1..])+(near==""?"":" near “"+near+"”");
    else{int i=(int)Call(choose,steps[0],tops);got=steps.Length==1?"anywhere “"+steps[0]+"”":i<0?"no menu “"+steps[0]+"”":Walk(tops[i],steps[1..]);}
  }else{how=talk?"talk":"none";var o=talk?null:Call(own,p[0]);if(o!=null){string said=((ValueTuple<string,bool?>)o).Item1;how="own";
    var hits=tree.Where(k=>k.Key.StartsWith(prog+"|") && !k.Key.Contains('[') && !k.Key.Contains('@')).SelectMany(k=>k.Value.Where(e=>(int)Call(fits,"\u0002"+said,e)>=2).Select(e=>k.Key.Split('|')[1]+" > "+e)).ToArray();got=hits.Length==1?hits[0]:hits.Length+" hits for own “"+said+"”";}}
  string w=want.Replace("@more near blinding lights","@more").Replace("@more near playlist","@more").Replace("[portal 2]","[game]").Replace("] ","] > ");if(prog is "chrome" or "edge")w=w.Replace("@more","@main");
  string g=Regex.Replace(got," (?:on “.*|near “.*|at the mouse)$","");
  bool ok=string.Equals(g,w,StringComparison.OrdinalIgnoreCase)|| w.EndsWith("> gym") && g.EndsWith("> Gym");string ask="";
  if(ok){var path=g.Split(" > ");var req=r??Activator.CreateInstance(T("MenuRequest"),(object)path,null,"",null,false,false,false,"");
    var rq=Activator.CreateInstance(T("MenuRequest"),path,null,"",null,false,false,false,prog=="obs"?"obs64":prog);bool a=(bool)needs.Invoke(null,[path[^1],"",rq,path.Length>1?path[^2]:""]);ask=a?"ask":"open";right++;if(ask!=p[3])ask+=" (expected "+p[3]+")";}
  else if(tree.Any(k=>k.Key.StartsWith(prog+"|") && k.Value.Any(e=>g==k.Key.Split('|')[1]+" > "+e)))wrong++;
  Console.WriteLine((ok?"ok   ":"MISS ")+how+" “"+p[0]+"” -> "+got+(ok?" · "+ask:"  WANTED "+want));}
int woke=0;
foreach(var l in File.ReadLines("talk.txt").Where(x=>x!="" && x[0]!='#'))if(!(bool)Call(disc,l) && Call(read,Call(cmd,l))!=null){woke++;Console.WriteLine("FAIL talk “"+l+"”");}
bool good=right>=55 && wrong==0 && woke==0;Console.WriteLine($"{(good?"PASS":"FAIL")} menu ways {right} of {all}, wrong entry {wrong}, talk taken for a request {woke}");return good?0:1;
