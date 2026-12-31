using DrewOrbit;

// The real order of steps, against a stand-in keyboard. No key is pressed and no window is used.
int passed=0;
void Check(bool ok,string what){if(!ok)throw new Exception("FAIL "+what);passed++;}

var k=new Keyboard();
Check(k.Run() && k.App==1 && k.Stops==0,"the app gets Esc, and GODVIEW does not stop itself");
Check(k.Owned,"the stop key is back");
k.Person(0,60);Check(k.Stops==1 && k.App==1,"the person's Esc right after the simulated one stops GODVIEW");
k=new(){Late=20};Check(k.Run() && k.App==1 && k.Owned,"a simulated key that Windows reports late is not the person's");
k=new(){Silent=true};Check(k.Run() && k.Owned,"a state that never shows the simulated key does not hang or stop anything");
k=new(){Old=true};Check(k.Run() && k.App==1,"an Esc from long ago does not count");
k=new();k.Hold=true;Check(!k.Run() && k.App==0 && k.Owned,"an Esc that is already down stops, and nothing is sent");
foreach(int at in new[]{0,5,10,20,30})foreach(int length in new[]{2,40,200}){
    k=new();k.Plan(at,length);
    Check((!k.Run() || k.Stops>0) && k.Owned,$"the person's Esc {at} ms after the simulated one, for {length} ms, stops");
}
k=new(){Fails=true};bool threw=false;
try{k.Run();}catch(InvalidOperationException){threw=true;}
Check(threw && k.Owned,"the stop key is back when sending fails, and the failure is reported");
k.Person(0,60);Check(k.Stops==1,"and it still stops GODVIEW");
k=new(){Taken=3};Check(k.Run() && k.Owned,"a key that is briefly taken is asked for again");
k=new(){Taken=99};Check(k.Run() && !k.Owned && k.Tries==5,"a key that stays taken is left to the timer");
for(int i=0;i<5;i++){k=i==0?new():k;Check(k.Run() && k.App==i+1 && k.Owned,"several presses in a row");}

// The window side: every way out passes the timer, and the owner is told to stop.
string code=File.ReadAllText(Path.Combine(Root(),"src","OwnEscapeTurn.cs"));
Check(code.Contains("finally{if(!cancelKey)KeepTakingEscape();}") && code.Contains("if(!go)Cancel(this,new());"),"the window keeps both promises");
foreach(string file in Directory.GetFiles(Path.Combine(Root(),"src"),"*.cs"))
    Check(!System.Text.RegularExpressions.Regex.IsMatch(File.ReadAllText(file),@"(?<!=>escape\(\(\)=>\{RequireFocus\(h\);)Send\(\s*\[?\s*Key\((?:27|0x1B)\b"),Path.GetFileName(file)+" sends no Esc past this rule");
Console.WriteLine($"PASS {passed} own Esc checks");

static string Root(){
    var at=new DirectoryInfo(AppContext.BaseDirectory);
    while(at!=null && !File.Exists(Path.Combine(at.FullName,"src","OwnEscape.cs")))at=at.Parent;
    return at?.FullName??throw new Exception("Run this inside the repository.");
}

// Esc goes to its owner when one is registered, and to the app in front otherwise.
sealed class Keyboard{
    internal bool Owned=true,Fails,Silent,Old,Hold;
    internal int App,Stops,Late,Taken,Tries;
    int now,sentAt=-1,from=-1,until=-1;bool pressed,shown,personSeen;
    internal void Plan(int after,int length){from=after;until=after+length;}
    internal void Person(int at,int length){if(Owned)Stops++;else App++;}
    internal bool Run(){
        now=0;sentAt=-1;shown=false;pressed=Old;personSeen=false;
        return OwnEscape.Press(()=>Owned=false,()=>{
            if(Fails)throw new InvalidOperationException("Windows blocked that action.");
            if(Owned)Stops++;else App++;
            sentAt=now;
        },()=>{Tries++;if(Taken-->0)return false;return Owned=true;},State,ms=>now+=ms);
    }
    short State(){
        if(Hold)return short.MinValue;
        if(sentAt>=0){
            if(!shown && !Silent && now-sentAt>=Late){shown=true;pressed=true;}
            int t=now-sentAt;
            // The person's press leaves the same mark, and shows as down while it lasts.
            if(from>=0 && t>=from && t<until){personSeen=true;return short.MinValue;}
            if(from>=0 && !personSeen && t>=until){personSeen=true;pressed=true;}
        }
        bool was=pressed;pressed=false;return (short)(was?1:0);
    }
}
