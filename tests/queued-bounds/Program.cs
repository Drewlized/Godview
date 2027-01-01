namespace DrewOrbit;

public static partial class Desktop{
    static ControlIdentity? ReadControl(Pointing point)=>throw new InvalidOperationException("Unexpected UI Automation read");
    static int Main(){
        int checks=0,failed=0;
        void Check(bool ok,string name){
            checks++;
            if(!ok){failed++;Console.WriteLine("FAIL "+name);}
        }
        var point=new Pointing(1,new(-11,19),new(-100,0,100,100),100,5,"Document");
        var button=new ControlIdentity("1.2",5,50000,"Edit","edit",-16,14,6,6,"");
        Pointing Bound(ControlIdentity? c)=>point with{QueuedControl=Task.FromResult(c)};
        Pointing At(int x,int y)=>point with{Cursor=new(x,y),At=101};
        var queued=Bound(button);
        Check(point.Matches(At(-5,25)),"ordinary pointer retains six pixel tolerance");
        Check(queued.Matches(At(-16,14)),"inclusive left and top");
        Check(queued.Matches(At(-11,19)),"last pixel inside the control");
        Check(queued.AcceptsControl(button) && !queued.Matches(At(-10,19)),"one pixel onto a neighbor despite unchanged identity");
        Check(!queued.Matches(At(-11,20)),"one pixel onto next row");
        Check(!queued.Matches(At(-17,19)),"crossing left edge");
        Check(!queued.Matches(At(-11,13)),"crossing top edge");
        Check(!Bound(button with{Width=5}).Matches(At(-12,19)),"original cursor outside");
        var fractional=Bound(button with{Left=-15.5,Width=5.75,Top=14.25,Height=6});
        Check(fractional.Matches(At(-10,20)),"fractional bottom right includes partial pixel");
        Check(!fractional.Matches(At(-16,15)) && !fractional.Matches(At(-15,14)),"fractional leading edges stay exact");
        Check(!Bound(button with{Width=50}).Matches(At(-4,19)),"wide control never widens tolerance");
        foreach(double invalid in new[]{0,-1,double.NaN,double.NegativeInfinity,double.PositiveInfinity}){
            Check(!Bound(button with{Width=invalid}).Matches(point),"invalid width "+invalid);
            Check(!Bound(button with{Height=invalid}).Matches(point),"invalid height "+invalid);
        }
        Check(!Bound(button with{Left=double.NaN}).Matches(point),"missing origin");
        Check(!Bound(null).Matches(point),"missing identity");
        Check(!(point with{QueuedControl=new TaskCompletionSource<ControlIdentity?>().Task}).Matches(point),"unfinished read");
        Check(!(point with{QueuedControl=Task.FromCanceled<ControlIdentity?>(new(true))}).Matches(point),"cancelled read");
        Check(!queued.AcceptsControl(button with{RuntimeId="1.3"}),"replacement with same bounds and label");
        Console.WriteLine($"{checks-failed} of {checks} queued bounds checks passed");
        return failed==0?0:1;
    }
}
