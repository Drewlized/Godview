#:property PublishAot=false
// Run after a Release publish:
// dotnet run --file tests/orchestration/p1-05/Orchestration.cs -- artifacts/program/DrewOrbit.dll
// Reflection keeps this deterministic harness outside the production assembly.
using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;

var assembly = Assembly.LoadFrom(Path.GetFullPath(args.Single()));
Type T(string name) => assembly.GetType("DrewOrbit." + name, true)!;
object New(string name, params object?[] values) =>
    Activator.CreateInstance(T(name), BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
        binder: null, args: values, culture: null)!;
object Call(object target, string method, params object?[] values) =>
    target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
        .Invoke(target, values)!;
object Static(string type, string method, params object?[] values) =>
    T(type).GetMethod(method, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!
        .Invoke(null, values)!;
object EnumValue(string type, string value) => Enum.Parse(T(type), value);
int failures = 0, checks = 0;
void Check(bool ok, string name) {
    checks++;
    Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {name}");
    if (!ok) failures++;
}
string[] Strings(object value) => ((IEnumerable)value).Cast<object>().Select(x => x.ToString()!).ToArray();
object Plan(params object[] specs) {
    var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(T("OrchestrationActionSpec")))!;
    foreach (var spec in specs) list.Add(spec);
    return list;
}
object Spec(string id, string app, string[] deps, string key) =>
    New("OrchestrationActionSpec", id, app, id, deps, key, "target exists", "fresh state confirms outcome");
object Result(string id, long version, string key, bool success = true, string evidence = "fresh state readback") =>
    New("OrchestrationActionResult", id, version, success, "done", evidence, key);
object NewTask(string instruction, int limit = 128) => New("ConversationOrchestrator", instruction, limit);

var task = NewTask("Prepare the report");
string taskId = (string)task.GetType().GetProperty("TaskId", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(task)!;
Check(taskId.Length == 32, "stable task identifier is created");
Call(task, "AddPlan", Plan(Spec("a", "Word", [], "write-a"), Spec("b", "Excel", ["a"], "write-b"), Spec("c", "PowerPoint", ["b"], "write-c")));
Check(Strings(Call(task, "TopologicalOrder")).SequenceEqual(["a", "b", "c"]), "dependency graph has deterministic topological order");
Check(Strings(Call(task, "ReadyActions")).SequenceEqual(["a"]), "only dependency-free action is initially ready");
long version = (long)task.GetType().GetProperty("PlanVersion", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(task)!;
object?[] startArgs = ["a", version, null];
bool started = (bool)Call(task, "TryStart", startArgs);
var token = (CancellationToken)startArgs[2]!;
Check(started && !token.IsCancellationRequested, "ready action starts with a cancellation token");
Check((bool)Call(task, "Complete", Result("a", version, "write-a")), "action completes only with independent evidence");
Check(Strings(Call(task, "ReadyActions")).SequenceEqual(["b"]), "dependent action unlocks after verified predecessor");
Check(!((bool)Call(task, "TryStart", "a", version, out _)), "completed action cannot be dispatched twice");

var stale = NewTask("Open the first document");
Call(stale, "AddPlan", Plan(Spec("open", "Explorer", [], "open-once")));
long staleVersion = (long)stale.GetType().GetProperty("PlanVersion", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(stale)!;
object?[] staleStart = ["open", staleVersion, null];
Check((bool)Call(stale, "TryStart", staleStart), "old-plan action starts");
Check((bool)Call(stale, "Revise", "Open the other document"), "correction increments the plan version");
var staleToken = (CancellationToken)staleStart[2]!;
Check(staleToken.IsCancellationRequested, "correction propagates cancellation to in-flight work");
Check(!(bool)Call(stale, "Complete", Result("open", staleVersion, "open-once")), "late result from superseded plan is rejected");

var stopped = NewTask("Type a draft");
Call(stopped, "AddPlan", Plan(Spec("type", "Notepad", [], "type-once")));
long stopVersion = (long)stopped.GetType().GetProperty("PlanVersion", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(stopped)!;
object?[] stopStart = ["type", stopVersion, null];
Call(stopped, "TryStart", stopStart);
var stopToken = (CancellationToken)stopStart[2]!;
Check((bool)Call(stopped, "Cancel", "User said stop") && stopToken.IsCancellationRequested, "stop cancels in-flight action");
Check(!(bool)Call(stopped, "Resume"), "cancelled task cannot be resumed");

var paused = NewTask("Review the page");
Check((bool)Call(paused, "Pause") && (bool)Call(paused, "Resume"), "pause and keep-going lifecycle transitions are explicit");

var refs = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(T("OrchestrationReference")))!;
refs.Add(New("OrchestrationReference", "left", "First card", "Browser", 1L, false, false));
refs.Add(New("OrchestrationReference", "right", "Second card", "Browser", 2L, false, false));
var ambiguous = Static("ContextualReferenceResolver", "Resolve", "that one", refs, null);
Check((bool)ambiguous.GetType().GetProperty("Ambiguous", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(ambiguous)!,
    "that one is held when multiple unselected candidates exist");
var other = Static("ContextualReferenceResolver", "Resolve", "the other one", refs, "left");
Check((bool)other.GetType().GetProperty("Resolved", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(other)! &&
      (string?)other.GetType().GetProperty("ReferenceId", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(other) == "right",
    "the other one resolves only the unique alternative");
refs[0] = New("OrchestrationReference", "left", "First card", "Browser", 1L, true, false);
var selected = Static("ContextualReferenceResolver", "Resolve", "that one", refs, null);
Check((string?)selected.GetType().GetProperty("ReferenceId", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(selected) == "left",
    "that one follows a uniquely focused grounded reference");

var directive = Static("ConversationDirective", "Parse", "Stop");
Check(directive.ToString()!.Contains("Stop", StringComparison.Ordinal), "stop directive is recognized");
directive = Static("ConversationDirective", "Parse", "Keep going");
Check(directive.ToString()!.Contains("Resume", StringComparison.Ordinal), "resume directive is recognized");
directive = Static("ConversationDirective", "Parse", "Actually do this instead: summarize the page");
Check(directive.ToString()!.Contains("ReplaceInstruction", StringComparison.Ordinal), "correction directive is recognized");
directive = Static("ConversationDirective", "Parse", "detén");
Check(directive.ToString()!.Contains("Stop", StringComparison.Ordinal), "Spanish stop directive is recognized");

var bounded = NewTask("Bounded history", 8);
for (int i = 0; i < 12; i++) Call(bounded, "Revise", "Revision " + i);
Check(((IEnumerable)bounded.GetType().GetProperty("Events", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(bounded)!).Cast<object>().Count() == 8,
    "event history is bounded");

Console.WriteLine($"SUMMARY {checks - failures}/{checks} deterministic checks passed");
return failures == 0 ? 0 : 1;
