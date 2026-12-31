// dotnet run --project tests/scroll-here -- <app folder>
// "Scroll down here" means the part under the mouse. Everything else keeps its meaning.
using System.Reflection;
using System.Runtime.Loader;

string folder=Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving+=(context,name)=>File.Exists(Path.Combine(folder,name.Name+".dll"))?context.LoadFromAssemblyPath(Path.Combine(folder,name.Name+".dll")):null;
var read=Assembly.LoadFrom(Path.Combine(folder,"Godview.dll")).GetType("DrewOrbit.Desktop")!.GetMethod("ScrollRequest",BindingFlags.NonPublic|BindingFlags.Static)!;
int bad=0,all=0;
foreach(var (said,want) in new (string,string?)[]{
    ("scroll down here","scroll down here"),("Scroll down here, please.","scroll down here"),("can you scroll up a little here","scroll up small here"),
    ("scroll down right here","scroll down here"),("scroll down over here","scroll down here"),("scroll slowly down here","scroll down small smooth here"),
    ("scroll to the right here","scroll right here"),("scroll left here","scroll left here"),
    ("scroll down","scroll down"),("scroll down a bit","scroll down small"),("keep scrolling","scroll repeat"),("scroll up on this page","scroll up"),
    ("scroll here",null),("come down here",null),("go down here",null),("don't scroll down here",null),("what happens if I scroll down here",null),
    ("scroll down here and click delete",null),("scroll down to here",null),("he said \"scroll down here\"",null)}){
    all++;
    string? got=(string?)read.Invoke(null,[said]);
    if(got!=want){bad++;Console.WriteLine($"FAIL {said}: {got??"nothing"}, wanted {want??"nothing"}");}
}
Console.WriteLine($"{all-bad} passed, {bad} failed");
return bad==0?0:1;
