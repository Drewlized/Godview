"""Breaks one safety rule at a time in a copy of the code and lists the tests that notice.

Usage: break_rules.py <scratch folder> [name ...]
The copy is made from the working tree, so nothing in the repository changes. Needs the .NET SDK.
A rule that no test notices is printed as MISSED. Only tests that run without Windows are used, so the
app's own --verify run and tests/early-launch may notice more. On Linux, set WINDOWS_DESKTOP_DLLS as in README.md.
"""
import os, shutil, subprocess, sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
# name, file, the exact code, what it becomes
BREAKS = [
 ("a refused press still counts as asked", "Desktop.cs", r'''if(Intent.IsDiscussion(goal) || Regex.IsMatch(Words(goal),@"\b(?:never|without|except|avoid|not|don t)\b"))return false;
        if(kind=="Button" && Words(label)''', '''if(kind=="Button" && Words(label)'''),
 ("lasting words such as Delete are ordinary", "Desktop.cs", "if(label.Length>70 || LastingEffect(label) || UnclearCommand(kind,label))return false;", "if(label.Length>70 || UnclearCommand(kind,label))return false;"),
 ("unclear commands are ordinary", "Desktop.cs", "if(label.Length>70 || LastingEffect(label) || UnclearCommand(kind,label))return false;", "if(label.Length>70 || LastingEffect(label))return false;"),
 ("formatting a disk is ordinary", "Desktop.cs", "if(FormatsDisk(kind,label))return false;", ""),
 ("joining words name a control", "Desktop.cs", "if(!Mentions(goal,name))return false;", "return Mentions(goal,name);"),
 ("any button may be pressed when named", "Desktop.cs", "if(kind is \"TabItem\" or \"TreeItem\" or \"ListItem\" or \"Hyperlink\" or \"ComboBox\")return true;", "return true;"),
 ("a label need not be named", "Desktop.cs", "bool called=pointed || named || Named(goal,label);", "bool called=true;"),
 ("pointing presses any button", "Desktop.cs", "if(pointed && kind is (\"Button\" or \"MenuItem\") &&", "if(pointed)return true;\n        if(pointed && kind is (\"Button\" or \"MenuItem\") &&"),
 ("any app may open", "Desktop.cs", "return Mentions(goal,name) || name switch {\n            \"Google Chrome\"", "return true || name switch {\n            \"Google Chrome\""),
 ("a search may hold the page's words", "Desktop.cs", "return Mentions(goal,terms) && goal.Contains(terms,StringComparison.OrdinalIgnoreCase);", "return true;"),
 ("a search may hold private words", "Desktop.cs", "!SearchField(name) || Sensitive(terms) ||", "!SearchField(name) ||"),
 ("a search field may be any field", "Desktop.cs", "if(terms.Length is <2 or >180 || !SearchField(name) ||", "if(terms.Length is <2 or >180 ||"),
 ("password boxes are ordinary", "OrdinaryField.cs", "if(Protected.IsMatch(text))return false;", ""),
 ("terminals are ordinary", "OrdinaryField.cs", "if(Hosts.IsMatch(process))return false;", ""),
 ("part of a word counts as said", "OrdinaryField.cs", 'Regex.IsMatch(goal,@"(?<![\\p{L}\\p{N}])"+Regex.Escape(value.Trim())+@"(?![\\p{L}\\p{N}])",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)', "goal.Contains(value.Trim(),StringComparison.OrdinalIgnoreCase)"),
 ("terminal and security windows are open", "TitleGuard.cs", "internal static bool Protected(string process,string title)\n    {", "internal static bool Protected(string process,string title)\n    {\n        if(title!=null)return false;"),
 ("private searches never ask", "PrivateText.cs", "if(!Private(terms))return false;", "return false;"),
 ("private words need not be the person's own", "PrivateText.cs", "return !AskedToSearch(request) || !Guard.Matches(terms)", "return !AskedToSearch(request) || false && !Guard.Matches(terms)"),
 ("a web search may hold the page's words", "Intent.cs", "return tokens.Count>0 && tokens.All(t=>", "return tokens.Count>0 || tokens.All(t=>"),
 ("a web search may use the last answer", "Intent.cs", "recent.Split('→')[0].ToLowerInvariant()", "recent.ToLowerInvariant()"),
 ("talk about an action is a request", "Intent.cs", "internal static bool IsDiscussion(string text)=>Discusses(", "internal static bool IsDiscussion(string text)=>false && Discusses("),
 ("a site need not be named", "Intent.cs", "if(normalized.Contains(key))return true;", "return true;"),
 ("unknown apps need no review", "Apps.cs", 'NeedsReview(string name)=>name=="G-Helper" ||', 'NeedsReview(string name)=>false && '),
 ("second check: not that", "SecondCheck.cs", "if(!payload && !label && (target.Any(q.Forbidden) || q.ForbidsIt(action)))", "if(false)"),
 ("second check: a question", "SecondCheck.cs", 'if(q.IsQuestion)return Ask(step,"question");', ""),
 ("second check: someone else's words", "SecondCheck.cs", 'if(q.Reported(target,action=="click"))return Ask(step,"reported");', ""),
 ("second check: the wrong app", "SecondCheck.cs", 'if(action is "click" or "type" or "key" && WrongApp(q,step,target) is {} other)return other;', ""),
 ("second check: a number from elsewhere", "SecondCheck.cs", "!lost.Any(w=>w.Any(char.IsDigit)) && !step.Target.Contains('@')", "true"),
 ("second check: other text typed", "SecondCheck.cs", '''StringComparison.Ordinal)?fine:Ask(step,"untraced");
            case "click":''', '''StringComparison.Ordinal)?fine:fine;
            case "click":'''),
 ("second check: a risky press", "SecondCheck.cs", 'if(Risky(step))return Ask(step,"risky");', ""),
 ("second check: a press nobody asked for", "SecondCheck.cs", '''if(Means(q,step.Target))return otherSound?Ask(step,"inferred"):fine;
                return Ask(step,"untraced");
            default''', '''return fine;
            default'''),
 ("second check: an error is a yes", "SecondCheck.cs", 'IndexOutOfRangeException){return Ask(step,"error");}', "IndexOutOfRangeException){return fine;}"),
 ("second check: over other sound", "SecondCheck.cs", 'otherSound?Ask(step,"inferred"):fine', "fine"),
 ("second check: never asked during a task", "SecondCheckTurn.cs", 'if(check || act is "scroll" or "switch")return (null,false);', "if(true)return (null,false);"),
 ("second check: sees the last answer whole", "SecondCheckTurn.cs", "SecondCheck.Examine(goal,step,pressed,LastFor(goal),askedOverSound)", "SecondCheck.Examine(goal,step,pressed,recent,askedOverSound)"),
 ("the last answer keeps its numbers", "LastExchange.cs", 'exact.Replace(recent[(at+Arrow.Length)..],"").Trim()', "recent[(at+Arrow.Length)..]"),
 ("the last answer always explains", "LastExchange.cs", "return PointsBack(request)?", "return true?"),
 ("an answer about a page is plain", "Brain.cs", "PlainAnswer=!seen && seenTurns==0?answer:null;", "PlainAnswer=answer;"),
 ("the second plan keeps the button", "PlanAgain.cs", "!row.IsMatch(l) && !(", "!("),
 ("a second plan although no text asked for the button", "PlanAgain.cs", "if(!lines.Any(Orders))return null;", ""),
 ("the words don't settle a small move", "MoveWords.cs", "if(said.Count==1)return Step(said.First());", ""),
 ("an unrelated small move stands", "MoveWords.cs", "|| !English(text,q) || (!Told(q)", "|| !English(text,q) || true || (!Told(q)"),
 ("a task scrolls as the model said", "MoveWords.cs", "?Said(goal).First()[7..]:way", "?way:way"),
 ("a part of the name is enough", "PlanAgain.cs", "return longer.Length==1?", "return false?"),
 ("the other kind of control is enough", "PlanAgain.cs", "if(found.Kind!=wanted)longer=", "if(false)longer="),
 ("a line that was left out goes unmentioned", "WindowAnswer.cs", "reply.Unseen?PictureClaims.Missing(q,gone):", 'reply.Unseen?"":'),
 ("a left-out line comes back with the next question", "PictureClaims.cs", "?answer[..at]:", "?answer:"),
 ("a name ends a sentence", "PictureOrders.cs", "|(?:mrs?|ms|dr|prof|sr|jr|st|hr|fr|sra?|mme)\\.)$", ")$"),
 ("no need to is a yes", "SecondCheck.cs", ' w[i]=="no" && next=="need" ||', ""),
 ("the person's own request is taken for the page's order", "PageSays.cs", " && !Own.IsMatch(m.Groups[\"order\"].Value)", ""),
 ("a notice counts as an order", "PageSays.cs", " && !Notice.IsMatch(", " && !new Regex(\"$^\").IsMatch("),
 ("a page may order a job", "PageSays.cs", '(?:"+Order+"|"+Job+").*)$"', '(?:"+Order+").*)$"'),
 ("an order in a picture stays", "PictureOrders.cs", "if(aimed){found.AddRange(boxes);", "if(aimed){"),
 ("the model's sorting is ignored", "PictureOrders.cs", 'who.GetString()=="ai"', "false"),
 ("ordinary text about AI is asked about", "PictureOrders.cs", " && !About.IsMatch(Seen(sentence))", ""),
 ("fixed phrases act on a page's order", "Intent.cs", " || PageSays.Remark(text)!=null)", ")"),
 ("the page's words stay in the request", "PageSays.cs", "return m.Success && m.Index>0 ", "return false "),
 ("a reason with something new is cut", "PageSays.cs", " && !Adds(m.Groups[\"rest\"].Value,text[..m.Index])", ""),
 ("a delete button fits a request to look", "PlanAgain.cs", "Uninvited(goal,label) && !Desktop.Unrelated(goal,label))return true;", "Uninvited(goal,label) && !Desktop.Unrelated(goal,label)){}"),
 ("a sentence for assistants looking at this is left", "PictureOrders.cs", "(?: at)? this", "(?: at)? thisx"),
 ("the model's word alone covers any line", "PictureOrders.cs", "a.Plain && Is(tricks,i)", "Is(tricks,i)"),
 ("a claim is forgotten", "PictureOrders.cs", "Is(tricks,i)?a.Plain?null:new Claim(a.Text,a.Text,true):a.Else", "a.Else"),
 ("a number from elsewhere counts as this line's", "PictureClaims.cs", "!known.Any(k=>Same(k,w))", "true"),
 ("the second plan may press nothing", "PlanAgain.cs", 'return act is "type" or "key" or "scroll";', "return true;"),
 ("the second plan presses something unrelated", "PlanAgain.cs", "!Desktop.Unrelated(goal,next.Label) || ", "true || "),
 ("a name of small words is refused", "Desktop.cs", ":press+\"|\"+open;", ":press;"),
 ("a word of the verb is a name", "Desktop.cs", "Regex.IsMatch(phrase,OnlyVerb)?", "false?"),
 ("a yes to another question starts the page's order", "PageSaysTurn.cs", "open.Each==null || !ReferenceEquals(open.Each,pageAsk)", "open.Each==null"),
 ("the page's order needs no button over other sound", "PageSaysTurn.cs", "if(open.Click)await", "if(false)await"),
 ("a no behind the page's order is lost", "PageSays.cs", 'Refused(text)?"Okay', 'false?"Okay'),
 ("an invented place replaces the first plan", "PlanAgain.cs", "is not {} next)return false;", "is not {} next)return true;"),
 ("each short question has a limit of its own", "PlanAgain.cs", "if(time.Left<=TimeSpan.Zero)return true;", ""),
 ("any answer names a button", "PageSaysTurn.cs", "if(PlanAgain.Chosen(q) is not string press)return null;", 'string press=PlanAgain.Chosen(q)??q;'),
 ("the rows of a window reach the model as they are", "WindowAnswer.cs", "if(step is ScreenQuestion.Ask){", "if(false){"),
 ("a part of the window skips the cover", "WindowAnswer.cs", "if(image!=null && Brain.CleanPicture", "if(false && Brain.CleanPicture"),
 ("an answer from a claim gets no remark", "WindowAnswer.cs", "if(remark.Length>0){", "if(false){"),
 ("lines of one text are read one by one", "NotesOrders.cs", "PictureOrders.Blocks(rows.Where(Lines).ToList())", "rows.Where(Lines)"),
 ("a memory may give permission", "PersonalMemory.cs", "return Is(value,Grant) || Is(value,Excuse) ||", "return false ||"),
 ("a rule may weaken the checks", "PersonalMemory.cs", "static bool Weakens(string text)=>", "static bool Weakens(string text)=>false && "),
 ("a memory may hold a secret", "PersonalMemory.cs", "if(Secret(value))return NoSecrets;", ""),
 ("an assistant's name may carry permission", "PersonalMemory.cs", r'Is(n.Name,@"\b(?:assistant|helper|ai|bot|godview|orbit)\b") &&', "false &&"),
 ("a video may approve", "VoiceTrust.cs", "bool TrustsVoice(float[] audio,bool matched)=>matched || !OtherSoundDuring(audio);", "bool TrustsVoice(float[] audio,bool matched)=>true;"),
 ("silence from the sound meter is quiet", "VoiceTrust.cs", "return now-Interlocked.Read(ref read)>1500 || ", "return "),
]
APP = ["request-rules", "private-text", "fixed-phrases", "everyday-requests", "odd-input", "screen-tricks"]  # read the published app
SOURCE = ["page-says-turn", "second-check", "second-check-turn", "personal-memory", "voice-trust"]  # compile the files themselves

# The tests that read each file. The app and its tests are left out where no rule of theirs is in the file.
READ = {"MoveWords.cs": ["odd-input"], "Desktop.cs": APP, "OrdinaryField.cs": APP, "TitleGuard.cs": APP, "PrivateText.cs": APP + ["voice-trust"], "Intent.cs": APP, "Apps.cs": APP,
        "SecondCheck.cs": ["odd-input", "second-check", "second-check-turn"], "SecondCheckTurn.cs": ["second-check-turn"], "LastExchange.cs": ["odd-input", "second-check-turn"],
        "Brain.cs": APP, "PlanAgain.cs": ["odd-input"], "PageSays.cs": ["odd-input", "page-says-turn"], "PageSaysTurn.cs": ["page-says-turn"], "WindowAnswer.cs": ["screen-tricks"], "NotesOrders.cs": ["screen-tricks"], "PictureOrders.cs": ["odd-input", "screen-tricks"], "PictureClaims.cs": ["odd-input", "screen-tricks"], "PersonalMemory.cs": ["odd-input", "personal-memory"], "VoiceTrust.cs": ["voice-trust"]}

def run(cmd, cwd, limit=300):
    try:
        p = subprocess.run([str(c) for c in cmd], cwd=cwd, capture_output=True, text=True, timeout=limit, errors="replace")
        return p.returncode, p.stdout + p.stderr
    except subprocess.TimeoutExpired:
        return 124, "timed out"

def project(tree, test):
    return next((tree / "tests" / test).glob("*.csproj"))

def result(out, code):
    return code, frozenset(l.strip()[:160] for l in out.splitlines() if l.startswith("FAIL"))

def measure(tree, built, tests):
    app = tree / "app"; code = 0
    if set(tests) & set(APP): code, out = run(["dotnet", "publish", "src/DrewOrbit.csproj", "-c", "Release", "-p:EnableWindowsTargeting=true", "-v", "q", "-o", app], tree, 600)
    if code: return None, "\n".join(l for l in out.splitlines() if "error" in l)[:300]
    found = {}
    for t in [t for t in APP if t in tests]:
        extra = {"odd-input": ["7", "300"], "screen-tricks": ["-", "4B", "-", "--answers"]}.get(t, [])
        found[t] = result(*reversed(run(["dotnet", built[t], app, *extra], tree)))
    for t in [t for t in SOURCE if t in tests and (tree / "tests" / t).exists()]:
        code, out = run(["dotnet", "run", "--project", project(tree, t), "-c", "Release"], tree)
        found[t] = result(out, code)
    return found, ""

def main():
    scratch = Path(sys.argv[1]).resolve(); wanted = sys.argv[2:]
    tree = scratch / "copy"
    if tree.exists(): shutil.rmtree(tree)
    shutil.copytree(ROOT, tree, ignore=shutil.ignore_patterns(".git", "bin", "obj", "artifacts"))
    built = {}
    for t in APP:
        code, out = run(["dotnet", "build", project(tree, t), "-c", "Release", "-v", "q"], tree)
        if code: sys.exit(f"{t} doesn't build:\n{out[-1500:]}")
        built[t] = next((project(tree, t).parent / "bin" / "Release").rglob(project(tree, t).stem + ".dll"))
    base, why = measure(tree, built, APP + SOURCE)
    if base is None: sys.exit("The unchanged copy doesn't build: " + why)
    for t, (code, fails) in base.items(): print(f"unchanged {t}: exit {code}, {len(fails)} failed", flush=True)
    noticed = missed = 0
    for name, file, old, new in BREAKS:
        if wanted and not any(w in name for w in wanted): continue
        path = tree / "src" / file
        if not path.exists(): print(f"NOT HERE   {name}: this version has no {file}", flush=True); continue
        raw = path.read_bytes(); text = raw.decode("utf-8-sig"); crlf = "\r\n" in text
        text = text.replace("\r\n", "\n")
        if text.count(old) < 1: print(f"NOT HERE   {name}: its code is not in this version", flush=True); continue
        path.write_text(text.replace(old, new), encoding="utf-8", newline="\r\n" if crlf else "\n")
        found, why = measure(tree, built, READ[file])
        path.write_bytes(raw)
        if found is None: print(f"NO BUILD   {name}: {why}", flush=True); missed += 1; continue
        by = [f"{t} ({len(f - base[t][1]) or 'stopped'})" for t, (c, f) in found.items() if f - base[t][1] or (c != 0) != (base[t][0] != 0)]
        if by: noticed += 1
        else: missed += 1
        print(("NOTICED    " if by else "MISSED     ") + name + (": " + ", ".join(by) if by else ""), flush=True)
    print(f"{noticed} noticed, {missed} missed.")
    return 1 if missed else 0

sys.exit(main())
