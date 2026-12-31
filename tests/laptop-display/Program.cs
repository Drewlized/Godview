using System.Drawing;
using System.Runtime.InteropServices;
using DrewOrbit;

int failed=0;
void Check(bool ok,string name){Console.WriteLine((ok?"PASS ":"FAIL ")+name);if(!ok)failed++;}
var left=new Desktop.Monitor(1,@"\\.\DISPLAY1",new(-1920,0,1920,1080),false);
var middle=new Desktop.Monitor(2,@"\\.\DISPLAY2",new(0,0,2560,1440),true);
var right=new Desktop.Monitor(3,@"\\.\DISPLAY3",new(2560,0,1920,1200),false);
Desktop.Monitor[] all=[left,middle,right];
void Windows(params (string device,bool builtIn)[] report)=>LaptopPanel.Read=()=>report.ToDictionary(r=>r.device,r=>r.builtIn);

Windows((left.Device,false),(middle.Device,false),(right.Device,true));
Check(LaptopPanel.Find(all)==(true,right),"a laptop on the right is found");
Windows((left.Device,true),(middle.Device,false),(right.Device,false));
Check(LaptopPanel.Find(all)==(true,left),"a laptop on the left is found");
Windows((left.Device,false),(middle.Device,false),(right.Device,false));
Check(LaptopPanel.Find(all)==(true,null),"a closed laptop does not become another display");
Windows((left.Device,true),(middle.Device,true),(right.Device,false));
Check(LaptopPanel.Find(all)==(true,null),"two built-in panels need a clearer name");
Windows();
Check(LaptopPanel.Find(all)==(false,null),"no answer from Windows keeps the old rule");
Windows((left.Device,false),(middle.Device,true));
Check(LaptopPanel.Find(all)==(false,null),"a display Windows did not describe keeps the old rule");
Check(new uint[]{6,11,13,0x80000000}.All(LaptopPanel.BuiltIn) && !new uint[]{0,4,5,10,12,15,17}.Any(LaptopPanel.BuiltIn),"cable types");
// Sizes documented for the Windows structures.
Check(Marshal.SizeOf<LaptopPanel.Route>()==72 && Marshal.SizeOf<LaptopPanel.Mode>()==64 && Marshal.SizeOf<LaptopPanel.SourceName>()==84,"structure sizes");
Check(Marshal.OffsetOf<LaptopPanel.Output>("Technology")==16 && Marshal.OffsetOf<LaptopPanel.Route>("Output")==20,"cable type position");
Console.WriteLine(failed==0?"All passed":failed+" failed");
return failed==0?0:1;
