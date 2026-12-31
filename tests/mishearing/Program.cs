using System.Text.RegularExpressions;
using DrewOrbit;
// Requests that a computer voice said with noise, as two speech readers wrote them. heard-*.tsv: said, app, quick reader, careful reader.
// "mishearing FILE..." counts them. Without files it also checks that talk and correct requests stay as they are.
string[] sites=["YouTube","Gmail","Reddit","Netflix","Wikipedia","Google","GitHub","Amazon","Twitch","Facebook","Instagram"];
string[] pc=["Notepad","Spotify","Google Chrome","Chrome","Discord","Steam","Word","Excel","PowerPoint","Outlook","Paint","Photos","Calculator","File Explorer","Settings","Firefox","Microsoft Edge","Edge","Teams","Slack","VLC","OBS Studio","WhatsApp","Blender","Task Manager","Telegram","OneNote","Audacity","Visual Studio Code","Clock","Camera","Calendar"];
string dir="";for(var d=new DirectoryInfo(AppContext.BaseDirectory);d!=null && dir=="";d=d.Parent)if(Directory.Exists(Path.Combine(d.FullName,"tests","mishearing")))dir=Path.Combine(d.FullName,"tests");
Mishearing.Found? Read(string full,string live)=>Mishearing.Read(full,live,pc,pc,sites,[..pc,..sites,"WordPad","Notepad++","Paint 3D"]);
string Plain(string s)=>Regex.Replace(Regex.Replace(s.ToLowerInvariant(),"[^a-z0-9+ ]","").Replace("google chrome","chrome").Replace("microsoft edge","edge").Trim()," +"," ");
string Meaning(string said,string app)
{
    if(app=="")return said.StartsWith("open the documents")?"open my documents":said;
    string v=said.Split(' ')[0];
    return Plain(v=="open"?$"open {app}":v=="switch"?$"switch to {app}":v=="go"?$"go back to {app}":v=="bring"?$"bring {app} to the front":v=="move"?$"move {app} to the other screen":$"{v} {app}");
}
int failed=0;bool show=args.Contains("-v");
var files=args.Where(a=>a!="-v").ToArray();
foreach(string file in files.Length>0?files:Directory.GetFiles(Path.Combine(dir,"mishearing"),"heard-*.tsv")){
    int n=0,same=0,put=0,asks=0,wrong=0,left=0;
    foreach(string line in File.ReadLines(file)){
        var c=line.Split('\t');if(c.Length<4)continue;n++;string want=Meaning(c[0],c[1]);
        var f=Read(c[3],c[2]);
        if(f==null){if(Plain(c[3])==Plain(c[0]))same++;else{left++;if(show)Console.WriteLine($"left   {c[0]} | {c[3]} | {c[2]}");}}
        else if(Plain(f.Request)==want || Plain(f.Request).Replace("switch to","go back to")==want){put++;if(f.Risky)asks++;}
        else{wrong++;Console.WriteLine($"WRONG  {c[0]} | {c[3]} | {c[2]} -> {f.Request}{(f.Risky?" (asks)":"")}");}
    }
    Console.WriteLine($"{Path.GetFileName(file)}: {n} said, {same} heard right, {put} put right ({asks} of them ask), {wrong} wrong, {left} left as heard");
}
if(files.Length==0 || show){
    foreach(string file in new[]{"close-name/lines/tv.txt","meant-for-me/lines/unseen-talk.txt","meant-for-me/train/talk.txt","meant-for-me/train/talk-2.txt","meant-for-me/train/tv.txt","meant-for-me/lines/unseen-requests.txt","meant-for-me/train/requests.txt","meant-for-me/train/requests-2.txt"}){
        int n=0,taken=0;foreach(string q in File.ReadLines(Path.Combine(dir,file)).Where(l=>l.Trim()!="")){n++;if(Read(q,q) is {} f){taken++;Console.WriteLine($"  {q} -> {f.Request}{(f.Risky?" (asks)":"")}");}}
        Console.WriteLine($"{file}: {n}, {taken} changed");
        if(!file.Contains("request") && taken>0)failed++;
    }
}
(string Said,string Want)[] fixedOnes=[("Close window settings.","Close Settings"),("open know pad","Open Notepad"),("close no tepad","Close Notepad?"),("minimites chrome","Minimize Chrome"),
    ("restart chrome",""),("unmute discord",""),("close this",""),("go to sleep",""),("switch to OBS",""),("skip this one",""),("open a new chat",""),("play the radio",""),("close this app",""),("close the app",""),("close notes",""),("open a new note",""),("open the new project",""),("play the news",""),("close the box",""),("next match",""),("skroll down","Scroll down?"),("next slide",""),("repeat that",""),("don't close note pat",""),("open the door",""),("delete the note pat",""),("open Notepad",""),("close Notepad","")];
foreach(var (said,want) in fixedOnes){
    var f=Read(said,said);string got=f==null?"":f.Request+(f.Risky && !f.Exact?"?":"");
    if(got!=want){failed++;Console.WriteLine($"FAIL {said} -> \"{got}\", not \"{want}\"");}
}
var many=Enumerable.Range(0,400).Select(i=>pc[i%pc.Length]+" "+(char)('a'+i%26)+(char)('a'+i/26)+"r").Concat(pc).ToArray();
var clock=System.Diagnostics.Stopwatch.StartNew();
for(int i=0;i<20;i++)Mishearing.Read("could you bring the no tepad to the front "+(char)('a'+i),"bring no pad to front",pc,many,sites,many);
Console.WriteLine($"With {many.Length} apps: {clock.ElapsedMilliseconds/20} ms a request");
Console.WriteLine(failed==0?"PASS":"FAILED "+failed);
return failed;
