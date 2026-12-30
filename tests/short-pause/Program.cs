using System.Diagnostics;
using DrewOrbit;

int passed=0;
void Check(bool ok,string name){if(!ok)throw new Exception(name);passed++;Console.WriteLine("PASS "+name);}
long Time(Func<bool> ready,int limit=140){var c=Stopwatch.StartNew();ShortPause.Wait(ready,limit,default);return c.ElapsedMilliseconds;}
int looks=0;
long quick=Time(()=>{looks++;return true;});
Check(looks==2 && quick is >=35 and <100,$"ready at once goes on after two looks ({quick} ms)");
long never=Time(()=>false);Check(never is >=138 and <200,"never ready waits as long as the old pause");
looks=0;Time(()=>++looks is 1 or 3 or 4);Check(looks==4,"one lucky look is not enough");
Check(Time(()=>throw new InvalidOperationException())>=138,"a busy page counts as not ready");
using var stop=new CancellationTokenSource(30);bool canceled=false;var clock=Stopwatch.StartNew();
try{ShortPause.Wait(()=>false,5000,stop.Token);}catch(OperationCanceledException){canceled=true;}
Check(canceled && clock.ElapsedMilliseconds<500,"stop ends it");
Console.WriteLine(passed+" checks passed.");
