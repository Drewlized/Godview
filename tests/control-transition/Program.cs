using DrewOrbit;

void Trial(string mode,int expectedDispatches,Type? failure=null){
    using var stop=new CancellationTokenSource();
    int sends=0,reads=0,after=0;
    State state=State.Off;
    State Read(){
        if(mode=="cancel initial")stop.Cancel();
        if(mode=="cancel recheck" && state==State.Mixed){
            stop.Cancel();
            return State.On;
        }
        if(sends>0){
            reads++;
            if(mode=="gone")throw new IOException();
            if(mode=="delayed" && reads==3)return State.On;
        }
        return state;
    }
    void Before(){
        if(mode=="cancel initial")throw new Exception("Validation after stop");
        if(mode=="cancel recheck")state=State.Mixed;
        if(mode=="changed")state=State.On;
        if(mode=="cancel")stop.Cancel();
    }
    void Dispatch(){
        sends++;
        if(mode=="mixed")state=State.Mixed;
        if(mode=="late cancel")stop.Cancel();
    }
    Exception? error=null;
    try{ControlTransition.Toggle(Read,Before,Dispatch,()=>after++,stop.Token);}
    catch(Exception ex){error=ex;}
    if(error?.GetType()!=failure || sends!=expectedDispatches || after!=sends ||
       (mode=="delayed" && reads!=3) || (mode=="stuck" && reads!=26))
        throw new Exception(mode,error);
    Console.WriteLine("PASS "+mode);
}
Trial("cancel initial",0,typeof(OperationCanceledException));
Trial("cancel recheck",0,typeof(OperationCanceledException));
Trial("delayed",1);
Trial("mixed",1);
Trial("changed",0,typeof(InvalidOperationException));
Trial("cancel",0,typeof(OperationCanceledException));
Trial("late cancel",1,typeof(OperationCanceledException));
Trial("gone",1,typeof(IOException));
Trial("stuck",1,typeof(InvalidOperationException));
void Selection(string mode,int expectedSends,int expectedReads,Type? failure=null){
    using var stop=new CancellationTokenSource();
    int sends=0,reads=0,after=0;
    bool Selected(){
        reads++;
        if(mode=="lost")throw new IOException();
        if(mode=="cancel read")stop.Cancel();
        return mode!="ignored" && (mode!="delayed" || reads>=3);
    }
    Exception? error=null;
    try{
        ControlTransition.Select(Selected,()=>{if(mode=="cancel")stop.Cancel();},
            ()=>sends++,()=>after++,stop.Token);
    }catch(Exception ex){error=ex;}
    if(error?.GetType()!=failure || sends!=expectedSends || reads!=expectedReads || after!=sends)
        throw new Exception(mode,error);
    Console.WriteLine("PASS selection "+mode);
}
Selection("lost",1,1,typeof(IOException));
Selection("immediate",1,1);
Selection("delayed",1,3);
Selection("cancel",0,0,typeof(OperationCanceledException));
Selection("cancel read",1,1,typeof(OperationCanceledException));
Selection("ignored",1,26,typeof(InvalidOperationException));
foreach(bool success in new[]{false,true}){
    var clock=new ProviderClock();
    int sends=0,reads=0;
    try{
        ControlTransition.Select(()=>{reads++;clock.Now+=1300;return success;},
            ()=>{},()=>sends++,()=>{},CancellationToken.None,clock);
        if(!success)throw new Exception("Unverified selection");
    }catch(InvalidOperationException) when(!success){}
    if(sends!=1 || reads!=1)throw new Exception("Repeated slow provider call");
    Console.WriteLine("PASS slow selection success="+success);
}
var link=new ImageLinkGuard("Photo","/a");
link.RequireCurrent(true,true,true,"Photo","/a");
for(int changed=0;changed<5;changed++){
    try{
        link.RequireCurrent(changed!=0,changed!=1,changed!=2,changed==3?"Other":"Photo",changed==4?"/b":"/a");
        throw new Exception("Accepted changed link "+changed);
    }catch(InvalidOperationException){}
}
Console.WriteLine("PASS stable image link and five rejection cases");
enum State { Off, On, Mixed }

sealed class ProviderClock:TimeProvider{
    public long Now;
    public override long TimestampFrequency=>1000;
    public override long GetTimestamp()=>Now;
}
