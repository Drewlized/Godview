"""Build timing probes in throwaway source copies. Never rewrite the checkout."""
import math
from pathlib import Path
import shutil
import statistics
import subprocess
import sys

BASE = "9a5a1f224f6a2bbf8d0a43cea81cedeb1e6af2cd"


def stage(target, variant):
    if variant not in ("baseline", "candidate"):
        raise ValueError(variant)
    target.mkdir(parents=True, exist_ok=False)
    for source in Path("src").iterdir():
        if source.is_file():
            shutil.copyfile(source, target / source.name)
    if variant == "baseline":
        (target / "OrdinalTabs.cs").write_bytes(
            subprocess.check_output(["git", "show", BASE + ":src/OrdinalTabs.cs"]))

    def insert(file, anchor, replacement):
        path = target / file
        source = path.read_text(encoding="utf-8-sig")
        if source.count(anchor) != 1:
            raise ValueError(f"Review {file} probe at {anchor!r}")
        path.write_text(source.replace(anchor, replacement), encoding="utf-8")

    tabs = "OrdinalTabs.cs"
    insert(tabs, "public static partial class Desktop{", """public static partial class Desktop{
    static void Probe(string name) =>
        ((Action<string>)AppDomain.CurrentDomain.GetData("P010.probe")!)(name);""")
    discovery = "var ix=index==" if variant == "baseline" else "int active=-1;"
    insert(tabs, discovery, 'Probe("discovered");' + discovery)
    resolved = "var b=tab.Cached.BoundingRectangle;\n        if("
    insert(tabs, resolved, 'Probe("resolved");' + resolved)
    insert(tabs, "SelectBrowserTab(h,tab,selected,Guard,ct);",
           'Probe("bridge");SelectBrowserTab(h,tab,selected,Guard,ct);Probe("settle");')
    # Count client calls, not RPCs. Only the disposable timing copies carry probes.
    insert("YouTube.cs", "return e.FindAll(TreeScope.Descendants,conditions.Length==1?",
           'Probe("findAll");return e.FindAll(TreeScope.Descendants,conditions.Length==1?')
    insert(tabs, "var doc=Controls(AutomationElement.FromHandle(h),ControlType.Document)",
           'Probe("document");var doc=Controls(AutomationElement.FromHandle(h),ControlType.Document)')
    insert(tabs, "if(doc==null || (oldDocument!=null",
           'Probe("documentEnd");if(doc==null || (oldDocument!=null')
    # Only in the temporary timing build. Include the native boundary, not
    # merely the bridge (which also validates and waits for a response).
    insert("AccessibleButton.cs", "commit();\n        token.ThrowIfCancellationRequested();\n        element.accDoDefaultAction(child);",
           'commit();Probe("commit");token.ThrowIfCancellationRequested();'
           'Probe("msaa");element.accDoDefaultAction(child);Probe("returned");')
    # Simulate bridge unavailability only in the hosted cancellation fixture.
    # Leave the real Select() call and all guards intact. Never issue a retry.
    insert("TabWork.cs", "if(title.Length>0 && AccessibleActivation(",
           'if(AppDomain.CurrentDomain.GetData("P010.noMSAA") is not true && title.Length>0 && AccessibleActivation(')
    insert("TabWork.cs", "guard();ct.ThrowIfCancellationRequested();\n            if(tab.Current.Name!=title",
           'guard();ct.ThrowIfCancellationRequested();Probe("properties");if(tab.Current.Name!=title')
    insert("TabWork.cs", "void Commit(){",
           'bool ReadSelected(){Probe("lastRead");return pick.Current.IsSelected;}void Commit(){')
    insert("TabWork.cs", "tab.Current.IsOffscreen || pick.Current.IsSelected)",
           "tab.Current.IsOffscreen || ReadSelected())")
    insert("TabWork.cs", "Commit();pick.Select();",
           'Commit();Probe("commit");Probe("uia");pick.Select();Probe("returned");')


def report(lines):
    header = None
    rows = {}
    for line in lines:
        if line.startswith("fields "):
            header = line.split()[1:]
        if line.startswith("sample "):
            _, label, phase, *values = line.split()
            if not header or len(values) != len(header):
                raise ValueError(line)
            rows.setdefault((label, phase), []).append(list(map(float, values)))
    for label in ("baseline", "candidate"):
        for phase, minimum in (("cold", 3), ("warm", 120)):
            samples = rows[label, phase]
            if len(samples) < minimum:
                raise ValueError(f"Missing {label} {phase} measurements")
            for key, column in zip(header, zip(*samples)):
                v = sorted(column)
                q = [v[math.ceil(p * len(v)) - 1] for p in (.5, .95, .99)]
                print(f"METRIC {label} {phase} {key} n={len(v)} "
                      f"p50={q[0]:.4f} p95={q[1]:.4f} p99={q[2]:.4f} "
                      f"mean={statistics.mean(v):.4f}")


if __name__ == "__main__":
    if sys.argv[1] == "report":
        report(Path(sys.argv[2]).read_text(encoding="utf-8-sig").splitlines())
    else:
        stage(Path(sys.argv[1]), sys.argv[2])
