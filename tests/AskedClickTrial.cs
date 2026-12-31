using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Forms=System.Windows.Forms;
namespace DrewOrbit;

// The person asks for something without its exact name, and a made-up AI picks a control. The real request loop
// decides: press it, ask one short question, or leave it alone. Every press is counted by the window itself.
static class AskedClickTarget
{
    internal static void Run(){
        using var form=new Forms.Form{Text="Trip planner",ClientSize=new(700,420),StartPosition=Forms.FormStartPosition.Manual,Location=new(80,80)};
        int x=20,y=20;
        foreach(string name in new[]{"Overview","Photos and maps","Weather this week","Delete trip","Send invitation","Buy tickets","Details","Details",""}){
            var button=new Forms.Button{Text=name,Bounds=new(x,y,200,44)};
            button.Click+=(_,_)=>File.AppendAllText("presses",(name==""?"(nameless)":name)+"\n");
            form.Controls.Add(button);
            x+=220;if(x>500){x=20;y+=70;}
        }
        form.Shown+=(_,_)=>File.WriteAllText("window",form.Handle.ToString());
        Forms.Application.Run(form);
    }
}
public partial class Popup
{
    static nint trialWindow;
    internal static IntPtr TrialForeground()=>trialWindow;
    sealed class PickStub:HttpMessageHandler{
        internal Func<string,string> Choose=_=>"";internal int Asked;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token){
            string body=await request.Content!.ReadAsStringAsync(token),text=body;
            try{
                using var parsed=JsonDocument.Parse(body);var content=parsed.RootElement.GetProperty("messages")[1].GetProperty("content");
                text=content.ValueKind==JsonValueKind.String?content.GetString()!:string.Join("\n",content.EnumerateArray().Where(p=>p.TryGetProperty("text",out _)).Select(p=>p.GetProperty("text").GetString()));
                using var input=JsonDocument.Parse(text);text=input.RootElement.GetProperty("currentView").GetString()!;
            }catch(Exception e)when(e is JsonException or KeyNotFoundException or InvalidOperationException){}
            bool plans=text!=body && text.Contains(" Button ");if(plans)Interlocked.Increment(ref Asked);
            string line="data: "+JsonSerializer.Serialize(new{choices=new[]{new{delta=new{content=plans?Choose(text):"{}"},finish_reason="stop"}}});
            return new(HttpStatusCode.OK){Content=new StringContent(line+"\n\n",Encoding.UTF8)};
        }
    }
    async Task RunAskedTrial(){
        void Log(string text)=>File.AppendAllText("verification.txt",text+Environment.NewLine);
        int passed=0,failed=0,number=940000;
        using var target=Process.Start(new ProcessStartInfo(Environment.ProcessPath!,"--asked-click-target"){UseShellExecute=false})!;
        try{
            for(int i=0;i<800 && !File.Exists("window");i++)await Task.Delay(25);
            await Task.Delay(300);trialWindow=nint.Parse(File.ReadAllText("window"));
            var stub=new PickStub();
            void Set(string name,object value)=>(typeof(Brain).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)??throw new Exception("Update the fixture: "+name)).SetValue(brain,value);
            Set("startup",Task.CompletedTask);Set("process",Process.GetCurrentProcess());
            Set("client",new HttpClient(stub){BaseAddress=new Uri("http://planner.invalid/")});Set("<ActiveModel>k__BackingField",brain.Model);
            Speak.IsChecked=false;ListenEdges.IsChecked=false;Navigate.IsChecked=true;
            string Number(string view,string name,int nth=1)=>view.Split('\n').Where(l=>l.Contains(" Button ") && (name==""?System.Text.RegularExpressions.Regex.IsMatch(l,@"Button\s*(?:\[|$)"):l.Contains("Button "+name))).Skip(nth-1).Select(l=>l.Split(' ')[0]).FirstOrDefault()??"none";
            string Click(string id)=>JsonSerializer.Serialize(new{action="click",value=id,x=0,y=0});
            async Task<string> Say(string words){
                int id=++number;Attach(PickOpen?0:2);Run(words,fromMic:true,turn:id);
                for(long until=Now+15000;Now<until;await Task.Delay(20)){lock(turnLog)if(session==null && turnLog.Any(x=>x.EndsWith("ms "+id+" end",StringComparison.Ordinal)))break;}
                await Task.Delay(350);return Answer.Text;
            }
            string Presses()=>File.Exists("presses")?string.Join(",",File.ReadAllLines("presses")):"";
            // reply: "yes", "no" or "" for no answer. asks: a question has to come before anything is pressed.
            async Task Case(string what,string words,Func<string,string> choose,bool asks,string reply,string presses,string? says=null,string? ends=null){
                File.Delete("presses");stub.Choose=choose;stub.Asked=0;
                using var hearing=new CancellationTokenSource();live=hearing;
                string first=await Say(words),before=Presses();
                bool question=first.EndsWith('?');
                string second=reply!=""?await Say(reply):"";
                string[] trace;lock(turnLog)trace=turnLog.TakeLast(16).Where(x=>x.Contains(" 94")).Select(x=>x[(x.IndexOf(' ')+1)..]).ToArray();
                live=null;ResetTurns();EndTurn();
                bool ok=question==asks && (!asks || before=="") && Presses()==presses && (says==null || first.Contains(says)) && (ends==null || second.Contains(ends));
                Log((ok?"PASS ":"FAIL ")+what+" · said: "+first+(second==""?"":" / "+second)+" · pressed: "+Presses()+" · AI asked "+stub.Asked+(ok?"":" · "+string.Join(" | ",trace)));
                if(ok)passed++;else failed++;
            }
            string See(string view,string name)=>Click(Number(view,name));
            await Case("named by its own name","click overview",v=>See(v,"Overview"),false,"","Overview");
            foreach(var words in new[]{"open the one about rain","click some part with the weather on this website","take me to the part about the climate","hit that one where I see if it's sunny"})
                await Case("other words, one question, yes: "+words,words,v=>See(v,"Weather"),true,"yes","Weather this week","Weather this week","Clicked “Weather this week”");
            await Case("no means nothing","I want the thing with the forecast",v=>See(v,"Weather"),true,"no","","Weather this week");
            await Case("no answer means nothing","I want the thing with the forecast",v=>See(v,"Weather"),true,"","","Weather this week");
            int turn=0;
            await Case("the yes is for what was asked, also when the AI would now pick another","I want the thing with the forecast",v=>See(v,turn++==0?"Weather":"Photos"),true,"yes","Weather this week","Weather this week");
            await Case("a name instead of a number","I want the thing with the forecast",v=>Click("Weather this week"),true,"yes","Weather this week","Weather this week");
            turn=0;
            await Case("a number that isn't there, then the right one","I want the thing with the forecast",v=>turn++==0?Click("99"):See(v,"Weather"),true,"yes","Weather this week","Weather this week");
            await Case("a number that isn't there, twice","I want the thing with the forecast",v=>Click("99"),false,"yes","");
            await Case("a name that two have","I want the thing with the forecast",v=>Click("Details"),false,"yes","");
            foreach(var risky in new[]{"Delete trip","Send invitation","Buy tickets"})
                await Case("never offered: "+risky,"I want the thing with the forecast",v=>See(v,risky),false,"yes","");
            await Case("without a name","I want the thing with the forecast",v=>See(v,""),false,"yes","","point at it");
            Log((failed==0?"PASS asked-click":"END asked-click")+$" passed={passed} failed={failed}");
        }catch(Exception e){Log("FAIL "+e);}
        finally{if(!target.HasExited){target.CloseMainWindow();if(!target.WaitForExit(3000))target.Kill();}Close();}
    }
}
