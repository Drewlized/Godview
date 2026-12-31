using System.Text.Json;
using DrewOrbit;

// dotnet run --project tests/known-steps                  the rules of the step format
// dotnet run --project tests/known-steps -- FILE...       checks steps in files: a JSON list of steps, or anything with "steps" in it
if(args.Length>0){
    int bad=0,jobs=0;
    void Look(JsonElement e,string where){
        if(e.ValueKind==JsonValueKind.Object)foreach(var p in e.EnumerateObject()){
            if(p.Name=="steps")Job(p.Value,where+(e.TryGetProperty("id",out var id)?" "+id:""));else Look(p.Value,where);
        }else if(e.ValueKind==JsonValueKind.Array)foreach(var x in e.EnumerateArray())Look(x,where);
    }
    void Job(JsonElement steps,string where){
        jobs++;
        if(steps.GetArrayLength()==0)return; // Only a start page.
        try{foreach(string p in KnownSteps.Problems(KnownSteps.Read(steps.GetRawText()))){bad++;Console.WriteLine($"{where}: {p}");}}
        catch(JsonException e){bad++;Console.WriteLine($"{where}: {e.Message}");}
    }
    foreach(string file in args)foreach(string text in file.EndsWith(".jsonl")?File.ReadLines(file).Where(l=>l.Trim().Length>0):[File.ReadAllText(file)]){
        using var doc=JsonDocument.Parse(text);
        if(doc.RootElement is {ValueKind:JsonValueKind.Array} list && list.EnumerateArray().FirstOrDefault() is {ValueKind:JsonValueKind.Object} first && first.TryGetProperty("do",out _))Job(list,file);
        else Look(doc.RootElement,Path.GetFileName(file));
    }
    Console.WriteLine($"{jobs} jobs, {bad} problems.");
    return bad==0?0:1;
}

int passed=0;
void Check(bool ok,string name){if(!ok)throw new Exception("FAIL "+name);passed++;Console.WriteLine("PASS "+name);}
string? Wrong(string json){try{return KnownSteps.Problems(KnownSteps.Read(json)) is {Count:>0} p?string.Join(" ",p):null;}catch(JsonException e){return e.Message;}}
const string press="""{"do":"press","name":["Insert"],"role":"TabItem","then":{"see":["PivotTable"]}}""";
foreach(var good in new[]{press,
    """{"do":"press","name":["Insert"],"role":"TabItem"},{"do":"press","name":["PivotTable","Pivot table"],"role":"Button","in":"Tables","then":{"see":["Create"]},"wait":9000}""",
    """{"do":"set","name":["Dark mode"],"role":"CheckBox","on":true}""","""{"do":"fill","name":["Search"],"role":"Edit","text":"{what}"},{"do":"key","key":"Enter","then":{"gone":["Start page"]}}""",
    """{"do":"key","key":"Ctrl+Shift+B","then":{"unsure":true}}""","""{"do":"key","key":"K","then":{"see":["Play"]}}""","""{"do":"key","key":"Alt+F1","then":{"title":["Chart"]}}""","""{"do":"key","key":"F5","then":{"title":["Slide Show"]}}""",
    """{"do":"press","name":["{person}"],"role":"ListItem","match":"starts","then":{"title":["{person}"]}}""","""{"do":"press","name":["Mute"],"role":"Button","unless":{"see":["Unmute"]},"then":{"see":["Unmute"]}}""",
    """{"do":"press","name":["Got it"],"role":"Button","maybe":true},"""+press,"""{"do":"yours","text":"Choose the file you want."},{"do":"wait","then":{"see":["Preview"]},"wait":30000}"""})
    Check(Wrong("["+good+"]") is null,"accepted: "+good+Wrong("["+good+"]"));
foreach(var (bad,why) in new[]{("","1 to"),(string.Join(',',Enumerable.Repeat(press,41)),"1 to"),
    ("""{"do":"press","name":["Insert"],"role":"TabItem"}""","nothing shows"),("""{"do":"press","name":["Insert"],"role":"TabItem","when":{"see":["x1"]}}""","when"),
    ("""{"do":"tap","name":["Insert"],"role":"TabItem"}""","JSON"),("""{"do":"press","role":"TabItem","then":{"see":["A"]}}""","needs the name"),("""{"do":"press","name":["A1"],"then":{"see":["B"]}}""","needs the role"),
    ("""{"do":"press","name":["A1"],"role":"Thing","then":{"see":["B"]}}""","not a role"),("""{"do":"press","name":["Mute"],"role":"Button","then":{"see":["mute"]}}""","own name"),
    ("""{"do":"press","name":["+"],"role":"Button","then":{"see":["B"]}}""","letter"),("""{"do":"press","name":["A1"],"role":"Button","then":{"see":["B"],"gone":["C"]}}""","one of"),("""{"do":"press","name":["A1"],"role":"Button","then":{}}""","one of"),
    ("""{"do":"key","key":"Ctrl+S","then":{"unsure":true}},"""+press,"only the last"),("""{"do":"key","key":"Alt+F4","then":{"unsure":true}}""","not allowed"),("""{"do":"key","key":"Ctrl+W","then":{"unsure":true}}""","not allowed"),
    ("""{"do":"key","key":"Win+R","then":{"unsure":true}}""","not allowed"),("""{"do":"key","key":"Ctrl+Alt+Delete","then":{"unsure":true}}""","not allowed"),("""{"do":"key","key":"Ctrl+Shift+N","then":{"unsure":true}}""","not allowed"),("""{"do":"key","key":"Delete","then":{"unsure":true}}""","not allowed"),
    ("""{"do":"set","name":["A1"],"role":"CheckBox"}""","“on”"),("""{"do":"fill","name":["A1"],"role":"Edit"}""","“text”"),("""{"do":"fill","name":["A1"],"role":"Edit","text":"x","then":{"see":["B"]}}""","read back"),
    ("""{"do":"press","name":["{what is}"],"role":"Button","then":{"see":["B"]}}""","slot"),("""{"do":"fill","name":["A1"],"role":"Edit","text":"a\nb"}""","line breaks"),
    ("""{"do":"press","name":["Anna"],"role":"ListItem","match":"starts","then":{"see":["B"]}}""","starts"),("""{"do":"press","name":["Allow"],"role":"Button","maybe":true},"""+press,"permission"),
    (press+""",{"do":"press","name":["Next"],"role":"Button","maybe":true,"then":{"see":["B"]}}""","last step"),("""{"do":"press","name":["Send"],"role":"Button","unless":{"see":["Sent"]},"then":{"see":["Sent"]}}""","skip a question"),
    ("""{"do":"press","name":["A1"],"role":"Button","wait":60000,"then":{"see":["B"]}}""","ms"),("""{"do":"wait"}""","needs “then”"),("""{"do":"press","name":["Next"],"role":"Button"},{"do":"press","name":["Tip"],"role":"Button","maybe":true},"""+press,"nothing shows")})
    Check(Wrong("["+bad+"]")?.Contains(why)==true,$"refused, {why}: "+(bad.Length>150?bad[..150]+"…":bad)+" "+Wrong("["+bad+"]"));
var steps=KnownSteps.Read("""[{"do":"press","name":["{person}"],"role":"ListItem","match":"starts","then":{"title":["{person}"]}},{"do":"fill","name":["Message"],"role":"Edit","text":"{words}"}]""");
Check(KnownSteps.Slots(steps).SequenceEqual(["person","words"]),"the slots are found");
Check(KnownSteps.Fill(steps,new Dictionary<string,string>{["person"]="Anna",["words"]="on my way"}) is {} done && done[0].Name![0]=="Anna" && done[0].Then!.Title![0]=="Anna" && done[1].Text=="on my way","and filled in everywhere");
foreach(var (person,words) in new[]{("Anna",""),("","x"),("{words}","x"),("Anna","a\nb"),("…","x"),(new string('a',201),"x")})
    Check(KnownSteps.Fill(steps,new Dictionary<string,string>{["person"]=person,["words"]=words})==null,$"a value that doesn't fit is refused: “{(person.Length>9?person[..9]:person)}”, “{words.Replace("\n","\\n")}”");
Check(KnownSteps.Fill(steps,new Dictionary<string,string>{["person"]="Anna"})==null,"a missing value is refused");
foreach(var (role,has,want) in new[]{("Button","Button",1),("Button","MenuItem",1),("MenuItem","SplitButton",1),("Button","SplitButton MenuItem",2),("Button","Button MenuItem",1),("Button","Button Button",2),("Button","CheckBox",0),("Button","TabItem",0),("CheckBox","Button",0),("Edit","Button",0)})
    Check(KnownSteps.Meant(role,has.Split(' '),k=>k).Length==want,$"a step for a {role} where the name belongs to {has}: {want switch{0=>"nothing",1=>"that one",_=>"unclear, so it stops"}}");
Console.WriteLine($"{passed} checks passed.");
return 0;
