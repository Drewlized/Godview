using DrewOrbit;

// "It" after an app was opened. The app's window comes a moment after the answer, and the person may bring
// another window to the front in between. Nothing here touches Windows.
int passed=0,failed=0;
void Is(bool ok,string what){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+what);}}
const nint Notepad=11,Paint=12,Word=13;
Desktop.WindowFact Fact(nint h)=>h==Notepad?new(h,1,"n","notepad","Notepad",false,false,false,1,1):h==Paint?new(h,2,"p","mspaint","Paint",false,false,false,1,1):new(h,3,"w","winword","Word",false,false,false,1,1);

// open: the windows that are there. before and after: in front around the request. Then what came to the front, and "it".
string It(string words,string kind,string name,nint before,nint after,nint[] seen,nint front,params nint[] open)
{
    var c=new Conversation();
    Desktop.WindowFact? Read(nint h)=>open.Contains(h)?Fact(h):null;
    Conversation.Pc Pc()=>new(2000,front==0?null:Fact(front),Read,n=>open.Select(Fact).FirstOrDefault(f=>f.App.Equals(n,StringComparison.OrdinalIgnoreCase)),_=>null,_=>null,_=>false,1);
    var thing=new Conversation.Thing{Name=name};if(kind!="open")thing.Bind(open.Select(Fact).First(f=>f.App==name));
    c.Add(new(kind,kind+" "+name,1000,thing),before,after);
    foreach(nint h in seen)c.Saw(h,Read);
    return c.Resolve(words,Pc()) is {} f?f.Windows is [var w]?w.Kind+":"+w.App+(w.Sure?" sure":""):"“"+f.Reply+"”":"nothing";
}
void Want(string got,string want,string what)=>Is(got==want,what+", got "+got);

Want(It("close it","open","Notepad",0,0,[],Paint,Notepad,Paint),"close:Paint","nothing was in front yet, then Paint was brought there");
Want(It("make it bigger","open","Notepad",0,0,[],Paint,Notepad,Paint),"maximize:Paint","the same for its size");
Want(It("close it","open","Notepad",0,0,[],Notepad,Notepad,Paint),"close:Notepad sure","the app that was opened is in front");
Want(It("close it","open","Notepad",Paint,Paint,[Notepad,Paint],Paint,Notepad,Paint),"close:Paint","Paint was there before, Notepad came, and the person went back to Paint");
Want(It("close it","open","Notepad",Paint,Notepad,[],Paint,Notepad,Paint),"close:Paint","Notepad was in front at once, and the person went back to Paint");
Want(It("close it","open","Notepad",Paint,Paint,[],Paint,Notepad,Paint),"close:Notepad","Notepad opened behind Paint and never came to the front: it was just asked for");
Want(It("close it","open","Notepad",Paint,Paint,[Word],Word,Notepad,Paint,Word),"close:Word","a third window came to the front");
Want(It("close it","open","Notepad",0,0,[Paint],Paint,Paint),"close:Paint","Notepad never came, and Paint is in front");
Want(It("close it","minimize","Notepad",Notepad,0,[],Word,Notepad,Word),"close:Notepad","after a minimize Windows brings the next window by itself");
Want(It("bring it back","minimize","Notepad",Notepad,0,[Word],Word,Notepad,Word),"restore:Notepad","and it can be brought back");
Want(It("close it","move","Notepad",Notepad,Notepad,[Paint],Paint,Notepad,Paint),"close:Paint","after a move");
{
    // "Open Paint, open Notepad": Paint was slow and came last, by itself.
    foreach(bool saw in new[]{false,true}){
        nint[] there=[Notepad,Paint];Desktop.WindowFact? Read(nint h)=>there.Contains(h)?Fact(h):null;var c=new Conversation();
        var paint=new Conversation.Thing{Name="Paint"};paint.Bind(Fact(Paint));
        c.Add(new("open","open Paint",1000,paint),0,0);c.Add(new("open","open Notepad",1100,new(){Name="Notepad"}),0,0);if(saw)c.Saw(Paint,Read);
        var w=c.Resolve("close it",new(2000,Fact(Paint),Read,n=>there.Select(Fact).FirstOrDefault(f=>f.App==n),_=>null,_=>null,_=>false,1))?.Windows?[0];
        Is(w is {App:"Paint",Sure:false},"an earlier app that came by itself is asked about, got "+w);
    }
    // A start window, then the real one of the same program.
    foreach(bool gone in new[]{true,false}){
        nint[] there=[21];Desktop.WindowFact Chat(nint h)=>new(h,7,"c"+h,"chat","Chat",false,false,false,1,1);
        Desktop.WindowFact? Read(nint h)=>there.Contains(h)?h==Paint?Fact(h):Chat(h):null;var c=new Conversation();
        c.Add(new("open","open Chat",1000,new(){Name="Chat"}),Paint,Paint);c.Saw(21,Read);there=gone?[22,Paint]:[21,22,Paint];c.Saw(22,Read);
        var f=c.Resolve("make it bigger",new(2000,Read(22),Read,_=>null,_=>null,_=>null,_=>false,1));
        Is(f?.Windows is [{Kind:"maximize",Window:22}],"the real window after a start window, start window gone "+gone+", got "+f?.Reply+f?.Windows?[0]);
        if(gone){there=[Paint];f=c.Resolve("close it",new(2100,Fact(Paint),Read,_=>null,_=>null,_=>null,_=>false,1));Is(f?.Windows is not [{Sure:true}],"it closed: nothing else is closed in its place, got "+f?.Reply+f?.Windows?[0]);}
    }
}
Console.WriteLine($"{passed} passed, {failed} failed");
return failed;
