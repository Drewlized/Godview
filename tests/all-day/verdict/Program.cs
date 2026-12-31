using AllDay;

// Made-up runs with a known truth. Each one is repeated with 200 different random numbers, because a rule
// that works for one lucky run proves nothing.
const int Runs=200;
int passed=0,failed=0;
void Check(bool ok,string name){if(ok)passed++;else failed++;Console.WriteLine((ok?"PASS ":"FAIL ")+name);}
double Noise(Random r)=>Math.Sqrt(-2*Math.Log(1-r.NextDouble()))*Math.Cos(2*Math.PI*r.NextDouble());

// 60 samples over 3,000 rounds, as in one ordinary job.
int Caught(double limit,Func<int,Random,double> value,int samples=60,int every=50)=>Enumerable.Range(0,Runs).Count(seed=>{
    var r=new Random(seed);
    var run=Enumerable.Range(1,samples).Select(i=>new Sample(i*every,new Dictionary<string,double>{["x"]=value(i*every,r)})).ToArray();
    return Verdict.Judge(run,[],[new("x",limit)])[0].Outcome==Outcome.Fail;
});
void Leak(string name,double limit,Func<int,Random,double> value){int n=Caught(limit,value);Check(n>=Runs*.98,$"caught: {name} ({n} of {Runs})");}
void Quiet(string name,double limit,Func<int,Random,double> value){int n=Caught(limit,value);Check(n<=Runs*.01,$"left alone: {name} ({n} of {Runs} failed)");}

Leak("one handle in 20 rounds",25,(n,r)=>900+n/20+6*Noise(r));
Leak("40 KB of memory a round",15,(n,r)=>220+n*.04+4*Noise(r));
Leak("a thread that stays behind every 100 rounds",4,(n,r)=>45+n/100+1.5*Noise(r));
Leak("a leak under a sawtooth",15,(n,r)=>220+n*.04+n%400*.05+2*Noise(r));
Leak("a leak that starts after a big warm-up",25,(n,r)=>900+300*(1-Math.Exp(-n/150d))+n/20+6*Noise(r));
Quiet("noise only",15,(n,r)=>220+12*Noise(r));
Quiet("noise with wild single samples",15,(n,r)=>220+5*Noise(r)+(r.NextDouble()<.05?400:0));
foreach(double when in new[]{.25,.4,.5,.6,.8,.95})
    Quiet($"one step of 200 at {when*100:0}% of the run",15,(n,r)=>220+(n>3000*when?200:0)+4*Noise(r));
foreach(int period in new[]{120,400,900,1300})
    Quiet($"a sawtooth of 60 with a period of {period} rounds",15,(n,r)=>220+60d*(n%period)/period+3*Noise(r));
Quiet("growth that ends with the warm-up",25,(n,r)=>900+400*(1-Math.Exp(-n/120d))+5*Noise(r));
Quiet("steady growth under the limit",25,(n,r)=>900+n*.012+2*Noise(r));
Quiet("a number that falls",15,(n,r)=>400-n*.05+3*Noise(r));

// Answer times: three kinds of request, one of each kind in every six rounds.
int Slow(Func<int,Random,double> ms,Func<int,Random,double>? yard=null)=>Enumerable.Range(0,Runs).Count(seed=>{
    var r=new Random(seed);
    var run=Enumerable.Range(1,60).Select(i=>new Sample(i*50,new Dictionary<string,double>())).ToArray();
    var answers=Enumerable.Range(1,3000).Where(n=>n%6==0).Select(n=>new Answer(n,"short",ms(n,r))).ToList();
    if(yard!=null)answers.AddRange(Enumerable.Range(1,60).Select(i=>new Answer(i*50,Verdict.Yardstick,yard(i*50,r))));
    return Verdict.Judge(run,answers,[]).Any(f=>f.Outcome==Outcome.Fail);
});
double Usual(Random r,double middle)=>middle*Math.Exp(.25*Noise(r));
void Slower(string name,Func<int,Random,double> ms){int n=Slow(ms);Check(n>=Runs*.98,$"caught: {name} ({n} of {Runs})");}
void Same(string name,Func<int,Random,double> ms,Func<int,Random,double>? yard=null){int n=Slow(ms,yard);Check(n<=Runs*.01,$"left alone: {name} ({n} of {Runs} failed)");}
Slower("answers that take twice as long at the end",(n,r)=>Usual(r,150)*(1+n/3000d));
Slower("only one answer in five gets slower and slower",(n,r)=>Usual(r,150)+(r.Next(5)==0?n*.5:0));
Same("times that only vary",(n,r)=>Usual(r,150));
Same("a slow minute in the middle",(n,r)=>Usual(r,150)*(n is >1400 and <1700?4:1));
Same("a slow minute near the end",(n,r)=>Usual(r,150)*(n is >2600 and <2750?4:1));
Same("rare very slow answers all day",(n,r)=>Usual(r,150)+(r.NextDouble()<.02?3000:0));
Same("a few milliseconds more on a fast answer",(n,r)=>Usual(r,8)*(1+n/3000d));
Same("times that rise and fall",(n,r)=>Usual(r,150)*(1+.5*(n%500)/500d));
Same("a computer that gets slower itself",(n,r)=>Usual(r,150)*(1+n/3000d),(n,r)=>20*(1+n/3000d)*(1+.03*Noise(r)));

// Too little is said to be too little.
var brief=Verdict.Judge([new(1,new Dictionary<string,double>{["x"]=1}),new(2,new Dictionary<string,double>{["x"]=1})],[new(2,"short",5)],[new("x",1)]);
Check(brief.All(f=>f.Outcome==Outcome.TooShort) && Verdict.Report(brief).Code==2,"a short run is not called good");
Check(Caught(15,(n,r)=>n,60,10)==0 && Verdict.Growth(new("x",1),[..Enumerable.Range(0,60).Select(i=>(i*10d,(double)i))]).Outcome==Outcome.TooShort,"600 rounds are too few to judge growth");
Check(Verdict.Growth(new("x",1),[..Enumerable.Range(0,60).Select(i=>(i*100d,0d))]).Outcome==Outcome.TooShort,"a number that is always 0 was not measured");
Check(Verdict.Judge([],[],[new("x",1)])[0].Outcome==Outcome.TooShort,"an empty run is not called good");
Check(Math.Abs(Verdict.Slope([(0,0),(1,2),(2,4),(3,900),(4,8)])-2)<.5,"one wild point does not move the slope");
var ends=Verdict.Report([new("a",Outcome.Ok,"a"),new("b",Outcome.Fail,"b")]);
Check(ends.Code==1 && ends.Lines[0]=="FAIL b" && ends.Lines[^1].StartsWith("VERDICT failed"),"a failure comes first in the report");
Console.WriteLine($"{passed} passed, {failed} failed.");
return failed==0?0:1;
