using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using DrewOrbit;

/// <summary>The same code with a real llama-server: lines of app, request and the right skill or "none".</summary>
static class RealModel
{
    internal static async Task<int> Run(string url,string file)
    {
        // The model is on this machine, so no proxy.
        using var http=new HttpClient(new SocketsHttpHandler{UseProxy=false}){Timeout=TimeSpan.FromMinutes(5)};
        int right=0,none=0,wrong=0,extra=0,wishes=0,others=0,phrase=0,phraseWrong=0;
        var times=new List<double>();
        var rows=File.ReadLines(file).Where(l=>l.Trim()!="" && l[0]!='#').Select(l=>l.Split('\t')).OrderBy(r=>r[0],StringComparer.Ordinal);
        foreach(var row in rows){
            string[] front=row[0]==""?[]:[row[0]],want=row[2].Split('|');
            string said="";
            async Task<string> Ask(string instructions,string prompt,string grammar,CancellationToken token)
            {
                var body=new{model="local",messages=new[]{new{role="system",content=instructions},new{role="user",content=prompt}},temperature=0.0,max_tokens=40,grammar,cache_prompt=true};
                using var answer=await http.PostAsJsonAsync(url+"/v1/chat/completions",body,token);
                answer.EnsureSuccessStatusCode();
                using var json=JsonDocument.Parse(await answer.Content.ReadAsStringAsync(token));
                string text=json.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString()!;
                said+=(said==""?"":" ")+text;
                return text;
            }
            // A phrase that fits comes first in the app too. Then no model is asked.
            var clock=Stopwatch.StartNew();
            string got,how;
            if(SkillFinder.Find(row[1],front) is {} fixedPhrase){got=fixedPhrase.Skill.Id;how="phrase";phrase++;if(!want.Contains(got))phraseWrong++;}
            else{
                var r=await SkillPick.Pick(row[1],front,Ask,()=>Task.FromResult(true),default,300000);
                got=r.Asks?r.Skill!.Id:"none";how=r.No+" "+r.Skill?.Id;
                if(said!="")times.Add(clock.Elapsed.TotalSeconds);
                if(r.No is PickNo.Failed or PickNo.TooSlow)Console.WriteLine("  TROUBLE "+row[1]);
            }
            var likely=SkillFinder.Likely(row[1],front).Select(s=>s.Id);
            if(want.Contains("none")){others++;if(got!="none"){extra++;Say("EXTRA");}else if(how.EndsWith('.')||how.StartsWith("Unsure"))Say("saved");}
            else{
                wishes++;
                if(want.Contains(got))right++;
                else if(got=="none"){none++;Say("none ");}
                else{wrong++;Say("WRONG");}
            }
            void Say(string what)=>Console.WriteLine($"  {what} {row[0]} | {row[1]} ({row[2]}) -> {got} [{how}] {said} likely: {string.Join(", ",likely)}");
        }
        times.Sort();
        Console.WriteLine($"{Path.GetFileName(file)}: right {right}, none {none}, wrong {wrong} of {wishes}; for requests no skill does {extra} of {others}; by phrase {phrase} (wrong {phraseWrong}); median {(times.Count==0?0:times[times.Count/2]):0.0} s, longest {(times.Count==0?0:times[^1]):0.0} s over {times.Count}");
        return 0;
    }
}
