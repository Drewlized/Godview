using System.Reflection;

namespace DrewOrbit.EarlyOpenTests;

// Runs the cases through the rules in the compiled app. Give the app's folder in GODVIEW_APP.
// Every update counts as settled, which is stricter than the app: it waits 650 ms first.
// Opening, voices and pauses are the live handler's job and are tested by the feature trial.
sealed class Adapter:IEarlyOpen{
    static readonly Assembly App=Assembly.LoadFrom(Path.Combine(Path.GetFullPath(Environment.GetEnvironmentVariable("GODVIEW_APP")!),"DrewOrbit.dll"));
    static readonly BindingFlags Any=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
    static readonly Type Rules=App.GetType("DrewOrbit.EarlyLaunch",true)!;
    static readonly MethodInfo Find=Rules.GetMethod("App",Any)!,Keeps=Rules.GetMethod("Kept",Any)!,Plain=Rules.GetMethod("Letters",Any)!;
    static readonly MethodInfo Repair=App.GetType("DrewOrbit.SpokenRepair",true)!.GetMethod("Resolve",Any)!;
    static string Letters(string s)=>(string)Plain.Invoke(null,[s])!;
    Scene scene=null!;IDesktop desktop=null!;(string App,string Said)? early;
    public void Start(Scene s,IDesktop d){scene=s;desktop=d;}
    IEnumerable<string> Names(string app)=>app=="Google Chrome"?[app,"chrome"]:[app];
    string? Exact(string name)=>scene.Installed.FirstOrDefault(a=>Names(a).Any(n=>Letters(n)==Letters(name)));
    bool Longer(string name)=>scene.Installed.Any(a=>Names(a).Any(n=>Letters(n).Length>Letters(name).Length && Letters(n).StartsWith(Letters(name))) && !Names(a).Any(n=>Letters(n)==Letters(name)));
    public void Hear(Heard h){
        if(h.Event=="part"){
            if(early!=null || h.Voice!="me" || scene.State!="ready")return;
            if(Find.Invoke(null,[h.Words,true,(Func<string,string?>)Exact,(Func<string,bool>)Longer]) is ValueTuple<string,string> found){early=found;desktop.Open(found.Item1);}
            return;
        }
        if(h.Event!="final"){if(h.Event=="lost")early=null;return;}
        var arguments=Repair.GetParameters().Select((p,i)=>i==0?h.Words:p.HasDefaultValue?p.DefaultValue:p.ParameterType==typeof(string)?"":(object?)false).ToArray();
        object turn=Repair.Invoke(null,arguments)!;
        string kind=turn.GetType().GetProperty("Kind")!.GetValue(turn)!.ToString()!,text=(string)turn.GetType().GetProperty("Text")!.GetValue(turn)!;
        bool kept=early is {} e && kind is not ("Withdrawn" or "Unclear") && (bool)Keeps.Invoke(null,[text,e.App,e.Said])!;
        desktop.Continue(h.Words,kept?early!.Value.App:null);early=null;
    }
}
