using System.Reflection;
using System.Runtime.Loader;

var app=Path.GetFullPath(args.Single());
var directory=Path.GetDirectoryName(app)!;
AssemblyLoadContext.Default.Resolving+=(context,name)=>{
    var file=Path.Combine(directory,name.Name+".dll");
    return File.Exists(file)?context.LoadFromAssemblyPath(file):null;
};
var assembly=AssemblyLoadContext.Default.LoadFromAssemblyPath(app);
var normalize=assembly.GetType("DrewOrbit.SpokenSites",true)!.GetMethod("Normalize",BindingFlags.Static|BindingFlags.NonPublic)!;
var command=assembly.GetType("DrewOrbit.Actions",true)!.GetMethod("CommandText",BindingFlags.Static|BindingFlags.NonPublic)!;
var direct=assembly.GetType("DrewOrbit.Intent",true)!.GetMethod("DirectApp",BindingFlags.Static|BindingFlags.Public)!;
string Normalize(string text)=>(string)normalize.Invoke(null,[text])!;
int passed=0;
void Check(bool ok,string name){
    if(!ok)throw new Exception(name);
    Console.WriteLine("PASS "+name);passed++;
}
foreach(var (text,expected) in new[]{
    ("¿puedes abrir la calculadora?","Calculator"),
    ("Abre el bloc de notas, por favor.","Notepad"),
    ("¿Podrías abrir Paint para mí?","Paint"),
    ("Could you abrir la calculadora?","Calculator"),
    ("¿Puedes open Notepad?","Notepad"),
    ("Ouvre calculatrice","Calculator"),
    ("Öffne Rechner","Calculator"),
    ("Apri Paint","Paint"),
    ("abre Microsoft Edge","Microsoft Edge"),
    ("abre el explorador de archivos","File Explorer")}){
    string result=Normalize(text);
    Check(result=="open "+expected && (string)command.Invoke(null,[result])! == result && (bool)direct.Invoke(null,[expected])!,
        "canonical app request: "+text);
}
foreach(string text in new[]{"No abras la calculadora","¿Cómo abrir Paint?","abre Paint y envía algo","me dijo abre Paint","abre una aplicación desconocida"})
    Check(Normalize(text)==text,"preserve discussion or unknown destination: "+text);
Check(Normalize("¿puedes abrir YouTube?")=="open YouTube","existing site route remains available");
Console.WriteLine($"Spoken app checks: {passed} passed.");
