# Makes a scratch copy of src with the test microphone in it. Usage: apply.py <src> <out>
# Each change must match exactly once, so a renamed method fails loudly.
import sys,shutil,pathlib
src,out=map(pathlib.Path,sys.argv[1:3]);here=pathlib.Path(__file__).parent
shutil.copytree(src,out,dirs_exist_ok=True);shutil.copy(here/"TrialHook.cs.txt",out/"TrialHook.cs")
def once(file,old,new):
    p=out/file;s=p.read_bytes().decode("utf-8")
    if s.count(old)!=1:sys.exit(f"Update apply.py: {old!r} is {s.count(old)} times in {file}")
    p.write_bytes(s.replace(old,new).encode("utf-8"))
def enter(file,signature,code):
    p=out/file;s=p.read_bytes().decode("utf-8")
    if s.count(signature)!=1:sys.exit(f"Update apply.py: {signature!r} is {s.count(signature)} times in {file}")
    at=s.index("{",s.index(signature)+len(signature));p.write_bytes((s[:at+1]+code+s[at+1:]).encode("utf-8"))
NL=lambda f:"\r\n" if b"\r\n" in (out/f).read_bytes() else "\n"
enter("Popup.cs","[STAThread] static void Main(string[] args)","if(TrialHook.InstallOnly())return;")
once("Streaming.cs","mic=new WaveInEvent{","mic=new TrialMic{")
enter("Live.cs","void OnWords(string words,bool final,float[] samples,CancellationToken token)",'TrialHook.Add(final?"live-final":"live",words);')
enter("Live.cs","void Caption(string text)",'TrialHook.Add("caption",text);')
enter("Popup.cs","void Thread(string question,string answer)",'TrialHook.Add("card",question+" => "+answer);')
enter("Popup.cs","void Cancel(object? s,RoutedEventArgs e)",'TrialHook.Add("cancel","");')
enter("Popup.cs","async void Run(string? text,",'TrialHook.Add("run",(fromMic?"mic ":"typed ")+text);')
once("Voice.cs","internal async Task<string> Decode(float[] data, CancellationToken ct)",'''internal async Task<string> Decode(float[] data, CancellationToken ct){
        try{var text=await DecodeCore(data,ct);TrialHook.Add("careful",text);return text;}catch(Exception e){TrialHook.Add("careful-failed",e.GetType().Name);throw;}
    }
    async Task<string> DecodeCore(float[] data, CancellationToken ct)''')
enter("Live.cs","internal void Flow(int id,string stage)",'if(!stage.Contains("window sample"))TrialHook.Add("step",id+" "+stage);')
if "void BarBegins(string request)" in (out/"ListeningBar.cs").read_text("utf-8"):enter("ListeningBar.cs","void BarBegins(string request)",'TrialHook.Add("bar","begins");')
# Hosted computers have UAC off, so every window there counts as an administrator window. Only that one check is off.
once("Desktop.cs","out int elevated,4,out _) && elevated==0","out int elevated,4,out _) && elevated>=0")
once("WindowReason.cs","elevated!=0?Refusal.Administrator","elevated<0?Refusal.Administrator")
# Where the time goes after the words are ready.
once("Brain.cs","double? firstContentMs=null;",'TrialHook.Add("ai","asked, "+payload.Length+" bytes");double? firstContentMs=null;')
once("Brain.cs","try{observe?.Invoke(timing);}catch{}",'TrialHook.Add("ai",$"answered {outcome}, first {firstContentMs:0} ms, {outputCharacters} letters");try{observe?.Invoke(timing);}catch{}')
once("Operator.cs","else tree=Desktop.InspectFor(h,goal,out seen);",'else {TrialHook.Add("do","read controls");tree=Desktop.InspectFor(h,goal,out seen);TrialHook.Add("do","controls read");}')
once("Operator.cs","try { image=Capture(h); }",'try { TrialHook.Add("do","picture");image=Capture(h);TrialHook.Add("do","picture taken"); }')
enter("ClearView.cs","public static async Task<ClearView> Begin(Window window,nint target,CancellationToken token)",'TrialHook.Add("do","clear view");')
enter("KnownTurn.cs","async Task<KnownAnswer> KnownPart(",'TrialHook.Add("do","known part");')
enter("SkillTurn.cs","async Task<SkillPicked?> PickSkill(",'TrialHook.Add("do","pick skill");')
enter("SkillTurn.cs","static async Task<Skill[]> NearSkills(",'TrialHook.Add("do","near skills");')
enter("HandOver.cs","internal static async Task HandOver(",'TrialHook.Add("do","hand over");')
enter("LookTwiceTurn.cs","internal static async Task<Sight?> LookAgain(",'TrialHook.Add("do","look again");')
enter("Live.cs","async Task TaskCheckpoint(CancellationToken ct)",'TrialHook.Add("do","checkpoint");')
enter("SeveralTurn.cs","async Task<string?> SplitRequest(",'TrialHook.Add("do","split");')
enter("KnownTurn.cs","async Task<bool> KnownPresses(",'TrialHook.Add("do","known presses");')
enter("Presence.cs","internal static Snapshot CaptureMoment(",'TrialHook.Add("do","capture");')
# Why the address bar was not taken.
if "NoAddressField" in (out/"WebQuery.cs").read_text("utf-8"):once("WebQuery.cs","throw new NoAddressField();","{Desktop.TrialField(h,page,field,original);throw new NoAddressField();}")
else:once("WebQuery.cs","throw Error(\"I couldn't confirm the browser address field.\");",'{Desktop.TrialField(h,page,field,original);throw Error("I couldn\'t confirm the browser address field.");}')
old=next(l for l in ("if(h==0)return \"I couldn’t verify the YouTube tab. I stopped.\";","if(h==0)return \"I asked your browser to open YouTube, but no YouTube window has appeared yet. I stopped waiting.\";") if l in (out/"Playback.cs").read_text("utf-8"))
once("Playback.cs",old,'if(h==0){TrialHook.Add("do","windows: "+Desktop.WindowList());'+old[8:]+"}")
once("TubeSearch.cs","static AutomationElement? TubeField(AutomationElement page){","""internal static void TrialField(IntPtr h,AutomationElement page,AutomationElement? e,string before){
        for(int i=0;i<4;i++){
            void Say(string what,Func<object?> f){string v;try{v=f()+"";}catch(Exception x){v="! "+x.GetType().Name;}TrialHook.Add("field",i+" "+what+" = "+v);}
            if(i>0)e=AutomationElement.FocusedElement;
            Say("name",()=>e?.Current.Name);Say("type",()=>e?.Current.ControlType.ProgrammaticName);Say("usable",()=>UsableText(e!));
            Say("box",()=>e!.Current.BoundingRectangle);Say("page",()=>page.Current.BoundingRectangle+" off "+page.Current.IsOffscreen);
            Say("owned",()=>OwnedElement(h,e!,true));Say("in window",()=>InWindow(h,page));
            Say("top",()=>{var p=ActionPoint(e!);var t=TopAt(p);return (t==h)+" "+Name(t)+" receives "+ReceivesNow(e!,p);});Say("focus",()=>ExactFocus(e!));
            Say("page address same",()=>Val(page)==before);Say("all",()=>AddressField(h,page,e!));
            System.Threading.Thread.Sleep(250);
        }
    }
    static AutomationElement? TubeField(AutomationElement page){""")
