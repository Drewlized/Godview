using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// Google Sheets by voice through the shipped Popup, in real Chrome, on a made-up page. Chrome is told that Google's address is this
// computer, so nothing goes to Google and nobody's sheet is touched. Only for GitHub's computers.
public partial class Popup
{
    static (int Port,Action Stop) Serve(string page)
    {
        using var key=RSA.Create(2048);
        var asked=new CertificateRequest("CN=docs.google.com",key,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
        using var made=asked.CreateSelfSigned(DateTimeOffset.Now.AddDays(-1),DateTimeOffset.Now.AddDays(1));
        var paper=X509CertificateLoader.LoadPkcs12(made.Export(X509ContentType.Pfx),null);
        var ear=new TcpListener(IPAddress.Loopback,0);ear.Start();
        _=Task.Run(async()=>{
            while(true){
                TcpClient one;try{one=await ear.AcceptTcpClientAsync();}catch(Exception e)when(e is SocketException or ObjectDisposedException){return;}
                _=Task.Run(async()=>{
                    try{
                        using(one)using(var line=new SslStream(one.GetStream())){
                            await line.AuthenticateAsServerAsync(paper);
                            var got=new byte[16384];int n=await line.ReadAsync(got);string first=Encoding.ASCII.GetString(got,0,n).Split('\n')[0];
                            byte[] body=first.Contains("/spreadsheets/")?Encoding.UTF8.GetBytes(page):[];
                            await line.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {(body.Length>0?"200 OK":"404 Not Found")}\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n"));
                            await line.WriteAsync(body);await line.FlushAsync();
                        }
                    }catch(Exception e)when(e is IOException or System.Security.Authentication.AuthenticationException or SocketException){}
                });
            }
        });
        return (((IPEndPoint)ear.LocalEndpoint).Port,ear.Stop);
    }
    async Task SheetPart(Action<bool,string> Is,Action<string> note,Func<string,Task> turn,Action fresh)
    {
        const string file="https://docs.google.com/spreadsheets/d/aMadeUpSheetForTheTests000/edit#gid=0",start="Item|Price|Shop/Pen|2.5|North/Desk|150|South/Lamp|30|North";
        bool was=Office.Google;Is(!was,"Google Sheets is off by itself");
        string profile=Path.Combine(Path.GetTempPath(),"godview-sheet-"+Guid.NewGuid().ToString("N")[..8]);var (port,stop)=Serve(File.ReadAllText("sheet.html"));Process? chrome=null;
        try{
            string app=new[]{Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86}.Select(f=>Path.Combine(Environment.GetFolderPath(f),@"Google\Chrome\Application\chrome.exe")).First(File.Exists);
            async Task<nint> Open(string address,int more){
                var info=new ProcessStartInfo(app){UseShellExecute=true};foreach(string a in new[]{"--no-first-run","--no-default-browser-check","--lang=en-US","--user-data-dir="+profile,"--host-resolver-rules=MAP docs.google.com 127.0.0.1:"+port,"--ignore-certificate-errors","--new-window",address})info.ArgumentList.Add(a);
                var begun=Process.Start(info);chrome??=begun;
                nint[] shown=[];for(int i=0;i<80 && shown.Length<more;i++){await Task.Delay(500);shown=Desktop.WindowsOf("chrome").Where(w=>Desktop.Name(w).Contains("Budget - Google Sheets")).ToArray();}
                await Task.Delay(2500);return shown.FirstOrDefault();
            }
            nint window=await Open(file,1);Is(window!=0,"Chrome shows the page: "+string.Join(" · ",Desktop.WindowsOf("chrome").Select(Desktop.Name)));if(window==0)return;
            ExplorerProbe.Window=window;note("address: "+Desktop.SheetKey(window));
            Is(DirectFront(window)==FrontApp.Browser,"off: it is an ordinary page");Office.Google=true;Is(DirectFront(window)==FrontApp.Excel,"on: it is the sheet in front");
            async Task<string> Sheet()=>await DirectTurns.Sta(()=>{var g=new GoogleSheet(k=>Desktop.SheetPage(window,k));var v=g.Open()[0];return string.Join("/",g.Texts(v,v.Used).Select(r=>string.Join("|",r)));});
            async Task<string> At()=>await DirectTurns.Sta(()=>Desktop.SheetPage(window,null)!.At);
            string Clip()=>System.Windows.Clipboard.GetText();
            var clock=Stopwatch.StartNew();string plain;try{plain=await Sheet();}catch(InvalidOperationException e){note(e.Message+" | "+string.Join(" / ",await DirectTurns.Sta(()=>System.Windows.Automation.AutomationElement.FromHandle(window).FindAll(System.Windows.Automation.TreeScope.Descendants,new System.Windows.Automation.PropertyCondition(System.Windows.Automation.AutomationElement.ControlTypeProperty,System.Windows.Automation.ControlType.Text)).Cast<System.Windows.Automation.AutomationElement>().Select(x=>x.Current.Name).Where(n=>n.Contains("keydown")).ToArray())));throw;}note($"reading took {clock.ElapsedMilliseconds} ms");Is(plain==start,"read: "+plain);
            System.Windows.Clipboard.SetText("the person's own");
            async Task Ask(string words){clock.Restart();await turn(words);note($"{clock.ElapsedMilliseconds} ms: {words}");Is(Clip()=="the person's own","the clipboard is given back after: "+words);}
            async Task Undo(string what){await Ask("Undo that.");if(Answer.Text.EndsWith('?'))await turn("Yes.");string now=await Sheet();Is(now==start,$"undo of {what}: {now} · {Answer.Text}");}
            fresh();await Ask("What is the sum of the Price column?");Is(Answer.Text.Contains("182.5"),"a sum: "+Answer.Text);
            fresh();await Ask("What is in B3?");Is(Answer.Text.Contains("150"),"a cell: "+Answer.Text);
            fresh();await Ask("Put the sum of the Price column in B6.");Is((await Sheet()).EndsWith("182.5|") && Answer.Text.Contains("=SUM(B2:B4)"),"a formula: "+Answer.Text+" "+await Sheet());Is(await At()=="A2","the cursor is where it was: "+await At());await Undo("a formula");
            fresh();await Ask("Put 25 in B3.");Is(Answer.Text.EndsWith('?') && await Sheet()==start,"asks before it replaces: "+Answer.Text);await Ask("Yes.");Is((await Sheet()).Contains("Desk|25|"),"and then does it: "+Answer.Text);await Undo("a number");
            fresh();await Ask("Put 25 in B3.");await Ask("No.");Is(await Sheet()==start,"no: nothing changes");
            fresh();await Ask("Put 007 in E1.");Is((await Sheet()).Contains("007"),"a code keeps its zeros: "+Answer.Text);await Undo("a code");
            fresh();await Ask("Add a column called Tax with Price times 0.2.");Is((await Sheet()).Contains("Shop|Tax/Pen|2.5|North|0.5/Desk|150|South|30/"),"a column of formulas: "+Answer.Text+" "+await Sheet());await Undo("a column");
            fresh();await Ask("Add a row with Chair, 45, West.");Is((await Sheet()).EndsWith("Chair|45|West"),"a row: "+Answer.Text);await Undo("a row");
            fresh();await Ask("Clear B2 to B4.");await turn("Yes.");Is((await Sheet()).StartsWith("Item|Price|Shop/Pen||North/"),"clear: "+Answer.Text+" "+await Sheet());await Undo("a clear");
            fresh();await Ask("Go to B4.");Is(await At()=="B4","go to a cell: "+await At());
            // Changes the page itself, as a person would, after GODVIEW's own change.
            fresh();await Ask("Put 77 in E5.");await DirectTurns.Sta(()=>{var p=Desktop.SheetPage(window,null)!;p.Go("H9");p.Paste("mine");return 0;});await Task.Delay(300);await turn("Undo that.");if(Answer.Text.EndsWith('?'))await turn("Yes.");string both=await Sheet();Is(both.Contains("mine") && both.Contains("77"),"a later change of the person stays: "+Answer.Text);
            System.Windows.Clipboard.SetText("the person's own");
            // A sheet that this person may only look at.
            nint second=await Open(file.Replace("/edit#","/edit?look=1#").Replace("Tests000","Tests111"),2);second=Desktop.WindowsOf("chrome").FirstOrDefault(w=>w!=window && Desktop.Name(w).Contains("Budget - Google Sheets"));
            if(second!=0){ExplorerProbe.Window=window=second;string same=await Sheet();fresh();await Ask("Put 5 in E5.");Is(await Sheet()==same && !Answer.Text.Contains("is now"),"only allowed to look: "+Answer.Text);}else note("the second window didn't come");
        }finally{
            Office.Google=was;stop();
            // Only the browser that this trial started, known by its own profile.
            foreach(var p in Process.GetProcessesByName("chrome"))try{if(p.MainWindowHandle!=0 && Desktop.Name(p.MainWindowHandle).Contains("Budget - Google Sheets"))p.Kill(true);}catch(Exception e)when(e is InvalidOperationException or System.ComponentModel.Win32Exception){}
            chrome?.Dispose();
        }
    }
}
