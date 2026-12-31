using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using DrewOrbit;

int bad=0;
void Is(string what,bool ok){Console.WriteLine((ok?"ok    ":"WRONG ")+what);if(!ok)bad++;}
static bool Until(Func<bool> done){for(int i=0;i<200 && !done();i++)Thread.Sleep(10);return done();}

Is("an answer comes through",InTime.Ask(1,1000,()=>"yes",out var word) && word=="yes");
Is("and nothing stays open",InTime.Open==0);

// A program that hangs, asked sixty times: one hour with a request every minute.
var free=new ManualResetEventSlim();int asked=0,inside=0;
string? Hangs(){Interlocked.Increment(ref asked);Interlocked.Increment(ref inside);free.Wait();Interlocked.Decrement(ref inside);return "late";}
var clock=Stopwatch.StartNew();
bool any=Enumerable.Range(0,60).Select(_=>InTime.Ask(2,60,Hangs,out string? _)).ToArray().Any(x=>x);
Is($"a program that hangs never answers, and holds {inside} threads after 60 requests, not 60",!any && asked==InTime.Most && inside==InTime.Most && InTime.Open==InTime.Most);
Is($"later requests don't wait for it ({clock.ElapsedMilliseconds} ms for 60)",clock.ElapsedMilliseconds<1500);
Is("another window is still asked",InTime.Ask(3,1000,()=>7,out int seven) && seven==7);
free.Set();
Is("when it answers again, nothing stays behind",Until(()=>InTime.Open==0));
Is("and it is asked again",InTime.Ask(2,1000,()=>"back",out var back) && back=="back");

// Faults and "stop".
bool fault=false;try{InTime.Ask<int>(4,1000,()=>throw new InvalidOperationException(),out _);}catch(AggregateException e){fault=e.InnerException is InvalidOperationException;}
Is("a fault arrives as before",fault && InTime.Open==0);
using var stop=new CancellationTokenSource(50);var wait=new ManualResetEventSlim();bool stopped=false;
try{InTime.Ask(5,5000,()=>{wait.Wait();return 1;},out _,stop.Token);}catch(OperationCanceledException){stopped=true;}
Is("stop ends the wait at once, and the open one counts",stopped && InTime.Open==1);
wait.Set();Is("until it is back",Until(()=>InTime.Open==0));
bool late=false;try{InTime.Ask(6,20,()=>{Thread.Sleep(80);if(late || true)throw new InvalidOperationException();return 0;},out int _);}catch(AggregateException){late=true;}
Is("a fault that comes too late hurts nobody",!late && Until(()=>InTime.Open==0));
Console.WriteLine(bad==0?"in-time: all right":$"in-time: {bad} wrong");return bad;
