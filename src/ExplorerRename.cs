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
            Regex.IsMatch(name,@"(?i)^(?:con|prn|aux|nul|com\d|lpt\d)(?:\.|$)|\b(?:and then|then|instead|never mind|cancel|don t|do not)\b|[\u202a-\u202e\u2066-\u2069]"))
            throw Error("Give me a single valid folder name.");
    }
    internal static string MoveFolder(string path,string name){
        ValidateName(name);
        var info=new DirectoryInfo(path);
        if(!info.Exists || info.Parent==null || (info.Attributes & (FileAttributes.System|FileAttributes.ReparsePoint|FileAttributes.Hidden))!=0)
            throw Error("Choose a regular folder.");
        var dest=Path.Combine(info.Parent.FullName,name);
        if(File.Exists(dest)||Directory.Exists(dest))throw Error("That name is already in use. I left the folder unchanged.");
        Directory.Move(info.FullName,dest);
        return Directory.Exists(dest)?"Renamed "+info.Name+" to "+name+".":"I couldn't verify the new name.";
    }
    internal static string SelectedFolder(IntPtr h){
        if(Target(h)!=h || ProcessName(Check(h))!="explorer")throw Error("Select one folder in File Explorer first.");
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!)!;
        string? found=null;
        foreach(dynamic window in shell.Windows()){
            if((long)window.HWND!=h.ToInt64())continue;
            dynamic doc=window.Document;
            dynamic selection=doc.SelectedItems();
            if(selection.Count!=1 || !selection.Item(0).IsFolder || !selection.Item(0).IsFileSystem)continue;
            string path=selection.Item(0).Path;
            if(!Path.IsPathFullyQualified(path)||path.StartsWith(@"\\")||!Directory.Exists(path))continue;
            if(found!=null)throw Error("There are multiple selected Explorer tabs. Select one folder only.");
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
