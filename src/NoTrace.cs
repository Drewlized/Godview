using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>What a crash would leave behind: Windows' own report of it, and work files that nobody could delete any more.</summary>
internal static class NoTrace
{
    // WER_FAULT_REPORTING_FLAG_NOHEAP. The heap holds the words that were heard, read and typed, and Windows can send its report away.
    [DllImport("kernel32.dll")] static extern int WerSetFlags(uint flags);
    internal static void Begin()
    {
        try{WerSetFlags(1);}catch(Exception e)when(e is EntryPointNotFoundException or DllNotFoundException){}
        _=Task.Run(()=>Sweep(Path.GetTempPath(),DateTime.UtcNow));
    }
    static readonly Regex Work=new(@"^(?:Godview-art-.+|godview-video-.+|slides-[0-9a-f]{32}|godview-[0-9a-f]{32}\.(?:png|pdf))$",RegexOptions.CultureInvariant);
    /// <summary>Work files from a run that ended in the middle: descriptions of pictures, charts, copies of slides and videos.
    /// Only names that GODVIEW gives, only after a day, and never through a link to another place.</summary>
    internal static int Sweep(string folder,DateTime now)
    {
        int gone=0;
        try{
            foreach(var entry in new DirectoryInfo(folder).EnumerateFileSystemInfos("*odview-*"))Drop(entry);
            foreach(var entry in new DirectoryInfo(folder).EnumerateDirectories("slides-*"))Drop(entry);
        }catch(Exception e)when(e is IOException or UnauthorizedAccessException){}
        return gone;
        void Drop(FileSystemInfo entry){
            if(!Work.IsMatch(entry.Name) || entry is DirectoryInfo==(Path.GetExtension(entry.Name) is ".png" or ".pdf") || (entry.Attributes&FileAttributes.ReparsePoint)!=0 || now-entry.LastWriteTimeUtc<TimeSpan.FromDays(1))return;
            try{if(entry is DirectoryInfo d)d.Delete(true);else entry.Delete();gone++;}
            catch(Exception e)when(e is IOException or UnauthorizedAccessException){}
        }
    }
}
