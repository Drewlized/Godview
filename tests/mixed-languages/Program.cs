using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Whisper.net;

// Usage: MixedLanguages <large-v3-turbo file> <sound folder> [language, or auto+ for the hint] [part/parts]
var lines=File.ReadAllLines(Path.Combine(AppContext.BaseDirectory,"../../../cases.tsv")).Where(l=>l!="" && l[0]!='#').Select(l=>l.Split('\t')).ToArray();
string lang=args.Length>2?args[2]:"auto";bool hint=lang.EndsWith('+');lang=lang.TrimEnd('+');var part=(args.Length>3?args[3]:"0/1").Split('/').Select(int.Parse).ToArray();int turn=0;
static string Plain(string s)=>string.Concat(s.ToLowerInvariant().Normalize(NormalizationForm.FormD).Where(c=>CharUnicodeInfo.GetUnicodeCategory(c)!=UnicodeCategory.NonSpacingMark));
using var model=WhisperFactory.FromPath(args[0],new WhisperFactoryOptions{UseGpu=false});
int all=0,whole=0,wanted=0,heard=0;
foreach(var line in lines)foreach(string who in new[]{"woman","man"}){
    if(turn++%part[1]!=part[0])continue;
    var data=MemoryMarshal.Cast<byte,float>(File.ReadAllBytes(Path.Combine(args[1],$"{line[0]}.{who}.f32"))).ToArray();
    var clock=System.Diagnostics.Stopwatch.StartNew();string text=await ReadWhisper(model,data,lang,1500,default,manner:hint?Hint:null);string plain=" "+Plain(text)+" ";
    var missed=line[2].Split(';').Where(w=>!plain.Contains(Plain(w))).ToArray();int words=line[2].Split(';').Length;
    all++;wanted+=words;heard+=words-missed.Length;if(missed.Length==0)whole++;
    var took=clock.Elapsed.TotalSeconds;Console.WriteLine($"{(missed.Length==0?"PASS":"FAIL")} {line[0]} {who}: {line[1]} -> {text} ({took:0} s){(missed.Length>0?"  missed "+string.Join(", ",missed):"")}");
}
Console.WriteLine($"{lang}{(hint?"+":"")}: {whole} of {all} whole, {heard} of {wanted} key words");
partial class Program{const string Hint="Open YouTube y busca recetas de paella. Ouvre Chrome, please. Apri Spotify and play some music. Haz clic en Save.";}
