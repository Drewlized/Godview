namespace DrewOrbit;

public static partial class Desktop{
    static ControlIdentity? ReadControl(Pointing point)=>throw new InvalidOperationException();

    static void Main(){
        var point=new Pointing(1,new(-11,19),new(-100,0,100,100),100,5,"Document");
        var button=new ControlIdentity("1.2",5,50000,"Edit","edit",-16,14,6,6,"");
        Pointing Bound(ControlIdentity? c)=>point with{QueuedControl=Task.FromResult(c)};
        var queued=Bound(button);
        void Check(bool ok,string name){
            if(!ok)throw new Exception(name);
            Console.WriteLine("PASS "+name);
        }
        var next=point with{Cursor=new(-10,19)};
        Check(point.Matches(next),"ordinary pointer keeps its drift tolerance");
        Check(queued.Matches(point with{Cursor=new(-16,14)}),"drift within the control");
        Check(queued.AcceptsControl(button) && !queued.Matches(next),"adjacent button with original identity unchanged");
        Check(!queued.Matches(point with{Cursor=new(-11,20)}),"next row");
        Check(!queued.Matches(point with{Cursor=new(-17,19)}),"left edge crossed");
        Check(!queued.Matches(point with{Cursor=new(-11,13)}),"top edge crossed");
        Check(!Bound(button with{Width=5}).Matches(point with{Cursor=new(-12,19)}),"original cursor outside");
        Check(!Bound(button with{Height=double.PositiveInfinity}).Matches(point),"invalid bounds");
        Check(!Bound(null).Matches(point),"missing identity");
        Check(!(point with{QueuedControl=new TaskCompletionSource<ControlIdentity?>().Task}).Matches(point),"unfinished identity");
    }
}
