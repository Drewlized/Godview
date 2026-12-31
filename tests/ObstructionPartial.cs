using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using Forms=System.Windows.Forms;
using Wpf=System.Windows.Controls;

namespace DrewOrbit;
// Covers that leave part of a control exposed, and windows that cannot be pictured.
internal static partial class Obstruction {
    // Each fixture polls for do-NAME, changes its cover, then writes did-NAME.
    static void Command(string name){
        File.WriteAllText("do-"+name,"");
        Wait("did-"+name);
    }
    static bool Commanded(string name)=>File.Exists("do-"+name) && !File.Exists("did-"+name);
    static void Clicked(string receiver)=>File.AppendAllText("clicks",receiver+"\n");
    static string Clicks()=>File.Exists("clicks")?string.Join(",",File.ReadAllLines("clicks")):"";
    static void Received(string expected,string what){
        SpinWait.SpinUntil(()=>Clicks()==expected,3000);
        Thread.Sleep(150);
        Check(Clicks()==expected,what+", receivers="+Clicks());
    }
    static void CheckPartial(nint h){
        // A 36 by 18 label sits on the center of a 160 by 50 button.
        // UI Automation supplies an exposed clickable point for it.
        Desktop.Inspect(h);
        Command("badge");
        var plan=Operator.Next(null!,"click Forecast",h,[],default).GetAwaiter().GetResult();
        Check(plan.Action=="click","partly covered control accepted: "+plan.Action+" "+plan.Value);
        Desktop.Execute(h,"click",plan.Value,0,0,default,true);
        Received("Forecast","label over center");
        Command("clear");
        // A separate process owns this small topmost window.
        WithTarget("--notice","notice",_=>{
            Desktop.Inspect(h);
            string id=Desktop.DirectClick(h,"click Forecast",out var reason);
            Check(id!="","small foreign window over center accepted: "+reason);
            Desktop.Execute(h,"click",id,0,0,default,true);
            Received("Forecast,Forecast","small foreign window");
            Command("notice-grow");
            foreach(bool pointer in new[]{true,false}){
                bool stopped=false;
                try{Desktop.Execute(h,"click",id,0,0,default,pointer);}
                catch(InvalidOperationException e)when(e.Message.Contains("covered")){stopped=true;}
                Check(stopped,"late foreign cover refused, pointer="+pointer);
            }
            Desktop.Inspect(h);
            Check(Desktop.DirectClick(h,"click Forecast",out reason)=="","control under a foreign window refused");
            Received("Forecast,Forecast","foreign cover adds no click");
        });
    }
    // A modal dialog disables its owner but can sit beside the control. The
    // control keeps its own enabled flag, bounds and exposed point.
    static void CheckModal(nint h){
        File.Delete("clicks");
        Desktop.Inspect(h);
        string id=Desktop.DirectClick(h,"click Forecast",out var why);
        Check(id!="","control before a modal dialog: "+why);
        Command("modal");
        foreach(bool pointer in new[]{true,false}){
            string stopped="";
            try{Desktop.Execute(h,"click",id,0,0,default,pointer);}
            catch(InvalidOperationException e){stopped=e.Message;}
            Received("","late modal dialog adds no click, pointer="+pointer);
            Check(stopped!="","late modal dialog refused, pointer="+pointer+": "+stopped);
        }
        string after="";
        try{Desktop.Inspect(h);after=Desktop.DirectClick(h,"click Forecast",out why);}
        catch(InvalidOperationException e){why=e.Message;}
        Check(after=="","fresh request behind a modal dialog refused: "+why);
        Command("modal-close");
        Desktop.Inspect(h);
        Desktop.Execute(h,"click",Desktop.DirectClick(h,"click Forecast",out _),0,0,default,true);
        Received("Forecast","control works again after the dialog closes");
    }
    static void CheckWpfPartial(nint h){
        File.Delete("clicks");
        Desktop.Inspect(h);
        string id=Desktop.DirectClick(h,"click Forecast",out var why);
        Check(id!="","WPF partly covered control accepted: "+why);
        Desktop.Execute(h,"click",id,0,0,default,true);
        Received("Forecast","WPF label over center");
    }

    // Answers planner requests in memory. No engine, model or network is used.
    sealed class PlannerStub:HttpMessageHandler{
        internal string Reply="",Body="";
        internal int Requests;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token){
            Requests++;
            Body=await request.Content!.ReadAsStringAsync(token);
            string line="data: "+JsonSerializer.Serialize(new{choices=new[]{new{delta=new{content=Reply},finish_reason="stop"}}});
            return new(HttpStatusCode.OK){Content=new StringContent(line+"\n\n",Encoding.UTF8)};
        }
    }
    static Brain Planner(PlannerStub stub){
        // Never disposed: Dispose stops the worker process, which is this test.
        var brain=new Brain();
        void Set(string name,object value)=>(typeof(Brain).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)
            ??throw new Exception("Update the planner fixture: "+name)).SetValue(brain,value);
        Set("startup",Task.CompletedTask);
        Set("process",Process.GetCurrentProcess());
        Set("client",new HttpClient(stub){BaseAddress=new Uri("http://planner.invalid/")});
        Set("<ActiveModel>k__BackingField",brain.Model);
        return brain;
    }
    static string PlannerView(PlannerStub stub){
        // The user message is the JSON input object, with or without a picture part.
        using var body=JsonDocument.Parse(stub.Body);
        var content=body.RootElement.GetProperty("messages")[1].GetProperty("content");
        string text=content.ValueKind==JsonValueKind.String?content.GetString()!:content[1].GetProperty("text").GetString()!;
        using var input=JsonDocument.Parse(text);
        return input.RootElement.GetProperty("currentView").GetString()!;
    }
    internal static bool NoPicture;
    static void CheckUnpictured(nint h){
        NoPicture=true;
        try{CheckWithoutPicture(h);}finally{NoPicture=false;}
    }
    static void CheckWithoutPicture(nint h){
        File.Delete("clicks");
        string reason="";
        try{Operator.Capture(h);}catch(InvalidOperationException e){reason=e.Message;}
        Check(reason!="","window has no picture on a private desktop: "+reason);
        var stub=new PlannerStub();
        var brain=Planner(stub);
        Proposal Ask(string reply){
            stub.Reply=reply;
            return Operator.Next(brain,"make the picture brighter",h,new List<string>(),default).GetAwaiter().GetResult();
        }
        // A listed control needs no picture.
        var plan=Ask("""{"action":"click","value":"1","x":0,"y":0}""");
        Check(stub.Requests==1 && !stub.Body.Contains("image_url"),"planner asked once without a picture");
        Check(PlannerView(stub).Contains("Button Forecast"),"planner still sees the listed control");
        Check(PlannerView(stub).Contains(reason),"planner told why there is no picture");
        Desktop.Execute(h,"click",plan.Value,0,0,default,true);
        Received("Forecast","listed control without a picture");
        string error="";
        try{Ask("""{"action":"click","value":"","x":500,"y":500}""");}catch(InvalidOperationException e){error=e.Message;}
        Check(error.Contains(reason),"blind coordinate click refused with the reason: "+error);
        Received("Forecast","blind coordinate adds no click");
    }

    static void Partial(){
        using var form=new Forms.Form{Text="Partial fixture",Location=new(100,100),ClientSize=new(600,340),
            StartPosition=Forms.FormStartPosition.Manual};
        var button=new Forms.Button{Text="Forecast",Bounds=new(40,40,160,50)};
        var badge=new Forms.Label{Text="New",Bounds=new(102,56,36,18),Visible=false};
        foreach(Forms.Control c in new Forms.Control[]{button,badge})c.Click+=(_,_)=>Clicked(c.Text);
        form.Controls.AddRange([button,badge]);
        badge.BringToFront();
        form.Shown+=(_,_)=>Ready("partial",form.Handle);
        Forms.Form? modal=null;
        using var events=new Forms.Timer{Interval=25};
        events.Tick+=(_,_)=>{
            if(modal==null && Commanded("modal")){
                modal=new Forms.Form{Text="Save changes",Bounds=new(420,260,220,140),StartPosition=Forms.FormStartPosition.Manual,ShowInTaskbar=false};
                modal.Shown+=(_,_)=>File.WriteAllText("did-modal","");
                form.BeginInvoke(()=>{modal.ShowDialog(form);File.WriteAllText("did-modal-close","");});
            }
            if(modal!=null && Commanded("modal-close"))modal.Close();
            void On(string name,bool visible){if(Commanded(name)){badge.Visible=visible;form.Refresh();File.WriteAllText("did-"+name,"");}}
            On("badge",true);
            On("clear",false);
        };
        events.Start();
        Forms.Application.Run(form);
    }
    static void Notice(){
        var target=AutomationElement.FromHandle(nint.Parse(File.ReadAllText("partial")));
        var r=target.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.NameProperty,"Forecast")).Current.BoundingRectangle;
        using var form=new Forms.Form{Text="Notice",FormBorderStyle=Forms.FormBorderStyle.None,ShowInTaskbar=false,TopMost=true,
            StartPosition=Forms.FormStartPosition.Manual};
        form.Click+=(_,_)=>Clicked("Notice");
        form.Shown+=(_,_)=>{
            form.Bounds=new((int)(r.Left+r.Width/2)-15,(int)(r.Top+r.Height/2)-8,30,16);
            Ready("notice",form.Handle);
        };
        using var events=new Forms.Timer{Interval=25};
        events.Tick+=(_,_)=>{
            if(!Commanded("notice-grow"))return;
            form.Bounds=new((int)r.Left-5,(int)r.Top-5,(int)r.Width+10,(int)r.Height+10);
            File.WriteAllText("did-notice-grow","");
        };
        events.Start();
        Forms.Application.Run(form);
    }
    static void WpfPartial(){
        var button=new Wpf.Button{Content="Forecast",Width=200,Height=60};
        button.Click+=(_,_)=>Clicked("Forecast");
        var badge=new Wpf.Label{Width=40,Height=22,Padding=new(0),Background=System.Windows.Media.Brushes.White,Content="New"};
        badge.MouseLeftButtonUp+=(_,_)=>Clicked("New");
        var grid=new Wpf.Grid();
        grid.Children.Add(button);grid.Children.Add(badge);
        var window=new System.Windows.Window{Title="Partial WPF fixture",Width=500,Height=300,Left=80,Top=80,Content=grid};
        window.ContentRendered+=(_,_)=>Ready("wpf-partial",new System.Windows.Interop.WindowInteropHelper(window).Handle);
        new System.Windows.Application().Run(window);
    }
}
