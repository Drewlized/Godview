using DrewOrbit;
using System.Text.RegularExpressions;

/// <summary>Requests as people say them, requests that belong to nobody here, and files that try more than they may.</summary>
static class More
{
    static string[] Front(string app)=>app switch{""=>[],"youtube" or "gmail" or "docs" or "canva" or "photopea"=>[app,"chrome"],_=>[app]};

    public static void Run(Action<bool,string> check,Skill[] skills,string root)
    {
        int asked=0,right=0;
        foreach(string line in new[]{"requests.tsv","creative.tsv"}.SelectMany(f=>File.ReadLines(Path.Combine(root,"tests/skills",f))).Where(l=>l.Length>0 && l[0]!='#')){
            var c=line.Split('\t');
            var hit=SkillFinder.Find(c[1],Front(c[0]),skills);
            bool good=(hit?.Skill.Id??"none")==c[2];
            asked++;if(good)right++;
            check(hit==null || SkillFinder.Possible(c[1],skills),"the quick look keeps “"+c[1]+"”");
            check(good,$"[{c[0]}] “{c[1]}” gave {hit?.Skill.Id??"none"} {hit?.Mode}, wanted {c[2]}");
            // The same words with another app in front never reach this skill, unless they name the app or Windows.
            if(c[2]!="none" && !skills.First(s=>s.Id==c[2]).Anywhere && c[0]!="" && !Regex.IsMatch(c[1],"(?i)excel|word,|outlook|discord|explorer|zoom|gmail|obs"))
                check(SkillFinder.Find(c[1],["another-program"],skills) is null or {Skill.Anywhere:true},$"“{c[1]}” stays in its app");
        }
        Console.WriteLine($"requests as people say them: {right} of {asked}");

        // The app's other phrases: a skill never answers one that wants something else.
        string[] allowed=["next-tab","tab-","last-tab","new-tab","new-sheet","next-sheet","previous-sheet","page-back","back","back-10","update","search","find"];
        int others=0;
        foreach(string f in new[]{"phrases.tsv","guards.tsv","endings.tsv"})
        foreach(string line in File.ReadLines(Path.Combine(root,"tests/spoken-intent",f)).Where(l=>!l.StartsWith('#')))
        foreach(string text in line.Split('\t')[2].Split("||"))
        foreach(string app in SkillApps.All.Select(a=>a.Id).Append("")){
            others++;
            var hit=SkillFinder.Find(text.Trim(),Front(app),skills);
            check(hit==null || allowed.Any(a=>hit.Skill.Id[(hit.Skill.Id.IndexOf('.')+1)..].StartsWith(a)),$"[{app}] “{text.Trim()}” gave {hit?.Skill.Id} {hit?.Mode}");
        }
        Console.WriteLine($"other requests of the app: {others}");

        // The example in an explanation is one that works.
        foreach(var s in skills){
            string example=SkillReply.Example(s).Replace("…",s.Id=="excel.goto"?"B12":s.Id=="word.goto"?"7":"Anna Berg");
            check(SkillFinder.Find(example,Front(s.Apps[0]),skills) is {Mode:SkillMode.Do} hit && hit.Skill.Id==s.Id,s.Id+": its own example works: "+example);
            string text=SkillReply.Explain(s,s.AppName);
            check(text.Length<700 && !text.Contains("..") && !text.Contains('{'),s.Id+": its explanation reads well: "+text);
        }
        Files(check);
        Addresses(check);
        Places(check);
        Hostile(check,skills);
    }

    const string Start="""{"format":1,"apps":["excel"],"version":"x","language":"en-US","sources":{"a":{"url":"https://support.microsoft.com/x","read":"2026-12-30"}},"skills":[""";
    static string One(string more,string steps="""[{"do":"key","key":"F9","then":{"unsure":true}}]""",string say="""["calculate it all"]""")=>
        Start+$$"""{"id":"excel.test","do":"Test","say":{{say}},"steps":{{steps}},"how":"Press F9.","source":"a","checked":"page"{{more}}}]}""";
    static int Count(string json){var p=new List<string>();return SkillBook.Load(json,"test",p).Length;}

    static void Files(Action<bool,string> check)
    {
        check(Count(One(""))==1,"a plain skill loads");
        // Each of these asks for more than data may have.
        foreach(var (json,what) in new[]{
            (One(",\"allow\":true"),"a permission field"),(One(",\"command\":\"cmd /c del\""),"a command field"),(One(",\"skipQuestions\":true"),"a field to skip questions"),
            (One(",\"go\":\"https://evil.example/\""),"a foreign address"),(One(",\"go\":\"file:///c:/windows/system32/cmd.exe\""),"a file address"),(One(",\"go\":\"ms-settings:unknown-page\""),"an unknown settings page"),
            (One(",\"go\":\"steam://run/400\""),"a Steam link that starts a game"),(One(",\"go\":\"steam://uninstall/400\""),"a Steam link that removes a game"),(One(",\"go\":\"https://www.youtube.com@evil.example/\""),"a disguised address"),
            (One(",\"go\":\"https://www.youtube.com/results?search_query={x}\""),"a slot that no phrase gives"),(One(",\"anywhere\":true"),"an app skill for everywhere"),
            (One("","""[{"do":"run","text":"cmd"}]"""),"an unknown kind of step"),(One("","""[{"do":"press","name":["OK"],"role":"Button","x":10,"y":20,"then":{"unsure":true}}]"""),"a screen position"),
            (One("","""[{"do":"key","key":"Alt+F4","then":{"unsure":true}}]"""),"a key that closes the app"),(One("","""[{"do":"key","key":"Win+R","then":{"unsure":true}}]"""),"a Windows key"),
            (One("","""[{"do":"press","name":["Allow"],"role":"Button","maybe":true,"then":{"see":["x"]}},{"do":"key","key":"F9","then":{"unsure":true}}]"""),"an answer that may be skipped"),
            (One("","""[{"do":"key","key":"F9"}]"""),"a step that nothing checks"),(One("","[]"),"a skill that does nothing"),
            (One("",say:"""["go"]"""),"one common word"),(One("",say:"""["(a|b"]"""),"a broken phrase"),(One("",say:"""["do .* now"]"""),"a pattern in a phrase"),
            (One("").Replace("https://support","http://support"),"a source without https"),(One("").Replace("\"excel\"","\"bank\""),"an unknown app"),(One("").Replace("\"format\":1","\"format\":2"),"another format"),
            ("not json","no JSON"),("[]","a list"),("null","nothing")})check(Count(json)==0,"refused: "+what);
        // One wrong skill does not take the others with it.
        var problems=new List<string>();
        string two=One("").Replace("]}","]}".Insert(0,",{\"id\":\"excel.bad\",\"do\":\"Bad\",\"say\":[\"do bad things\"],\"steps\":[],\"how\":\"x\",\"source\":\"a\",\"checked\":\"page\"}"));
        check(SkillBook.Load(two,"test",problems).Length==1 && problems.Count>0,"a wrong skill is left out and named");
    }

    static void Addresses(Action<bool,string> check)
    {
        foreach(string words in new[]{"cats & dogs","a#b","../../account_delete","https://evil.example","x\" onload=","x%26list=WL","ünï côde","100% real","a/b?c=d"}){
            string a=SkillApps.Address("https://www.youtube.com/results?search_query={what}",new Dictionary<string,string>{["what"]=words});
            check(Uri.TryCreate(a,UriKind.Absolute,out var u) && u.Host=="www.youtube.com" && u.AbsolutePath=="/results" && u.Fragment=="" && !u.Query.Contains('&') && SkillApps.Allowed(a,_=>false),"address stays in place for “"+words+"”");
        }
        foreach(string secret in new[]{"my password is hunter2","4111 1111 1111 1111","code verification code 123","cvv 123"})check(SkillFinder.Private(secret),"private: "+secret);
        foreach(string plain in new[]{"blue whales","iphone 17","area 51","2026-12-30"})check(!SkillFinder.Private(plain),"not private: "+plain);
        foreach(string bad in new[]{"https://www.youtube.com/watch?v=x","https://www.youtube.com/results?search_query=a&b=c","https://mail.google.com/mail/u/0/#search/a#b","https://docs.google.com/document/d/abc/edit","http://www.youtube.com/","https://www.youtube.com.evil.example/","ms-settings:x","javascript:alert(1)","steam://open/console","steam://install/1","https://www.youtube.com/\n"})
            check(!SkillApps.Allowed(bad,_=>false),"not a start page: "+bad.Trim());
    }

    static void Places(Action<bool,string> check)
    {
        void Is(string process,string title,string address,string want)=>check(string.Join('+',SkillApps.InFront(process,title,address))==want,$"{process} {title} {address} is {want}, got {string.Join('+',SkillApps.InFront(process,title,address))}");
        Is("chrome","x","https://www.youtube.com/watch?v=1","youtube+chrome");
        Is("msedge","x","https://mail.google.com/mail/u/1/#inbox","gmail+edge");
        Is("chrome","x","https://docs.google.com/document/d/1/edit","docs+chrome");
        Is("chrome","x","https://docs.google.com/spreadsheets/d/1/edit","chrome");
        Is("chrome","YouTube","https://youtube.com.evil.example/","chrome");
        Is("chrome","YouTube","https://evil.example/www.youtube.com/","chrome");
        Is("chrome","YouTube","http://www.youtube.com/","chrome");
        Is("chrome","YouTube","https://www.youtube.com@evil.example/","chrome");
        Is("wordpad","YouTube - Gmail - Excel","","");
        Is("EXCEL","Book1 - Excel","","excel");
        Is("ApplicationFrameHost","Settings","","settings");
        Is("ApplicationFrameHost","Calculator","","calculator");
        Is("ApplicationFrameHost","Photo of a Calculator","","");
        Is("olk","Mail","","outlook");
    }

    static void Hostile(Action<bool,string> check,Skill[] skills)
    {
        string[] odd=["",".","a",new string('a',300),new string(' ',200),string.Join(' ',Enumerable.Repeat("go to the next",25)),"search for "+new string('x',280),"find\nemails from anna","🎵🎵🎵","(((","{what}","search for {what}","turn on "+string.Concat(Enumerable.Repeat("the ",60))];
        var clock=System.Diagnostics.Stopwatch.StartNew();
        foreach(string text in odd)foreach(var app in SkillApps.All){
            var hit=SkillFinder.Find(text,Front(app.Id),skills);
            check(hit==null || !hit.Values.Values.Any(v=>v.Contains('{') || v.Length>160),"odd text: "+text[..Math.Min(20,text.Length)]);
        }
        check(clock.ElapsedMilliseconds<4000,"odd texts take no time, took "+clock.ElapsedMilliseconds);
        // Taking the politeness off keeps every letter in its place.
        foreach(string text in new[]{"Search for Émile Zola’s “J’accuse”, please!","Find emails from ANNA-Lena O'Neil?"}){
            var w=SkillWords.Read(text);
            check(w.Original.Length==w.Plain.Length && text.Contains(w.Original),"letters stay in place: "+text);
        }
        check(SkillFinder.Find("Find emails from ANNA-Lena O’Neil?",Front("gmail"),skills)?.Values["who"]=="ANNA-Lena O’Neil","a name keeps its spelling");
    }
}
