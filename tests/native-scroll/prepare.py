"""Run upstream W05 tests without shipping its experimental dispatch interfaces."""
from pathlib import Path
import subprocess

pin = "ad778445ab76367b3cc10d8afbd981d4b339f91e"
subprocess.run(["git", "restore", "--source="+pin, "--worktree", "--", "tests/scroll/p0-11"],check=True)
original = subprocess.check_output(["git","show",pin+":src/Scroll.cs"]).decode("utf-8-sig").replace("\r\n","\n")
root = Path("tests/scroll/p0-11")
src = Path("src/Scroll.cs")
code = src.read_text(encoding="utf-8-sig")
def once(s,old,new):
    if s.count(old)!=1:
        raise RuntimeError("Review fixture seam: "+old)
    return s.replace(old,new)

# Only the disposable candidate compiled by NativeScroll.ps1 receives the
# original experimental API. The Release build has no grant or test hooks.
for begin,end in [("    // Read-only candidate,", "    static bool AxisScrollable"),
                  ("    // Experimental typed interface:", "    // A new element-only snapshot")]:
    chunk=original[original.index(begin):original.index(end)].replace("int page=ScrollPage","var page=ScrollPage")
    code=once(code,end,chunk+end)
code=once(code,"double otherStart=0){","double otherStart=0,ScrollSearchLedger? ledger=null){")
code=once(code,"            stable=last==after?", "            if(after!=start)ledger?.ObserveMovement();\n            stable=last==after?")
for call in ["if(ButtonMessage(renderer,", "scroll.SetScrollPercent(horizontal?", "scroll.Scroll(horizontal?"]:
    line="            RequireScrollLease(token);\n            "+call
    code=once(code,line,"            ledger?.BeforeDispatch(h,renderer,point,token);\n            ScrollIntegration.CancelAtEntry?.Invoke();\n"+line)
(root/"Candidate.txt").write_text(code,encoding="utf-8")
ps=root/"NativeScroll.ps1"
script=ps.read_text(encoding="utf-8-sig")
ps.write_text(once(script,"    $scrollPath=Join-Path", """    if ($variant -eq 'candidate') { Copy-Item "$PSScriptRoot/Candidate.txt" "$src/Scroll.cs" -Force }
    $scrollPath=Join-Path"""),encoding="utf-8")
cs=root/"ScrollIntegration.cs"
fixture=cs.read_text(encoding="utf-8-sig")
marker=fixture.index("{",fixture.index("internal static class ScrollIntegration"))+1
fixture=fixture[:marker]+"\n    internal static System.Action? CancelAtEntry;\n"+fixture[marker:]
needle='            bool rejected=false;\n            try{Run("keep scrolling");}'
fixture=once(fixture,needle,"""            if(!baseline){
                using var entryStop=new CancellationTokenSource();
                int entries=0;
                bool cancelledAtEntry=false;
                CancelAtEntry=()=>{entries++;entryStop.Cancel();};
                try{Run("scroll down",null,entryStop.Token);}
                catch(OperationCanceledException) when(entryStop.IsCancellationRequested){cancelledAtEntry=true;}
                finally{CancelAtEntry=null;}
                Thread.Sleep(700);
                Require(entries==1 && cancelledAtEntry && latest?.Y==up.Y,"Final native cancellation crossed the dispatch boundary");
                Console.WriteLine("PASS cancellation directly before native entry; zero movement");
            }
"""+needle)
cs.write_text(fixture,encoding="utf-8")
