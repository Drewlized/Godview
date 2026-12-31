using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// "Move this file over there". The checks and questions are those of every other file job.
public partial class Popup
{
    sealed record FileSpot(string Folder,string? Item,bool Named,bool Wallpaper,bool Tree=false);
    // Runs where the shell's own interface may be used.
    FileSpot? FileSpotAt(PointTrail.Rest rest)
    {
        if(rest.Under is not {} under)return null;
        bool wall=Desktop.Wallpaper(under.Window);
        if(!wall && !Desktop.FolderWindow(under.Window))return null;
        var found=Desktop.ItemAt(rest.Spot,under.Window);
        string folder=wall?explorer.Place("desktop")??"":explorer.Views().FirstOrDefault(v=>v.Window==under.Window)?.Folder??"";
        if(found is {Tree:true} branch)return explorer.Place(branch.Name.ToLowerInvariant().Replace(" ","")) is {} known?new(known,null,true,false,true):null;
        if(folder=="")return null;
        if(found is not {} item)return new(folder,null,false,wall);
        string[] lists=wall?[folder,Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)]:[folder];
        return new(folder,ExplorerJobs.Shown(item.Name,lists.Where(Directory.Exists).SelectMany(Directory.EnumerateFileSystemEntries)),true,wall);
    }
    async Task<Conversation.Follow?> FileAt(string q,PointedWords.Move move,PointedWords.Places places,Desktop.Pointing first,PointTrail.Rest there,CancellationToken token)
    {
        Conversation.Follow? Say(string reply)=>new(q,Reply:reply);
        bool file=move.Object=="file";
        if(!Desktop.Wallpaper(first.Window) && !Desktop.FolderWindow(first.Window))return file?Say("I can move files from File Explorer or the desktop this way. I didn’t see one where you pointed first."):null;
        var (from,to)=await DirectTurns.Sta(()=>(FileSpotAt(places.This!),FileSpotAt(there))).WaitAsync(TimeSpan.FromSeconds(5),token);
        if(from is not {Named:true})return file?Say("I couldn’t tell which file you pointed at. Rest the mouse on its name while you say “"+move.This+"”."):null;
        if(from.Item==null)return Say("Two files there have the same name, or I can’t reach that one. Nothing was moved.");
        // "This" on a file, and a place that takes no files: the window is meant, unless the words say file.
        if(to==null || to.Named && to.Item!=null && !Directory.Exists(to.Item) && !file && to.Wallpaper)return file?Say("That place can’t take a file. Point at a folder, a File Explorer window or the desktop."):null;
        // Something is there, but not what it is: two of the same name, or a window on top of it.
        if(to.Named && to.Item==null && !to.Tree)return Say("I couldn’t tell which folder you pointed at second. Nothing was moved.");
        string folder=to.Item!=null && Directory.Exists(to.Item)?to.Item:to.Folder;
        if(folder.Equals(from.Item,StringComparison.OrdinalIgnoreCase))return Say("Both places are the same folder.");
        if(string.Equals(Path.GetDirectoryName(from.Item),folder,StringComparison.OrdinalIgnoreCase)){
            // Only the window can move within its own folder.
            return !file && !Desktop.Wallpaper(first.Window) && to.Item==null && there.Under?.Window!=first.Window?null:Say("It is already in that folder.");
        }
        // The empty desktop may also be the new place for the whole window.
        bool ask=!places.Exact || !PointedWords.Apart(places.This!,there,PointedWords.Near) || to.Tree || !file && to.Wallpaper && to.Item==null;
        return new(q,File:new(from.Item,folder,move.Copy,ask));
    }
    async Task<string> MovePointed(string q,PointedFile f,nint target,CancellationToken token)
    {
        var jobs=new ExplorerJobs(explorer,target);
        var one=new DirectRequest([new FileJob(f.Copy?FileVerb.Copy:FileVerb.Move)],[],[]);
        return await DirectRun(q,new(DirectStep.Other,one,0,jobs,null,null,""),()=>jobs.Pointed(f),token)??"I left it alone.";
    }
}
