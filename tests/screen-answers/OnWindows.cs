using System;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Drawing;

namespace DrewOrbit;
// Reads the made-up screens the way GODVIEW does on a real PC: Windows' own accessibility and text reader.
// Built together with src by OnWindows.ps1. A window handle and a name come in on each line, one JSON line goes out.
static class ScreensOnWindows{
    static readonly JsonSerializerOptions plain=new(){Encoder=JavaScriptEncoder.UnsafeRelaxedJsonEscaping};
    static void Main()=>Task.Run(Run).GetAwaiter().GetResult();
    static async Task Run(){
        Console.OutputEncoding=new System.Text.UTF8Encoding(false);
        var read=typeof(ScreenReader).GetMethod("Controls",BindingFlags.Static|BindingFlags.NonPublic)!;
        while(Console.ReadLine() is string line){
            var o=new JsonObject{["id"]=line.Split(' ')[0]};
            try{
                nint window=0;
                for(int i=0;i<100 && window==0;i++){
                    foreach(var p in Process.GetProcessesByName("chrome").Concat(Process.GetProcessesByName("msedge"))){
                        if(p.MainWindowHandle!=0 && p.MainWindowTitle.Contains(line[(line.IndexOf(' ')+1)..],StringComparison.Ordinal))window=p.MainWindowHandle;}
                    if(window==0)await Task.Delay(50);
                }
                if(window==0)throw new Exception("no window");
                var clock=Stopwatch.StartNew();
                bool hidden=await Desktop.MayBePrivate(window,default);o["privateMs"]=clock.ElapsedMilliseconds;
                if(hidden)throw new Exception("taken for private");
                clock.Restart();
                var seen=await ScreenReader.Read(window,null,default);o["ms"]=clock.ElapsedMilliseconds;
                clock.Restart();var parts=(ScreenNotes.Control[])read.Invoke(null,[(IntPtr)window,CancellationToken.None])!;o["controlMs"]=clock.ElapsedMilliseconds;
                parts=ScreenSecrets.Hide(parts,seen.Words).Controls; // As Read does it. What the model gets is checked too.
                if(line.Contains("password") || line.Contains("shown") || line.Contains("no-name") || line.Contains("ordinary"))o["notes"]=seen.Notes.Text("");
                // The page's corner, so that places can be compared with the made-up page.
                var page=AutomationElement.FromHandle(window).FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.AutomationIdProperty,"RootWebArea"))?.Current.BoundingRectangle??default;
                if(page.IsEmpty || page.Width<1)throw new Exception("no page");
                JsonArray Box(Rectangle r)=>new((int)(r.Left-page.X),(int)(r.Top-page.Y),(int)(r.Right-page.X),(int)(r.Bottom-page.Y));
                o["page"]=new JsonArray((int)page.Width,(int)page.Height);
                o["controls"]=new JsonArray(parts.Select(c=>(JsonNode)new JsonObject{["role"]=c.Kind,["name"]=c.Name,["value"]=c.Value,["help"]=c.Help,["secret"]=c.Secret,["toggle"]=c.On,["selected"]=c.Selected,["dialog"]=c.Dialog,["box"]=Box(c.Box)}).ToArray());
                o["words"]=new JsonArray(seen.Words.Select(w=>(JsonNode)new JsonObject{["text"]=w.Text,["box"]=Box(w.Box)}).ToArray());
                o["text"]=seen.Notes.Text("").Length;
            }catch(Exception e){o["error"]=(e.InnerException??e).GetType().Name+": "+(e.InnerException??e).Message;}
            Console.WriteLine(o.ToJsonString(plain));Console.Out.Flush();
        }
    }
}
