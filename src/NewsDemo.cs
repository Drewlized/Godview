using System.Runtime.InteropServices;using System.Windows.Interop;using System;using System.Diagnostics;using System.Drawing;using System.Drawing.Imaging;using System.IO;using System.Linq;using System.Threading.Tasks;using System.Windows;using F=System.Windows.Forms;using Rectangle=System.Drawing.Rectangle;using Point=System.Drawing.Point;
namespace DrewOrbit;
// Test only. Runs "What's new" in the real app and takes pictures.
public partial class Popup{
 [DllImport("user32.dll",EntryPoint="IsWindowVisible")]static extern bool FilmSeen(nint h);[DllImport("user32.dll",EntryPoint="GetForegroundWindow")]static extern nint FilmFront();[DllImport("user32.dll",EntryPoint="GetWindowThreadProcessId")]static extern uint FilmPid(nint h,out uint p);[DllImport("user32.dll",EntryPoint="GetWindowDisplayAffinity")]static extern bool FilmAffinity(nint h,out uint a);
 delegate bool FilmVisit(nint h,nint l);[DllImport("user32.dll",EntryPoint="EnumWindows")]static extern bool FilmEach(FilmVisit f,nint l);[DllImport("user32.dll",EntryPoint="ShowWindow")]static extern bool FilmShow(nint h,int n);[DllImport("user32.dll",EntryPoint="GetClassNameW",CharSet=CharSet.Unicode)]static extern int FilmName(nint h,System.Text.StringBuilder s,int n);static string FilmClass(nint h){var c=new System.Text.StringBuilder(200);FilmName(h,c,200);return c.ToString();}
 [DllImport("user32.dll",EntryPoint="SystemParametersInfoW")]static extern bool NewsMotion(uint a,uint b,nint c,uint d);
 async void NewsDemo(){
  if(Environment.GetEnvironmentVariable("NEWSFILM")!=null)NewsMotion(0x1043,0,1,2);
  string dir=Environment.GetEnvironmentVariable("NEWSDEMO")!;using var log=new StreamWriter(Path.Combine(dir,"log.txt")){AutoFlush=true};int bad=0,pic=0;
  void Say(string s)=>log.WriteLine(s);void Check(bool ok,string what){if(!ok)bad++;Say((ok?"ok   ":"FAIL ")+what);}
  async Task<long> Until(Func<bool> done,int most){var w=Stopwatch.StartNew();while(!done() && w.ElapsedMilliseconds<most)await Task.Delay(20);return done()?w.ElapsedMilliseconds:-1;}
  void Shot(string name){var at=Desktop.ReplyBoxOf(new System.Windows.Interop.WindowInteropHelper(this).Handle)??default;if(at.Width<1)return;using var b=new Bitmap(at.Width,at.Height,PixelFormat.Format32bppRgb);using(var g=Graphics.FromImage(b))g.CopyFromScreen(at.Location,Point.Empty,at.Size);b.Save(Path.Combine(dir,$"{pic++:00}-{name}.png"));}
  bool Line()=>newsLine?.Visibility==Visibility.Visible;
  try{
   using var back=new F.Form{FormBorderStyle=F.FormBorderStyle.None,StartPosition=F.FormStartPosition.Manual,Bounds=new Rectangle(0,0,F.Screen.PrimaryScreen!.Bounds.Width,F.Screen.PrimaryScreen.Bounds.Height-60),BackColor=Color.FromArgb(150,170,190),ShowInTaskbar=false};back.Show();Topmost=false;Topmost=true;
   await Task.Delay(4000);var w=Stopwatch.StartNew();SetMini(true);
   _=Task.Run(async()=>{while(true){await Task.Delay(3000);await Dispatcher.InvokeAsync(()=>{if(!Line() && !newsOpen)Say($"  waits: news {news.Length} ready {newsReady} calm {NewsCalm} mini {mini} loaded {loaded} modal {modal} standby {standby} session {session!=null} mode {mode} heard {heard.Length}/{lastHeard.Length} card {CardOpen} setup {setupTitle} ai {waitsForAi} quiet {quietUntil-Now} float {floating?.Visible} words {floatingWords?.Visible} caption {CaptionPill.Visibility}:{PillText.Text} films {films.Now.Length}");});}});FollowWindowsMotion.IsChecked=false;Motion.IsChecked=false;await Task.Delay(300);Say("moves: "+!ReducedMotion+" "+!LabelSurface.Reduced);Say("new: "+news.Length+", seen file "+File.Exists(NewsFile));setupTitle=null;
   long t=await Until(()=>{setupTitle=null;return Line();},40000);Check(t>=0,$"the line shows after {w.ElapsedMilliseconds} ms: "+(newsLine?.Child as System.Windows.Controls.TextBlock)?.Text);await Task.Delay(400);Shot("line");
   Check(!File.Exists(NewsFile),"not counted as seen yet");
   heard="open";await Task.Delay(400);Check(!Line(),"goes while somebody talks");heard="";
   t=await Until(()=>{setupTitle=null;return Line();},15000);Check(t>=7000,$"back after a quiet moment, {t} ms");
   if(Environment.GetEnvironmentVariable("NEWSFILM")!=null){
    string player=Path.Combine(dir,"filmplayer.exe");File.Copy(Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe"),player,true);
    Process Film(string body)=>Process.Start(new ProcessStartInfo(player){ArgumentList={"-NoProfile","-ExecutionPolicy","Bypass","-WindowStyle","Hidden","-Command","Add-Type -AssemblyName System.Windows.Forms,System.Drawing;$f=New-Object Windows.Forms.Form;$f.Text='A film';$f.BackColor='DarkGreen';$f.FormBorderStyle='None';$f.StartPosition='Manual';$f.Bounds=[Windows.Forms.Screen]::PrimaryScreen.Bounds;"+body+"$f.Add_Shown({$f.Activate()});[void]$f.ShowDialog()"},UseShellExecute=false,CreateNoWindow=true})!;
    var film=Film("");Check(await Until(()=>films.Now.Length>0,20000)>=0,"a film starts");await Task.Delay(600);Check(!Line(),"the line is not over a film");bool came=false;var wf=Stopwatch.StartNew();while(wf.ElapsedMilliseconds<12000){setupTitle=null;came|=Line();await Task.Delay(50);}Check(!came,"and does not come up during it");
    TalksNow();heardOpen=new("close it",null,Now,0);Notice("Close it?","Say yes or no.","Yes",()=>{});await Task.Delay(11000);Check(FilmSeen(new WindowInteropHelper(this).Handle) && SmallCard.IsVisible,"an open question is still in sight 11 s later, over the film");heardOpen=null;ClearCard();Check(await Until(()=>!FilmSeen(new WindowInteropHelper(this).Handle),3000)>=0,"answered: the film has the display again");
    try{film.Kill(true);film.WaitForExit(3000);}catch{}
    t=await Until(()=>{setupTitle=null;return Line();},25000);Check(t>=0 && !newsMoment.Seen,$"it is back {t} ms after the film");
   }
   Caption("Something else");await Task.Delay(400);Check(!Line(),"makes room for other words");
   t=await Until(()=>{setupTitle=null;return Line();},25000);Check(t>=0,"back again");
   newsLine!.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0,System.Windows.Input.MouseButton.Left){RoutedEvent=UIElement.MouseLeftButtonUpEvent});
   await Task.Delay(300);Check(newsOpen && SmallCard.IsVisible && !Line(),"a click opens the things to try");Check(newsRows!.Children.Count is 2 or 3,"rows: "+newsRows.Children.Count);Check(newsPreview!.Playing,"the first example plays");
   Check(File.Exists(NewsFile) && File.ReadAllText(NewsFile)==WhatsNew.Newest(WhatsNew.All()),"counted as seen");
   foreach(int ms in new[]{500,900,900}){await Task.Delay(ms);Shot("open");}
   Check(await Until(()=>!newsPreview.Playing,5000)>=0,"it ends by itself");Shot("ended");
   var box=Desktop.ReplyBoxOf(new System.Windows.Interop.WindowInteropHelper(this).Handle)??default;var card=SmallCard.PointToScreen(new(0,SmallCard.ActualHeight));Check(card.Y<=box.Bottom,$"the card fits: ends {card.Y:0}, window {box.Bottom}");
   var second=(System.Windows.Controls.Button)((System.Windows.Controls.DockPanel)newsRows.Children[1]).Tag;second.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));await Task.Delay(100);Check(newsPreview.Playing && newsPlaying==second,"the second example plays");
   int n=0;foreach(var thing in WhatsNew.All().GroupBy(x=>x.Scene).Select(g=>g.First()))foreach(double part in new[]{.25,.55,.75,1}){newsPreview.Freeze(thing,part);UpdateLayout();var at=newsPreview.PointToScreen(new(0,0));var to=newsPreview.PointToScreen(new(newsPreview.ActualWidth,newsPreview.ActualHeight));await Task.Delay(120);using var b=new Bitmap((int)(to.X-at.X),(int)(to.Y-at.Y),PixelFormat.Format32bppRgb);using(var g=Graphics.FromImage(b))g.CopyFromScreen(new Point((int)at.X,(int)at.Y),Point.Empty,b.Size);b.Save(Path.Combine(dir,$"scene{n++:00}-{thing.Scene}.png"));}
   BarBegins("open notepad");await Task.Delay(200);Check(!newsOpen && !SmallCard.IsVisible,"a request closes it");BarEnds();
   news=WhatsNew.Since(WhatsNew.All(),null);await Task.Delay(500);
   Run("what's new");Check(await Until(()=>newsOpen,8000)>=0,"\"what's new\" opens it again");await Task.Delay(700);Shot("asked");Say("answer: "+Answer.Text);
   Check(session==null && mode is 0 or 1,"and the request is over");
   CloseCard(this,new());await Task.Delay(200);Check(!newsOpen && !SmallCard.IsVisible,"the cross closes it");
   await Task.Delay(12000);Check(!Line(),"the line doesn't come back");
   Notice("Voice","A question comes.","Set up",()=>{});OpenNews(WhatsNew.Latest(WhatsNew.All()));await Task.Delay(200);FillCard("A","Another message",9000);cardNote=true;SyncCard();await Task.Delay(200);Check(!newsOpen && CardScroll.IsVisible,"a message takes the place");
   CloseCard(this,new());back.Hide();Say("animations off: "+ReducedMotion);
   FilmEach((h,_)=>{FilmPid(h,out uint p);if(p!=Environment.ProcessId && FilmSeen(h) && Desktop.Name(h)!="" && FilmClass(h) is not ("Progman" or "WorkerW" or "Shell_TrayWnd"))FilmShow(h,7);return true;},0);await Task.Delay(700);Say("windows to avoid: "+Desktop.ReplyCovers().Count(c=>c.Avoid));
   foreach(var look in DrewOrbit.ReplyStyle.Looks){
    FloatReply("First words.",true);await Until(()=>floating?.Visible==true,3000);replyChoice=new(look.Name);floating!.Style=look;floating.Drop();int frames=0;double slow=0;floating.Measure((_,ms)=>{frames++;slow=Math.Max(slow,ms);});
    FloatReply("Your visit is on Tuesday at 10:30. Come ten minutes early and bring your insurance card, please.",true);Check(await Until(()=>floating.Visible,3000)>=0,look.Name+" shows");await Task.Delay(4500);Check(floating.Visible,look.Name+$" stays: {frames} frames, slowest {slow:0.0} ms");floating.Stop();Check(await Until(()=>!floating.Visible,1500)>=0,look.Name+" goes");
   }
   Say(bad==0?"PASS what is new":"FAILED: "+bad);
  }catch(Exception e){Say("FAILED: "+e);}
  Process.GetCurrentProcess().Kill();
 }
}
