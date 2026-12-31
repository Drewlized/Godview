using System.Text.RegularExpressions;
using DrewOrbit;

// dotnet run --project tests/skill-pick -- .                  all checks, with a stand-in for the model
// dotnet run --project tests/skill-pick -- --model URL FILE   a set of requests with a real llama-server
if(args is ["--model",var url,var file])return await RealModel.Run(url,file);
string root=args.FirstOrDefault()??".";
int failed=0,checks=0;
void Check(bool good,string what){checks++;if(!good){failed++;Console.WriteLine("FAIL "+what);}}

string[] excel=["excel"];
const string request="the titles vanish as I go down";
var list=SkillPick.List("excel");
int At(string id)=>Array.FindIndex(list,s=>s.Id==id)+1;
string top=At("excel.freeze-top-row").ToString();
int calls=0,looks=0;
var seen=new List<(string Instructions,string Prompt,string Grammar)>();
Func<string,string,string,CancellationToken,Task<string>> Says(params string[] answers)
{
    calls=looks=0;seen.Clear();
    return (i,p,g,_)=>{seen.Add((i,p,g));return Task.FromResult(answers[calls++]);};
}
Func<Task<bool>> Still(bool same=true)=>()=>{looks++;return Task.FromResult(same);};
Task<SkillPicked> Pick(Func<string,string,string,CancellationToken,Task<string>>? ask,string text=request,int ms=5000,CancellationToken token=default,bool same=true)=>SkillPick.Pick(text,excel,ask,Still(same),token,ms);

// 1. The right pick leads to a question and nothing more.
var r=await Pick(Says(top,"yes"));
Check(r is {Asks:true,Skill.Id:"excel.freeze-top-row",App:"excel"} && calls==2 && looks==1,"a pick that is confirmed is asked about");
Check(SkillReply.Offer(r.Skill!,"Excel")=="Keep the top row in view in Excel?","the question is short");
Check(seen[0].Prompt==request && !seen[0].Instructions.Contains(request) && !seen[0].Grammar.Contains(request),"the person's words are only in the changing part");
Check(seen[0].Instructions.StartsWith(SkillPick.Instructions) && seen[1].Instructions==SkillPick.CheckInstructions,"the constant part comes first");
string first=seen[0].Instructions;
r=await Pick(Says("0"),"something else entirely");
Check(seen[0].Instructions==first,"the constant part is the same for every request in an app");

// 2. No pick, and a pick that the second reading refuses.
Check(r is {Asks:false,Skill:null,No:PickNo.NothingFits} && calls==1 && looks==0,"none of them asks nothing");
r=await Pick(Says(top,"no"));
Check(r is {Asks:false,Skill.Id:"excel.freeze-top-row",No:PickNo.Unsure},"an unsure pick is only a hint");

// 3. Odd answers. None throws and none leads to a question.
foreach(string? odd in new[]{"","  ","none","-1","+1","01","1.0","1 2","1,2","[1]","\"1\"","1\n2","١","１","999","1000","99999999999999999999",(list.Length+1).ToString(),"yes","{\"n\":1}",new string('1',5000),null}){
    r=await Pick(Says(odd!,"yes"));
    Check(r is {Asks:false,Skill:null,No:PickNo.BadAnswer} && calls==1,"“"+(odd?.Length>30?"long":odd)+"” is not a pick");
}
foreach(string? odd in new[]{"","Yes","YES!","yes, do it","maybe","1",null})
    Check(await Pick(Says(top,odd!)) is {Asks:false,No:PickNo.BadAnswer},"“"+odd+"” is not a confirmation");
Check(SkillPick.Read(" 12\n",20)==12 && SkillPick.Read("0",20)==0 && SkillPick.Read(list.Length.ToString(),list.Length)==list.Length,"numbers on the list are read");

// 4. A slow, missing or broken model.
r=await Pick(async (_,_,_,ct)=>{await Task.Delay(Timeout.Infinite,ct);return top;},ms:60);
Check(r is {Asks:false,Skill:null,No:PickNo.TooSlow},"a slow model is not waited for");
var late=new TaskCompletionSource<string>();
var waiting=Pick((_,_,_,_)=>late.Task,ms:60);
r=await waiting;late.SetResult(top);
Check(r is {Asks:false,Skill:null,No:PickNo.TooSlow} && looks==0,"an answer that comes late changes nothing, also from an engine that can't be stopped");
int turn=0;
r=await Pick(async (_,_,_,ct)=>{if(turn++==0)return top;await Task.Delay(Timeout.Infinite,ct);return "yes";},ms:60);
Check(r is {Asks:false,Skill.Id:"excel.freeze-top-row",No:PickNo.TooSlow},"without the second reading there is no question");
Check(await Pick(null) is {Asks:false,No:PickNo.NoModel},"no model, no question");
Check(await Pick((_,_,_,_)=>throw new IOException("gone")) is {Asks:false,No:PickNo.Failed},"an engine that stops is no error");
Check(await Pick((_,_,_,_)=>Task.FromException<string>(new InvalidOperationException())) is {Asks:false,No:PickNo.Failed},"a failed answer is no error");
Check(await Pick((_,_,_,_)=>Task.FromException<string>(new OperationCanceledException("Provider changed."))) is {Asks:false},"a changed model is no error");

// 5. The person said something else, or another window came to the front.
foreach(int when in new[]{0,1}){
    using var stop=new CancellationTokenSource();int n=0;bool ended=false;looks=0;
    try{await Pick((_,_,_,_)=>{if(n++==when)stop.Cancel();return Task.FromResult(n==1?top:"yes");},token:stop.Token);}
    catch(OperationCanceledException){ended=true;}
    Check(ended && looks==0,"cancelled during reading "+(when+1)+": the turn ends");
}
r=await Pick(Says(top,"yes"),same:false);
Check(r is {Asks:false,Skill:null,No:PickNo.Moved},"another window in front: no question and no hint about the old app");

// 6. Skills that need words from the person are never asked about.
int slots=0;
foreach(var app in SkillApps.All){
    // An app that waits for its first run has no list yet. Then what is written for it has to fit.
    var book=app.Waits?SkillBook.Written:SkillBook.All;
    var all=SkillPick.List(app.Id,book);
    Check(all.Length is >0 and <=120,app.Id+" fits in one list");
    Check(all.Length==book.Count(s=>s.Apps.Contains(app.Id)),app.Id+": no skill is cut off");
    for(int i=0;i<all.Length;i++){
        var got=await SkillPick.Pick(request,[app.Id],Says((i+1).ToString(),"yes"),Still(),default,skills:book);
        bool needs=all[i].Say.Any(s=>s.Contains('{')) || all[i].Go.Contains('{') || all[i].Steps.Any(s=>s.ToString().Contains("{what}")||s.ToString().Contains("{who}"));
        if(needs){slots++;Check(got is {Asks:false,No:PickNo.NeedsWords} && got.Skill==all[i] && calls==1,all[i].Id+" needs words, so it is only a hint");}
        else Check(got.Asks && got.Skill==all[i],all[i].Id+" is the one with number "+(i+1));
    }
    string tasks=SkillPick.Tasks(app.Id,all);
    Check(tasks.Length<9000 && !tasks.Contains('{') && tasks.Split('\n').Count(l=>Regex.IsMatch(l,@"^\d+\. "))==all.Length+1,$"{app.Id}: one line for each task, {tasks.Length} characters");
}
Check(slots>5,"there are skills with slots, "+slots);

// 7. Requests that never cost a question to the model.
foreach(string text in new[]{"","hm","undo","how do I freeze the top row","what's the shortcut to freeze panes","is this column sorted","write a letter to the landlord","tell sam I'm on my way","play some jazz",
    "make it bold and then send it","my password is hunter2 put it in","put \"freeze\" in here",new string('a',150)+" "+new string('b',150)}){
    r=await Pick(Says(top,"yes"),text);
    Check(r is {Asks:false,No:PickNo.NotForThis} && calls==0,"“"+(text.Length>60?"long":text)+"” asks no model");
}
Check(SkillPick.Possible("what was I watching yesterday") && SkillPick.Possible("text is too small") && SkillPick.Possible("don't bother me with pings"),"wishes in other words do");
await Pick(Says("0"),"make\nit\u0000 \u2028 bigger");
Check(seen[0].Prompt=="make it bigger","line breaks don't reach the model");
Check(SkillPick.Grammar(3)=="root ::= \"0\" | \"1\" | \"2\" | \"3\"\n","the grammar has only the numbers");
{
    bool old=false;try{await SkillPick.Pick(request,["excel"],(_,_,_,_)=>throw new LateRequestException(RequestMoment.Slept),Still(),default);}catch(LateRequestException){old=true;}
    Check(old,"a pick for a request from before the PC slept ends the request");
}
Check((await SkillPick.Pick(request,["no such app"],Says("1","yes"),Still(),default)).No==PickNo.NotForThis && calls==0,"an app without skills asks no model");

// 8. The hint for the planner.
var a=list[0];var b=list[1];var c=list[2];
Check(SkillPick.Hints(new(a,"excel",PickNo.Unsure),[b,c]).SequenceEqual([a,b]) && SkillPick.Hints(new(a,"excel",PickNo.TooSlow),[a,b]).SequenceEqual([a,b]) && SkillPick.Hints(null,[b,c]).SequenceEqual([b,c]),"the picked skill comes first and only once");

// 9. Nothing that could lose something is carried out without the yes. The window itself needs Windows, so this part reads the source.
string pickFile=File.ReadAllText(Path.Combine(root,"src/SkillPick.cs")),turnFile=File.ReadAllText(Path.Combine(root,"src/SkillTurn.cs"));
Check(!Regex.IsMatch(pickFile,@"DoSkill|CarrySkill|RunKnown|Process\.|Desktop\.|Operate\("),"SkillPick has no way to act");
string Method(string name)=>Regex.Match(turnFile,@"\n    (?:static )?async Task<[^\n]*?>? "+name+@"\(.*?\n    \}",RegexOptions.Singleline).Value;
string pickPart=Method("PickSkill"),offer=Method("OfferSkill");
Check(pickPart!="" && !Regex.IsMatch(pickPart,@"DoSkill|CarrySkill|RunKnown|Operate\("),"PickSkill only reads");
Check(File.ReadLines(Path.Combine(root,"src","Brain.cs")).SkipWhile(l=>!l.Contains("Task<string> FastPick(")).Take(2).Last().Contains("offlineOnly:true") && pickPart.Contains("SkillsOn") && pickPart.Contains("brain.FastPick"),"only with skills on and only with the model on this PC");
Check(pickPart.Contains("MouseWords.Read(Actions.CommandText(goal))!=null)return null;"),"words for the mouse never go to the model first");
Check(File.ReadAllText(Path.Combine(root,"src/Popup.cs")).Contains("var picked=anchor==null && done==null &&"),"after a yes nothing is picked anew");
int door=offer.IndexOf("return await Everyday(goal,question,question??skill.Do+",StringComparison.Ordinal);
Check(door>0 && !Regex.IsMatch(offer[..door],@"DoSkill|Operate\(") && Regex.Matches(offer,@"DoSkill\(").Count==1,"the steps are only in the part behind the question");
string everyday=File.ReadAllText(Path.Combine(root,"src/EverydayTurn.cs"));
Check(Regex.IsMatch(everyday,@"else if\(question!=null\)\{Ask\(.*?\);return question;\}\s*\}?\s*return await run\(token\);"),"with a question, Everyday returns before it runs anything");

Check(offer.Contains("string? question=gentle?null:SkillReply.Offer(") && offer.Contains("bool gentle=SkillPick.Gentle(skill);"),"only the list in the code leaves the question out");
// 10. Which tasks go without a question after a guess. A new one has to be looked at and written into the file by hand.
var goes=SkillPick.Usable().Where(SkillPick.Gentle).Select(s=>s.Id).Order(StringComparer.Ordinal).ToArray();
var looked=File.ReadAllLines(Path.Combine(root,"tests/skill-pick/goes.txt")).Where(l=>l.Trim()!="").ToHashSet();
foreach(string id in goes.Where(id=>!looked.Contains(id)))Check(false,id+" goes without a question and is not in goes.txt");
foreach(string id in new[]{"browser.reload","browser.page-back","npp.sort","npp.trim","obs.studio-on","photos.rotate","vlc.stop","chrome.translate","settings.filter-keys-on","settings.color-filters-on","notepad.select-all","calculator.memory-store","paint.new"})
    Check(SkillBook.All.Single(s=>s.Id==id) is var s && !SkillPick.Gentle(s),id+" asks first");
Check(SkillPick.Usable().All(s=>s.Tested!="none" && !s.UsesMouse),"by default the model may only choose tasks that worked in the real program");

Console.WriteLine($"{checks-failed} of {checks} checks passed");
return failed==0?0:1;
