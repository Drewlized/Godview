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
