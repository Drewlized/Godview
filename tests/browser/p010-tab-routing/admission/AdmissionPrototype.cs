using System;
using System.Threading;
using System.Threading.Tasks;
internal static class AdmissionPrototype {
 sealed record Operation(string TaskId,string ActionId,string IdempotencyKey,int PlanVersion,string AttemptId,string SpecSha256);
 sealed record Stamp(int Speech,int Context,int Monitor,int Cancellation,string Window,string Target,string Parameters);
 sealed record State(Operation Operation,Stamp Authority,bool Consumed);
 sealed class Owner {
  State current;
  public readonly State Issued,Committed;
  public Owner(Operation op,Stamp stamp){current=Issued=new State(op,stamp,false);Committed=new State(op,stamp,true);}
  public State Read()=>Volatile.Read(ref current);
  public bool Consume(State expected)=>ReferenceEquals(expected,Issued)&&ReferenceEquals(Interlocked.CompareExchange(ref current,Committed,expected),expected);
  public void Replace(Stamp stamp)=>Interlocked.Exchange(ref current,new State(Issued.Operation,stamp,false));
 }
 static void Require(bool ok){if(!ok)throw new Exception("Admission invariant failed");}
 public static void Main(){
  var op=new Operation("task","action","key",1,"attempt","spec");
  var stamp=new Stamp(1,1,1,1,"window","tab","select");
  foreach(var replacement in new[]{stamp with {Speech=2},stamp with {Context=2},stamp with {Monitor=2},stamp with {Cancellation=2},stamp with {Window="other"},stamp with {Target="other"},stamp with {Parameters="other"},stamp with {}}){var owner=new Owner(op,stamp);var snapshot=owner.Read();owner.Replace(replacement);Require(!owner.Consume(snapshot));Require(!owner.Consume(owner.Read()));}
  for(int i=0;i<1000;i++){var owner=new Owner(op,stamp);int wins=0;void Try(){if(owner.Consume(owner.Issued))Interlocked.Increment(ref wins);}Parallel.Invoke(Try,Try);Require(wins==1);Require(!owner.Consume(owner.Issued));owner.Replace(stamp with {Cancellation=2});Require(!owner.Consume(owner.Issued));}
  Console.WriteLine("PASS: isolated reference CAS; no native effects tested");
 }
}
