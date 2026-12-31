using System.Text;
namespace DrewOrbit;
// How long the end of a sentence takes to be noticed, and whether a pause inside it cuts it in two.
// kind, pause in ms, voice, parts, ms from the last sound to the end, ms to the first look at the whole sentence, smart-turn, the parts
static class Waits{
    internal static readonly List<(long At,float Score)> Scores=new();
    internal static void Run(string file){
        using var log=new StreamWriter(file);
        int part=int.Parse(Environment.GetEnvironmentVariable("PART")??"0"),parts=int.Parse(Environment.GetEnvironmentVariable("PARTS")??"1"),n=0;
        foreach(var line in File.ReadAllLines(Path.Combine(AppContext.BaseDirectory,"waits.txt")).Where(l=>l.Contains('|') && l[0]!='#')){
            var f=line.Split('|');
            foreach(int who in new[]{2,16,21,34})foreach(int pause in f[1].Contains('…')?new[]{0,400,600,800}:f[1].Contains('^')?new[]{400,600,800}:new[]{0}){
                if(n++%parts!=part)continue;
                var pcm=new List<float>();var pieces=f[1].Split('…');
                int mark=f[1].IndexOf('^');
                // Said in one breath, with silence put in at the quietest spot near the mark, so the voice still says that more is coming.
                if(mark>=0){
                    var whole=Speaker.Line(f[1].Replace("^",""),who);int near=(int)((long)whole.Length*mark/(f[1].Length-1)),best=near;double least=1e9;
                    for(int at=Math.Max(400,near-6400);at<Math.Min(whole.Length-400,near+6400);at+=80){double e=0;for(int i=at-400;i<at+400;i++)e+=whole[i]*whole[i];if(e<least){least=e;best=at;}}
                    pcm.AddRange(whole[..best]);pcm.AddRange(new float[pause*16]);pcm.AddRange(whole[best..]);
                }
                else if(pause==0)pcm.AddRange(Speaker.Line(f[1].Replace("… ",""),who));
                else{pcm.AddRange(Speaker.Line(pieces[0].Trim(),who));pcm.AddRange(new float[pause*16-1600]);pcm.AddRange(Speaker.Line(pieces[1].Trim(),who));}
                Scores.Clear();Popup.Lead=16000;long began=Clock.Now;
                var p=Popup.Hear(pcm.ToArray(),.15f,n);
                long end=began+1000+pcm.Count/16-50;
                var finals=p.Seen.Where(s=>s.Final && s.Words.Trim()!="").ToArray();
                long last=finals.Length>0?finals[^1].At:0;
                log.WriteLine(string.Join('\t',f[0],pause,who,finals.Length,finals.Length==0?"":(last-end).ToString(),p.Seen.Where(s=>!s.Final).Select(s=>s.At-end).DefaultIfEmpty(0).Last(),
                    string.Join(" ",Scores.Select(s=>(s.At-end)+":"+s.Score.ToString("0.00"))),string.Join(" / ",finals.Select(x=>(x.At-end)+" "+x.Words)),string.Join(" / ",p.Ran)));log.Flush();
            }
        }
    }
}
