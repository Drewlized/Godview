using DrewOrbit;
using System.Text;
// The kind of a speech model, read from the notes at the end of its file. With a path, it reads that file.
if(args.Length>0){Console.WriteLine($"'{ReaderKind.Of(args[0])}'");return 0;}
int failed=0;string file=Path.GetTempFileName();
void Check(string what,byte[] content,string kind){File.WriteAllBytes(file,content);bool good=ReaderKind.Of(file)==kind;if(!good)failed++;Console.WriteLine((good?"PASS ":"FAIL ")+what);}
byte[] B(string s)=>Encoding.Latin1.GetBytes(s);
byte[] Note(string kind)=>[..B("r"),(byte)(kind.Length+14),..B("\n\nmodel_type\x12"),(byte)kind.Length,..B(kind),..B("r\f\n\aversion\x12\x01"),..B("1")];
Check("the shipped kind is recognised",[..new byte[9000],..Note("zipformer2")],"zipformer2");
Check("an older kind is left to the library",[..new byte[9000],..Note("zipformer")],"");
Check("a kind whose name only starts the same is left to the library",[..new byte[9000],..Note("zipformer2x")],"");
Check("a file without notes",new byte[9000],"");Check("a very short file",[1,2],"");Check("an empty file",[],"");
Check("the name somewhere in the middle of the file doesn't count",[..Note("zipformer2"),..new byte[9000]],"");
File.Delete(file);bool gone=ReaderKind.Of(file)=="";if(!gone)failed++;Console.WriteLine((gone?"PASS ":"FAIL ")+"a missing file");
Console.WriteLine(failed==0?"All passed.":failed+" failed.");return failed;
