using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Pause=System.Threading.Thread;
using Forms=System.Windows.Forms;
namespace DrewOrbit;

// Copied into a test build by MouseTrial.ps1. It moves the real mouse of a disposable computer.
// The window that gets the clicks and drops is a program of its own, like any other app.
static class MouseTarget
{
    static readonly object gate=new();
    static void Out(string text){lock(gate){Console.Out.WriteLine(text);Console.Out.Flush();}}
    internal static void Run(){
        Forms.Application.EnableVisualStyles();
        using var form=new Forms.Form{Text="Mouse trial",ClientSize=new(820,620),StartPosition=Forms.FormStartPosition.Manual,Location=new(80,60),BackColor=Color.White};
        var list=new Forms.ListView{Bounds=new(10,10,520,240),View=Forms.View.Details,FullRowSelect=true,AllowDrop=true,MultiSelect=false,HideSelection=false};
        list.Columns.Add("Name",380);list.Columns.Add("Kind",120);
        foreach(var (name,kind) in new[]{("a.txt","Text"),("b.txt","Text"),("Trip","File folder"),("Archive","File folder"),("setup.exe","Program"),("Photos","File folder")})list.Items.Add(new Forms.ListViewItem([name,kind]));
        var many=new Forms.ListBox{Bounds=new(550,10,250,330),IntegralHeight=false};
        for(int i=1;i<=15;i++)many.Items.Add("Entry "+i);
        // These do nothing at all when pressed.
        var dead=new[]{"Next page","Previous page","Filters","Settings"}.Select((n,i)=>new Forms.Button{Text=n,Bounds=new(10+i*130,270,120,36)}).ToArray();
        var menu=new Forms.ContextMenuStrip();
        foreach(string entry in new[]{"Open","Properties","Delete"})menu.Items.Add(entry,null,(_,_)=>Out("menu "+entry));
        list.ContextMenuStrip=menu;
        var native=new Forms.TextBox{Bounds=new(10,330,520,30),Text="Right-click here for a menu of Windows itself",AccessibleName="Plain text"};
        // Live mode follows things here.
        var field=new Forms.Panel{Bounds=new(10,400,800,210),BackColor=Color.WhiteSmoke};int went=0;
        field.MouseDown+=(_,e)=>{went=0;Out($"press {e.X},{e.Y}");};field.MouseMove+=(_,e)=>{if(e.Button!=0)went++;};field.MouseUp+=(_,e)=>Out($"let go {e.X},{e.Y} after {went}");
        form.Controls.Add(field);
        form.Controls.Add(list);form.Controls.Add(many);form.Controls.AddRange(dead);form.Controls.Add(native);
        list.MouseDown+=(_,e)=>Out($"down {e.Button} {list.HitTest(e.Location).Item?.Text}");
        list.MouseDoubleClick+=(_,e)=>Out($"double {list.HitTest(e.Location).Item?.Text}");
        list.ItemDrag+=(_,e)=>{Out("drag "+((Forms.ListViewItem)e.Item!).Text);var done=list.DoDragDrop(((Forms.ListViewItem)e.Item!).Text,Forms.DragDropEffects.Move);Out("dragged "+done);};
        Forms.ListViewItem? Under(Forms.DragEventArgs e)=>list.HitTest(list.PointToClient(new Point(e.X,e.Y))).Item;
        list.DragOver+=(_,e)=>e.Effect=Under(e) is {} on && on.SubItems[1].Text=="File folder"?Forms.DragDropEffects.Move:Forms.DragDropEffects.None;
        list.DragDrop+=(_,e)=>Out($"drop {e.Data!.GetData(typeof(string))} > {Under(e)?.Text}");
        form.Shown+=(_,_)=>Out("window "+form.Handle);
        new Pause(()=>{
            while(Console.In.ReadLine() is {} line)
                form.BeginInvoke(()=>{
                    if(line=="reset"){list.Items[2].Text="Trip";list.SelectedItems.Clear();menu.Close();many.ClearSelected();form.TopMost=true;form.Activate();}
                    if(line=="rename")list.Items[2].Text="Trap";
                    Out("done "+line);
                });
            form.BeginInvoke(form.Close);
        }){IsBackground=true}.Start();
        Forms.Application.Run(form);
    }
}

public partial class Popup
{
    /// <summary>Stands in for the model in the test build.</summary>
    internal static Func<string,string,string>? TrialPlan;
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out Point p);
    [DllImport("user32.dll")] static extern bool SwapMouseButton(bool swap);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out WindowEdges r);
    [DllImport("user32.dll")] static extern void mouse_event(uint flags,int x,int y,int data,nuint extra);
    [DllImport("user32.dll")] static extern void keybd_event(byte key,byte scan,uint flags,nuint extra);
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action,uint value,nint data,uint how);
    struct WindowEdges{public int L,T,R,B;}

    /// <summary>GODVIEW itself ends in the middle of a drag. The caller then looks at the button.</summary>
    internal static void DieHolding(nint window,string how){
        Desktop.Inspect(window);
        var step=Desktop.DirectMouse(window,MouseWords.Read("drag a.txt to Trip")!)!;
        new Pause(()=>{while(GetAsyncKeyState(1)>=0)Pause.Sleep(1);Pause.Sleep(250);if(how=="kill")Process.GetCurrentProcess().Kill();if(how=="crash")throw new Exception("crash on purpose");Environment.Exit(7);}).Start();
        Desktop.MouseAct(window,"drag",step.Value,step.To,default,null,null);
    }

    async Task RunMouseTrial(){
        int passed=0,failed=0,skipped=0;
        void Log(string text){lock(turnLog)File.AppendAllText("verification.txt",text+Environment.NewLine);}
        void Check(bool ok,string name,string seen=""){if(ok)passed++;else failed++;Log((ok?"PASS ":"FAIL ")+name+(seen==""?"":" · "+seen));}
        void Skip(string name,string why){skipped++;Log("SKIP "+name+" · "+why);}
        // Only the window under test, small enough to travel in the log.
        void Shot(string name,nint h){
            try{
                using var full=Copy(h);int w=Math.Min(720,full.Width),t=full.Height*w/full.Width;
                using var small=new Bitmap(full,w,t);small.Save("shot-"+name+".jpg",System.Drawing.Imaging.ImageFormat.Jpeg);
            }catch(Exception e){Log("NOTE no picture: "+e.Message);}
        }
        string About(nint h){
            if(h==0)return "none";
            GetWindowThreadProcessId(h,out var pid);string who="?";try{using var p=Process.GetProcessById((int)pid);who=p.ProcessName;}catch(Exception){}
            var c=new System.Text.StringBuilder(100);GetClassName(h,c,100);GetWindowRect(h,out var r);
            return $"{who} {c} “{Desktop.Name(h)}” {r.L},{r.T} {r.R-r.L}x{r.B-r.T}";
        }
        // Writes down every change of the window in front, so a stop can be explained.
        IDisposable Fronts(){
            var end=new CancellationTokenSource();
            new Pause(()=>{nint last=-1;var t=Stopwatch.StartNew();while(!end.IsCancellationRequested){var h=GetForegroundWindow();if(h!=last){last=h;Log($"front {t.ElapsedMilliseconds} ms {About(h)}");}Pause.Sleep(5);}}){IsBackground=true}.Start();
            return new EndFronts(end);
        }
        bool Up()=>GetAsyncKeyState(1)>=0 && GetAsyncKeyState(2)>=0;
        Point Mouse()=>GetCursorPos(out var p)?p:default;
        async Task<bool> Until(Func<bool> done,int limit){for(long end=Now+limit;Now<end;await Task.Delay(15))if(done())return true;return done();}
        bool Bring(nint h){
            for(int i=0;i<6 && GetForegroundWindow()!=h;i++){
                SetForegroundWindow(h);Pause.Sleep(120);
                if(GetForegroundWindow()!=h && GetWindowRect(h,out var r)){SetCursorPos(r.L+140,r.T+12);mouse_event(2,0,0,0,0);mouse_event(4,0,0,0,0);Pause.Sleep(150);}
            }
            return GetForegroundWindow()==h;
        }
        // The whole way from the words to the mouse. Only Operate's loop is left out.
        Desktop.DropWatch? drop=null;
        async Task<(string Verdict,string? Error)> Do(nint h,string words,CancellationToken stop=default,Action? during=null){
            try{
                return await Task.Run(()=>{
                    var said=MouseWords.Read(Actions.CommandText(words))??throw new Exception("words not understood");
                    Desktop.Inspect(h);
                    var step=Desktop.DirectMouse(h,said);
                    if(step==null)return ("not found",null);
                    if(step.Action=="stop")return ("asked: "+step.Value,(string?)null);
                    var judged=Desktop.JudgeMouse(h,step.Action,step.Value,step.To,words,said);
                    // Outside File Explorer every drop asks first. Here the person says yes.
                    if(!judged.Auto && judged.Ask?.EndsWith("does with it.")!=true)return ((judged.Ask!=null?"card: "+judged.Ask:"refused: "+judged.Refuse),null);
                    drop=step.Action=="drag"?Desktop.WatchDrop(h,step.Value,step.To):null;
                    if(during!=null)new Pause(()=>during()){IsBackground=true}.Start();
                    Desktop.MouseAct(h,step.Action,step.Value,step.To,stop,null,null);
                    return ("ran",null);
                });
            }catch(Exception e){return ("ran",e.GetType().Name+": "+e.Message);}
        }
        // Waits until the button is down and the mouse has gone some way, like a person who changes their mind.
        void Midway(Action act){
            // Both must be true at once: the button is down, and the mouse has moved since it went down.
            for(long end=Now+30000;Now<end;){
                while(Up() && Now<end)Pause.Sleep(1);
                var from=Mouse();
                while(!Up() && Math.Abs(Mouse().Y-from.Y)+Math.Abs(Mouse().X-from.X)<25 && Now<end)Pause.Sleep(1);
                if(!Up())break;
            }
            act();
        }

        LongerJobs.On=true; // Off in the app until someone switches it on.
        SystemParametersInfo(0x2001,0,0,0); // Lets this test bring windows forward.
        Speak.IsChecked=false;ListenEdges.IsChecked=false;Navigate.IsChecked=true;
        Log($"SETUP {Environment.OSVersion.VersionString} · displays {string.Join(" ",Forms.Screen.AllScreens.Select(s=>s.Bounds))}");
        var lines=new ConcurrentQueue<string>();nint window=0;
        using var target=Process.Start(new ProcessStartInfo(Environment.ProcessPath!,"--mouse-trial-target"){UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true})!;
        _=Task.Run(()=>{while(target.StandardOutput.ReadLine() is {} line){if(line.StartsWith("window "))window=nint.Parse(line[7..]);lines.Enqueue(line);}});
        void Send(string text){target.StandardInput.WriteLine(text);target.StandardInput.Flush();}
        async Task Fresh(){Send("reset");await Until(()=>lines.Contains("done reset"),2000);await Task.Delay(80);Bring(window);SetCursorPos(700,560);await Task.Delay(350);lines.Clear();}
        string Seen()=>string.Join(", ",lines.Where(l=>!l.StartsWith("done")));
        async Task Part(string name,Func<Task> work){try{await work();}catch(Exception e){Check(false,name,e.GetType().Name+": "+e.Message);}finally{if(!Up()){Check(false,name+" left a button down");mouse_event(4|0x10,0,0,0,0);}}}
        try{
            if(Environment.GetEnvironmentVariable("GODVIEW_TRIAL_ADMIN")=="1"){
                // The desktop's own File Explorer belongs to the runner, so this part runs as that account.
                target.StandardInput.Close();target.WaitForExit(3000);
                await Part("File Explorer",()=>Explorer());await Part("Paint",()=>Drawing());return;
            }
            await Until(()=>window!=0,20000);
            await Fresh();
            Check(window!=0 && GetForegroundWindow()==window,"The test window is in front");

            await Part("Drag",async()=>{
                var home=Mouse();var time=Stopwatch.StartNew();
                var r=await Do(window,"drag a.txt to Trip");await Until(()=>Seen().Contains("dragged"),1500);
                Check(r.Error==null && lines.Contains("drop a.txt > Trip") && Up() && Mouse()==home,"1 A drag drops the item on the named place and brings the mouse back",$"{r} [{Seen()}] mouse {Mouse()} {time.ElapsedMilliseconds} ms");
            });
            foreach(var (name,act) in new (string,Action<CancellationTokenSource>)[]{
                ("3 Stop",c=>c.Cancel()),
                ("4 The person's mouse",_=>mouse_event(1,140,-60,0,0)),
                ("4 A key",_=>{keybd_event(0x87,0,0,0);Pause.Sleep(400);keybd_event(0x87,0,2,0);}),
                ("The place gets another name",_=>Send("rename"))}){
                await Part(name,async()=>{
                    await Fresh();var home=Mouse();using var stop=new CancellationTokenSource();Point after=default;long up=0;
                    var r=await Do(window,name.StartsWith("The place")?"drag a.txt to Trip":"drag a.txt to Photos",stop.Token,()=>Midway(()=>{act(stop);long at=Stopwatch.GetTimestamp();after=Mouse();while(!Up())Pause.Sleep(1);up=(long)Stopwatch.GetElapsedTime(at).TotalMilliseconds;}));
                    await Until(()=>Seen().Contains("dragged"),1500);await Task.Delay(60);
                    Check(r.Error!=null && !Seen().Contains("drop ") && Up(),name+" in the middle of a drag drops nothing",$"{r} [{Seen()}] button up after {up} ms");
                    if(name.Contains("person"))Check(Math.Abs(Mouse().X-after.X)<=100 && Math.Abs(Mouse().Y-after.Y)<=100 && Mouse()!=home,"4 The mouse stays with the person",$"{Mouse()}, they had it at {after}");
                    else if(name.Contains("Stop"))Check(Mouse()==home,"3 After stop the mouse is back",$"{Mouse()}");
                });
            }
            await Part("A window over the start",async()=>{
                await Fresh();GetWindowRect(window,out var w);string got="";Forms.Form? cover=null;
                var r=await Do(window,"drag a.txt to Photos",default,()=>Midway(()=>{
                    new Pause(()=>{
                        cover=new Forms.Form{Text="Chat for the trial",StartPosition=Forms.FormStartPosition.Manual,Bounds=new(w.L+4,w.T+34,560,280),TopMost=true,AllowDrop=true};
                        cover.DragOver+=(_,e)=>e.Effect=Forms.DragDropEffects.Move;cover.DragDrop+=(_,e)=>got+="drop "+e.Data!.GetData(typeof(string));
                        cover.Shown+=(_,_)=>SetForegroundWindow(cover.Handle);Forms.Application.Run(cover);
                    }){IsBackground=true}.Also(t=>{t.SetApartmentState(System.Threading.ApartmentState.STA);t.Start();});
                }));
                await Until(()=>Seen().Contains("dragged"),1500);await Task.Delay(200);
                Check(r.Error!=null && got=="" && !Seen().Contains("drop ") && Up(),"A window that opens over the start doesn't get the item",$"{r} [{Seen()}] the new window: [{got}]");
                if(cover!=null)try{cover.Invoke(cover.Close);}catch(Exception){}
            });
            // A movement can come just before one of GODVIEW's own steps, so once is not enough.
            await Part("Many takeovers",async()=>{
                int dropped=0,unseen=0,lost=0;var random=new Random(7);
                for(int n=0;n<24;n++){
                    await Fresh();Point after=default;bool slow=n%3==2;
                    var r=await Do(window,"drag a.txt to Photos",default,()=>Midway(()=>{
                        Pause.Sleep(random.Next(12));
                        if(slow)for(int i=0;i<30 && !Up();i++){mouse_event(1,1,1,0,0);Pause.Sleep(6);}
                        else mouse_event(1,random.Next(2)==0?90:-60,random.Next(20,80),0,0);
                        after=Mouse();
                    }));
                    await Until(()=>Seen().Contains("dragged"),1500);await Task.Delay(40);
                    if(Seen().Contains("drop ")){dropped++;Log($"NOTE takeover {n}{(slow?" slow":"")}: {r} [{Seen()}]");}
                    if(r.Error?.Contains("You moved")!=true)unseen++;
                    if(Mouse()==new Point(700,560))lost++;
                }
                Check(dropped==0 && unseen==0 && lost==0 && Up(),"4 Twenty-four times, quick or slow: your mouse always wins",$"dropped {dropped}, not noticed {unseen}, mouse taken away {lost}");
            });
            await Part("Live mouse",async()=>{
                await Fresh();GetWindowRect(window,out var w);
                Point Place(int x,int y)=>new(w.L+18+x,w.T+431+y); // The frame and the title are 8 and 31 pixels.
                async Task<(string Error,long Took)> Hold(Action<HeldMouse> work,CancellationToken stop=default){
                    return await Task.Run(()=>{var time=Stopwatch.StartNew();try{using(var mouse=Desktop.HoldMouse(window,stop))work(mouse);return ("",time.ElapsedMilliseconds);}catch(Exception e){return (e.Message,time.ElapsedMilliseconds);}});
                }
                var start=Mouse();var click=await Hold(m=>m.Click(Place(100,60),()=>{}));await Until(()=>Seen().Contains("let go"),500);
                Check(click.Error=="" && Seen().Contains("press ") && Seen().Contains("let go ") && Up() && Mouse()==start,"Live: a click",$"{click} [{Seen()}] mouse {Mouse()} was {start}");
                await Fresh();click=await Hold(m=>{for(int i=0;i<5;i++)m.Click(Place(100+i*80,60),()=>{});});await Task.Delay(100);
                Check(click.Error=="" && Seen().Split("press ").Length==6 && click.Took<700,"Live: five clicks in five places",$"{click}");
                await Fresh();click=await Hold(m=>{m.Press(Place(50,50),()=>{});m.To(Place(600,150),250);m.Release();});await Until(()=>Seen().Contains("let go"),500);
                Check(click.Error=="" && Seen().Contains("let go") && click.Took<800 && Up(),"Live: a quick drag",$"{click} [{Seen()}]");
                await Fresh();int sent=0;long worst=0;
                click=await Hold(m=>{
                    m.Press(Place(100,100),()=>{});
                    for(var all=Stopwatch.StartNew();all.ElapsedMilliseconds<3000;){
                        double t=all.ElapsedMilliseconds/300d;long before=Stopwatch.GetTimestamp();
                        m.To(Place(400+(int)(300*Math.Sin(t)),100+(int)(70*Math.Cos(t))));worst=Math.Max(worst,(long)Stopwatch.GetElapsedTime(before).TotalMilliseconds);sent++;Pause.Sleep(20);
                    }
                    m.Release();
                });await Until(()=>Seen().Contains("let go"),500);
                Check(click.Error=="" && sent>70 && Up() && Seen().Split("press ").Length==2,"Live: hold and follow for three seconds",$"{click} {sent} places, slowest {worst} ms [{Seen()}]");
                foreach(bool person in new[]{true,false}){
                    await Fresh();long up=-1;using var stop=new CancellationTokenSource();
                    click=await Hold(m=>{
                        m.Press(Place(100,100),()=>{});m.To(Place(200,100));
                        long at=Stopwatch.GetTimestamp();if(person)mouse_event(1,40,20,0,0);else stop.Cancel();
                        while(!Up() && Stopwatch.GetElapsedTime(at).TotalSeconds<2)Pause.Sleep(1);
                        up=(long)Stopwatch.GetElapsedTime(at).TotalMilliseconds;m.To(Place(300,100));
                    },stop.Token);
                    Check(click.Error!="" && Up() && up<120,person?"Live: your mouse lets go while it waits":"Live: stop lets go while it waits",$"{click.Error} after {up} ms");
                }
            });
            await Part("Archive",async()=>{
                await Fresh();var r=await Do(window,"drag a.txt to Archive");
                Check(r.Verdict.StartsWith("card") && !Seen().Contains("down"),"5 A place that may do more than keep a file asks first",r.Verdict);
            });
            foreach(string how in new[]{"exit","crash","kill"})
                await Part("Godview ends",async()=>{
                    await Fresh();
                    using var dying=Process.Start(new ProcessStartInfo(Environment.ProcessPath!,$"--mouse-trial-die {window} {how}"){UseShellExecute=false})!;
                    bool pressed=await Until(()=>!Up(),15000);await dying.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(40));await Until(Up,how=="kill"?3000:200);await Task.Delay(200);
                    Check(pressed && Up() && !Seen().Contains("drop "),$"Godview {(how=="exit"?"closing":how=="kill"?"closed by force":"crashing")} in the middle of a drag lets go and drops nothing",$"pressed {pressed}, up {Up()} [{Seen()}]");
                });
            await Part("Double-click",async()=>{
                await Fresh();var r=await Do(window,"double-click a.txt");await Task.Delay(150);
                Check(r.Error==null && lines.Count(l=>l=="double a.txt")==1 && Up(),"6 Double-click opens once",$"{r} [{Seen()}]");
                await Fresh();r=await Do(window,"double-click setup.exe");
                Check(r.Verdict.StartsWith("card") && !Seen().Contains("down"),"6 A program asks first",r.Verdict);
                await Fresh();var row=await Task.Run(()=>{Desktop.Inspect(window);return 0;});
                r=await Do(window,"double-click bananas");Check(r.Verdict=="not found","Something that isn't there is not clicked",r.Verdict);
            });
            await Part("Right-click",async()=>{
                await Fresh();var r=await Do(window,"right-click a.txt");await Task.Delay(400);
                Desktop.Inspect(window);string tree=await Task.Run(()=>Desktop.Inspect(window));Shot("menu",window);
                Check(r.Error==null && Seen().Contains("down Right a.txt") && Regex.IsMatch(tree,@"(?m)^\d+ MenuItem Properties"),"7 The menu stays open and its entries can be read",$"{r} [{Seen()}] "+string.Join(" | ",tree.Split('\n').Where(l=>l.Contains("MenuItem")).Take(6).Select(l=>l.Trim())));
                var entry=Regex.Match(tree,@"(?m)^(\d+) MenuItem Properties");
                if(entry.Success){
                    string? wrong=null;try{await Task.Run(()=>Desktop.Execute(window,"click",entry.Groups[1].Value,0,0,default,true));}catch(Exception e){wrong=e.Message;}
                    await Task.Delay(250);Check(lines.Contains("menu Properties"),"7 The entry in that menu can be clicked",$"{wrong} [{Seen()}]");
                }
                await Fresh();r=await Do(window,"right-click Plain text");await Task.Delay(400);
                tree=await Task.Run(()=>Desktop.Inspect(window));
                Check(r.Error==null && Regex.IsMatch(tree,@"(?m)^\d+ MenuItem "),"7 Windows' own kind of menu can be read too",$"{r} "+string.Join(" | ",tree.Split('\n').Where(l=>l.Contains("MenuItem")).Take(8).Select(l=>l.Trim())));
                keybd_event(27,0,0,0);keybd_event(27,0,2,0);await Task.Delay(200);
            });
            await Part("Pointed",async()=>{
                await Fresh();await Do(window,"double-click b.txt"); // Finds where the row is.
                await Fresh();Point at=default;
                using(var found=new CancellationTokenSource()){await Do(window,"drag b.txt to Trip",found.Token,()=>{while(Up())Pause.Sleep(1);at=Mouse();found.Cancel();});}
                await Fresh();SetCursorPos(at.X,at.Y);await Task.Delay(200);
                var r=await Do(window,"double-click this");await Task.Delay(150);
                Check(r.Error==null && lines.Contains("double b.txt") && Mouse()==at,"8 “Double-click this” takes the item under the mouse",$"{r} [{Seen()}]");
            });
            await Part("Swapped buttons",async()=>{
                await Fresh();SwapMouseButton(true);
                try{
                    await Task.Delay(200);var r=await Do(window,"drag b.txt to Trip");await Until(()=>Seen().Contains("dragged"),1500);
                    Check(r.Error==null && lines.Contains("drop b.txt > Trip") && Up(),"9 A left-handed mouse drags too",$"{r} [{Seen()}]");
                }finally{SwapMouseButton(false);await Task.Delay(200);}
            });

            // Whole jobs through Operate, with made-up answers in place of the model.
            async Task<string> Job(string goal,Func<int,string,string> plan,CancellationToken stop=default){
                int n=0;TrialPlan=(rules,prompt)=>plan(n++,prompt);
                try{return await Operate(goal,window,stop,++trialTurn).WaitAsync(TimeSpan.FromMinutes(3));}
                catch(Exception e){return e.GetType().Name+": "+e.Message;}
                finally{TrialPlan=null;}
            }
            string Click(string prompt,string kind,string name){
                string view=JsonDocument.Parse(prompt).RootElement.GetProperty("currentView").GetString()!;
                var m=Regex.Match(view,@"(?m)^(\d+) "+kind+" "+Regex.Escape(name)+@"(?: \[|\r?$)");
                return JsonSerializer.Serialize(m.Success?new{action="click",value=m.Groups[1].Value,x=0,y=0}:new{action="stop",value="no "+name,x=0,y=0});
            }
            const string Done="{\"action\":\"done\",\"value\":\"All entries were selected.\",\"x\":0,\"y\":0}",Whole="{\"complete\":true,\"missing\":\"\"}";
            string all="select "+string.Join(", ",Enumerable.Range(1,15).Select(i=>"Entry "+i));
            await Part("Long job",async()=>{
                await Fresh();int last=0;var time=Stopwatch.StartNew();
                string said=await Job(all,(n,p)=>{if(!p.Contains("currentView") || p.Contains("actionsDone"))return Whole;last=n;return n<15?Click(p,"ListItem","Entry "+(n+1)):Done;});
                Check(last==15 && (said.Contains("All entries") || said.Contains("15 steps")),"10 A job of 15 steps finishes",$"{said} · {last} steps in {time.ElapsedMilliseconds} ms");
                await Fresh();using var stop=new CancellationTokenSource();last=0;
                said=await Job(all,(n,p)=>{last=n;if(n==6)stop.CancelAfter(20);return Click(p,"ListItem","Entry "+(n+1));},stop.Token);
                Check(last<=7 && said.Contains("Cancel"),"10 Stop ends it at once",$"{said} · {last} steps");
                await Fresh();string[] nothing=["Next page","Previous page","Filters","Settings"];last=0;
                said=await Job("click Next page, Previous page, Filters and Settings",(n,p)=>{last=n;return Click(p,"Button",nothing[n%4]);});
                Check(last is 3 && said.Contains("changed nothing"),"11 A job that changes nothing ends after three steps",$"{said} · {last} steps");
            });
            await Part("Words to the end",async()=>{
                // A program that isn't File Explorer: the card comes first, and only its button lets the item go.
                await Fresh();var job=Job("drag a.txt to Trip",(_,_)=>Done);
                bool card=await Until(()=>consent!=null,15000);await Task.Delay(300);
                Check(card && !Seen().Contains("down"),"5 A drop in another program waits for the button",$"[{Seen()}]");
                consent?.TrySetResult();string said=await job;
                Check(lines.Contains("drop a.txt > Trip"),"The whole request, from the words to the reply",$"{said} [{Seen()}]");
            });
            target.StandardInput.Close();target.WaitForExit(3000);

            await Part("File Explorer",()=>Explorer());
            await Part("Paint",()=>Drawing());
        }catch(Exception e){failed++;Log("FAIL trial · "+e);}
        finally{
            TrialPlan=null;if(!Up())mouse_event(4|0x10,0,0,0,0);
            try{if(!target.HasExited)target.Kill();}catch(InvalidOperationException){}
            Log($"{passed} passed, {failed} failed, {skipped} skipped");Log(failed==0?"PASS mouse trial":"FAILED mouse trial");
            System.Windows.Application.Current.Shutdown(failed==0?0:1);
        }

        async Task Explorer(){
            string root=Directory.CreateDirectory(Path.GetFullPath("Files for the trial")).FullName;
            Directory.CreateDirectory(Path.Combine(root,"Trip"));
            void Put(){foreach(string f in new[]{"a.txt","b.txt","c.txt","d.txt","setup.exe","invoice.pdf.exe"}){File.Delete(Path.Combine(root,"Trip",f));File.WriteAllText(Path.Combine(root,f),"trial");}}
            Put();Process.Start(new ProcessStartInfo("explorer.exe",$"/separate,\"{root}\""){UseShellExecute=true})?.Dispose();
            nint h=0;await Until(()=>(h=Desktop.TrialWindow("Files for the trial"))!=0,20000);
            if(h==0){Skip("File Explorer","it didn't open for this account");return;}
            await Task.Delay(2500);
            if(!Bring(h)){Skip("File Explorer","it couldn't be brought to the front");return;}
            bool In(string f)=>File.Exists(Path.Combine(root,"Trip",f)) && !File.Exists(Path.Combine(root,f));
            bool Stayed(string f)=>!File.Exists(Path.Combine(root,"Trip",f)) && File.Exists(Path.Combine(root,f));
            async Task Ready(){Bring(h);SetCursorPos(1000,700);await Task.Delay(700);}
            // Ctrl+Shift+6 is details and Ctrl+Shift+2 is large icons.
            async Task View(byte key){await Ready();keybd_event(17,0,0,0);keybd_event(16,0,0,0);keybd_event(key,0,0,0);keybd_event(key,0,2,0);keybd_event(16,0,2,0);keybd_event(17,0,2,0);await Task.Delay(1200);}
            foreach(var (key,view,file) in new[]{((byte)0x36,"details","a.txt"),((byte)0x32,"large icons","b.txt")}){
                Desktop.MouseTrace=Log;await View(key);Shot("explorer-"+view.Replace(' ','-'),h);
                var home=Mouse();var time=Stopwatch.StartNew();
                var r=await Do(h,$"drag {file} to Trip");await Until(()=>In(file),5000);
                Check(r.Error==null && In(file) && Up() && Mouse()==home,$"2 File Explorer, {view}: the file moves",$"{r} moved {In(file)} {time.ElapsedMilliseconds} ms");
                Check(drop?.Look()==$"Moved “{file}” into “Trip”.",$"2 File Explorer, {view}: the reply comes from the disk",drop?.Look()??"no proof");
                Bring(h);await Task.Delay(800);
            }
            // Everything is selected, and one file is named.
            await Ready();keybd_event(17,0,0,0);keybd_event(65,0,0,0);keybd_event(65,0,2,0);keybd_event(17,0,2,0);await Task.Delay(600);
            var one=await Do(h,"drag c.txt to Trip");await Until(()=>In("c.txt"),5000);await Task.Delay(500);
            Check(one.Error==null && In("c.txt") && Stayed("d.txt") && File.Exists(Path.Combine(root,"setup.exe")),"2 File Explorer: with everything selected, only the named file moves",$"{one} c moved {In("c.txt")}, d stayed {Stayed("d.txt")}");
            if(In("c.txt"))File.Move(Path.Combine(root,"Trip","c.txt"),Path.Combine(root,"c.txt"));await Task.Delay(1000);
            // File Explorer shows a file that comes back at the end of the list, out of sight, until it is refreshed.
            await Ready();keybd_event(0x74,0,0,0);keybd_event(0x74,0,2,0);await Task.Delay(1500);
            foreach(var (name,file,person) in new[]{("stop","c.txt",false),("the person's mouse","d.txt",true)}){
                await Ready();using var stop=new CancellationTokenSource();
                var r=await Do(h,$"drag {file} to Trip",stop.Token,()=>Midway(()=>{if(person)mouse_event(1,160,80,0,0);else stop.Cancel();}));
                await Task.Delay(1200);Check(r.Error!=null && Stayed(file) && Up(),$"3 File Explorer: {name} leaves the file where it was",$"{r} stayed {Stayed(file)}");
            }
            await Ready();var asked=await Do(h,"double-click setup.exe");Check(asked.Verdict.StartsWith("card"),"6 File Explorer: a program asks first",asked.Verdict);
            foreach(var (words,why) in new[]{("drag c.txt to setup.exe","not a folder"),("drag c.txt to setup","not a folder"),("drag b.txt to Trip","already there")}){
                if(why=="already there"){Put();File.WriteAllText(Path.Combine(root,"Trip","b.txt"),"other");await Task.Delay(1200);}
                await Ready();asked=await Do(h,words);Check(asked.Verdict.StartsWith("card") && asked.Verdict.Contains(why),"5 File Explorer asks first: "+words,asked.Verdict);
            }
            await Ready();asked=await Do(h,"double-click invoice.pdf");Check(asked.Verdict.StartsWith("card") && asked.Verdict.Contains(".exe"),"6 File Explorer: a program that looks like a PDF asks first",asked.Verdict);
            await Ready();var menu=await Do(h,"right-click c.txt");await Task.Delay(1200);Shot("explorer-menu",h);
            foreach(string line in Desktop.TrialWindows(h))Log("part window "+line);
            foreach(string line in Desktop.TrialMenus(h))Log("part window "+line);
            string tree=await Task.Run(()=>Desktop.Inspect(h));
            Check(menu.Error==null && Regex.IsMatch(tree,@"(?m)^\d+ MenuItem (?:Open|Copy|Delete|Properties|Rename)"),"7 File Explorer: the menu can be read",$"{menu} "+string.Join(" | ",tree.Split('\n').Where(l=>l.Contains("MenuItem")).Take(10).Select(l=>l.Trim())));
            keybd_event(27,0,0,0);keybd_event(27,0,2,0);await Task.Delay(400);
            await Ready();var open=await Do(h,"double-click Trip");
            Check(open.Error==null && open.Verdict=="ran" && await Until(()=>Desktop.Name(h).StartsWith("Trip"),4000),"6 File Explorer: a folder opens at once",$"{open} title {Desktop.Name(h)}");
            Desktop.TrialClose(h);
        }
        async Task Drawing(){
            var exe=new[]{Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Microsoft\WindowsApps\mspaint.exe"),Path.Combine(Environment.SystemDirectory,"mspaint.exe")}.FirstOrDefault(File.Exists);
            if(exe==null){Skip("Paint","it isn't installed on this computer");return;}
            async Task<(string Said,nint Paint)> Draw(string words,nint paint,Action? during=null,CancellationToken stop=default,Point? at=null){
                var sketch=PaintSketch.Read(Actions.CommandText(words),paint!=0)??throw new Exception("words not understood: "+words);
                try{
                    nint h=sketch.Here?paint:await Task.Run(()=>Desktop.NewPaint(words,stop));paint=h;
                    if(during!=null)new Pause(()=>during()){IsBackground=true}.Start();
                    return (await Task.Run(()=>Desktop.DrawInPaint(h,sketch,sketch.Known.Select(PaintSketch.Lines).ToArray(),at,()=>{},Log,stop)),h);
                }catch(Exception e){return (e.GetType().Name+": "+e.Message,paint);}
            }
            using var fronts=Fronts();
            var time=Stopwatch.StartNew();
            var (said,paint)=await Draw("open Paint and draw a red star",0);await Task.Delay(300);Shot("paint-star",paint);
            Check(said.StartsWith("I drew") && Up(),"12 A star on a new canvas",$"{said} {time.ElapsedMilliseconds} ms");
            if(paint==0)return;
            foreach(string line in Desktop.TrialParts(paint))Log("part "+line);
            Check(said.StartsWith("I drew") && !said.Contains("color"),"12 The star is red",said);
            Bring(paint);var before=Copy(paint);
            (said,_)=await Draw("draw a heart in this picture",paint);await Task.Delay(300);Shot("paint-heart",paint);
            int lost=0;using(var now=Copy(paint))for(int y=before.Height/4;y<before.Height;y+=2)for(int x=0;x<before.Width;x+=2){var c=before.GetPixel(x,y);if(PaintSketch.LooksLike("red",c) && !PaintSketch.LooksLike("red",now.GetPixel(x,y)))lost++;}
            before.Dispose();
            Check(said.StartsWith("I drew") && lost<6,"13 A heart beside it, and the star is untouched",$"{said} changed {lost}");
            SetCursorPos(1000,700);await Task.Delay(500);
            bool taken=false;(said,paint)=await Draw("open Paint and draw a house",0,()=>Midway(()=>{taken=!Up();mouse_event(1,150,-40,0,0);}));await Task.Delay(300);Shot("paint-taken",paint);
            Check(taken && !said.StartsWith("I drew") && Up(),"14 Moving the mouse ends the drawing",said);
            foreach(var p in Process.GetProcessesByName("mspaint"))try{p.Kill();}catch(Exception e){Log("NOTE "+e.Message);}
        }
        Bitmap Copy(nint h){GetWindowRect(h,out var r);var b=new Bitmap(r.R-r.L,r.B-r.T);using var g=Graphics.FromImage(b);g.CopyFromScreen(r.L,r.T,0,0,b.Size);return b;}
    }
    sealed class EndFronts(CancellationTokenSource s):IDisposable{public void Dispose()=>s.Cancel();}
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,System.Text.StringBuilder text,int size);
    static int trialTurn=940000;
}
public static partial class Desktop
{
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h,uint message,nint a,nint b);
    internal static nint TrialWindow(string title)=>Windows().FirstOrDefault(w=>Name(w).StartsWith(title,StringComparison.OrdinalIgnoreCase));
    internal static List<string> TrialParts(nint h){
        List<string> found=[];
        try{
            foreach(System.Windows.Automation.AutomationElement e in System.Windows.Automation.AutomationElement.FromHandle(h).FindAll(System.Windows.Automation.TreeScope.Descendants,System.Windows.Automation.Condition.TrueCondition)){
                var c=e.Current;if(c.Name=="" || found.Count>=140)continue;
                var b=c.BoundingRectangle;
                found.Add($"{c.ControlType.ProgrammaticName[12..]} “{c.Name}” {(c.IsOffscreen?"offscreen ":"")}{(b.IsEmpty?"hidden":$"{b.X:0},{b.Y:0} {b.Width:0}x{b.Height:0}")} {string.Join("+",e.GetSupportedPatterns().Select(p=>p.ProgrammaticName.Replace("PatternIdentifiers.Pattern","")))}");
            }
        }catch(Exception e){found.Add(e.GetType().Name);}
        return found;
    }
    // Every window of the same program that can be seen, to find out what a menu belongs to.
    internal static List<string> TrialWindows(nint h){
        List<string> found=[];GetWindowThreadProcessId(h,out uint mine);
        EnumWindows((w,_)=>{
            uint thread=GetWindowThreadProcessId(w,out uint pid);
            if(pid==mine && IsWindowVisible(w)){
                var c=new System.Text.StringBuilder(120);GetClassName(w,c,120);var b=Bounds(w);
                found.Add($"{c} {b.X},{b.Y} {b.Width}x{b.Height} root {(GetAncestor(w,3)==w?"itself":GetAncestor(w,3)==h?"the window":"another")} same thread {thread==GetWindowThreadProcessId(h,out uint same) && same==mine} front {GetForegroundWindow()==w} menu {MenuOf(h,w)}");
            }
            return found.Count<30;
        },0);
        return found;
    }
    internal static List<string> TrialMenus(nint h){
        List<string> found=[];
        foreach(var w in OpenMenus(h))foreach(string part in TrialParts(w))found.Add(part);
        var top=System.Windows.Automation.AutomationElement.FocusedElement;
        for(int i=0;top!=null && i<8;i++){found.Add($"focus {top.Current.ControlType.ProgrammaticName} “{top.Current.Name}” {top.Current.ClassName} {top.Current.NativeWindowHandle}");top=System.Windows.Automation.TreeWalker.RawViewWalker.GetParent(top);}
        return found;
    }
    internal static void TrialClose(nint h)=>PostMessage(h,16,0,0);
}
static class TrialMore{internal static void Also<T>(this T it,System.Action<T> work)=>work(it);}
