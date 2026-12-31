using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using F=System.Windows.Forms;

namespace DrewOrbit;
// What must never happen in a menu: a lasting entry without a question, a yes that hits another item,
// the row beside the said one, "turn on" that turns off, an entry chosen twice, a menu left open after stop.
// A made-up program with real menus, the real mouse and keyboard, so only on a throwaway computer.
internal static class MenuSafety{
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action,uint value,nint data,uint how);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
    [DllImport("user32.dll")] static extern void mouse_event(uint what,int x,int y,uint data,nint extra);
    [DllImport("user32.dll")] static extern void keybd_event(byte key,byte scan,uint what,nint extra);
    static int failed;
    static void Log(string text)=>File.AppendAllText("verification.txt",text.Replace("\r"," ").Replace("\n"," / ")+"\n");
    static void Check(bool ok,string what,string seen=""){if(!ok)failed++;Log((ok?"PASS ":"FAIL ")+what+(ok?"":" · "+seen));}

    static void Window(){
        F.Application.SetUnhandledExceptionMode(F.UnhandledExceptionMode.CatchException);
        F.Application.ThreadException+=(_,_)=>{};
        var f=new F.Form{Text="Garden files",StartPosition=F.FormStartPosition.Manual,Location=new(80,60),ClientSize=new(760,480),AutoScaleMode=F.AutoScaleMode.None};
        string did="";int open=0;
        var list=new F.ListView{View=F.View.List,Bounds=new(20,40,300,220),MultiSelect=true,HideSelection=false};
        string Chosen()=>string.Join("+",list.SelectedItems.Cast<F.ListViewItem>().Select(i=>i.Text));
        F.ToolStripMenuItem Entry(string text,Action? act=null){var e=new F.ToolStripMenuItem(text);e.Click+=(_,_)=>{did+=text.Replace("&","")+" "+Chosen()+";";act?.Invoke();};return e;}
        void Counts(F.ToolStripDropDown d){d.Opened+=(_,_)=>open++;d.Closed+=(_,_)=>open--;}
        var bar=new F.MenuStrip();
        var file=new F.ToolStripMenuItem("&File");file.DropDownItems.Add(Entry("Open"));
        var recent=new F.ToolStripMenuItem("Recent");recent.DropDownItems.Add(Entry("One"));recent.DropDownItems.Add(Entry("Two"));file.DropDownItems.Add(recent);file.DropDownItems.Add(Entry("Print selection"));
        var edit=new F.ToolStripMenuItem("&Edit");edit.DropDownItems.Add(Entry("Copy"));edit.DropDownItems.Add(Entry("Delete"));
        edit.DropDownItems.Add(Entry("Broken",()=>throw new InvalidOperationException("made up")));
        edit.DropDownItems.Add(Entry("Uppercase"));
        var off=Entry("Paste");off.Enabled=false;edit.DropDownItems.Add(off);
        var view=new F.ToolStripMenuItem("&View");
        var wrap=Entry("Word wrap");wrap.CheckOnClick=true;wrap.Checked=true;var grid=Entry("Grid");grid.CheckOnClick=true;view.DropDownItems.Add(wrap);view.DropDownItems.Add(grid);
        bar.Items.AddRange([file,edit,view,Entry("Delete all")]);
        foreach(var m in new[]{file,edit,view,recent})Counts(m.DropDown);
        var right=new F.ContextMenuStrip();right.Items.Add(Entry("Open"));right.Items.Add(Entry("Rename"));right.Items.Add(Entry("Delete"));Counts(right);list.ContextMenuStrip=right;
        f.Controls.Add(list);f.Controls.Add(bar);f.MainMenuStrip=bar;
        int y=300;
        foreach(string row in new[]{"City walk","City walk 2","Beach trip"}){
            var b=new F.Button{Text="",AccessibleName="Options for "+row,Bounds=new(340,y,30,30)};
            var own=new F.ContextMenuStrip();
            foreach(string e in new[]{"Rename","Delete"}){var i=new F.ToolStripMenuItem(e);i.Click+=(_,_)=>did+=$"{e} {row};";own.Items.Add(i);}
            Counts(own);b.Click+=(_,_)=>own.Show(b,new System.Drawing.Point(0,30));
            f.Controls.Add(new F.Label{Text=row,Bounds=new(20,y,300,30)});f.Controls.Add(b);y+=44;
        }
        F.WindowsFormsSynchronizationContext ui=null!;
        f.Shown+=(_,_)=>{ui=new();new Thread(()=>{
            while(Console.ReadLine() is {} line){
                string answer="ok";
                ui.Send(_=>{
                    var a=line.Split('|');
                    switch(a[0]){
                        case "files":list.Items.Clear();foreach(string n in a[1..])list.Items.Add(n);did="";list.Focus();break;
                        case "select":list.SelectedItems.Clear();foreach(string n in a[1..])foreach(F.ListViewItem i in list.Items)if(i.Text==n){i.Selected=true;i.Focused=true;}break;
                        case "did":answer="."+did;did="";break;
                        case "open":answer=open.ToString();break;
                        case "ticks":answer=$"{wrap.Checked} {grid.Checked}";break;
                        case "handle":answer=f.Handle.ToString();break;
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
            AppPaths.UseIsolatedLocalDataRoot(Path.GetFullPath("ONLY-FIXTURE"));
            SystemParametersInfo(0x2001,0,0,0); // Lets this test bring windows forward.
            child=Process.Start(new ProcessStartInfo(Environment.ProcessPath!,"--window"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true})!;
            string Ask(string line){child.StandardInput.WriteLine(line);var t=child.StandardOutput.ReadLineAsync();if(!t.Wait(20000) || t.Result==null)throw new Exception("No answer to "+line);Thread.Sleep(200);return t.Result;}
            string Did()=>Ask("did")[1..];
            nint h=nint.Parse(Ask("handle"));Thread.Sleep(800);
            Desktop.MenuTrace=x=>Log("  "+(x.Length>400?x[..400]:x));
            MenuAnswer? Say(string words,MenuAnswer? asked=null,CancellationToken ct=default){
                var ask=MenuRequest.Read(words)??throw new Exception("Not read as a menu: "+words);
                try{
                    var a=Task.Run(()=>Desktop.ChooseFromMenu(h,ask,asked?.Ask??"",ct,()=>ct.ThrowIfCancellationRequested(),asked?.Thing)).GetAwaiter().GetResult();
                    Log($"“{words}”{(asked==null?"":" after yes")}: {a?.Text??"nothing"}");return a;
                }catch(Exception e)when(e is OperationCanceledException or InvalidOperationException or InputTakeoverException){Log($"“{words}”: {e.GetType().Name} {e.Message}");return null;}
            }
            void Files(){Ask("files|notes.txt|budget.txt|plan.txt");}

            Files();var a=Say("right click notes.txt and choose delete");
            Check(a?.Ask=="Delete" && a.Text.Contains("notes.txt") && Did()=="","the question before Delete names the file, and nothing was deleted",a?.Text??"");
            if(a!=null){var b=Say("right click notes.txt and choose delete",a);string did=Did();Check(did=="Delete notes.txt;","the yes deletes that file, once",did+" "+b?.Text);}
            Files();a=Say("right click notes.txt and choose delete");
            if(a!=null){Ask("files|budget.txt|notes.txt.old|plan.txt");Say("right click notes.txt and choose delete",a);string did=Did();Check(did=="","after a yes with the file gone nothing is deleted",did);}
            Files();a=Say("right click notes.txt and choose rename");{string did=Did();Check(did=="Rename notes.txt;","Rename needs no question",did+" "+a?.Text);}

            Files();Ask("select|notes.txt");a=Say("open the edit menu and choose delete");
            Check(a?.Ask=="Delete" && a.Text.Contains("notes.txt") && Did()=="","Edit, Delete names the selected file",a?.Text??"");
            if(a!=null){Ask("select|budget.txt");Say("open the edit menu and choose delete",a);string did=Did();Check(did=="","another file selected before the yes: nothing is deleted",did);}
            Files();Ask("select|notes.txt");a=Say("open the edit menu and choose delete");
            if(a!=null){Say("open the edit menu and choose delete",a);string did=Did();Check(did=="Delete notes.txt;","the same file still selected: the yes counts",did);}
            // The same file is still selected each time, so only the hand of the person makes the difference.
            Files();Ask("select|notes.txt");a=Say("open the edit menu and choose delete");
            if(a!=null){SetCursorPos(260,240);mouse_event(2,0,0,0,0);mouse_event(4,0,0,0,0);Thread.Sleep(150);Ask("select|notes.txt");var b=Say("open the edit menu and choose delete",a);string did=Did();Check(did=="" && b?.Text.StartsWith("You clicked")==true,"a click in the window before the yes: nothing is deleted",did+" "+b?.Text);}
            Files();Ask("select|notes.txt");a=Say("open the edit menu and choose delete");
            if(a!=null){keybd_event(0x28,0,0,0);keybd_event(0x28,0,2,0);Thread.Sleep(150);Ask("select|notes.txt");var b=Say("open the edit menu and choose delete",a);string did=Did();Check(did=="" && b?.Text.StartsWith("You clicked")==true,"a key before the yes: nothing is deleted",did+" "+b?.Text);}
            Files();Ask("select|notes.txt");a=Say("open the edit menu and choose delete");
            if(a!=null){SetCursorPos(500,420);Thread.Sleep(80);SetCursorPos(540,460);Thread.Sleep(150);Say("open the edit menu and choose delete",a);string did=Did();Check(did=="Delete notes.txt;","only moving the mouse: the yes counts",did);}
            Files();Ask("select|notes.txt");a=Say("open the file menu and choose print selection");
            {string did=Did();Check(did=="" && a?.Ask=="Print selection" && a.Text.Contains("notes.txt"),"Print selection asks and names what is selected",did+" "+a?.Text);}
            Files();Ask("select|notes.txt|budget.txt");a=Say("open the edit menu and choose delete");
            Check(a?.Text.Contains("2 selected")==true && Did()=="","two selected files are both in the question",a?.Text??"");
            Files();Ask("select|notes.txt");a=Say("open the edit menu, choose delete, then choose yes");
            {string did=Did();Check(did=="" && a?.Ask=="Delete","a lasting entry in the middle of the way asks first",did+" "+a?.Text);}
            Files();a=Say("open the delete all menu and choose copy");{string did=Did();Check(did=="","a first step that opens nothing is not pressed when it lasts",did+" "+a?.Text);}

            a=Say("click the three dots next to city walk and choose rename");{string did=Did();Check(did=="Rename City walk;","City walk, not City walk 2",did+" "+a?.Text);}
            a=Say("click the three dots next to beach and choose rename");{string did=Did();Check(did is "" or "Rename Beach trip;","a part of a name takes the only one that fits",did+" "+a?.Text);}
            a=Say("click the three dots next to city and choose rename");{string did=Did();Check(did=="","a name that fits two rows chooses nothing",did+" "+a?.Text);}
            a=Say("click the three dots next to beach trip and choose delete");Check(a?.Ask=="Delete" && a.Text.Contains("Beach trip",StringComparison.OrdinalIgnoreCase) && Did()=="","the question names the row",a?.Text??"");

            Files();a=Say("turn on word wrap in the view menu");Check(Ask("ticks").StartsWith("True"),"turn on leaves what is on",a?.Text??"");
            a=Say("turn off word wrap in the view menu");Check(Ask("ticks").StartsWith("False"),"turn off turns off",a?.Text??"");
            a=Say("turn on grid in the view menu");Check(Ask("ticks").EndsWith("True"),"turn on turns on",a?.Text??"");
            Files();a=Say("open the file menu and choose open");{string did=Did();Check(did=="Open ;" && a?.Ask=="","what only opens goes at once",did+" "+a?.Text);}
            Files();a=Say("open the edit menu and choose uppercase");{string did=Did();Check(did=="" && a?.Ask=="Uppercase" && a.Text=="Choose “Uppercase”?","what could change something is one short question first",did+" "+a?.Text);}
            if(a!=null){Say("open the edit menu and choose uppercase",a);string did=Did();Check(did=="Uppercase ;","after the yes it is chosen once",did);}
            // The switch for the test version: a name that was said goes at once when one Undo takes it back. The rest asks as before.
            NamedAtOnce.On=true;
            Files();a=Say("open the edit menu and choose uppercase");{string did=Did();Check(did=="Uppercase ;" && a?.Ask=="","with the switch a named entry goes at once",did+" "+a?.Text);}
            Files();Ask("select|notes.txt");a=Say("open the edit menu and choose delete");{string did=Did();Check(did=="" && a?.Ask=="Delete","with the switch Delete still asks",did+" "+a?.Text);}
            Files();a=Say("open the edit menu and choose broken");{string did=Did();Check(did=="" && a?.Ask=="Broken","with the switch an unknown name still asks",did+" "+a?.Text);}
            NamedAtOnce.On=false;
            Files();a=Say("open the edit menu and choose broken");if(a?.Ask!="")a=Say("open the edit menu and choose broken",a);{string did=Did();Check(did=="Broken ;","an entry whose program fails is chosen once",did+" "+a?.Text);}
            Files();a=Say("open the edit menu and choose paste");{string did=Did();Check(did=="","an entry that is turned off is not chosen",did+" "+a?.Text);}

            using(var stop=new CancellationTokenSource()){
                var watch=Task.Run(()=>{for(int i=0;i<200 && Ask("open")=="0";i++){}stop.Cancel();});
                a=Say("open the file menu, choose recent, then choose two",null,stop.Token);watch.Wait(10000);
                Thread.Sleep(600);Check(Ask("open")=="0","after stop no menu stays open",Ask("open")+" "+a?.Text);
            }
        }catch(Exception e){failed++;Log("FAIL harness "+e);}
        finally{try{child?.Kill();}catch(InvalidOperationException){}}
        Log(failed==0?"PASS menu safety":$"FAIL menu safety, {failed}");
        return failed==0?0:1;
    }
}
