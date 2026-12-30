using System.IO;
using System.Reflection;
using System.Runtime.Loader;
using System.Windows;

// Usage on Windows 11: ClipboardMark <path to DrewOrbit.dll> [--clipboard]
// Without --clipboard it only inspects what would be copied. With it, the
// clipboard is replaced by sample text, so save anything you need first.
static class Program{
    [STAThread] static void Main(string[] args){
        var path=Path.GetFullPath(args[0]);
        AssemblyLoadContext.Default.Resolving+=(context,name)=>{
            var file=Path.Combine(Path.GetDirectoryName(path)!,name.Name+".dll");
            return File.Exists(file)?context.LoadFromAssemblyPath(file):null;
        };
        var copy=AssemblyLoadContext.Default.LoadFromAssemblyPath(path).GetType("DrewOrbit.CopyText",true)!;
        object? Call(string name,params object[] a)=>copy.GetMethod(name,BindingFlags.Static|BindingFlags.NonPublic)!.Invoke(null,a);
        const string mark="ExcludeClipboardContentFromMonitorProcessing";
        int passed=0;
        void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);passed++;}
        foreach(var (text,secret) in new[]{("sample password hunter2",true),("meet me at noon",false)}){
            var data=(DataObject)Call("Package",text)!;
            Check(data.GetText()==text && data.GetDataPresent(mark,false)==secret,(secret?"marked: ":"not marked: ")+text);
            if(!args.Contains("--clipboard"))continue;
            Check((string?)Call("Commit",text,"done")=="done" && Clipboard.GetText()==text,"pastes as usual: "+text);
            Check(Clipboard.ContainsData(mark)==secret,"Windows sees the right mark: "+text);
        }
        if(args.Contains("--clipboard"))Console.WriteLine("Now press Win+V. Only “meet me at noon” should be listed.");
        Console.WriteLine($"PASS {passed} clipboard mark checks");
    }
}
