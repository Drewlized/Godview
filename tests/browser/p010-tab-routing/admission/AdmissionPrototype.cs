using System;
using System.Threading;
using System.Threading.Tasks;

// Test-only owner model. Production issuance and durable replay belong to W03.
internal static class AdmissionPrototype {
 sealed record Operation(string TaskId,string ActionId,string IdempotencyKey,int PlanVersion,string AttemptId,string SpecSha256);
 sealed record Stamp(int Speech,int Context,int Monitor,int Cancellation,string Window,string Target,string Parameters);
 sealed record State(long Generation,Operation? Operation,Stamp? Authority,bool Consumed);
 sealed record Grant(State Issued,State Committed);
 sealed class Owner {
  State current=new(0,null,null,false);
  public State Read()=>Volatile.Read(ref current);
  public Grant? Issue(State expected,Operation op,Stamp stamp){
   var issued=new State(checked(expected.Generation+1),op,stamp,false);
   var grant=new Grant(issued,issued with {Consumed=true});
   return ReferenceEquals(Interlocked.CompareExchange(ref current,issued,expected),expected)?grant:null;
  }
  public bool Consume(Grant grant)=>ReferenceEquals(Interlocked.CompareExchange(ref current,grant.Committed,grant.Issued),grant.Issued);
  public bool Revoke(State expected){
   var revoked=new State(checked(expected.Generation+1),null,null,false);
   return ReferenceEquals(Interlocked.CompareExchange(ref current,revoked,expected),expected);
  }
 }
 static void Require(bool ok,string name){if(!ok)throw new Exception(name);}
 static Grant Issue(Owner owner,Operation op,Stamp stamp)=>owner.Issue(owner.Read(),op,stamp)??throw new Exception("issuance failed");
 public static void Main(){
  var op=new Operation("task","action","key",1,"attempt","spec");
  var stamp=new Stamp(1,1,1,1,"window","tab","select");
  foreach(var replacement in new[]{stamp with {Speech=2},stamp with {Context=2},stamp with {Monitor=2},stamp with {Cancellation=2},stamp with {Window="other"},stamp with {Target="other"},stamp with {Parameters="other"},stamp with {}}){
   var owner=new Owner();var a=Issue(owner,op,stamp);
   var b=Issue(owner,op with {AttemptId="b"},replacement);
   var c=Issue(owner,op with {AttemptId="c"},stamp);
   Require(a.Issued.Generation<b.Issued.Generation && b.Issued.Generation<c.Issued.Generation,"generation");
   Require(!owner.Consume(a)&&!owner.Consume(b),"ABA stale");
   Require(owner.Consume(c)&&!owner.Consume(c),"fresh single use");
  }
  {
   var owner=new Owner();var a=Issue(owner,op,stamp);
   var b=Issue(owner,op,stamp with {Context=2});
   var c=Issue(owner,op,stamp);
   Require(a.Issued.Operation==c.Issued.Operation && a.Issued.Authority==c.Issued.Authority,"exact semantic ABA");
   Require(!owner.Consume(a)&&!owner.Consume(b)&&owner.Consume(c),"exact ABA reference rejection");
   Require(!new Owner().Consume(c),"foreign owner rejection");
  }
  foreach(bool revokeFirst in new[]{true,false}){
   var owner=new Owner();var grant=Issue(owner,op,stamp);
   var read=new ManualResetEventSlim();var proceed=new ManualResetEventSlim();
   var stop=new CancellationTokenSource();
   bool won=false;
   var worker=Task.Run(()=>{Require(ReferenceEquals(owner.Read(),grant.Issued),"initial read");read.Set();Require(proceed.Wait(TimeSpan.FromSeconds(10),stop.Token),"release barrier timeout");stop.Token.ThrowIfCancellationRequested();won=owner.Consume(grant);});
   Exception? failure=null;
   try {
    Require(read.Wait(TimeSpan.FromSeconds(10)),"worker did not reach barrier");
    if(revokeFirst)Require(owner.Revoke(grant.Issued),"revocation wins");
    proceed.Set();worker.WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult();
   } catch(Exception ex){failure=ex;throw;}
   finally {
    stop.Cancel();proceed.Set();
    try {worker.WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult();}
    catch(Exception ex){Console.Error.WriteLine("Worker retirement: "+ex);if(failure==null)throw;}
    finally {
     if(worker.IsCompleted){read.Dispose();proceed.Dispose();stop.Dispose();}
     else Console.Error.WriteLine("Worker failed to retire; synchronization objects retained");
    }
   }
   Require(won!=revokeFirst,"ordered race");
   if(!revokeFirst){Require(!owner.Revoke(grant.Issued),"stale revoke");Require(owner.Revoke(grant.Committed),"postcommit revoke");}
   Require(!owner.Consume(grant),"no replay");
  }
  for(int i=0;i<1000;i++){
   var owner=new Owner();var grant=Issue(owner,op,stamp);int wins=0;
   void Try(){if(owner.Consume(grant))Interlocked.Increment(ref wins);}
   Parallel.Invoke(Try,Try);Require(wins==1,"concurrent consumption");
   Require(!owner.Consume(grant),"duplicate");
  }
  Console.WriteLine("PASS: fresh issuance, generation, ABA, ordered revocation, 1000 concurrent pairs; no native or durable replay evidence");
 }
}
