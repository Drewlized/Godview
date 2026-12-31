using System.Text.RegularExpressions;
// Reads the app's source and lists every place that can put a picture, a sound or a video in a file. A new one fails here until somebody
// has looked at it and added it below. The run on real Windows (tests/real-session) checks the disk itself.
string src=Path.GetFullPath(args.Length>0?args[0]:Path.Combine(AppContext.BaseDirectory,"../../../../../src"));
// Only what the person asked for: "take a screenshot", an edited picture, a made picture.
string[] allowed=["StudioTasks.cs|b.Save(path,ImageFormat.Png)","StudioTasks.cs|b.Save(file,ImageFormat.Png)","AreaPick.cs|cut.Save(path,ImageFormat.Png)"];
// Looked at: these make a picture or a clip in memory only. What the person said yes to is saved by Desktop.KeepShot.
string[] memory=["ShotTake.cs|MediaTranscoder","CameraLook.cs|MediaCapture","InsideFile.cs|BitmapEncoder"];
// Checks that a developer starts by hand, never part of a session.
string[] checks=["Verify.cs","LocalChecks.cs","FieldTrial.cs","SpeechAudit.cs","VirtualPointerTest.cs"];
var picture=new Regex(@"\w[\w.!)(?]*\.Save\((?<to>[^,;()]+),\s*(?<format>[\w.]*ImageFormat\.\w+|format)\)");
var sound=new Regex(@"WaveFileWriter|MediaFoundationEncoder|CreateWaveFile|LameMP3|OpusOgg|MediaCapture\b|MediaTranscoder|VideoWriter|AviWriter|Graphics\.Capture\.\w*Encoder|SetOutputToWaveFile|EncodeToMp3|BitmapEncoder|AudioFileOutput|MediaRecording|StartRecordTo");
int failed=0,streams=0,asked=0,files=0;
foreach(string file in Directory.EnumerateFiles(src,"*.cs",SearchOption.AllDirectories).Where(f=>!Regex.IsMatch(f,@"[\\/](?:bin|obj)[\\/]"))){
    string name=Path.GetFileName(file),text=File.ReadAllText(file);files++;if(checks.Contains(name))continue;
    foreach(Match m in picture.Matches(text)){
        string to=m.Groups["to"].Value.Trim();
        // Into memory is fine: the variable must be a MemoryStream in the same file.
        if(Regex.IsMatch(text,$@"\b{Regex.Escape(to)}\s*=\s*new (?:System\.IO\.)?MemoryStream|MemoryStream {Regex.Escape(to)}\b")){streams++;continue;}
        if(allowed.Any(a=>a.Split('|')[0]==name && Regex.Replace(m.Value,@"\s","").EndsWith(a.Split('|')[1]))){asked++;continue;}
        failed++;Console.WriteLine($"LOOK {name}: {m.Value}");
    }
    foreach(Match m in sound.Matches(text)){if(memory.Contains(name+"|"+m.Value) && text.Contains("InMemoryRandomAccessStream")){streams++;continue;}failed++;Console.WriteLine($"LOOK {name}: {m.Value}");}
}
if(files<100){failed++;Console.WriteLine("The source was not found");}
if(asked!=allowed.Length){failed++;Console.WriteLine($"{asked} of {allowed.Length} known places were found, so the search may be blind");}
Console.WriteLine($"{(failed==0?"PASS":"FAILED")} {files} files: {streams} pictures only in memory, {asked} saved because the person asked, {failed} to look at");return failed==0?0:1;
