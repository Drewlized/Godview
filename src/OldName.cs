using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace DrewOrbit;

/// <summary>Godview had another name before, and its folders too. This finds what they hold and carries it to the new folder.
/// Nothing in the old folders is changed or deleted, so the old version still works. Apart from tests, only this file knows the old folders.</summary>
internal sealed class OldName(string root,Action<string,string>? link=null)
{
    const string Marker="About this folder.txt";
    // While files are carried over, this lists what was put into the new folder. It is gone when everything is here.
    const string Begun="Carrying over.txt";
    // Files this large are models. They get a second name on the disk instead of a second copy.
    internal const long Large=1<<20;
    readonly Action<string,string> link=link??SecondName;
    internal string New=>Path.Combine(root,"Godview");
    internal string Old=>Path.Combine(root,"Drew Orbit");
    string OldAudio=>Path.Combine(root,"DrewOrbit","audio.json");
    bool done;

    /// <summary>The new folder is only used when it has everything. If carrying over failed, the old one goes on being used.</summary>
    bool Moved=>done || (done=File.Exists(Path.Combine(New,Marker)) || !Directory.Exists(Old) && !File.Exists(OldAudio));
    internal string Folder=>Moved?New:Old;
    internal string Audio=>Moved?Path.Combine(New,"audio.json"):OldAudio;
    // Models can stay behind alone, for example on a disk where a file can't have two names.
    internal string Models=>Moved && (Directory.Exists(Path.Combine(New,"Models")) || !Directory.Exists(Path.Combine(Old,"Models")))?Path.Combine(New,"Models"):Path.Combine(Old,"Models");

    /// <summary>Call this once at the start, when no other Godview runs. Null, or why an old folder is still used.</summary>
    internal Exception? CarryOver(){
        Exception? models=null;
        try{
            Directory.CreateDirectory(New);
            bool first=!Moved;
            if(first)BeginAgain();
            if(first && !Directory.Exists(Path.Combine(New,"Models")))Note("Models");
            try{CarryModels();}catch(Exception e) when(Expected(e)){models=e;}
            if(first){
                if(Directory.Exists(Old)){
                    // Settings, memory, voice, words, history. Copies from updates and backups stay where they are.
                    CopyFiles("");
                    if(Directory.Exists(Path.Combine(Old,"References")))CopyFiles("References");
                }
                if(File.Exists(OldAudio))Copy(OldAudio,"audio.json");
            }
            // On a new PC too: an old version that is started later must not take over.
            Describe();
            // Only now: from here on the new folder has the newer files, and they must never be taken for copies.
            File.Delete(Path.Combine(New,Begun));
            return models;
        }catch(Exception e) when(Expected(e)){return e;}
    }
    static bool Expected(Exception e)=>e is IOException or UnauthorizedAccessException or System.Security.SecurityException or NotSupportedException;
    // Written last. It says that everything is here.
    void Describe(){
        string file=Path.Combine(New,Marker),part=file+".part";
        bool shared=Directory.Exists(Path.Combine(Old,"Models")) && !Directory.Exists(Path.Combine(New,"Models"));
        string text="Godview keeps its settings, memory and models in this folder.\r\n\r\n"+
            (shared?"It copied its settings from the folder \"Drew Orbit\" beside this one, and still uses the models there. Keep that folder.\r\n\r\n":
            Directory.Exists(Old)?"It copied them from the folder \"Drew Orbit\" beside this one. That folder is only needed to go back to an older version.\r\nLarge models in both folders use the space on the disk only once. Deleting one of the two folders does no harm to the other.\r\n\r\n":"")+
            "Keep this file. Without it Godview looks in the old folder again.\r\n";
        if(File.Exists(file) && File.ReadAllText(file)==text)return;
        File.WriteAllText(part,text);File.Move(part,file,true);
    }
    // A start that was cut off left copies here. Since then the old folder was used, so its files are the right ones:
    // settings may have changed there, and something may have been forgotten on purpose. Only what is on the list goes.
    void BeginAgain(){
        string list=Path.Combine(New,Begun);
        if(File.Exists(list))foreach(string line in File.ReadAllLines(list)){
            if(line=="Models"){
                // Second names and small copies. The files of the old folder stay.
                string models=Path.Combine(New,"Models");
                if(Directory.Exists(models))Directory.Delete(models,true);
                continue;
            }
            string name=Path.GetFileName(line);
            if(name=="" || name!=line && line!=Path.Combine("References",name))continue;
            File.Delete(Path.Combine(New,line));File.Delete(Path.Combine(New,line)+".part");
        }
        File.WriteAllText(list,"");
    }
    // Before the copy, so that no copy is ever missing on the list.
    void Note(string name){
        using var list=new FileStream(Path.Combine(New,Begun),FileMode.Append,FileAccess.Write,FileShare.None);
        list.Write(System.Text.Encoding.UTF8.GetBytes(name+"\n"));list.Flush(true);
    }
    void CopyFiles(string folder){
        Directory.CreateDirectory(Path.Combine(New,folder));
        foreach(string file in Directory.EnumerateFiles(Path.Combine(Old,folder)))if(!Unfinished(file))Copy(file,Path.Combine(folder,Path.GetFileName(file)));
    }
    static bool Unfinished(string file)=>Path.GetExtension(file).ToLowerInvariant() is ".tmp" or ".part" or ".partial";
    // What is already in the new folder is newer, so it stays.
    void Copy(string from,string name){
        string to=Path.Combine(New,name);
        if(File.Exists(to))return;
        Note(name);
        string part=to+".part";
        File.Copy(from,part,true);File.Move(part,to,false);
    }
    void CarryModels(){
        string from=Path.Combine(Old,"Models"),to=Path.Combine(New,"Models"),part=to+".part";
        if(!Directory.Exists(from) || Directory.Exists(to))return;
        // A shortcut to another disk stays a shortcut to another disk.
        if((File.GetAttributes(from)&FileAttributes.ReparsePoint)!=0)throw new IOException("The model folder is a link.");
        if(Directory.Exists(part))Directory.Delete(part,true); // Ours, from a start that was cut off. Second names only, never the files themselves.
        Fill(from,part,top:true);
        Directory.Move(part,to);
    }
    void Fill(string from,string to,bool top){
        Directory.CreateDirectory(to);
        foreach(var item in new DirectoryInfo(from).EnumerateFileSystemInfos()){
            string target=Path.Combine(to,item.Name);
            if((item.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("A model file is a link.");
            if(item is DirectoryInfo){if(!top || !item.Name.Equals("Downloads",StringComparison.OrdinalIgnoreCase))Fill(item.FullName,target,false);}
            else if(Unfinished(item.Name)){}
            else if(((FileInfo)item).Length>=Large)link(item.FullName,target);
            else File.Copy(item.FullName,target);
        }
    }
    static void SecondName(string file,string name){
        if(!CreateHardLinkW(name,file,0))throw new IOException("Windows gave a model no second name ("+Marshal.GetLastPInvokeError()+").");
    }
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)]
    static extern bool CreateHardLinkW(string name,string existing,nint security);
}
