using System.Globalization;
using System.Text.RegularExpressions;
using DrewOrbit;

/// <summary>Folder windows over a real temporary folder. The bin is another temporary folder.</summary>
sealed class FakeExplorer(string root):IExplorer
{
    internal List<ExplorerView> Windows=[];
    internal List<string> Did=[];
    internal HashSet<string> Marked=new();
    internal string? NoBin;
    internal string[]? Shown;
    /// <summary>Fails the way the real one does, once a folder was made.</summary>
    internal string? Unclear;
    public ExplorerView[] Views()=>Unclear!=null && Directory.Exists(Path.Combine(Windows[0].Folder,"Taxes"))?throw new InvalidOperationException(Unclear):Windows.ToArray();
    public string[] Order(ExplorerView view)=>Shown??Directory.GetFileSystemEntries(view.Folder).Order().ToArray();
    public string? Sort(ExplorerView view,string column,bool down){Did.Add($"sort:{column}:{(down?"down":"up")}");return null;}
    public string? Show(ExplorerView view,string how){Did.Add("view:"+how);return null;}
    public void Mark(ExplorerView view,string path,bool on,bool clear){if(clear)Marked.Clear();if(on)Marked.Add(Path.GetFileName(path));else Marked.Remove(Path.GetFileName(path));}
    public void Clear(ExplorerView view)=>Marked.Clear();
    public string Recycle(string path)
    {
        if(NoBin!=null)throw new InvalidOperationException(NoBin);
        string to=Path.Combine(root,"bin",Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.GetDirectoryName(to)!);
        if(Directory.Exists(path))Directory.Move(path,to);else File.Move(path,to);
        return to;
    }
    public string? Place(string name)=>name is "desktop" or "documents" or "downloads" or "pictures"?Path.Combine(root,char.ToUpper(name[0])+name[1..]):null;
}
