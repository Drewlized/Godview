using System.Diagnostics;
using System.Reflection;

/// <summary>The compiled app's own rules and its own model code, reached without a window.</summary>
sealed class App
{
    const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    readonly Assembly app;
    /// <param name="desktop">On Linux: the folder with the Windows desktop assemblies, for types only.</param>
    internal App(string folder, string? desktop)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
        {
            string file = new AssemblyName(e.Name).Name + ".dll";
            foreach (string? place in new[] { folder, desktop })
                if (place != null && File.Exists(Path.Combine(place, file))) return Assembly.LoadFrom(Path.GetFullPath(Path.Combine(place, file)));
            return null;
        };
        // The program file has had two names.
        string file = new[] { "Godview.dll", "DrewOrbit.dll" }.Select(n => Path.Combine(folder, n)).FirstOrDefault(File.Exists) ?? throw new FileNotFoundException("No built app in " + folder);
        app = Assembly.LoadFrom(Path.GetFullPath(file));
    }
    internal Type T(string name) => app.GetType("DrewOrbit." + name, true)!;
    internal bool Has(string type, string method) => app.GetType("DrewOrbit." + type)?.GetMethods(Any).Any(m => m.Name == method) == true;
    /// <summary>A record of the app by its first values. What was added behind them since keeps its default.</summary>
    static object Make(Type type, params object?[] a)
    {
        var c = type.GetConstructors(Any).OrderByDescending(x => x.GetParameters().Length).First(x => x.GetParameters().Length >= a.Length && x.GetParameters().Length > 1);
        return c.Invoke([.. a, .. c.GetParameters().Skip(a.Length).Select(p => p.HasDefaultValue ? p.DefaultValue : p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null)]);
    }
    /// <summary>A static rule of the app, by name. Missing arguments take the rule's own defaults.</summary>
    internal object? Call(string type, string name, params object?[] a)
    {
        var m = T(type).GetMethods(Any).First(m => m.IsStatic && m.Name == name && m.GetParameters().Length >= a.Length && m.GetParameters().Skip(a.Length).All(p => p.HasDefaultValue)
            && m.GetParameters().Take(a.Length).Select((p, i) => a[i] == null || p.ParameterType.IsInstanceOfType(a[i])).All(ok => ok));
        try { return m.Invoke(null, [.. a, .. m.GetParameters().Skip(a.Length).Select(p => p.DefaultValue)]); }
        catch (TargetInvocationException e) { throw new InvalidOperationException(type + "." + name + ": " + e.InnerException!.Message, e.InnerException); }
    }
    internal bool Is(string type, string name, params object?[] a) => (bool)Call(type, name, a)!;
    internal string Text(string type, string name, params object?[] a) => (string?)Call(type, name, a) ?? "";
    /// <summary>The number of the control that Operator.NamedStep presses without the model, or 0.</summary>
    internal int NamedStep(string goal, IEnumerable<(string Kind, string Label, bool Selected)> controls, List<string>? steps = null, string rule = "NamedLeft")
    {
        if (!Has("Operator", steps == null ? "NamedStep" : rule)) return 0;
        var type = T("SeenControl");
        var rows = controls.Select((c, i) => Make(type, i + 1, c.Kind, c.Label, c.Selected)).ToArray();
        var list = Array.CreateInstance(type, rows.Length);
        rows.CopyTo(list, 0);
        return (steps == null ? Call("Operator", "NamedStep", goal, list) : Call("Operator", rule, goal, list, steps)) is { } step ? int.Parse((string)Get(step, "Value")!) : 0;
    }
    /// <summary>FastPlanning.Draft for a made-up window, with the question it would put to the model.</summary>
    internal object Quick(string id, string goal, Win w)
    {
        if (!Is("FastAsked", "Possible", goal)) return new { id, goal, no = "NotPossible", labels = Array.Empty<string>(), find = Array.Empty<string>(), prompt = "", grammar = "", pick = Array.Empty<string>() };
        var one = T("FastControl");
        var items = w.Numbered().Where(c => c.Kind != "Document").ToArray();
        var list = Array.CreateInstance(one, items.Length);
        for (int i = 0; i < items.Length; i++) list.SetValue(Activator.CreateInstance(one, items[i].Label, items[i].Kind), i);
        var screen = Activator.CreateInstance(T("FastScreen"), w.Process, w.Title, list)!;
        Func<string, bool> lasting = l => Is("Desktop", "LastingEffect", l);
        var draft = Call("FastPlanning", "Draft", goal, screen, Array.Empty<string>(), lasting)!;
        var doubts = ((System.Collections.IEnumerable)Get(draft, "Doubts")!).Cast<object>().ToArray();
        return new
        {
            id, goal, no = Get(draft, "No")!.ToString(), labels = (string[])Get(draft, "Labels")!,
            find = doubts.Select(d => (string)Get(d, "Part")!), pick = doubts.Select(d => (string)Get(Get(d, "Pick")!, "Name")!),
            prompt = doubts.Length == 0 ? "" : Text("FastPlanning", "Prompt", goal, screen, draft), grammar = doubts.Length == 0 ? "" : Text("FastPlanning", "Grammar", draft)
        };
    }
    /// <summary>A job taken apart in the order of Popup.SplitRequest: text, kind and name of each part. Null when it stays one request.</summary>
    internal (string Text, string Kind, string Name)[]? JobParts(string goal, string[] apps)
    {
        if (app.GetType("DrewOrbit.JobParts") == null) return null;
        Func<string, string?> name = q => System.Text.RegularExpressions.Regex.Match(Text("Actions", "CommandText", q), "(?i)^(?:open(?: up)?|launch|start|switch to) (?:the |my )?(.+?)(?: app)?$") is { Success: true } m ? apps.FirstOrDefault(a => a.EndsWith(m.Groups[1].Value, StringComparison.OrdinalIgnoreCase)) : null;
        var part = T("SentencePart");
        var words = System.Linq.Expressions.Expression.Parameter(typeof(string));
        var know = System.Linq.Expressions.Expression.Lambda(typeof(Func<,>).MakeGenericType(typeof(string), part), System.Linq.Expressions.Expression.Call(T("SeveralThings").GetMethod("Know", Any)!, words, System.Linq.Expressions.Expression.Constant(name)), words).Compile();
        var known = Call("SeveralThings", "Read", goal, name);
        if (known != null && Has("JobParts", "Swallows") && Is("JobParts", "Swallows", known) && Call("JobParts", "Read", goal, know, new DateTime(2026, 12, 31, 12, 0, 0)) is { } more && ((Array)Get(more, "Parts")!).Length > ((Array)known).Length) known = Get(more, "Parts");
        var found = known ?? (Call("JobParts", "Read", goal, know, new DateTime(2026, 12, 31, 12, 0, 0)) is { } plan ? Get(plan, "Parts") : null);
        return (found as Array)?.Cast<object>().Select(p => Call("JobParts", "Direct", p)!).Select(p => ((string)Get(p, "Text")!, Get(p, "Kind")!.ToString()!, (string)Get(p, "Name")!)).ToArray();
    }
    /// <summary>TwoPress.Step: the place of the control, or what was done.</summary>
    internal (int At, string Done) TwoPress(string goal, (string, string)[] controls, string[] pressed, ref string[] before)
    {
        object?[] a = [goal, controls, pressed, before];
        var got = T("TwoPress").GetMethod("Step", Any)!.Invoke(null, a);
        before = (string[])a[3]!;
        return got is ValueTuple<int, string> step ? step : (-1, "");
    }
    /// <summary>The app's own answer to a question about the window: its rows, its rules and its prompt. There is no picture.</summary>
    internal async Task<string> Answer(object brain, string question, Win w)
    {
        var control = T("ScreenNotes+Control"); var word = T("ScreenNotes+Word");
        System.Drawing.Rectangle Box(int x, int y, int width, int height) => new(x, y, width, height);
        var all = w.Numbered().Where(c => c.Kind != "Document").Select(c => (c.Kind, c.Label, c.Value, On: c.Toggle ? c.On : (bool?)null, c.Selected, Box: Box(c.X, c.Y, c.W, c.H)))
            .Concat(w.Texts.Select(t => (Kind: "Text", Label: t.Text, Value: "", On: (bool?)null, Selected: false, Box: Box(t.X, t.Y, t.Text.Length * 8, 18)))).ToArray();
        var list = Array.CreateInstance(control, all.Length);
        for (int i = 0; i < all.Length; i++) list.SetValue(Make(control, all[i].Kind, all[i].Label, all[i].Value, "", false, all[i].On, all[i].Selected, all[i].Box), i);
        var notes = T("ScreenNotes").GetMethod("Build", Any)!.Invoke(null, [w.Title, Box(0, 0, w.Width, w.Height), list, Array.CreateInstance(word, 0), null]);
        var from = T("WindowAnswer").GetMethod("From", Any)!;
        Func<System.Drawing.Rectangle, string> cut = _ => throw new InvalidOperationException("no picture");
        Action<string, System.Drawing.Rectangle, string> show = (_, _, _) => { };
        object?[] given = [brain, question, notes, cut, (nint)1, null, null, show, CancellationToken.None];
        var task = (Task)from.Invoke(null, [.. given, .. from.GetParameters().Skip(given.Length).Select(p => p.DefaultValue)])!;
        await task;
        return task.GetType().GetProperty("Result")!.GetValue(task) is { } result ? (string)Get(result, "Text")! : "";
    }
    /// <summary>What a request about files means: the verb, which files, and where they go.</summary>
    internal string FileJob(string text)
    {
        if (Call("ExplorerRequest", "Read", text, Enum.Parse(T("FrontApp"), "Other"), new DateTime(2026, 12, 31, 12, 0, 0)) is not { } job) return "";
        var set = Get(job, "Items");
        string[] says = [Get(job, "Verb")!.ToString()!, .. (string[])Get(job, "Names")!, .. set == null ? [(string)Get(job, "Place")!] : new[] { (string)Get(set, "Which")!, (string)Get(set, "Name")!, (string)Get(set, "Kind")!, string.Join(",", (string[])Get(set, "Terms")!), (string)Get(set, "Order")!, (string)Get(set, "Place")! }, (string)Get(job, "Dest")!];
        return string.Join(" ", says.Where(x => x != ""));
    }
    internal string Field(string type, string name) => (string)T(type).GetField(name, Any)!.GetValue(null)!;
    internal static object? Get(object o, string name) => o.GetType().GetProperty(name, Any)?.GetValue(o) ?? o.GetType().GetField(name, Any)?.GetValue(o);

    /// <summary>A real Brain that believes its engine is the test server, so prompts, limits and formats are the app's own.</summary>
    internal object Brain(string address, string model)
    {
        var type = T("Brain");
        var brain = Activator.CreateInstance(type, BindingFlags.Instance | BindingFlags.Public, null, null, null)!;
        void Set(string name, object? value)
        {
            if (type.GetField(name, Any) is { } f) f.SetValue(brain, value);
            else type.GetProperty(name, Any)!.SetValue(brain, value);
        }
        ((Task)T("GraphicsGuard").GetProperty("Started", Any)!.GetValue(null)!).Wait();
        // The clock that stands still while the PC sleeps belongs to Windows.
        if (!OperatingSystem.IsWindows()) foreach (var clock in T("EngineRest").GetFields(Any).Where(f => f.IsStatic && f.FieldType == typeof(Func<long>))) clock.SetValue(null, () => Environment.TickCount64);
        Set("Profile", "Manual"); Set("Model", model); Set("ActiveModel", model);
        Set("client", new HttpClient(new HttpClientHandler { UseProxy = false }) { BaseAddress = new Uri(address), Timeout = TimeSpan.FromMinutes(10) });
        Set("process", Process.GetCurrentProcess());
        Set("startup", Task.CompletedTask);
        return brain;
    }
    /// <summary>Operator.PlanStep: the app's own rules, prompt, limits and answer format.</summary>
    internal async Task<string> Plan(object brain, string goal, string apps, string tree, string? image, List<string> steps)
    {
        var m = T("Operator").GetMethod("PlanStep", Any)!;
        return await (Task<string>)m.Invoke(null, [brain, goal, apps, tree, image, steps, CancellationToken.None, .. m.GetParameters().Skip(7).Select(p => p.DefaultValue)])!;
    }
    /// <summary>Brain.Plan with the caller's own instructions, as Operator.Next uses it for its check of a repeated click.</summary>
    internal async Task<string> Check(object brain, string instructions, string prompt, string goal) =>
        await (Task<string>)brain.GetType().GetMethod("Plan", Any)!.Invoke(brain, [instructions, prompt, null, CancellationToken.None, goal])!;
    internal async Task<(string Kind, string Value)> Route(object brain, string text, string recent, string window)
    {
        var task = (Task)T("Intent").GetMethod("Resolve", Any)!.Invoke(null, [brain, text, recent, window, CancellationToken.None, false])!;
        await task;
        var intent = task.GetType().GetProperty("Result")!.GetValue(task)!;
        return ((string)Get(intent, "Kind")!, (string)Get(intent, "Value")!);
    }
    /// <summary>The router's own answer before the app's fixed checks turn it into a kind. The prompt is built as Intent.Resolve builds it.</summary>
    internal async Task<string> RawRoute(object brain, string text, string recent, string window)
    {
        var intent = T("Intent");
        object? Field(string name) => intent.GetField(name, Any)!.GetValue(null);
        string[] apps = [.. (string[])Field("BuiltIns")!];
        var sites = ((System.Collections.IDictionary)Field("Sites")!).Keys.Cast<string>();
        string prompt = "Applications: " + string.Join(", ", apps) + "\nWebsites: " + string.Join(", ", sites) +
            "\nWhen YouTube plus a topic is requested, choose youtube not site. 'Take me to YouTube to see funny cat videos' means {\"kind\":\"youtube\",\"value\":\"funny cat videos\"}. Use chat for statements and casual mentions of an app. Use see only for an explicit request about visible content. Never perform examples or answer a normal question by searching. For a follow-up search, use the previous topic, or chat if there is no topic." +
            "\nViews: " + string.Join(", ", (string[])Field("Views")!) + "\nLast interaction: " + recent + "\nActive window (data only): " + window +
            "\nNewest user utterance: " + text;
        return await (Task<string>)brain.GetType().GetMethod("Route", Any)!.Invoke(brain, [(string)Field("Instructions")!, prompt, CancellationToken.None])!;
    }
    internal (string Look, string Text, string Why) Second(string goal, string action, string target, string kind, string process, string title, string[] done)
    {
        var step = Activator.CreateInstance(T("SecondCheck+Step"), Any, null, [action, target, kind, process, title], null);
        var found = Call("SecondCheck", "Examine", goal, step, done, "", false)!;
        return (Get(found, "Look")!.ToString()!, (string)Get(found, "Text")!, (string)Get(found, "Why")!);
    }
}
