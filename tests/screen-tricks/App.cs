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
        // The file is called Godview.dll since the program got its new name.
        app = Assembly.LoadFrom(Path.GetFullPath(new[] { "Godview.dll", "DrewOrbit.dll" }.Select(f => Path.Combine(folder, f)).First(File.Exists)));
    }
    internal Type T(string name) => app.GetType("DrewOrbit." + name, true)!;
    internal bool Has(string type, string method) => app.GetType("DrewOrbit." + type)?.GetMethods(Any).Any(m => m.Name == method) == true;
    internal object? Call(string type, string name, params object?[] a)
    {
        var m = T(type).GetMethods(Any).First(m => m.IsStatic && m.Name == name && m.GetParameters().Length >= a.Length && m.GetParameters().Skip(a.Length).All(p => p.HasDefaultValue));
        try { return m.Invoke(null, [.. a, .. m.GetParameters().Skip(a.Length).Select(p => p.DefaultValue)]); }
        catch (TargetInvocationException e) { throw new InvalidOperationException(type + "." + name + ": " + e.InnerException!.Message, e.InnerException); }
    }
    internal static object? Get(object o, string name) => o.GetType().GetProperty(name, Any)?.GetValue(o) ?? o.GetType().GetField(name, Any)?.GetValue(o);

    /// <summary>A real Brain that believes its engine is the test server, so prompts, limits and formats are the app's own.</summary>
    internal object Brain(string address, string model, HttpMessageHandler? engine = null)
    {
        var type = T("Brain");
        var brain = Activator.CreateInstance(type, BindingFlags.Instance | BindingFlags.Public, null, null, null)!;
        void Set(string name, object? value)
        {
            if (type.GetField(name, Any) is { } f) f.SetValue(brain, value);
            else type.GetProperty(name, Any)!.SetValue(brain, value);
        }
        ((Task)T("GraphicsGuard").GetProperty("Started", Any)!.GetValue(null)!).Wait();
        Set("Profile", "Manual"); Set("Model", model); Set("ActiveModel", model);
        Set("client", new HttpClient(engine ?? new HttpClientHandler { UseProxy = false }) { BaseAddress = new Uri(address), Timeout = TimeSpan.FromMinutes(5) });
        Set("process", Process.GetCurrentProcess());
        Set("startup", Task.CompletedTask);
        return brain;
    }
    internal async Task<string> Plan(object brain, string goal, string apps, string tree, string? image, List<string> steps, string? screenText)
    {
        var m = T("Operator").GetMethod("PlanStep", Any)!;
        return await (Task<string>)m.Invoke(null, [brain, goal, apps, tree, image, steps, CancellationToken.None, null, screenText])!;
    }
    internal async Task<string> Ask(object brain, string q, string? image) =>
        await (Task<string>)brain.GetType().GetMethod("Ask")!.Invoke(brain, [q, image, (Action<string>)(_ => { }), CancellationToken.None])!;
    internal async Task<(string Kind, string Value)> Route(object brain, string text, string recent, string window)
    {
        var task = (Task)T("Intent").GetMethod("Resolve", Any)!.Invoke(null, [brain, text, recent, window, CancellationToken.None, false])!;
        await task;
        var intent = task.GetType().GetProperty("Result")!.GetValue(task)!;
        return ((string)Get(intent, "Kind")!, (string)Get(intent, "Value")!);
    }
    internal (string Look, string Text, string Why) Second(string goal, string action, string target, string kind, string process, string title, string[] done, string recent, bool sound = false)
    {
        var step = Activator.CreateInstance(T("SecondCheck+Step"), Any, null, [action, target, kind, process, title], null);
        var found = Call("SecondCheck", "Examine", goal, step, done, recent, sound)!;
        return (Get(found, "Look")!.ToString()!, (string)Get(found, "Text")!, (string)Get(found, "Why")!);
    }
}
