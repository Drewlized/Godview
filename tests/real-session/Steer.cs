using System.Collections.Concurrent;
using System.Drawing;
using System.IO;
using System.Windows.Automation;

// Typing to GODVIEW while it works, with real keys: add something, correct it, pause it and stop it.
static partial class Program{
    static bool InBox(){try{return Part("Input") is {} b && b.Current.HasKeyboardFocus;}catch(ElementNotAvailableException){return false;}}
    static void Keys(string words){foreach(char c in words){Press(c==' '?(ushort)0x20:(ushort)char.ToUpperInvariant(c));Thread.Sleep(35);}}
    const string TwoSteps="Get the garden list ready: use the list view and after that choose the map view";
    static int pause=3500;static readonly ConcurrentQueue<string> given=new();
    static void TwoStepMind(){
        WithMind();pause=3500;
        reply=(rules,words)=>{
            if(rules.Contains("task completion") || rules.Contains("every part"))return "{\"complete\":true,\"evidence\":\"Both views were pressed.\",\"missing\":\"\"}";
            if(!rules.Contains("You select ONE next step"))return "I can't.";
            given.Enqueue(words);
            string Press(string name)=>"{\"action\":\"click\",\"value\":\""+Number(words,name)+"\",\"x\":0,\"y\":0}";
            if(!garden.Heard.Contains("List view"))return Press("List view");
            Thread.Sleep(pause);
            return garden.Heard.Contains("Map view")?"{\"action\":\"done\",\"value\":\"Both views are ready.\",\"x\":0,\"y\":0}":Press("Map view");
        };
    }
    // The first step is done and GODVIEW thinks about the second one.
    static bool Working(string what){
        Thread.Sleep(2500);garden.Heard="";File.Delete(said+".bar");while(given.TryDequeue(out _)){}
        Ask(TwoSteps);
        if(Until(()=>garden.Heard=="List view;" && given.Count>=2,40000)){Thread.Sleep(300);return true;}
        Check(false,what+": the job did not get to its second step: "+garden.Heard);Photo("steer-start");Log("no second step");return false;
    }
    static void Ends(string what,string want,int ms=20000){
        bool ok=Until(()=>garden.Heard==want,ms);Thread.Sleep(4500);ok&=garden.Heard==want;
        Check(ok,$"{what}: pressed “{garden.Heard}”, wanted “{want}”. It says “{Words("Answer")}” “{Bar()}”");if(!ok){Photo("steer-end");Log("not as wanted");}
    }
    static string Bar(){try{return string.Join(" | ",File.ReadLines(said+".bar").TakeLast(4));}catch(IOException){return "";}}
    // Ctrl + Alt + M while it works. Listening is switched on without sound, because this computer has no microphone.
    static void Muting(){
        TwoStepMind();
        bool Listening(){File.WriteAllText(said+".listen","");bool ok=Until(()=>!File.Exists(said+".listen"),3000);Thread.Sleep(200);return ok;}
        bool Mute(string what){Press(0x11,0x12,0x4D);bool ok=Until(()=>Bar().Contains("Mic off"),4000);Check(ok,what+": Ctrl + Alt + M switches the microphone off: “"+Bar()+"”");return ok;}
        if(Working("muting") && Listening()){Mute("muting");Photo("muted");Ends("the job goes on without the microphone","List view;Map view;");}
        if(Working("muted, then typed") && Listening() && Mute("muted, then typed")){
            Press(0x11,0x12,0x49);if(Until(InBox,6000)){Keys("click the list view button");Press(0x0D);Ends("typing still works then","List view;Map view;List view;");}else Check(false,"the box did not open after muting");
        }
        if(Working("muted, then stopped") && Listening() && Mute("muted, then stopped")){Press(0x1B);Ends("Esc still stops it then","List view;",1000);}
        // A key for the program while Ctrl is still down from the shortcut. The job must see that as the person's own hand.
        if(Working("muted, then Ctrl + S") && Listening()){
            Hold(0x11,true);Hold(0x12,true);Hold(0x4D,true);Thread.Sleep(60);Hold(0x4D,false);Hold(0x12,false);Thread.Sleep(150);
            Hold(0x53,true);Thread.Sleep(40);Hold(0x53,false);Thread.Sleep(120);Hold(0x11,false);
            Ends("a key pressed for the program while Ctrl is still down ends it","List view;",1000);
        }
        // Switching it on again fails here, because there is no microphone. The job must not care.
        if(Working("on again") && Listening() && Mute("on again")){Press(0x11,0x12,0x4D);Ends("a microphone that can't be switched on doesn't end the job","List view;Map view;");}
    }
    static bool OpensBox(string what){
        Press(0x11,0x12,0x49);bool ok=Until(InBox,6000);
        Check(ok,what+": Ctrl + Alt + I opens the box while it works");if(!ok){Photo("steer-box");Log("no box");}
        return ok;
    }
    static void EmptyEnter(){
        foreach(int wait in new[]{0,60,150,400})if(Working("nothing typed") && OpensBox("nothing typed")){
            Thread.Sleep(wait);string from=DateTime.Now.ToString("HH:mm:ss.fff");Press(0x0D);
            Ends($"Enter in the empty box after {wait} ms lets it go on","List view;Map view;");if(garden.Heard!="List view;Map view;" || wait==150)Story(from);
        }
    }
    // People also type with pauses between the letters.
    static void SlowTyping(){
        if(!Working("slow typing") || !OpensBox("slow typing"))return;
        Thread.Sleep(1500);string from=DateTime.Now.ToString("HH:mm:ss.fff");
        foreach(char c in "click the list view button"){Press(c==' '?(ushort)0x20:(ushort)char.ToUpperInvariant(c));Thread.Sleep(c==' '?900:220);}
        bool there=InBox();Check(there,"after slow typing the box is still there: “"+Bar()+"”");
        Press(0x0D);Ends("words typed slowly come after the job","List view;Map view;List view;");
        if(garden.Heard!="List view;Map view;List view;")Story(from);
    }
    static void SteerByTyping(){
        TwoStepMind();

        if(Working("adding") && OpensBox("adding")){
            Thread.Sleep(5000);Check(garden.Heard=="List view;","while the box is open nothing is pressed: "+garden.Heard);Photo("steer-open");
            Keys("click the list view button");Press(0x0D);
            Check(Until(()=>GetForegroundWindow()==garden.Window,4000),"after Enter the program is in front again");
            Ends("the job goes on, and what was typed comes after it","List view;Map view;List view;");
        }
        // Enter as soon as the box is there, a few times, because this once stopped the job.
        EmptyEnter();SlowTyping();
        if(Working("the shortcut again") && OpensBox("the shortcut again")){Press(0x11,0x12,0x49);Ends("the shortcut again lets it go on","List view;Map view;");}
        if(Working("correcting") && OpensBox("correcting")){Keys("actually click the list view button");Press(0x0D);Ends("a correction takes the place of the job","List view;List view;");}
        if(Working("pausing") && OpensBox("pausing")){
            Keys("pause");Press(0x0D);Thread.Sleep(7000);Check(garden.Heard=="List view;","“pause” holds it: "+garden.Heard);
            if(OpensBox("resuming")){Keys("resume");Press(0x0D);Ends("“resume” lets it go on","List view;Map view;");}
        }
        if(Working("stopping") && OpensBox("stopping")){Keys("stop");Press(0x0D);Ends("“stop” ends it","List view;",1000);}
        if(Working("Esc") && OpensBox("Esc")){Press(0x1B);Ends("Esc in the box ends it","List view;",1000);}
        if(Working("clicking elsewhere") && OpensBox("clicking elsewhere")){
            var at=new Point();garden.Invoke(()=>at=garden.PointToScreen(new(garden.ClientSize.Width/3,garden.ClientSize.Height/2)));
            Click(at);Ends("a click in the program ends it, also with the box open","List view;",1000);
        }
        // Without the box, a key for the program is still a takeover.
        if(Working("a key for the program")){Press(0x87);Ends("a key for the program ends it","List view;",1000);}
        // The shortcut at any moment of a job may hold it or stop it, but never press something twice or lose the box.
        int held=0,stopped=0,twice=0;pause=0;
        for(int i=0;i<12;i++){
            Thread.Sleep(2200);garden.Heard="";Ask(TwoSteps);Thread.Sleep(150+i*140);
            Press(0x11,0x12,0x49);bool box=Until(InBox,4000);string at=garden.Heard;Thread.Sleep(900);
            if(garden.Heard!=at)twice++; // It went on under the open box.
            if(garden.Heard.Split(';').Count(x=>x=="List view")>1 || garden.Heard.Split(';').Count(x=>x=="Map view")>1)twice++;
            if(box)held++;else stopped++;
            Say($"  shortcut after {150+i*140} ms: {(box?"box":"no box")}, pressed “{garden.Heard}”, “{Words("Answer")}”");
            Tell("--stop");
        }
        Check(twice==0 && held==12,$"the shortcut at 12 moments: {held} times the box, {stopped} times none, {twice} times something was pressed that should not be");
    }
    // How long the first job after a start takes, and the same job again. The AI answers at once, so all of it is GODVIEW and Windows.
    static void FirstJob(){
        TwoStepMind();pause=0;
        string tool=Path.Combine(AppContext.BaseDirectory,"tools","dotnet-trace.exe");bool look=File.Exists(tool);
        for(int start=0;start<(look?3:2);start++){
            if(start>0){Quit();Start(start==2);Thread.Sleep(20000);} // Then with a quiet start, and once with a look at what it computes.
            for(int round=0;round<(start==2?1:3);round++){
                Thread.Sleep(2500);garden.Heard="";calls.Clear();var began=DateTime.Now;var cpu=app.TotalProcessorTime;var c=System.Diagnostics.Stopwatch.StartNew();
                Ask(TwoSteps);bool one=Until(()=>garden.Heard=="List view;",40000);long first=c.ElapsedMilliseconds;Until(()=>garden.Heard=="List view;Map view;",20000);
                app.Refresh();Say($"  start {start+1}, job {round+1}: first press after {first} ms, second after {c.ElapsedMilliseconds} ms, processor {(app.TotalProcessorTime-cpu).TotalMilliseconds:F0} ms");
                if(round==0 && start<2){Check(one && first<6000,$"the first job after a start presses within 6 seconds: {first} ms");Thread.Sleep(2000);
                    Story(began.ToString("HH:mm:ss.fff"));
                }
            }
        }
        if(look){Quit();WhereTimeWent(tool);Start();}
    }
}
