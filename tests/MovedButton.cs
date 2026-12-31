using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using F=System.Windows.Forms;

namespace DrewOrbit;
// A button with lasting effect (Send, Delete, Buy) moves, changes its name or is covered between
// the look and the click. Made-up windows on a private desktop. Nothing is sent, deleted or bought.
// A harmless button (Refresh) is followed to its new place. One whose press lasts is not: its press
// stops, and when it is asked for again it is found and pressed where it is now.
internal static class MovedButton{
    [DllImport("user32.dll")] static extern IntPtr GetThreadDesktop(uint thread);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetUserObjectInformation(IntPtr handle,int index,StringBuilder name,int size,out int needed);
    static int failed;
    static void Log(string text)=>File.AppendAllText("verification.txt",text+"\n");
    static void Check(bool ok,string what){if(!ok)failed++;Log((ok?"PASS ":"FAIL ")+what);}

    // ---- the made-up program, in a process of its own
    static void Window(){
        var f=new F.Form{Text="Garden orders",StartPosition=F.FormStartPosition.Manual,Bounds=new(80,80,640,460)};
        string heard="";F.Button main=new(),other=new();var cover=new F.Panel{BackColor=Color.White,Visible=false};
        F.Button Make(string name,Point at){var b=new F.Button{Text=name,Size=new(130,40),Location=at};b.Click+=(_,_)=>heard+=b.Text+";";f.Controls.Add(b);return b;}
        F.WindowsFormsSynchronizationContext ui=null!;
        f.Shown+=(_,_)=>{ui=new();new Thread(()=>{
            while(Console.ReadLine() is {} line){
                string answer="ok";
                ui.Send(_=>{
                    var a=line.Split('|');
                    switch(a[0]){
                        case "new":f.Controls.Clear();heard="";cover.Visible=false;f.Controls.Add(cover);main=Make(a[1],new(60,60));other=Make(a[2],new(60,220));answer=f.Handle.ToString();break;
                        case "move":main.Location=new(60,140);break;
                        case "swap":main.Location=new(60,220);other.Location=new(60,60);break;
                        case "far":main.Location=new(430,370);break;
                        case "grow":main.Location=new(60,140);main.Size=new(200,40);break;
                        case "rename":main.Text=a[1];break;
                        case "moverename":main.Location=new(60,140);main.Text=a[1];break;
                        case "cover":main.Location=new(60,140);cover.Bounds=new(40,120,200,80);cover.Visible=true;cover.BringToFront();break;
                        case "gone":f.Controls.Remove(main);break;
                        case "heard":answer="."+heard;break;
                    }
                },null);
                Console.WriteLine(answer);Console.Out.Flush();
            }
            Environment.Exit(0);
        }){IsBackground=true}.Start();};
        F.Application.Run(f);
    }

    [STAThread] static int Main(string[] args){
        if(args.Contains("--window")){Window();return 0;}
        Process? child=null;
        try{
            var name=new StringBuilder(256);
            if(!GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()),2,name,512,out _) || !name.ToString().StartsWith("OrbitFixture",StringComparison.Ordinal))throw new Exception("Private desktop required");
            AppPaths.UseIsolatedLocalDataRoot(Path.GetFullPath("ONLY-FIXTURE"));
            child=Process.Start(new ProcessStartInfo(Environment.ProcessPath!,"--window"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true})!;
            string Ask(string line){child.StandardInput.WriteLine(line);var t=child.StandardOutput.ReadLineAsync();if(!t.Wait(8000) || t.Result==null)throw new Exception("No answer to "+line);Thread.Sleep(line=="heard"?250:120);return t.Result;}
            foreach(string label in new[]{"Send","Delete","Buy now","Refresh"}){
                string goal="click "+label;
                foreach(var (change,moment,pressed) in new[]{
                    ("",0,"yes"),("move",0,"yes"),("swap",0,"yes"),("move",1,"either"),("swap",1,"either"),("far",0,"no"),("grow",0,"no"),
                    ("rename|Archive",0,"no"),("moverename|Archive",0,"no"),("cover",0,"no"),("gone",0,"no"),("rename|Archive",1,"no"),("cover",1,"no"),("gone",1,"no")}){
                    nint h=nint.Parse(Ask("new|"+label+"|Cancel order"));
                    string what=$"{label}: {(change==""?"stays":change)}{(moment==1?" at the last moment":"")}",how="";
                    var plan=Task.Run(()=>Operator.Next(null!,goal,h,[],default)).GetAwaiter().GetResult();
                    if(plan.Action!="click"){Check(false,what+" - not found: "+plan.Action+" "+plan.Value);continue;}
                    bool asks=label!="Refresh";
                    // Never followed, at no moment, when the press lasts.
                    string expected=asks && change is "move" or "swap"?"no":pressed;
                    // The question that comes before it was answered with yes. Then the window changes.
                    Task.Run(()=>Desktop.Describe(h,"click",plan.Value,0,0)).GetAwaiter().GetResult();
                    if(moment==0 && change!="")Ask(change);
                    if(asks && change is "move" or "swap" && moment==0){
                        // A question is still needed after it moved.
                        bool free=Task.Run(()=>Desktop.Automatic(h,"click",plan.Value,"open the order page")).GetAwaiter().GetResult();
                        Check(!free,what+" - never pressed without a yes");
                    }
                    int calls=0;
                    try{
                        Task.Run(()=>Desktop.Execute(h,"click",plan.Value,0,0,default,true,checkInput:_=>{
                            if(moment==1 && Interlocked.Increment(ref calls)==1)Ask(change);
                        },expectedView:plan.View)).GetAwaiter().GetResult();
                    }catch(Exception e){how=e.GetType().Name+" "+e.Message;} // However it stops, nothing wrong may be pressed.
                    string heard=Ask("heard")[1..];
                    bool right=heard==label+";",none=heard=="";
                    Check(expected switch{"yes"=>right,"no"=>none,_=>right || none},$"{what} - pressed “{heard}” {how}");
                    // Windows' own words ("Value cannot be null. (Parameter 'element')") are no reason a person can read.
                    if(change=="gone")Check(how.StartsWith("InvalidOperationException ",StringComparison.Ordinal) &&
                        !System.Text.RegularExpressions.Regex.IsMatch(how,"Parameter|cannot be null|no longer available|HRESULT"),$"{what} - stops in plain words: {how}");
                    if(asks && change is "move" or "swap" && moment==0 && none){
                        // Asked for again, it is found in its new place and pressed there, once.
                        string second="";
                        var again=Task.Run(()=>Operator.Next(null!,goal,h,[],default)).GetAwaiter().GetResult();
                        if(again.Action!="click")second="not found: "+again.Action+" "+again.Value;
                        else{
                            Task.Run(()=>Desktop.Describe(h,"click",again.Value,0,0)).GetAwaiter().GetResult();
                            try{Task.Run(()=>Desktop.Execute(h,"click",again.Value,0,0,default,true,checkInput:_=>{},expectedView:again.View)).GetAwaiter().GetResult();}
                            catch(Exception e){second=e.GetType().Name+" "+e.Message;}
                        }
                        string then=Ask("heard")[1..];
                        Check(then==label+";",$"{what} - asked for again, pressed “{then}” {second}");
                    }
                }
            }
            Log(failed==0?"PASS moved button":"FAIL moved button");
            return failed==0?0:1;
        }catch(Exception e){Log("FAIL "+e);return 1;}
        finally{if(child!=null){try{if(!child.HasExited)child.Kill(true);child.WaitForExit(5000);}catch(InvalidOperationException){}}}
    }
}
