using DrewOrbit;

void Trial(string mode,int expectedDispatches,Type? failure=null){
    using var stop=new CancellationTokenSource();
    int sends=0,reads=0,after=0;
    State state=State.Off;
    State Read(){
        if(sends>0){
            reads++;
            if(mode=="gone")throw new IOException();
            if(mode=="delayed" && reads==3)return State.On;
        }
        return state;
    }
    void Before(){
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
Trial("delayed",1);
Trial("mixed",1);
Trial("changed",0,typeof(InvalidOperationException));
Trial("cancel",0,typeof(OperationCanceledException));
Trial("late cancel",1,typeof(OperationCanceledException));
Trial("gone",1,typeof(IOException));
Trial("stuck",1,typeof(InvalidOperationException));
enum State { Off, On, Mixed }
