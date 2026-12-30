using DrewOrbit;

int passed=0;
void Check(bool ok,string name){
    if(!ok)throw new InvalidOperationException(name);
    Console.WriteLine("PASS "+name);
    passed++;
}

var queue=new EndpointRefreshQueue();
Check(!queue.TakeWhenIdle(false),"no refresh without a device change");
queue.Changed();
Check(!queue.TakeWhenIdle(true) && queue.Pending,"busy preview retains notification");
Check(!queue.TakeWhenIdle(true) && queue.Pending,"busy speech check retains notification");
queue.Changed();
Check(queue.TakeWhenIdle(false) && !queue.Pending,"multiple changes coalesce after idle");
Check(!queue.TakeWhenIdle(false),"completed refresh is not repeated");
queue.Changed();
Check(queue.TakeWhenIdle(false),"a later change triggers a new refresh");
Console.WriteLine($"Endpoint refresh checks: {passed} passed.");
