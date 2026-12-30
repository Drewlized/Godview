using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using DrewOrbit;

// Every step the app records must have words in Recent activity, or be listed
// here as an engine detail. A new step without either fails this check.
string[] quiet=["noise retry ","language check ","revised transcript discarded provisional decode",
    "full transcript selected","streaming transcript retained","interim characters=",
    "enabled","disabled"]; // The last two end "screen glow".
var folder=new DirectoryInfo(AppContext.BaseDirectory);
while(folder!=null && !File.Exists(Path.Combine(folder.FullName,"src/ActivitySummary.cs")))folder=folder.Parent;
if(folder==null)throw new Exception("Source folder not found");
var stages=new SortedSet<string>(StringComparer.Ordinal);
foreach(string file in Directory.GetFiles(Path.Combine(folder.FullName,"src"),"*.cs"))
    foreach(Match call in Regex.Matches(File.ReadAllText(file),@"\b(?:Flow\([\w.+ ]+,|TraceStep\()(?<args>[^;]*?)\);"))
        foreach(Match text in Regex.Matches(call.Groups["args"].Value,@"(?<lead>[+]\s*)?\$?""(?<s>[^""]*)"""))
            // Text after a plus is the middle of a step, not its start.
            if(!text.Groups["lead"].Success && text.Groups["s"].Value.Length>2)stages.Add(Regex.Replace(text.Groups["s"].Value,@"\{[^}]*\}","x"));
var missing=stages.Where(s=>ActivitySummary.Describe(s.EndsWith(' ')||s.EndsWith('=')?s+"x":s)=="" && !quiet.Contains(s)).ToArray();
foreach(string s in missing)Console.WriteLine("FAIL no words for: "+s);
bool many=stages.Count>50 && stages.Contains("follow-up declined at capacity") && stages.Contains("click before input");
Console.WriteLine((many?"PASS ":"FAIL ")+"read "+stages.Count+" recorded steps from the source");
// Private details never pass through.
bool plain=ActivitySummary.Describe("window private")=="Arranging a window" && ActivitySummary.Describe("site timeout Address https://private.invalid")=="" && ActivitySummary.Describe("something new")=="";
Console.WriteLine((plain?"PASS ":"FAIL ")+"details after a step are not shown");
if(missing.Length==0)Console.WriteLine("PASS every step has words");
return missing.Length==0 && many && plain?0:1;
