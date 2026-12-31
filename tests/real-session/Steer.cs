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
        // Switching it on again fails here, because there is no microphone. The job must not care.
        if(Working("on again") && Listening() && Mute("on again")){Press(0x11,0x12,0x4D);Ends("a microphone that can't be switched on doesn't end the job","List view;Map view;");}
    }
    static void SteerByTyping(){
        TwoStepMind();
        bool Box(string what){
            Press(0x11,0x12,0x49);bool ok=Until(InBox,6000);
            Check(ok,what+": Ctrl + Alt + I opens the box while it works");if(!ok){Photo("steer-box");Log("no box");}
            return ok;
        }

        if(Working("adding") && Box("adding")){
            Thread.Sleep(5000);Check(garden.Heard=="List view;","while the box is open nothing is pressed: "+garden.Heard);Photo("steer-open");
            Keys("click the list view button");Press(0x0D);
            Check(Until(()=>GetForegroundWindow()==garden.Window,4000),"after Enter the program is in front again");
            Ends("the job goes on, and what was typed comes after it","List view;Map view;List view;");
        }
        if(Working("nothing typed") && Box("nothing typed")){Press(0x0D);Ends("Enter in the empty box lets it go on","List view;Map view;");}
        if(Working("the shortcut again") && Box("the shortcut again")){Press(0x11,0x12,0x49);Ends("the shortcut again lets it go on","List view;Map view;");}
        if(Working("correcting") && Box("correcting")){Keys("actually click the list view button");Press(0x0D);Ends("a correction takes the place of the job","List view;List view;");}
        if(Working("pausing") && Box("pausing")){
            Keys("pause");Press(0x0D);Thread.Sleep(7000);Check(garden.Heard=="List view;","“pause” holds it: "+garden.Heard);
            if(Box("resuming")){Keys("resume");Press(0x0D);Ends("“resume” lets it go on","List view;Map view;");}
        }
        if(Working("stopping") && Box("stopping")){Keys("stop");Press(0x0D);Ends("“stop” ends it","List view;",1000);}
        if(Working("Esc") && Box("Esc")){Press(0x1B);Ends("Esc in the box ends it","List view;",1000);}
        if(Working("clicking elsewhere") && Box("clicking elsewhere")){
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
        string log=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Godview","voice-steps.log");
        for(int start=0;start<2;start++){
            if(start==1){Quit();Start();Thread.Sleep(20000);} // The second time with a quiet start.
            for(int round=0;round<3;round++){
                Thread.Sleep(2500);garden.Heard="";calls.Clear();var began=DateTime.Now;var cpu=app.TotalProcessorTime;var c=System.Diagnostics.Stopwatch.StartNew();
                Ask(TwoSteps);bool one=Until(()=>garden.Heard=="List view;",40000);long first=c.ElapsedMilliseconds;Until(()=>garden.Heard=="List view;Map view;",20000);
                app.Refresh();Say($"  start {start+1}, job {round+1}: first press after {first} ms, second after {c.ElapsedMilliseconds} ms, processor {(app.TotalProcessorTime-cpu).TotalMilliseconds:F0} ms");
                if(round==0){Check(one && first<6000,$"the first job after a start presses within 6 seconds: {first} ms");Thread.Sleep(2000);
                    var lines=calls.ToList();string from=began.ToString("HH:mm:ss.fff");
                    try{lines.AddRange(File.ReadLines(said+".times").Where(l=>string.CompareOrdinal(l,from)>=0));}catch(IOException){}
                    try{using var f=new StreamReader(new FileStream(log,FileMode.Open,FileAccess.Read,FileShare.ReadWrite));while(f.ReadLine() is string l)if(l.Length>6 && string.CompareOrdinal(l[6..],from)>=0)lines.Add(l[6..]);}catch(IOException){}
                    foreach(string l in lines.OrderBy(x=>x,StringComparer.Ordinal).Take(70))Say("    "+l);
                }
            }
        }
    }
}
