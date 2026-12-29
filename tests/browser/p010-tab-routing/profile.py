"""Build timing probes in throwaway source copies. Never rewrite the checkout."""
import math
from pathlib import Path
import shutil
import statistics
import subprocess
import sys

BASE = "36ffe7b4a3eeb043107bf55d68fff6d10ad0aed9"


def stage(target, variant):
    if variant not in ("baseline", "candidate"):
        raise ValueError(variant)
    target.mkdir(parents=True, exist_ok=False)
    for source in Path("src").iterdir():
        if source.is_file():
            shutil.copyfile(source, target / source.name)
    if variant == "baseline":
        for name in ("OrdinalTabs.cs","Recovery.cs","TabContinuation.cs","TabWork.cs"):
            (target / name).write_bytes(subprocess.check_output(["git","show",BASE+":src/"+name]))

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
    discovery = "int active=-1;"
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
    # Boundaries in the throwaway build only. Observe property returns without
    # adding cancellation checks, bypassing target checks or altering values.
    insert("TabWork.cs", "void Commit(){",
           'T Read<T>(string name,T value){Probe(name);return value;}'
           'bool ReadSelected(){Probe("lastRead");return Read("readSelected",pick.Current.IsSelected);}void Commit(){')
    insert("TabWork.cs", "if(tab.Current.Name!=title || tab.Current.BoundingRectangle!=box || !tab.Current.IsEnabled ||\n               tab.Current.IsOffscreen || pick.Current.IsSelected)",
           'if(Read("readName",tab.Current.Name)!=title || Read("readBounds",tab.Current.BoundingRectangle)!=box || '
           '!Read("readEnabled",tab.Current.IsEnabled) || Read("readOffscreen",tab.Current.IsOffscreen) || ReadSelected())')
    # Preserve each revision's actual cancellation boundary. The commit probe
    # remains before the candidate's new check; the native probe remains after it.
    final_check = "" if variant == "baseline" else "ct.ThrowIfCancellationRequested();"
    insert("TabWork.cs", "Commit();" + final_check + "pick.Select();",
           'Probe("transition");Commit();Probe("commit");' + final_check +
           'Probe("uia");pick.Select();Probe("returned");')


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
        for phase, minimum in (("cold", 4), ("warm", 160)):
            samples = rows[label, phase]
            if len(samples) < minimum:
                raise ValueError(f"Missing {label} {phase} measurements")
            for key, column in zip(header, zip(*samples)):
                v = sorted(column)
                q = [v[math.ceil(p * len(v)) - 1] for p in (.5, .95, .99)]
                print(f"METRIC {label} {phase} {key} n={len(v)} "
                      f"p50={q[0]:.4f} p95={q[1]:.4f} p99={q[2]:.4f} "
                      f"max={v[-1]:.4f} mean={statistics.mean(v):.4f}")


def extended(lines):
    # Additional, independent of the original 272 trials. One of each per block.
    phases = [mode+"-"+prop for mode in ("cancel","revoke") for prop in
              ("readName","readBounds","readEnabled","readOffscreen","readSelected")]
    required = {(str(b), forced, phase) for b in range(4) for forced in ("True","False")
                for phase in phases + (["revoke-transition"] if forced=="True" else [])}
    controls = {(str(b),str(i)) for b in range(4) for i in range(1,41)}
    failures = {}
    for line in lines:
        if line.startswith("dispatch candidate "):
            data = dict(v.split("=",1) for v in line.split()[2:])
            if data["sample"]=="0":
                continue
            key = data["block"],data["sample"]
            controls.remove(key)
            if data["backend"] != ("uia" if sum(map(int,key))%4<2 else "msaa"):
                raise ValueError("Unexpected authorized backend")
        if not line.startswith("extra candidate "):
            continue
        data = dict(v.split("=",1) for v in line.split()[2:])
        key = data["block"], data["fallback"], data["phase"]
        required.remove(key)
        if not ({data["prior"], data["target"]}=={"Alpha","Bravo"} and
                data["trial"]=="0" and data["stopped"]=="True" and data["returned"]=="False" and
                data["backend"]=="none" and data["changes"]=="0" and data["actual"]==data["prior"]):
            failures[key[1:]] = failures.get(key[1:],0)+1
    print(f"Extended safety missing={len(required)} missing_controls={len(controls)} failures={sum(failures.values())}")
    for key,n in sorted(failures.items()):
        print(f"::error::P0-10 forcedUIA={key[0]} {key[1]} failed {n} trials")
    if required or controls or failures:
        raise SystemExit("Extended browser safety evidence incomplete or unsafe")


def safety(lines):
    """Fail closed on missing, repeated, contradictory or unauthorized observations."""
    phases = ("before", "discovered", "properties", "transition", "lastRead",
              "commit", "revoked", "concurrent", "returned")
    required = {(str(block), forced, phase, str(trial))
                for block in range(4) for forced in ("True", "False")
                for phase in phases if forced == "True" or phase != "transition"
                for trial in range(4)}
    errors = {}
    observed = 0
    for line in lines:
        if not line.startswith("effect candidate "):
            continue
        data = dict(field.split("=", 1) for field in line.split()[2:])
        key = tuple(data[k] for k in ("block", "fallback", "phase", "trial"))
        if key not in required:
            raise ValueError(f"Unknown or duplicate observation {key}")
        required.remove(key)
        _, forced, phase, _ = key
        prior, target, actual = (data[k] for k in ("prior", "target", "actual"))
        if {prior, target} != {"Alpha", "Bravo"}:
            raise ValueError("Unrecognized fixture")
        observed += 1
        if phase in ("concurrent", "returned"):
            # A post-entry interruption must be reconciled, never replayed.
            ok = (data["backend"] == ("uia" if forced == "True" else "msaa")
                  and data["returned"] == "True" and actual == target and data["changes"] == "1")
        else:
            ok = (data["backend"] == "none" and data["returned"] == "False"
                  and actual == prior and data["changes"] == "0")
        if not ok or data["stopped"] != "True":
            group = (phase, forced)
            errors[group] = errors.get(group, 0) + 1
    print(f"Candidate safety observations={observed} missing={len(required)} failures={sum(errors.values())}")
    for (phase, forced), count in sorted(errors.items()):
        print(f"::error::P0-10 {phase} forcedUIA={forced} failed {count} trials")
    if required or errors:
        raise SystemExit("Unsafe or incomplete independent Chrome evidence. Release blocked.")


if __name__ == "__main__":
    if sys.argv[1] == "extended":
        extended(Path(sys.argv[2]).read_text(encoding="utf-8-sig").splitlines())
    elif sys.argv[1] == "safety":
        safety(Path(sys.argv[2]).read_text(encoding="utf-8-sig").splitlines())
    elif sys.argv[1] == "report":
        report(Path(sys.argv[2]).read_text(encoding="utf-8-sig").splitlines())
    else:
        stage(Path(sys.argv[1]), sys.argv[2])
