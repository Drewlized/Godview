// Reads WAV files with the app's own reader and prints: file, tab, words. The model is not in the repository.
// dotnet run -c Release -- <model folder> <threads> <verbatim|clean> <wav files or folders...>
using System.Diagnostics;
using DrewOrbit;

if(args.Length<4){Console.WriteLine("Usage: <model folder> <threads> <verbatim|clean> <wav files or folders>");return 2;}
var files=args.Skip(3).SelectMany(p=>Directory.Exists(p)?Directory.GetFiles(p,"*.wav").Order(StringComparer.Ordinal):(IEnumerable<string>)[p]).ToArray();
var load=Stopwatch.StartNew();
using var reader=new CohereReader(args[0],int.Parse(args[1]),args[2]=="clean");
Console.Error.WriteLine($"loaded in {load.ElapsedMilliseconds} ms");
if(reader.Read(new float[100])!="")throw new Exception("Too little sound must give no words.");
using(var stopped=new CancellationTokenSource()){
    stopped.Cancel();
    try{reader.Read(new float[16000],stopped.Token);throw new Exception("A cancelled reading must stop.");}catch(OperationCanceledException){}
}
var times=new List<(double Seconds,double Ms)>();
foreach(var file in files){
    var pcm=Wav(file);var watch=Stopwatch.StartNew();
    Console.WriteLine(Path.GetFileName(file)+"\t"+reader.Read(pcm));
    times.Add((pcm.Length/16000.0,watch.Elapsed.TotalMilliseconds));
}
foreach(var (from,to) in new[]{(0.0,2.5),(2.5,3.5),(3.5,7.0),(7.0,40.0)}){
    var t=times.Where(x=>x.Seconds>=from && x.Seconds<to).Select(x=>x.Ms).Order().ToArray();
    if(t.Length>0)Console.Error.WriteLine($"{from}-{to} s of sound: median {t[t.Length/2]:0} ms, slowest {t[^1]:0} ms, {t.Length} files");
}
Console.Error.WriteLine($"memory {Process.GetCurrentProcess().PeakWorkingSet64>>20} MB");
return 0;

static float[] Wav(string file){
    var b=File.ReadAllBytes(file);
    if(b.Length<44 || BitConverter.ToInt16(b,22)!=1 || BitConverter.ToInt32(b,24)!=CohereReader.Rate || BitConverter.ToInt16(b,34)!=16)throw new InvalidDataException(file+" is not 16 kHz mono 16 bit.");
    int at=12;
    while(System.Text.Encoding.ASCII.GetString(b,at,4)!="data")at+=8+BitConverter.ToInt32(b,at+4)+(BitConverter.ToInt32(b,at+4)&1);
    int size=Math.Min(BitConverter.ToInt32(b,at+4),b.Length-at-8)/2;
    var pcm=new float[size];
    for(int i=0;i<size;i++)pcm[i]=BitConverter.ToInt16(b,at+8+i*2)/32768f;
    return pcm;
}
