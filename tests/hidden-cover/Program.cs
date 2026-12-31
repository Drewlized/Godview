using System.Diagnostics;
using System.Text.RegularExpressions;
using DrewOrbit;

int passed=0;
void Check(bool ok,string name){if(!ok)throw new Exception(name);passed++;Console.WriteLine("PASS "+name);}
Check(HiddenCover.Left()==0,"nothing was hidden, so nothing waits");
HiddenCover.Note();int left=HiddenCover.Left();
Check(left is >60 and <=HiddenCover.Ms,"a copy right after hiding waits");
var clock=Stopwatch.StartNew();HiddenCover.Settle();
Check(clock.ElapsedMilliseconds>=left-2 && HiddenCover.Left()==0,"for the rest of the 85 ms");
clock.Restart();HiddenCover.Settle();Check(clock.ElapsedMilliseconds<20,"and only once");
// Every copy of the screen that can run while Godview is hidden has to wait first.
string src=Path.GetFullPath(args.Length>0?args[0]:"src");
string[] exempt=["OrbitMarks.cs","ScreenWatchTurn.cs"]; // A probe, and a check with its own way of hiding Godview.
foreach(string file in Directory.GetFiles(src,"*.cs")){
    var lines=File.ReadAllLines(file);string name=Path.GetFileName(file);
    if(exempt.Contains(name))continue;
    for(int i=0;i<lines.Length;i++){
        if(!Regex.IsMatch(lines[i],@"\w\.CopyFromScreen\("))continue;
        if(name=="Panorama.cs" && lines[i].Contains("g.CopyFromScreen(a.Location"))continue; // The steady recorder, which never hides Godview.
        Check(string.Concat(lines[Math.Max(0,i-9)..(i+1)]).Contains("HiddenCover.Settle()"),$"{name}:{i+1} waits before it copies the screen");
    }
}
Console.WriteLine(passed+" checks passed.");
