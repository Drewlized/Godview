using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using DrewOrbit;

// dotnet run --project tests/old-name -c Release [-- <repository>]
// Carries made-up folders over, and looks for the old name in the program's own words.
int passed=0,failed=0;
void Check(bool ok,string what){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+what);}}
string temp=Directory.CreateTempSubdirectory("godview-old-name-").FullName;
int n=0;
bool windows=OperatingSystem.IsWindows();
Action<string,string>? twice=windows?null:(a,b)=>{if(link(a,b)!=0)throw new IOException("link");};
string P(params string[] parts)=>Path.Combine(parts);
void Put(string file,string text){Directory.CreateDirectory(Path.GetDirectoryName(file)!);File.WriteAllText(file,text);}
void Big(string file,byte fill){Directory.CreateDirectory(Path.GetDirectoryName(file)!);var b=new byte[OldName.Large+5];Array.Fill(b,fill);File.WriteAllBytes(file,b);}
Dictionary<string,(long,DateTime)> Shot(string at)=>Directory.Exists(at)?Directory.EnumerateFiles(at,"*",SearchOption.AllDirectories).ToDictionary(f=>f,f=>(new FileInfo(f).Length,File.GetLastWriteTimeUtc(f))):[];
bool Same(Dictionary<string,(long,DateTime)> a,string at){var b=Shot(at);return a.Count==b.Count && a.All(x=>b.TryGetValue(x.Key,out var y) && y==x.Value);}
string Fresh(bool old=true){
    string root=P(temp,"pc"+n++),o=P(root,"Drew Orbit");Directory.CreateDirectory(root);
    if(!old)return root;
    Put(P(o,"preferences.json"),"{\"Speaker\":\"a\"}");Put(P(o,"memory-v2.bin"),"memory");Put(P(o,"speaker.dat"),"voice");Put(P(o,"vocabulary.bin"),"words");Put(P(o,"preferences.json.tmp"),"half");
    Put(P(o,"References","a.ref"),"ref");Put(P(o,"Backups","2026-12-01","preferences.json"),"older");Put(P(o,"Updates","staging","x.zip"),"package");
    Big(P(o,"Models","engine","model-4B.gguf"),4);Put(P(o,"Models","engine","runtime-b13805",".godview-model"),"id");Big(P(o,"Models","voice","asr.onnx"),7);
    Put(P(o,"Models","InstallState","asr.json"),"Installed");Big(P(o,"Models","Downloads","half.partial"),1);
    Put(P(root,"DrewOrbit","audio.json"),"{\"Mic\":\"m\"}");
    return root;
}
try{
    // An update from the old version.
    string pc=Fresh();var before=Shot(pc);
    var home=new OldName(pc,twice);
    Check(home.Folder==home.Old && home.Models==P(home.Old,"Models") && home.Audio==P(pc,"DrewOrbit","audio.json"),"until it is carried over, the old folders are used");
    Check(home.CarryOver()==null && home.Folder==home.New && home.Audio==P(home.New,"audio.json") && home.Models==P(home.New,"Models"),"then the new ones");
    foreach(string f in new[]{"preferences.json","memory-v2.bin","speaker.dat","vocabulary.bin",P("References","a.ref"),P("Models","engine","model-4B.gguf"),P("Models","engine","runtime-b13805",".godview-model"),P("Models","voice","asr.onnx"),P("Models","InstallState","asr.json")})
        Check(File.Exists(P(home.New,f)) && File.ReadAllBytes(P(home.New,f)).SequenceEqual(File.ReadAllBytes(P(home.Old,f))) && File.GetLastWriteTimeUtc(P(home.New,f))==File.GetLastWriteTimeUtc(P(home.Old,f)),"the same "+f);
    Check(File.ReadAllText(home.Audio)=="{\"Mic\":\"m\"}","the sound settings too");
    Check(!Directory.Exists(P(home.New,"Backups")) && !Directory.Exists(P(home.New,"Updates")) && !Directory.Exists(P(home.New,"Models","Downloads")) && !File.Exists(P(home.New,"preferences.json.tmp")),"backups, packages and half files stay behind");
    Check(Same(before.Where(x=>x.Key.StartsWith(home.Old)).ToDictionary(),home.Old),"nothing in the old folder changed");
    // One file on the disk, two names: a change of the attributes shows on both.
    string one=P(home.Old,"Models","engine","model-4B.gguf"),two=P(home.New,"Models","engine","model-4B.gguf");
    using(var f=File.Open(two,FileMode.Open)){f.WriteByte(9);}Check(File.ReadAllBytes(one)[0]==9,"a large model exists once");
    string state=P("Models","InstallState","asr.json");File.WriteAllText(P(home.New,state),"new");Check(File.ReadAllText(P(home.Old,state))=="Installed","small files are separate");

    // Going back and forth.
    File.WriteAllText(P(home.New,"preferences.json"),"new");File.WriteAllText(P(home.Old,"preferences.json"),"changed by the old version");
    home=new(pc,twice);Check(home.CarryOver()==null && File.ReadAllText(P(home.Folder,"preferences.json"))=="new","after going back and forward, the new version has its own settings");
    Check(File.ReadAllText(P(home.Old,"preferences.json"))=="changed by the old version","and the old one its own");
    Directory.Delete(home.Old,true);home=new(pc,twice);
    Check(home.CarryOver()==null && File.Exists(two) && home.Models==P(home.New,"Models") && !File.ReadAllText(P(home.New,"About this folder.txt")).Contains("Drew"),"the old folder can be deleted");

    // A new PC, and an old version that is started later.
    pc=Fresh(old:false);home=new(pc,twice);Check(home.Folder==home.New,"a new PC never sees the old name");
    home.CarryOver();Check(Directory.GetFileSystemEntries(pc).Length==1,"nor gets such a folder");
    Put(P(pc,"Drew Orbit","preferences.json"),"later");home=new(pc,twice);home.CarryOver();Check(home.Folder==home.New && !File.Exists(P(home.New,"preferences.json")),"an old version that starts later doesn't take over");

    // Only one of the old folders.
    pc=Fresh(old:false);Put(P(pc,"DrewOrbit","audio.json"),"only");home=new(pc,twice);Check(home.CarryOver()==null && File.ReadAllText(home.Audio)=="only","sound settings alone are carried over");

    // Trouble on the way: the old folder is used, whole, and the next start finishes it.
    pc=Fresh();home=new(pc,twice);Directory.CreateDirectory(P(home.New,"memory-v2.bin.part"));
    Check(home.CarryOver()!=null && home.Folder==home.Old && home.Audio==P(pc,"DrewOrbit","audio.json"),"when one file fails, all old ones are used");
    Directory.Delete(P(home.New,"memory-v2.bin.part"));File.WriteAllText(P(home.New,"vocabulary.bin.part"),"cut off");
    home=new(pc,twice);Check(home.CarryOver()==null && File.ReadAllText(P(home.Folder,"vocabulary.bin"))=="words","the next start finishes it");

    // Cut off, and then the old folder was used: settings changed there, something was forgotten, a model came and one went.
    foreach(bool twiceCut in new[]{false,true}){
        string cut=twiceCut?", cut off twice":"";
        pc=Fresh();Put(P(pc,"Drew Orbit","zz-last.json"),"last");home=new(pc,twice);Put(P(home.New,"mine.txt"),"mine");
        void Cut(string at){Directory.CreateDirectory(P(home.New,at));home=new(pc,twice);Check(home.CarryOver()!=null && home.Folder==home.Old && File.Exists(P(home.New,"preferences.json")),"cut off after most copies"+cut);Directory.Delete(P(home.New,at));}
        Cut("audio.json.part");
        Put(P(home.Old,"preferences.json"),"changed");File.Delete(P(home.Old,"memory-v2.bin"));File.Delete(P(home.Old,"References","a.ref"));
        File.Delete(P(home.Old,"Models","voice","asr.onnx"));Big(P(home.Old,"Models","engine","model-2B.gguf"),2);
        if(twiceCut){Put(P(home.Old,"References","new.ref"),"new");Cut(P("References","new.ref.part"));Put(P(home.Old,"preferences.json"),"changed again");}
        before=Shot(home.Old);home=new(pc,twice);
        Check(home.CarryOver()==null && home.Folder==home.New && File.ReadAllText(P(home.New,"preferences.json"))==(twiceCut?"changed again":"changed"),"the settings changed in between come along"+cut);
        Check(!File.Exists(P(home.New,"memory-v2.bin")) && !File.Exists(P(home.New,"References","a.ref")),"what was forgotten in between doesn't come back"+cut);
        Check(File.Exists(P(home.New,"Models","engine","model-2B.gguf")) && !File.Exists(P(home.New,"Models","voice","asr.onnx")) && File.Exists(P(home.New,"Models","engine","model-4B.gguf")),"the models are those of now"+cut);
        Check(Same(before,home.Old) && File.ReadAllText(P(home.New,"mine.txt"))=="mine","the old folder and other files stay as they are"+cut);
        Check(!File.Exists(P(home.New,"Carrying over.txt")),"the list is gone at the end"+cut);
    }
    // Somebody deletes the note later. The new folder was in use, so its files are the newer ones.
    File.WriteAllText(P(home.New,"preferences.json"),"used");File.Delete(P(home.New,"About this folder.txt"));
    home=new(pc,twice);Check(home.CarryOver()==null && File.ReadAllText(P(home.New,"preferences.json"))=="used","without the note, files that were in use stay");

    // No second name on this disk.
    pc=Fresh();home=new(pc,(_,_)=>throw new IOException("no"));
    Check(home.CarryOver()!=null && home.Folder==home.New && home.Models==P(home.Old,"Models"),"without second names the models are used where they are");
    Check(File.ReadAllText(P(home.New,"About this folder.txt")).Contains("Keep that folder"),"and the note says so");
    home=new(pc,twice);Check(home.CarryOver()==null && home.Models==P(home.New,"Models") && !File.ReadAllText(P(home.New,"About this folder.txt")).Contains("Keep that folder"),"it is tried again at the next start");
    pc=Fresh();home=new(pc,twice);Big(P(home.New,"Models.part","engine","old.gguf"),1);Check(home.CarryOver()==null && !File.Exists(P(home.New,"Models","engine","old.gguf")),"a cut-off try begins again");
    if(!windows){pc=Fresh();Directory.Move(P(pc,"Drew Orbit","Models"),P(pc,"elsewhere"));Directory.CreateSymbolicLink(P(pc,"Drew Orbit","Models"),P(pc,"elsewhere"));home=new(pc,twice);Check(home.CarryOver()!=null && home.Models==P(home.Old,"Models") && File.Exists(P(home.Models,"voice","asr.onnx")),"models on another disk stay there");}

    // Names of shortcuts.
    foreach(var (a,b) in new[]{("Drew Orbit.lnk","Godview.lnk"),("Talk to Orbit.lnk","Talk to Godview.lnk"),("Open Godview Test.lnk","Open Godview Test.lnk")})Check(OldShortcuts.Named(a)==b,a);
    if(windows){
        string desk=P(temp,"Desktop"),menu=P(temp,"Programs"),was=P(temp,"old app"),now=P(temp,"new app"),keep=P(temp,"keep");foreach(string d in new[]{desk,menu,was,now})Directory.CreateDirectory(d);
        File.WriteAllText(P(was,"DrewOrbit.exe"),"");File.WriteAllText(P(now,"Godview.exe"),"");File.WriteAllText(P(temp,"DrewOrbit.exe"),"");
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
        void Make(string at,string target,string args){dynamic l=shell.CreateShortcut(at);l.TargetPath=target;l.Arguments=args;l.Save();}
        (string,string) Read(string at){dynamic l=shell.CreateShortcut(at);return ((string)l.TargetPath,(string)l.Arguments);}
        string exe=P(was,"DrewOrbit.exe"),mine=P(now,"Godview.exe");
        Make(P(desk,"Drew Orbit.lnk"),exe,"");Make(P(desk,"Talk to Orbit.lnk"),exe,"--talk");Make(P(menu,"Talk to Orbit.lnk"),exe,"--talk");Make(P(desk,"Orbit elsewhere.lnk"),P(temp,"DrewOrbit.exe"),"");Make(P(desk,"Orbit notes.lnk"),Environment.SystemDirectory+@"\notepad.exe","");
        Check(OldShortcuts.Replace([desk,menu,desk],[was,now],mine,keep)==3,"three shortcuts are replaced");
        bool Is(string at,string args){var (target,said)=Read(at);return target.Equals(mine,StringComparison.OrdinalIgnoreCase) && said==args;}
        Check(Is(P(desk,"Godview.lnk"),"") && Is(P(desk,"Talk to Godview.lnk"),"--talk") && Is(P(menu,"Talk to Godview.lnk"),"--talk"),"they open the new program with the same arguments");
        Check(File.Exists(P(keep,"Desktop","Drew Orbit.lnk")) && File.Exists(P(keep,"Desktop","Talk to Orbit.lnk")) && File.Exists(P(keep,"Programs","Talk to Orbit.lnk")),"the old ones are kept");
        Check(Directory.GetFiles(desk).Length==4 && Directory.GetFiles(menu).Length==1,"others stay, and nothing is left over");
        Check(OldShortcuts.Replace([desk,menu],[was,now],mine,keep)==0,"a second start changes nothing");
        // The test copy: the new files are put beside the old ones, and the shortcut keeps its name.
        string test=P(desk,"Open Godview Test.lnk"),here=P(was,"Godview.exe");File.WriteAllText(here,"");Make(test,exe,"");
        Check(OldShortcuts.Replace([desk],[was],here,keep)==1 && Read(test).Item1.Equals(here,StringComparison.OrdinalIgnoreCase) && File.Exists(P(keep,"Desktop","Open Godview Test.lnk")),"the test copy's shortcut keeps its name and opens the new program");
    }else Console.WriteLine("The shortcuts are only tried on Windows.");
}finally{Directory.Delete(temp,true);}

// The old name in the program's own words and paths. "Orbit" in a rule for what somebody says is fine.
string? repo=args.FirstOrDefault();
for(var d=new DirectoryInfo(AppContext.BaseDirectory);repo==null && d!=null;d=d.Parent)if(Directory.Exists(P(d.FullName,"src")) && File.Exists(P(d.FullName,"src","Popup.xaml")))repo=d.FullName;
Check(repo!=null,"the repository is found");
if(repo!=null)foreach(string file in Directory.EnumerateFiles(P(repo,"src")).Where(f=>Path.GetExtension(f) is ".cs" or ".xaml" && Path.GetFileName(f) is not ("OldName.cs" or "OldShortcuts.cs" or "ModelsElsewhere.cs" or "LocalChecks.cs" or "Verify.cs"))){
    int line=0;
    foreach(string text in File.ReadLines(file)){
        line++;
        foreach(Match m in Regex.Matches(text,"\"(?:[^\"\\\\]|\\\\.)*\"")){
            string w=m.Value;
            if(!Regex.IsMatch(w,@"\bOrbit\b|DrewOrbit") || Regex.IsMatch(w,@"^""(?:Local\\DrewOrbit\.|DrewOrbit\.|clr-namespace)"))continue;
            Check(false,$"{Path.GetFileName(file)}:{line} still has the old name: {w}");
        }
    }
}
Console.WriteLine($"{passed} passed, {failed} failed");
return failed==0?0:1;
[DllImport("libc",SetLastError=true)] static extern int link(string from,string to);
