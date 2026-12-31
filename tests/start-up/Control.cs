using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Speech.AudioFormat;
using System.Speech.Synthesis;
using System.Text;
using System.Threading;

namespace DrewOrbit;

// The start measurement for somebody's own PC. It starts the copies beside it one after the other on a hidden desktop, so
// nothing is seen or heard, and writes the middle times to result.txt. It reads the installed speech models and changes nothing.
internal static class StartControl{
    static readonly string here=Path.GetDirectoryName(Path.GetDirectoryName(Environment.ProcessPath!)!)!,result=Path.Combine(here,"result.txt");
    static void Say(string line){File.AppendAllText(result,line+"\r\n");}
    static readonly string[] kinds=["none","later","spoken"];
    internal static int Run(){
        File.WriteAllText(result,"");
        using var one=new Mutex(true,@"Local\Godview.StartSteps.Control",out bool first);if(!first)return 1;
        if(Why() is {} no){Say("NOT STARTED: "+no);return 1;}
        string data=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string? models=new[]{Path.Combine(data,"Godview","Models"),Path.Combine(data,"Drew Orbit","Models")}.FirstOrDefault(m=>Directory.Exists(Path.Combine(m,"voice")));
        if(models==null){Say("NOT STARTED: no speech models are installed here");return 1;}
        string work=Path.Combine(here,"work");
        if(Directory.Exists(work))Directory.Delete(work,true); // Its own, from a run that was cut off.
        string profile=Path.Combine(work,"profile","Godview");Directory.CreateDirectory(profile);
        // No opening: this is about the start, and the graphics card is left alone.
        File.WriteAllText(Path.Combine(profile,"preferences.json"),"{\"Opening\":{\"Start\":\"none\",\"Menu\":\"none\",\"Sound\":false}}");
        string words=Path.Combine(work,"words.wav");
        using(var voice=new SpeechSynthesizer()){voice.SetOutputToWaveFile(words,new SpeechAudioFormatInfo(16000,AudioBitsPerSample.Sixteen,AudioChannel.Mono));voice.Speak("What time is it?");}
        foreach(var (name,value) in new[]{("STEPS_QUIET","1"),("STEPS_MODELS",models),("STEPS_PROFILE",Path.Combine(work,"profile")),("STEPS_WORDS",words)})Environment.SetEnvironmentVariable(name,value);
        string[] copies=[..new[]{"before","now"}.Where(c=>File.Exists(Path.Combine(here,c,"Godview.exe")))];
        Say($"{Environment.ProcessorCount} processors, {EngineRest.FreeMemoryMiB()/1024.0:0} GB of memory free. Times in milliseconds after the click: middle (lowest to highest).");
        var all=new Dictionary<string,List<string[]>>();int bad=0;string? ended=null;
        nint desktop=CreateDesktop("GodviewStart",0,0,0,0x10000000,0);if(desktop==0)throw new Win32Exception();
        try{
            for(int round=0;round<=5 && ended==null;round++)foreach(string kind in kinds){
                if(ended!=null)break;
                // The other copy begins every second time, so neither is always the one after a rest.
                foreach(string copy in round%2==0?copies:copies.Reverse()){
                    if((ended=Why())!=null)break;
                    string[] lines=Start(copy,kind,Path.Combine(work,"steps.txt"));
                    foreach(string line in lines.Where(l=>l.Contains("FAIL"))){bad++;if(bad<=10)Say($"round {round} {copy} {kind}: {line}");}
                    string key=(round==0?"first":"again")+"|"+kind+"|"+copy;
                    if(!all.TryGetValue(key,out var list))all[key]=list=[];list.Add(lines);
                    Thread.Sleep(1500);
                }
            }
        }finally{CloseDesktop(desktop);try{Directory.Delete(work,true);}catch(Exception e) when(e is IOException or UnauthorizedAccessException){}}
        foreach(var (key,runs) in all.OrderBy(k=>k.Key.StartsWith("again")).ThenBy(k=>Array.IndexOf(kinds,k.Key.Split('|')[1]))){
            string[] names=[..runs[0].Select(Part).Where(p=>p.StartsWith("POINT") || p.StartsWith("reader") || p.StartsWith("request") || p.StartsWith("microphone")).Distinct()];
            var said=names.Select(n=>(Name:n,At:runs.Select(r=>r.FirstOrDefault(l=>l.StartsWith("STEP") && Part(l)==n)).Where(l=>l!=null).Select(l=>int.Parse(l!.Split(' ')[1],CultureInfo.InvariantCulture)).Order().ToArray())).Where(x=>x.At.Length>0);
            Say($"{key.Replace("|",", ")} ({runs.Count}): "+string.Join(" | ",said.Select(x=>$"{x.Name.Replace("POINT ","**")} {x.At[(x.At.Length-1)/2]} ({x.At[0]} to {x.At[^1]})")));
        }
        foreach(string copy in copies)if(all.TryGetValue("again|none|"+copy,out var runs)){
            Say($"Longest pieces of the last start, {copy}:");int last=0;
            foreach(string line in runs[^1].Where(l=>l.StartsWith("STEP") && !Part(l).StartsWith("reader"))){int at=int.Parse(line.Split(' ')[1],CultureInfo.InvariantCulture);if(at-last>=15 && !Part(line).StartsWith("answer"))Say($"  {at-last} ms, done at {at}: {Part(line)}");last=at;}
        }
        Say(ended!=null?"STOPPED: "+ended:bad>0?$"DONE, with {bad} problems":"DONE");
        return ended!=null || bad>0?2:0;
    }
    static string Part(string line)=>line.Split(' ',3) is [_,_,var name]?name:"";
    // Why it doesn't start, or stops before the next start.
    static string? Why(){
        if(File.Exists(Path.Combine(here,"stop.txt")))return "stop.txt is there";
        // One start with Godview open would share the processor and the speech models with it.
        if(Mutex.TryOpenExisting(@"Local\DrewOrbit.Main.2026",out var other)){other.Dispose();return "Godview is open. Quit it from its icon near the clock first";}
        if(SHQueryUserNotificationState(out int state)==0 && state is 2 or 3 or 4)return "a game, film or presentation fills a screen";
        if(System.Windows.Forms.SystemInformation.PowerStatus.PowerLineStatus==System.Windows.Forms.PowerLineStatus.Offline)return "the PC runs on battery";
        if(EngineRest.FreeMemoryMiB() is not >=4096)return "less than 4 GB of memory is free";
        return null;
    }
    static string[] Start(string copy,string kind,string file){
        File.Delete(file);
        string exe=Path.Combine(here,copy,"Godview.exe");
        var startup=new Startup{Size=Marshal.SizeOf<Startup>(),Desktop="GodviewStart"};
        if(!CreateProcess(exe,new StringBuilder($"\"{exe}\" --start-steps {kind} \"{file}\""+(kind=="spoken"?" --talk":"")),0,0,false,0,0,Path.GetDirectoryName(file)!,ref startup,out var made))return ["STEP 0 FAIL did not start: "+Marshal.GetLastWin32Error()];
        CloseHandle(made.Thread);
        try{
            using var app=Process.GetProcessById(made.Id);
            if(!app.WaitForExit(60000)){app.Kill();app.WaitForExit(10000);} // The copy that was started here.
        }catch(ArgumentException){} // It has already ended.
        finally{CloseHandle(made.Handle);}
        return File.Exists(file)?File.ReadAllLines(file):["STEP 0 FAIL wrote nothing"];
    }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct Startup{
        public int Size;public string? Reserved,Desktop,Title;public int X,Y,Width,Height,Columns,Rows,Fill,Flags;public short Show,Bytes;public nint Extra,In,Out,Error;
    }
    [StructLayout(LayoutKind.Sequential)] struct Made{public nint Handle,Thread;public int Id,ThreadId;}
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern nint CreateDesktop(string name,nint device,nint mode,uint flags,uint access,nint security);
    [DllImport("user32.dll")] static extern bool CloseDesktop(nint desktop);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool CreateProcess(string exe,StringBuilder command,nint process,nint thread,bool inherit,uint flags,nint environment,string folder,ref Startup startup,out Made made);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(nint handle);
    [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
}
