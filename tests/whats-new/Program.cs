using System.Text.Json;
using DrewOrbit;
int passed=0,failed=0;
void Is(bool ok,string what){if(ok)passed++;else{failed++;Console.WriteLine("FAILED: "+what);}}

// The file itself. Whoever adds an update finds a mistake here.
var all=WhatsNew.All();
Is(all.Count>0,"the list is read");
using(var doc=JsonDocument.Parse(new StreamReader(typeof(WhatsNew).Assembly.GetManifestResourceStream("whats-new.json")!).ReadToEnd())){
    var ids=doc.RootElement.EnumerateArray().Select(u=>u.GetProperty("update").GetString()).ToArray();
    Is(ids.Distinct().Count()==ids.Length && ids.All(i=>!string.IsNullOrWhiteSpace(i)),"every update has its own name");
    Is(doc.RootElement.EnumerateArray().Sum(u=>u.GetProperty("things").GetArrayLength())==all.Count,"nothing is left out");
    foreach(var u in doc.RootElement.EnumerateArray())foreach(var t in u.GetProperty("things").EnumerateArray()){
        string say=t.GetProperty("say").GetString()!;
        Is(WhatsNew.Scenes.Contains(t.GetProperty("scene").GetString()),"known preview: "+say);
        Is(t.EnumerateObject().All(p=>p.Name is "say" or "does" or "scene" or "shows" or "best" or "ability"),"known fields: "+say);
    }
}
foreach(var t in all){
    Is(t.Say.Length<=44,"short enough to say and to show: "+t.Say);
    Is(t.Does.Length<=80 && t.Does.EndsWith('.'),"one plain sentence: "+t.Say);
    Is(!char.IsDigit(t.Say[0]) && !t.Say.EndsWith('.') && !t.Say.Contains('“'),"a phrase, without a number or quotes: "+t.Say);
    Is(t.Shows.Length<=44,"fits the preview: "+t.Say);
}
foreach(var u in all.GroupBy(t=>t.Update))Is(u.Count(t=>t.Best) is 2 or 3 || u.Count()<2,"two or three marked in update "+u.Key);
Is(all.Select(t=>t.Say).Distinct(StringComparer.OrdinalIgnoreCase).Count()==all.Count,"nothing twice");

// Which ones.
var some=WhatsNew.Read("""
[{"update":"c","things":[{"say":"C one","does":"C.","scene":"grow"},{"say":"C two","does":"C.","scene":"odd","best":true}]},
 {"update":"b","things":[{"say":"B one","does":"B.","best":true},{"say":"B off","does":"B.","best":true,"ability":"Edit text by talking"},{"say":"","does":"empty"}]},
 {"update":"a","things":[{"say":"A one","does":"A.","scene":"file","best":true}]}]
""");
string Say(IEnumerable<NewThing> t)=>string.Join("|",t.Select(x=>x.Say));
Is(some.Length==5 && some[1].Scene=="answer" && some[0].Update=="c","read, and an unknown preview becomes words");
Is(WhatsNew.Newest(some)=="c" && WhatsNew.Newest([])=="","the newest update");
Is(Say(WhatsNew.Since(some,"c"))=="","told already");
Is(Say(WhatsNew.Since(some,"b"))=="C one|C two","one update");
Is(Say(WhatsNew.Since(some,"a"))=="C one|C two|B one","two updates at once, without what is switched off");
WhatsNew.AbilityOn=n=>n=="Edit text by talking";
Is(Say(WhatsNew.Since(some,"a"))=="C one|C two|B one|B off","switched on");
WhatsNew.AbilityOn=null;
Is(Say(WhatsNew.Since(some,null))=="C one|C two" && Say(WhatsNew.Since(some,"gone"))=="C one|C two" && Say(WhatsNew.Since(some,""))=="C one|C two","no known earlier update: only the newest");
Is(WhatsNew.Since([],null).Length==0,"an empty list");
Is(Say(WhatsNew.Tries(some))=="C two|B one|B off","the marked ones, the newest first, at most three");
Is(Say(WhatsNew.Tries(some[..1]))=="C one" && Say(WhatsNew.Tries(some[..2]))=="C two|C one","filled up when too few are marked");
Is(Say(WhatsNew.Latest(some))=="C one|C two","asked for");
Is(WhatsNew.Line(1)=="1 new thing you can say" && WhatsNew.Line(3)=="3 new things you can say","the line");

foreach(string q in new[]{"what's new","What’s new?","what is new","Godview, what's new?","hey godview what's new","what's new in Godview","what's new in this version","what is new in the latest update","show me what's new","tell me what's new please","what can I say now?","what new things can I say now","show me the new things","what are the new things I can say","new things to try"})
    Is(WhatsNew.Asks(q),"asks: "+q);
foreach(string q in new[]{"what's new on this page","what's new on YouTube","what's new in Paris","what's new with my order","open what's new","new tab","show me the news","what's the news","what can I say here","what can I say now to calm her down","what new things did they release","show new videos","type what's new","what's new and open Chrome",""})
    Is(!WhatsNew.Asks(q),"asks for something else: "+q);

// The moment.
var m=new NewsMoment();long now=1000;
bool Run(bool calm,int ms){bool on=false;for(int i=0;i<ms;i+=250){now+=250;on=m.Look(calm,now);}return on;}
Is(!Run(true,7750),"waits for a quiet moment");
Is(Run(true,750) && m.Showing && !m.Seen,"then it shows");
Is(Run(true,3000) && !m.Seen,"not read yet");
Is(!Run(false,250) && !m.Showing,"goes at once when somebody talks");
Is(!Run(true,6000) && Run(true,2500),"comes back after another quiet moment");
Is(Run(true,4000) && m.Seen && !m.Over,"read");
Is(!Run(true,30000) && m.Over,"goes by itself");
Is(!Run(true,60000),"and stays away");
m=new();now=0;for(int i=0;i<200;i++){now+=250;m.Look(i%20!=19,now);}
Is(!m.Seen && !m.Showing,"never in a room where something happens all the time");
m=new();now=0;Run(true,9000);now+=3600000;m.Look(true,now);Is(!m.Over,"a sleeping PC doesn't count as time to read");
Console.WriteLine($"{passed} passed, {failed} failed");return failed==0?0:1;
