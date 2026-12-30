using System;using System.IO;using System.Threading.Tasks;using System.Windows;using System.Windows.Media;using System.Windows.Media.Imaging;
namespace DrewOrbit;
public partial class Popup{
 async void BarDemo(){
  string dir=Environment.GetEnvironmentVariable("BARDEMO")!;var log=new StreamWriter(Path.Combine(dir,"log.txt")){AutoFlush=true};int n=0;
  async Task Snap(string name,int wait=60){await Task.Delay(wait);UpdateLayout();var t=new RenderTargetBitmap((int)ActualWidth*2,(int)ActualHeight*2,192,192,PixelFormats.Pbgra32);t.Render(this);var e=new PngBitmapEncoder();e.Frames.Add(BitmapFrame.Create(t));using var f=File.Create(Path.Combine(dir,$"{++n:00}-{name}.png"));e.Save(f);
   log.WriteLine($"{n:00} {name} | {PillTitle.Text} | {PillTitle.ActualWidth:F0}/{PillTitle.MaxWidth} bar {MiniBar.ActualWidth:F0} of {ActualWidth} | level {HearLevel.Visibility} {hearMeter.Bars[0]:F2},{hearMeter.Bars[1]:F2} timer {meterTimer?.IsEnabled} | caption {(CaptionPill.Visibility==Visibility.Visible?PillText.Text:"-")} | card {(SmallCard.Visibility==Visibility.Visible?CardTitle.Text+"/"+CardText.Text:"-")} mode {mode}");}
  try{
  await Task.Delay(4000);SetMini(true);await Snap("ready",800);
  foreach(int style in new[]{0,2}){
   miniStyle=style;SetLook();quietUntil=0;ClearCard();
   State(1,"Mic on");quietUntil=0;RefreshPill();await Snap("listening");
   hearMeter.Offer(.7f);BarHears("open");await Snap("word",250);
   BarHears("move the browser to my left screen and make the window half as wide");await Snap("long",200);hearMeter.Offer(0);
   BarBegins("Open Chrome");State(2,"Thinking");await Snap("doing",600);
   State(0);BarAnswers("Opened Chrome.");await Snap("said");BarAnswers("Copied your words.");await Snap("done");BarAnswers("Clicked Save, but nothing visible changed.");await Snap("doubt");story.Clear();BarHears("my code is four eight two one");await Snap("private",300);
   await Snap("after",2000);
   NotHeard(HearReason.TooQuiet);await Snap("quiet");
   NotHeard(HearReason.ReadingsDiffer,"turn it up to fifteen");await Snap("differ",150);
   NotHeard(HearReason.Unsure,"new tab");await Snap("unsure",150);story.Clear();quietUntil=0;State(1,"Mic on");MicrophoneTooLoud();await Snap("tooloud",300);State(0);story.Clear();quietUntil=0;live=new();State(1,"Live mic");Caption("Getting ready  ·  you can start talking");await Snap("getting-ready",200);live=null;State(0);quietUntil=0;
   NotHeard(HearReason.MicrophoneInUse);await Snap("inuse");
   story.Clear();quietUntil=0;SetupBegins(new LocalModelSetup("Balanced","4B",LocalModelSetup.Scope.Profile));
   for(int i=0;i<12;i++){SetupSays($"2/3 · 4B · Downloading model-4B.gguf · {i*20+300:N0} / 2,381 MiB");await Task.Delay(200);}
   await Snap("setup");State(1,"Mic on");hearMeter.Offer(.5f);await Snap("setup-listen",200);State(0);SetupEnds(true,false,"");await Snap("ready-ai");
   story.Clear();RefreshPill();
  }
  miniStyle=0;SetLook();toldAboutAi=false;log.WriteLine($"brain failed {brain.Failed} missing {brain.Missing} issue {brain.StartupIssue}");
  if(!brain.Failed){await Prepare();log.WriteLine($"after prepare missing {brain.Missing}");}
  Run("what is the capital of France");for(int i=0;i<40 && (session!=null || i<4);i++)await Task.Delay(250);await Snap("ask-without-ai",300);
  ClearCard();story.Clear();quietUntil=0;Run("what time is it");for(int i=0;i<40 && (session!=null || i<4);i++)await Task.Delay(250);await Snap("simple-without-ai",50);
  ShowPrefs(null,new());Options.Visibility=Visibility.Visible;Run("open chrome",fromMic:true,turn:9);await Snap("settings-open");Options.Visibility=Visibility.Collapsed;
  var span=System.Diagnostics.Stopwatch.StartNew();ClearCard();story.Clear();quietUntil=0;State(1,"x");hearMeter.Offer(.6f);var c0=System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime;await Task.Delay(3000);log.WriteLine($"cpu while level moves {(System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime-c0).TotalMilliseconds/span.ElapsedMilliseconds:P0}");
  HearLevel.Opacity=1;meterTimer!.Stop();span.Restart();c0=System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime;await Task.Delay(3000);log.WriteLine($"cpu same state, level still {(System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime-c0).TotalMilliseconds/span.ElapsedMilliseconds:P0}");State(0);await Task.Delay(300);log.WriteLine($"timer off {meterTimer?.IsEnabled}");
  }catch(Exception e){log.WriteLine(e.ToString());}
  log.WriteLine("END");Environment.Exit(0);
 }}
