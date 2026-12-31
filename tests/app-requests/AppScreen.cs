using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>The controls of the pretend program in front. A press changes them the way the screens file says.</summary>
internal static class AppScreen
{
    internal sealed class Control{internal string Kind="",Name="",Other="",Opens="";internal bool? On;}
    sealed record Screen(string Named,string Process,string Title,Control[] Controls);
    static readonly Dictionary<string,Func<Screen>> screens=[];
    static Screen now=new("","","",[]);
    internal static string Named=>now.Named;
    internal static string Address="";
    internal static void Load(){
        string? name=null;string[] head=[];var lines=new List<string>();
        void Keep(){if(name==null)return;string n=name;var h=head;var l=lines.ToArray();screens[n]=()=>new(h[1],h[2],string.Join(" | ",h[3..]),l.Select(Read).ToArray());}
        foreach(string line in File.ReadLines("../screens.txt")){
            if(line==""||line[0]=='#')continue;
            if(line[0]=='['){Keep();head=line.Trim('[',']').Split(" | ");name=head[0];lines.Clear();}else lines.Add(line);
        }
        Keep();
    }
    static Control Read(string line){
        var c=new Control();int at=line.IndexOf(':');c.Kind=line[..at];string rest=line[(at+1)..];
        if(!rest.Contains("<>") && rest.LastIndexOf('>') is >0 and var open){c.Opens=rest[(open+1)..];rest=rest[..open];}
        if(rest.EndsWith("=on")||rest.EndsWith("=off")){c.On=rest.EndsWith("=on");rest=rest[..rest.LastIndexOf('=')];}
        var names=rest.Split("<>");c.Name=names[0];c.Other=names.Length>1?names[1]:"";
        return c;
    }
    internal static World.Win Front(string app){
        now=screens[app]();Address="";
        var w=World.Now.All.FirstOrDefault(w=>w.Process==now.Process)??World.Now.Put(now.Named,now.Process);
        World.Now.Raise(w);return w;
    }
    static Control[] Real=>now.Controls.Where(c=>c.Kind is not ("key" or "path" or "Text")).ToArray();
    static void Press(Control c){
        SpokenProbe.Act("press:"+c.Name);
        if(c.On is bool on)c.On=!on;
        if(c.Other!="")(c.Name,c.Other)=(c.Other,c.Name);
        if(c.Opens!="")now=screens[c.Opens]();
    }
    internal static Desktop.NamedControl? Named1(NamedPress ask){
        bool browser=false;var all=Real;
        var hits=NamedPress.Find(ask,all.Select(c=>(c.Kind,c.Name)).ToArray(),browser);
        if(hits.Length==0)return null;
        var c=all[hits[0]];string goal="click "+Desktop.PlainName(c.Name);
        bool page=now.Process is "spotify" or "discord" or "steamwebhelper" or "ms-teams" or "slack" or "whatsapp.root" or "olk" or "epicgameslauncher",toggle=c.On!=null;
        bool plain=Desktop.OrdinaryClick(c.Kind,c.Name,goal,false,toggle)||c.Kind=="CheckBox" && !page && Desktop.PlainTick(c.Name,goal)||NamedPress.Reversible(c.Kind,c.Name,goal,toggle,now.Process,page);
        return new(c.Name,c.Kind,null!,c.On,hits.Length>1,plain);
    }
    internal static (string,bool?) After(Desktop.NamedControl was,bool? wanted){
        var c=now.Controls.FirstOrDefault(c=>c.Name==was.Label||c.Other==was.Label);
        return c==null?(was.Label,null):(c.Name,c.On);
    }
    // No menus are recorded, so nothing is chosen in one.
    internal static string? Menu(MenuRequest ask)=>null;
    internal static string Operate(string goal,string? intended){
        string said=intended??Desktop.DirectLabel(goal);
        if(said!="" && Real.Where(c=>Desktop.CalledExactly(said,c.Name)).ToArray() is {Length:1} one){
            // "Click disconnect" gets the question that every press of that name gets.
            if(intended==null && !Desktop.OrdinaryClick(one[0].Kind,one[0].Name,goal,false,one[0].On!=null))SpokenProbe.Act("ask:Press “"+one[0].Name+"”?");
            string name=one[0].Name;Press(one[0]);return "Clicked “"+name+"”.";
        }
        // What people call a common button is known without the model.
        var table=typeof(World).Assembly.GetType("DrewOrbit.SaidControl")?.GetMethod("Find",BindingFlags.Static|BindingFlags.NonPublic);
        if(table!=null){
            object?[] args=[goal,Real.Select((c,i)=>new PickControl.Thing(i,c.Name,c.Kind,"")).ToArray(),false];
            if(table.Invoke(null,args) is PickControl.Thing thing){
                var c=Real[thing.Id];
                if(!(bool)args[2]! || !Desktop.OrdinaryClick(c.Kind,c.Name,"click "+c.Name,false,c.On!=null))SpokenProbe.Act("ask:Press “"+c.Name+"”?");
                Press(c);return "Clicked “"+thing.Name+"”.";
            }
        }
        return SpokenProbe.Model("operate:"+goal,"Planned.");
    }
    internal static T Opened<T>(string page,T back){if(now.Controls.FirstOrDefault(c=>c.Kind=="path" && c.Name==page) is {} to)now=screens[to.Opens]();return back;}
    static bool Seen(string[]? names)=>names?.Any(n=>now.Controls.Any(c=>c.Kind!="key" && Desktop.Words(c.Name).Contains(Desktop.Words(n))))==true;
    static readonly MethodInfo? own=typeof(Desktop.FastDesk).GetMethod("KeyIsOwn",BindingFlags.Static|BindingFlags.NonPublic);
    static bool Free(string key,bool clear)=>clear && own!=null && (bool)own.Invoke(null,[now.Process,key])! ||
        Desktop.FastDesk.OpensOnly(now.Process,key)||Desktop.FastDesk.PlaysOnly(now.Process,key)||Regex.IsMatch(key,@"^(?:Esc|Alt|F(?:1|5|6|11)|Ctrl\+(?:F|L|T|K|B|I|U|[0-9]|Plus|Minus|Tab)|Alt\+(?:Up|Down))$");
    /// <summary>The steps of a skill on these controls. The same reasons to stop as the real loop, in short.</summary>
    internal static async Task<KnownResult> Steps(Popup popup,string goal,nint window,KnownStep[] steps,Func<nint,bool>? here,bool clear,CancellationToken token){
        await Task.Yield();
        KnownResult Stop(FastWhy why,int done,string text)=>new(why,done,false,false,[],text);
        if(here!=null && !here(window))return Stop(FastWhy.WindowChanged,0,"Not that page.");
        bool sure=true;
        for(int i=0;i<steps.Length;i++){
            var s=steps[i];token.ThrowIfCancellationRequested();
            if(s.Unless!=null && Seen(s.Unless.See))continue;
            if(s.Do==KnownDo.Yours)return Stop(FastWhy.Person,i,s.Text);
            if(s.Do==KnownDo.Key){
                if(!Free(s.Key,clear))SpokenProbe.Act("ask:Press "+s.Key+"?");
                SpokenProbe.Act("key:"+s.Key);
                if(now.Controls.FirstOrDefault(c=>c.Kind=="key" && c.Name==s.Key) is {} opens)now=screens[opens.Opens]();
            }else if(s.Do!=KnownDo.Wait){
                var hits=Real.Where(c=>(KnownSteps.Kinds(s.Role).Contains(c.Kind)) && s.Name!.Any(n=>Desktop.Words(n)==Desktop.Words(c.Name)||Desktop.CalledExactly(n,c.Name))).ToArray();
                if(hits.Length==0){if(s.Maybe)continue;return Stop(FastWhy.NotFound,i,"I couldn’t find “"+s.Name![0]+"” in this window.");}
                if(hits.Length>1)return Stop(FastWhy.Ambiguous,i,"More than one.");
                var c=hits[0];
                if(s.Do==KnownDo.Fill){SpokenProbe.Act("fill:"+s.Text);continue;}
                if(s.Do==KnownDo.Set){if(c.On==s.On)continue;if(c.On==null)return Stop(FastWhy.Refused,i,"No state.");}
                if(!clear && (Desktop.LastingEffect(c.Name)||Desktop.UnclearCommand(c.Kind,c.Name)))return Stop(FastWhy.Person,i,"“"+c.Name+"” is yours to do.");
                if(!clear && s.Do==KnownDo.Press && !Desktop.OrdinaryClick(c.Kind,c.Name,"click "+c.Name) && !ShowsOnly.Named(now.Process,c.Kind,c.Name,now.Title))SpokenProbe.Act("ask:Press “"+c.Name+"”?");
                Press(c);
            }
            if(s.Then?.Unsure==true)sure=false;
            if(s.Then?.See is {} see && !Seen(see) && screens.Count>0 && i<steps.Length-1)return Stop(FastWhy.NotConfirmed,i,"I used it, but didn’t see the result I expected.");
        }
        return new(FastWhy.None,steps.Length,false,sure,[],sure?"Done.":"I did every step, but I couldn’t check the result.");
    }
}
public partial class Popup
{
    async Task Flow(){
        using var log=new StreamWriter("verification.txt"){AutoFlush=true};
        try{
            AppScreen.Load();
            foreach(string line in File.ReadLines("../requests.txt")){
                if(line==""||line[0]=='#')continue;
                var p=line.Split(" | ");string app=p[0].Trim(),said=p[1],want=p.Length>2?p[2]:"";
                using var mic=Begin();
                World.Now.All.Clear();previous=AppScreen.Front(app).H;
                var (got,reply)=await Say(said,30,mic,false);
                bool model=SpokenProbe.Models.Count>0;
                if(windowsOpen.Each is {} each){
                    string question=each.Question;
                    var (then,after)=await Say("yes",3,mic,false);
                    got=(got==""?"":got+"+")+"ask:"+question+(then==""?"":"+"+then);reply+=" / "+after;model|=SpokenProbe.Models.Count>0;
                }
                if(mode==4){got+=(got==""?"":"+")+"ask:"+Answer.Text;DropReview();await Idle(mic);}
                live=null;mic.Cancel();
                bool asked=got.Contains("ask:");
                string did=string.Join("+",got.Split('+').Select(x=>x)).Trim('+');
                string plain=Regex.Replace(did,@"(?:^|\+)ask:(?:(?!\+(?:press|key|fill|web|path|app|volume|media|search|steam|program|system|ask):).)*","").Trim('+');
                bool Fits(string w){bool q=w.EndsWith('?');string t=w.TrimEnd('?').Trim();return (t=="-"?plain=="":plain.Equals(t,StringComparison.OrdinalIgnoreCase)) && (!q||asked);}
                bool ok=want!="" && !(model && plain=="") && Regex.Split(want," / (?=(?:press|key|fill|web|path|app|volume|media|program|system|ask):|-)").Any(Fits);
                string how=ok?asked?"ASKED":"RIGHT":plain!=""?"WRONG":model?"MODEL":"NOT DONE";
                log.WriteLine($"{how}\t{app}\t{said}\twant {want}\tgot {got}{(model?" {"+string.Join("+",SpokenProbe.Models)+"}":"")}\t«{reply.ReplaceLineEndings(" ")}»");
            }
            log.WriteLine("END OF FLOW");
        }catch(Exception e){log.WriteLine("BROKEN "+e.ToString().ReplaceLineEndings(" "));Environment.ExitCode=1;}
    }
}
