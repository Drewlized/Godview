using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// Compiled only into the copy made by StartUp.ps1. Says when each piece of the start was reached, counted from
// the moment Windows started the program. The last one is the moment the microphone would be opened.
internal static class Marks{
    static readonly DateTime began=Process.GetCurrentProcess().StartTime.ToUniversalTime();
    static readonly List<string> seen=[];
    internal static void Now(string what){
        double ms=(DateTime.UtcNow-began).TotalMilliseconds;
        lock(seen){
            if(seen.Any(s=>s.StartsWith(what+"=")))return;
            seen.Add($"{what}={ms:0}");
            string? file=Environment.GetEnvironmentVariable("GODVIEW_MARKS");
            // One write at the end, so that writing doesn't slow the start.
            if(file!=null && seen.Any(s=>s.StartsWith(Environment.GetCommandLineArgs().Contains("--talk")?"hears=":"reader ready=")) && seen.Any(s=>s.StartsWith("shown=")))File.WriteAllLines(file,seen);
        }
    }
    internal static async Task Install(){
        foreach(string part in new[]{"vad","zipformer-en","parakeet"}){await ModelInstaller.InstallComponentAsync(part,null,CancellationToken.None);Console.WriteLine("installed "+part);}
        await ModelInstaller.InstallWhisperAsync("tiny.en",null,CancellationToken.None); // Without it, a click on the program waits for the setup and loads nothing.
    }
}
