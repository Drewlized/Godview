using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

public static partial class Desktop
{
    /// <summary>The chosen files in the visible File Explorer tab. Null when another program is in front, or when it can't be told.</summary>
    internal static string[]? ChosenFiles(IntPtr h)
    {
        if(h==IntPtr.Zero || Target(h)!=h || ProcessName(Check(h))!="explorer")return null;
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!)!;
        var views=new List<object>();var tabs=new List<(string,string)>();
        foreach(dynamic window in shell.Windows()){
            if((long)window.HWND!=h.ToInt64())continue;
            dynamic view=window.Document;
            views.Add((object)view);tabs.Add(((string)view.Folder.Title,(string)view.Folder.Self.Path));
        }
        if(views.Count==0 || VisibleExplorerTab(Name(h),tabs.ToArray()) is var visible && visible<0)return null;
        dynamic chosen=((dynamic)views[visible]).SelectedItems();
        var found=new List<string>();
        for(int i=0;i<(int)chosen.Count && i<3;i++){
            string path=chosen.Item(i).Path;
            // A drive on this PC. A file from the network could change or vanish while a program works on it.
            if(!Path.IsPathFullyQualified(path) || path.StartsWith(@"\\",StringComparison.Ordinal) || !File.Exists(path))path="";
            found.Add(path);
        }
        return found.ToArray();
    }
    /// <summary>A program that can make a title itself is in front. Then "make a 3D title" is about that program. Store apps such as Paint 3D share one name.</summary>
    internal static bool MakesTitles(IntPtr h)
    {
        if(h==IntPtr.Zero)return false;
        GetWindowThreadProcessId(h,out uint pid);
        return TitleProgram(ProcessName(pid));
    }
    internal static bool TitleProgram(string name)=>name.ToLowerInvariant() is "powerpnt" or "winword" or "excel" or "onenote" or "mspub" or "visio" or "mspaint" or "paintstudio.view" or "applicationframehost"
        or "photoshop" or "illustrator" or "afterfx" or "shotcut" or "resolve" or "krita" or "inkscape" || name.StartsWith("gimp",StringComparison.OrdinalIgnoreCase) || name.StartsWith("adobe premiere",StringComparison.OrdinalIgnoreCase);
}

public partial class Popup
{
    /// <summary>
    /// One job on the picture, video or Blender file that is chosen in File Explorer. No question: the original is only
    /// read, and the result is a new file beside it. ORBIT_CREATIVE=0 switches it off.
    /// </summary>
    async Task<string?> CreativeTurn(string q,IntPtr target,CancellationToken token,int traceId)
    {
        // The words alone rule out nearly every other request, so the folder is not even looked at.
        if(!ImageJobs.On || Intent.IsDiscussion(q) || CreativeWords.Read(q)==null && VideoWords.Read(q)==null)return null;
        string[]? files;
        try{files=await Task.Run(()=>Desktop.ChosenFiles(target),token).WaitAsync(TimeSpan.FromSeconds(4),token);}
        catch(Exception e) when(!token.IsCancellationRequested && e is TimeoutException or InvalidOperationException or System.Runtime.InteropServices.COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException){files=null;}
        if(CreativePlan.Make(q,files,BlenderJobs.Ready && !Desktop.MakesTitles(target)) is not {} plan)return null;
        if(plan.Ask!="")return plan.Ask;
        await TaskCheckpoint(token);RequireReadyToDispatch();State(2,"Acting");
        Flow(traceId,"creative "+(plan.Picture?.Kind.ToString()??plan.Video!.Kind.ToString()));
        if(plan.Picture is {} picture){
            Thread(q,"Working on a copy of your picture…");
            return (await ImageJobs.Run(picture,plan.Files![0],Path.Combine(AppPaths.LocalDataRoot,"DrewOrbit","creative"),token)).Text;
        }
        var video=plan.Video!;
        Thread(q,video.Blender?"Blender is working. This can take a few minutes…":"Working on a copy of your video…");
        var done=video.Blender?await BlenderJobs.Run(video,plan.Files!.FirstOrDefault(),video.Kind==VideoKind.BlendTitle?Environment.GetFolderPath(Environment.SpecialFolder.MyPictures):null,token)
            :await VideoJobs.Run(video,plan.Files![0],plan.Files!.ElementAtOrDefault(1),token);
        return done.Say;
    }
}
