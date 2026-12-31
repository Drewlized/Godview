// Usage: dotnet run --project tests/voice-profile -- <folder of the built app>
// What the voice filter makes of a saved voice that is missing, held, refused or damaged. No voice is used.
using System.Reflection;
using System.Runtime.Loader;
int failed=0,passed=0;
void Check(bool ok,string what){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+what);}}
string folder=Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving+=(c,n)=>{string f=Path.Combine(folder,n.Name+".dll");return File.Exists(f)?c.LoadFromAssemblyPath(f):null;};
var read=Assembly.LoadFrom(Path.Combine(folder,"Godview.dll")).GetType("DrewOrbit.SpeakerFilter",true)!.GetMethod("Read",BindingFlags.Static|BindingFlags.NonPublic)!;
float[]? Read(Func<byte[]> bytes)=>(float[]?)read.Invoke(null,[bytes]);
byte[] Voice(float size){var p=new float[256];p[3]=size;var b=new byte[1024];Buffer.BlockCopy(p,0,b,0,1024);return b;}
Check(Read(()=>Voice(1)) is {Length:256},"a good one is used");
Check(Read(()=>throw new FileNotFoundException())==null && Read(()=>throw new DirectoryNotFoundException())==null,"none trained: the filter is off");
int tries=0;Check(Read(()=>++tries<3?throw new IOException("held by another program"):Voice(1)) is {Length:256} && tries==3,"held for a moment: tried again");
Check(Read(()=>throw new IOException("held"))  is {Length:0},"held for good: nobody gets through");
Check(Read(()=>throw new UnauthorizedAccessException()) is {Length:0},"refused by Windows: nobody gets through");
Check(Read(()=>throw new System.Security.Cryptography.CryptographicException()) is {Length:0},"from another account: nobody gets through");
foreach(var (bytes,what) in new[]{(Array.Empty<byte>(),"empty"),(new byte[1024],"all zero"),(Voice(9),"too strong"),(Voice(float.NaN),"not a number"),(new byte[3],"cut off")})
    Check(Read(()=>bytes) is {Length:0},what+": nobody gets through");
Console.WriteLine($"{passed} passed, {failed} failed");
return failed==0?0:1;
