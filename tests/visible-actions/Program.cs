using System.Drawing;
using DrewOrbit;
int passed=0,failed=0;
void Check(bool ok,string what){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+what);}}

// Dots
foreach(double scale in new[]{1,1.5,2.5}){
    var trail=new ActionTrail();var clear=new Rectangle(560,280,80,40);double t=0;int most=0;double near=double.MaxValue;
    Check(trail.Dot(1,0,scale,null)==null && trail.Over(0),"nothing before the first move");
    for(;t<=400;t+=8){
        var tip=new PointF((float)(100+500*t/400),(float)(100+200*t/400));trail.Add(tip,t);int seen=0;
        for(int i=1;i<=ActionTrail.Count;i++)if(trail.Dot(i,t,scale,clear) is {} d){
            seen++;double r=ActionTrail.Radius(i)*scale;
            Check(d.X+r<clear.Left || d.X-r>clear.Right || d.Y+r<clear.Top || d.Y-r>clear.Bottom || !RectangleF.Inflate(clear,(float)r,(float)r).Contains(d),"a dot stays off the target");
            near=Math.Min(near,Math.Sqrt(Math.Pow(d.X-8*scale-tip.X,2)+Math.Pow(d.Y-8*scale-tip.Y,2)));
        }
        most=Math.Max(most,seen);
    }
    Check(most==ActionTrail.Count,"all dots show on a long way at "+scale);
    Check(near>=ActionTrail.Near*scale-1e-3,"no dot under the arrow");
    Check(!trail.Over(t) && trail.Over(400+ActionTrail.Count*ReplyStyle.TailStep+1),"the dots catch up and end");
    Check(Enumerable.Range(1,ActionTrail.Count).All(i=>trail.Dot(i,400+170,scale,null)==null),"a resting pointer has no dots");
    trail.Add(new(0,0),2000);Check(Enumerable.Range(1,5).All(i=>trail.Dot(i,2000,scale,null)==null),"after a pause no line back to the old place");
}
for(int i=1;i<ActionTrail.Count;i++)Check(ActionTrail.Radius(i)>ActionTrail.Radius(i+1) && ActionTrail.Alpha(i)>ActionTrail.Alpha(i+1),"dots get smaller and lighter");
{
    var trail=new ActionTrail();for(int k=0;k<100000;k++)trail.Add(new(k%900,k%500),k*8);
    var field=typeof(ActionTrail).GetField("way",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!;
    Check(((System.Collections.ICollection)field.GetValue(trail)!).Count<40,"a long drag keeps few points");
}
// Light
Check(ActionLight.Alpha(0,false)==0 && ActionLight.Alpha(ActionLight.Appear,false)==1 && ActionLight.Alpha(ActionLight.Ends,false)==0,"comes, stays and fades");
for(double t=ActionLight.Appear+ActionLight.Hold;t<ActionLight.Ends;t+=5)Check(ActionLight.Alpha(t+5,false)<=ActionLight.Alpha(t,false),"only fades at the end");
Check(ActionLight.Ends<=800,"brief");
Check(ActionLight.Alpha(1,true)==1 && ActionLight.Alpha(ActionLight.Ends-1,true)==1 && ActionLight.Next(3,true)==ActionLight.Ends,"without movement it just appears and goes");
Check(ActionLight.Next(200,false)==ActionLight.Appear+ActionLight.Hold,"sleeps while nothing changes");
var display=new Rectangle(0,0,1920,1080);
Check(ActionLight.Around(new(100,100,80,30),display,1)==new Rectangle(100,100,80,30),"close around a button");
Check(ActionLight.Around(new(100,100,4,4),display,1) is {} small && small.Contains(new Rectangle(100,100,4,4)) && small.Width>=14,"a tiny thing gets room");
Check(ActionLight.Around(new(0,0,1900,1000),display,1)==null && ActionLight.Around(new(5000,0,10,10),display,1)==null && ActionLight.Around(new(5,5,0,10),display,1)==null,"nothing around a whole page, off the display or nothing");
Check(ActionNote.Box(System.Windows.Rect.Empty)==null && ActionNote.Box(null)==null && ActionNote.Box(new System.Windows.Rect(double.NaN,0,5,5))==null && ActionNote.Box(new System.Windows.Rect(1.4,2.6,10,10))==new Rectangle(1,2,11,11),"odd rectangles");
// Words
bool Secret(string s)=>s.Contains("Bank",StringComparison.OrdinalIgnoreCase);
string W(string act,string value,string description="")=>ActionWords.Step(act,value,description,Secret);
foreach(var (got,want) in new[]{
    (W("click","4","Click Button “Save as” in Untitled · Display 1"),"Pressing Save as"),(W("click","","Click 10%, 20% in Notes"),"Clicking"),
    (W("click","4","Click Button “My bank account” in Chrome"),"Clicking"),(W("click","4","Click Hyperlink “anna@example.com” in Mail"),"Clicking"),(W("click","4","Click Text “Card 4111 1111” in Shop"),"Clicking"),
    (W("type","my secret words","Type “my secret words” in Notepad"),"Typing"),(W("key","ctrl+f"),"Pressing a key"),(W("key","enter"),"Pressing Enter"),(W("key","down"),"Pressing an arrow key"),
    (W("scroll","down"),"Scrolling down"),(W("scroll","42"),"Scrolling"),(W("open","Paint"),"Opening Paint"),(W("switch","0x33","Switch to Letter to Anna"),"Changing the window"),
    (W("drag","","Drag “x”"),"Dragging"),(W("done","all"),""),(W("click","1","Click Button “A very long name that goes on and on” in App"),"Pressing A very long name that goes…"),
    (W("click","1","Click Button “Line\r\nbreak\u202E” in App"),"Pressing Line break")})Check(got==want,$"\"{got}\" instead of \"{want}\"");
Check(!W("type","hunter2","Type “hunter2” in X").Contains("hunter2"),"typed text is never shown");
Console.WriteLine($"visible-actions: {passed} passed, {failed} failed");
return failed==0?0:1;
