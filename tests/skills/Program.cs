using System.Diagnostics;
using System.Text.RegularExpressions;
using DrewOrbit;

int failed=0,checks=0;
void Check(bool good,string what){checks++;if(!good && ++failed<=60)Console.WriteLine("FAIL "+what);}
var clock=Stopwatch.StartNew();
string root=args.FirstOrDefault(a=>!a.StartsWith("--"))??".";

// 1. Every file loads, and every skill passes the check of its structure.
var skills=SkillBook.All;
foreach(string p in SkillBook.Left)Check(false,p);
Check(skills.Length>=300,"at least 300 skills, found "+skills.Length);
Check(skills.Select(s=>s.Id).Distinct().Count()==skills.Length,"ids are unique across files");
foreach(var app in SkillApps.All)Check(skills.Count(s=>s.Apps.Contains(app.Id))>=5,app.Name+" has at least five skills");

// 2. Rules for what a skill may do that go further than the step format.
var toggles=new Regex(@"^(?:Ctrl\+Shift\+M|Ctrl\+Shift\+O|Ctrl\+Shift\+D|Alt\+A|Alt\+V|Ctrl\+Space)$");
foreach(var s in skills){
    // A shortcut switches both ways. "Mute me" would switch a muted microphone on.
    if(s.Apps[0] is "zoom" or "teams" or "discord")Check(!s.Steps.Any(x=>x.Do==KnownDo.Key && toggles.IsMatch(x.Key)),s.Id+": microphone and camera go by name, never by a shortcut");
    bool answers=s.Steps.Any(x=>(x.Name??[]).Any(FastScope.Answer)) || s.Steps.Any(x=>(x.Name??[]).Any(n=>Regex.IsMatch(n,@"^(?:Go Live|Start Streaming|Leave\b.*|Reject.*)$")));
    if(answers)Check(s.Asks!="",s.Id+": says why a question comes");
    Check(!s.Steps.Any(x=>(x.Name??[]).Any(n=>Regex.IsMatch(n,@"(?i)^(?:delete|send|buy|pay|post|publish|sign out|log out|uninstall|reset|format (?:disk|drive)|empty)\b"))),s.Id+": never presses delete, send, buy or sign out");
    Check(!s.Steps.Any(x=>x.Do==KnownDo.Fill && (x.Name??[]).Any(n=>Regex.IsMatch(n,@"(?i)pass|pin|code|card|key"))),s.Id+": never fills a secret");
    Check(!Regex.IsMatch(s.How+s.Do+s.Wrong,@"—|–|→"),s.Id+": plain sentences");
    Check(s.How.EndsWith('.') && (s.Wrong=="" || s.Wrong.EndsWith('.')) && (s.Asks=="" || s.Asks.EndsWith('.')),s.Id+": sentences end with a full stop");
    Check(!s.Do.EndsWith('.'),s.Id+": “do” is a title");
}

// 3. Every way to ask finds its own skill: with the app in front, and with its name from anywhere.
var fills=new Dictionary<string,string>{["who"]="Anna Berg",["what"]="blue whales",["cell"]="B12",["page"]="7"};
int ways=0,named=0;
var missed=new Dictionary<string,int>();
foreach(var s in skills)foreach(string say in s.Say){
    foreach(string text in Examples(say,120)){
        ways++;
        string words=Regex.Replace(text,@"\{(\w+)\}",m=>fills[m.Groups[1].Value]);
        foreach(string app in s.Apps){
            var hit=SkillFinder.Find(words,Front(app));
            if(!(hit?.Skill.Id==s.Id && hit.Mode==SkillMode.Do)){
                string key=$"{s.Id} <- “{words}” gave {hit?.Skill.Id??"nothing"} {hit?.Mode}";
                if(missed.TryAdd(s.Id+(hit?.Skill.Id),1))Check(false,key);else{checks++;failed++;}
            }else checks++;
        }
    }
    // Fewer examples for the longer forms. They go through the same code.
    foreach(string text in Examples(say,6)){
        string words=Regex.Replace(text,@"\{(\w+)\}",m=>fills[m.Groups[1].Value]);
        string app=s.Apps[0],name=SkillApps.Find(app)!.Name;
        foreach(var (said,mode) in new[]{($"In {name}, {words}",SkillMode.Do),($"{Capital(words)} in {name}, please.",SkillMode.Do),($"Can you {words} in {name}?",SkillMode.Do)}){
            named++;
            if(Regex.IsMatch(words,@"(?i)\b(?:in|on|for|from|of) (?:youtube|gmail|outlook|discord|windows|spotify|steam|teams|my inbox)\b"))continue;
            var hit=SkillFinder.Find(said,[]);
            Check(hit?.Skill.Id==s.Id && hit.Mode==mode,$"{s.Id} <- “{said}” gave {hit?.Skill.Id??"nothing"} {hit?.Mode}");
        }
        if(Regex.IsMatch(words,@"^(?:how|what|which|who|where|why|i |i'm|it |my |the |is |oops|always|any|links|everything|nobody|people|windows|people|no one|there|sound|do i|do what)",RegexOptions.IgnoreCase))continue;
        foreach(string said in new[]{$"How do I {words} in {name}?",$"What’s the shortcut to {words} in {name}?"}){
            named++;
            var hit=SkillFinder.Find(said,[]);
            Check(hit?.Skill.Id==s.Id && hit.Mode==SkillMode.Explain,$"{s.Id} <- “{said}” gave {hit?.Skill.Id??"nothing"} {hit?.Mode}");
        }
    }
}
Console.WriteLine($"ways to ask {ways}, longer forms {named}, {clock.ElapsedMilliseconds} ms");

// Without ORBIT_SKILLS=1 only a clear request for a skill that ran in the real program is used.
foreach(var s in skills)foreach(var mode in Enum.GetValues<SkillMode>())
    Check(SkillBook.Everything || SkillBook.Ready(s,mode)==(s.Tested!="none" && mode!=SkillMode.Maybe),$"{s.Id} {mode} is used only when it is proven and clear");
Console.WriteLine($"proven {skills.Count(s=>s.Tested!="none")} of {skills.Length}");

string[] Front(string app)=>app switch{"youtube" or "gmail" or "docs"=>[app,"chrome"],"settings"=>["settings"],_=>[app]};
string Capital(string s)=>char.ToUpperInvariant(s[0])+s[1..];
// The quick look at the words may only leave out phrases that can't fit. It is compared with every phrase itself.
{
    var fresh=skills.SelectMany(s=>s.Say).Distinct().Select(SkillPhrase.Read).ToArray();
    var all=typeof(SkillPhrase).GetField("whole",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!;
    string[] said=[..File.ReadLines(Path.Combine(root,"tests/skills/requests.tsv")).Where(l=>l.Length>0 && l[0]!='#').Select(l=>l.Split('\t')[1]).Where((_,i)=>i%3==0),..fresh.Where((_,i)=>i%5==0).SelectMany(p=>p.Texts(2)).Select(t=>t.Replace("{","").Replace("}","")),"don't","rock 'n' roll"];
    var took=System.Diagnostics.Stopwatch.StartNew();
    int kept=0;foreach(string t in said.Take(200)){var w=SkillWords.Read(t);kept+=fresh.Count(p=>p.CanFit(w));}
    Console.WriteLine($"quick look: {fresh.Length} phrases, {kept/200.0:F1} left for each request, {took.Elapsed.TotalMilliseconds/200:F2} ms");
    Check(kept/200.0<fresh.Length/20.0,"the quick look leaves few phrases");
    int wrong=0;
    foreach(string t in said){var w=SkillWords.Read(t);foreach(var p in fresh)if(((Lazy<Regex>)all.GetValue(p)!).Value.IsMatch(" "+w.Plain) && !p.CanFit(w))if(wrong++<5)Console.WriteLine($"FAIL “{t}” fits “{p.Text}” and was left out");}
    Check(wrong==0,$"{said.Length} requests and {fresh.Length} phrases: nothing that fits is left out");
}
if(args.Contains("--ways"))return Done();
More.Run(Check,skills,root);
return Done();

int Done(){
    Console.WriteLine($"{skills.Length} skills, {checks:N0} checks, {failed} failed, {clock.Elapsed.TotalSeconds:F1} s");
    Console.WriteLine(failed==0?"PASS skills":"FAIL skills");
    return failed==0?0:1;
}

// Texts that a phrase allows. All of them when there are few, and otherwise an even spread that uses every word.
static IEnumerable<string> Examples(string say,int most)
{
    var tree=SkillPhrase.Read(say);
    var all=tree.Texts(most);
    return all.Distinct();
}
