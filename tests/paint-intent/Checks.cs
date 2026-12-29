using System.Reflection;

var apps = Assembly.LoadFrom(Path.GetFullPath(args[0])).GetType("DrewOrbit.Apps", true)!;
const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static;
var parse = apps.GetMethod("AppRequest", flags)!.CreateDelegate<Func<string,string?>>();
var cache = apps.GetField("Cache", flags)!.GetValue(null)!;
bool Loaded() => (bool)cache.GetType().GetProperty("IsValueCreated")!.GetValue(cache)!;
if (Loaded()) throw new Exception("Expected cold cache");
foreach (var text in new[] { "Could you open Paint for me?", "launch Microsoft Paint",
    "Start MS Paint", "pull M S Paint up", "open PAINT app" })
    if (parse(text) != "Paint") throw new Exception(text);
if (Loaded()) throw new Exception("Intent parsing triggered application discovery");
foreach (var text in new[] { "Don't open Paint", "never start Paint", "open Paint and then close it",
    "open Paint\nlaunch Paint", "open Paint instead", "open Paint; calc", "open Paint.exe" })
    if (parse(text) != null) throw new Exception(text);
bool installed = (bool)apps.GetMethod("Has", flags)!.Invoke(null, ["Paint"])!;
Console.WriteLine($"Paint installed={installed}");
if (!installed)
{
    if (apps.GetMethod("Match")!.Invoke(null, ["Open Paint"]) != null)
        throw new Exception("Missing Paint produced a launch plan");
    if ((bool)apps.GetMethod("NamedLaunch")!.Invoke(null, ["Paint","Open Paint"])!)
        throw new Exception("Missing Paint qualified for named launch");
}
Console.WriteLine("PASS Paint aliases, negatives, cold discovery and installed-state checks");
