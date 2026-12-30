using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
namespace DrewOrbit;
public static partial class Desktop {
    internal static string? FolderName(string q){
        var m=Regex.Match(q,@"(?i)^(?:(?:hey |drew )?orbit[, ]+|please |can you |could you |would you |i want (?:you )?to )*(?:rename (?:this|that|my selected|the selected|the highlighted|the current|the) folder(?: to| as)?|change (?:the )?name of (?:this|the selected|that) folder to|(?:name|call) this folder) (.+?)(?: please| for me)?[?.!]*$");
        return m.Success?m.Groups[1].Value.Trim().Trim('"','“','”'):null;
    }
    static void ValidateName(string name){
        if(name.Length is <1 or >100 || name!=name.Trim() || name.EndsWith('.') || name.IndexOfAny(Path.GetInvalidFileNameChars())>=0 ||
            Regex.IsMatch(name,@"(?i)^(?:con|prn|aux|nul|com\d|lpt\d)(?:\.|$)|\b(?:and then (?=\w)|never mind|don'?t|do not)\b|\bthen (?:open|close|move|delete|copy|go|show|click|rename)\b|\b(?:instead|cancel)$|^cancel (?:it|that|this)\b|[\u202a-\u202e\u2066-\u2069]"))
            throw Error("Give me a single valid folder name.");
    }
    internal static string MoveFolder(string path,string name){
        ValidateName(name);
        var info=new DirectoryInfo(path);
        if(!info.Exists || info.Parent==null || (info.Attributes & (FileAttributes.System|FileAttributes.ReparsePoint|FileAttributes.Hidden))!=0)
            throw Error("Choose a regular folder.");
        var dest=Path.Combine(info.Parent.FullName,name);
        // Windows finds the folder itself when only the capitalization changes.
        bool caseOnly=info.Name!=name && info.Name.Equals(name,StringComparison.OrdinalIgnoreCase);
        if(!caseOnly && (File.Exists(dest)||Directory.Exists(dest)))throw Error("That name is already in use. I left the folder unchanged.");
        Directory.Move(info.FullName,dest);
        if(Directory.Exists(dest))UndoLog.Add(new("move","renamed "+info.Name+" to "+name,path,dest,After:UndoLog.Stamp(dest)));
        return Directory.Exists(dest)?"Renamed "+info.Name+" to "+name+".":"I couldn't verify the new name.";
    }
    // Explorer tabs share one window handle. The window title starts with the visible tab's folder.
    internal static int VisibleExplorerTab(string title,(string Name,string Path)[] tabs){
        if(tabs.Length==1)return 0;
        int Match((string Name,string Path) tab)=>new[]{tab.Name,tab.Path}.Where(s=>!string.IsNullOrEmpty(s) &&
            title.StartsWith(s,StringComparison.OrdinalIgnoreCase) && (title.Length==s.Length || !char.IsLetterOrDigit(title[s.Length])))
            .Select(s=>s.Length).DefaultIfEmpty(0).Max();
        var lengths=tabs.Select(Match).ToArray();
        int best=lengths.DefaultIfEmpty(0).Max();
        return best>0 && lengths.Count(n=>n==best)==1?Array.IndexOf(lengths,best):-1;
    }
    internal static string SelectedFolder(IntPtr h){
        if(Target(h)!=h || ProcessName(Check(h))!="explorer")throw Error("Select one folder in File Explorer first.");
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!)!;
        string? found=null;
        var documents=new System.Collections.Generic.List<object>();
        var tabs=new System.Collections.Generic.List<(string,string)>();
        foreach(dynamic window in shell.Windows()){
            if((long)window.HWND!=h.ToInt64())continue;
            dynamic view=window.Document;
            documents.Add((object)view);tabs.Add(((string)view.Folder.Title,(string)view.Folder.Self.Path));
        }
        if(documents.Count>0){
            int visible=VisibleExplorerTab(Name(h),tabs.ToArray());
            if(visible<0)throw Error("I couldn't tell which Explorer tab is in view. Open that folder in its own window first.");
            dynamic doc=documents[visible];
            dynamic selection=doc.SelectedItems();
            if(selection.Count!=1 || !selection.Item(0).IsFolder || !selection.Item(0).IsFileSystem)throw Error("Select one folder in File Explorer first.");
            string path=selection.Item(0).Path;
            if(!Path.IsPathFullyQualified(path)||path.StartsWith(@"\\")||!Directory.Exists(path))throw Error("Select one folder in File Explorer first.");
            var root=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)+Path.DirectorySeparatorChar;
            var dir=new DirectoryInfo(path);
            if(!dir.FullName.StartsWith(root,StringComparison.OrdinalIgnoreCase) || dir.Parent==null ||
               !string.Equals(dir.Parent.FullName,(string)doc.Folder.Self.Path,StringComparison.OrdinalIgnoreCase) ||
               Enum.GetValues<Environment.SpecialFolder>().Any(x=>string.Equals(Environment.GetFolderPath(x),dir.FullName,StringComparison.OrdinalIgnoreCase)))
                throw Error("Select an ordinary folder within your user files.");
            found=dir.FullName;
        }
        return found??throw Error("Select one folder in File Explorer first.");
    }
}
public partial class Popup {
    async Task<string> RenameFolder(string q,string name,IntPtr h,CancellationToken ct){
        var path=await Task.Run(()=>Desktop.SelectedFolder(h),ct).WaitAsync(TimeSpan.FromSeconds(4),ct);
        if(Navigate.IsChecked!=true)await Review(q,"Rename "+Path.GetFileName(path)+" to "+name+"?","Rename",ct);
        return await Task.Run(()=>{
            if(Desktop.SelectedFolder(h)!=path)throw new InvalidOperationException("The selected folder changed.");
            ct.ThrowIfCancellationRequested();return Desktop.MoveFolder(path,name);
        },ct);
    }
}
