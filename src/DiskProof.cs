using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DrewOrbit;

// Looks at names and times in the person's usual folders, never inside a file.
internal static class DiskProof{
    static readonly string[] partial=[".crdownload",".part",".partial",".tmp",".download",".opdownload"];

    internal static Proof Look(DiskQuestion asked,IReadOnlyList<string> documents,string downloads){
        try{
            if(asked.Outcome=="download"){
                // Browsers can copy the server's old change time, so the creation time counts.
                var fresh=new DirectoryInfo(downloads).EnumerateFiles().Where(f=>Newer(f.CreationTimeUtc,asked.Since)).ToArray();
                if(fresh.Any(f=>partial.Contains(f.Extension,StringComparer.OrdinalIgnoreCase)))return Proof.Missing;
                return fresh.Length>0?Proof.Seen:Proof.Unknown;
            }
            if(asked.File=="" || asked.File.IndexOfAny(['\\','/',':','*','?','"','<','>','|'])>=0)return Proof.Unknown;
            foreach(string folder in documents.Where(Directory.Exists))
                // The title can leave out the extension: "Report - Word".
                foreach(var file in new DirectoryInfo(folder).EnumerateFiles(asked.File+"*"))
                    if((file.Name.Equals(asked.File,StringComparison.OrdinalIgnoreCase) || Path.GetFileNameWithoutExtension(file.Name).Equals(asked.File,StringComparison.OrdinalIgnoreCase)) &&
                       !partial.Contains(file.Extension,StringComparer.OrdinalIgnoreCase) && Newer(file.LastWriteTimeUtc,asked.Since))return Proof.Seen;
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException or ArgumentException){}
        return Proof.Unknown;
    }
    static bool Newer(DateTime time,DateTime since)=>time>=since && time<=DateTime.UtcNow.AddMinutes(1);
}
