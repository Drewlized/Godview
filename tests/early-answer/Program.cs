using DrewOrbit;

// Runs on Linux with the real code from src/LivePlanner.cs and a clock that is moved by hand.
int passed=0;
void Check(bool ok,string name){if(!ok)throw new Exception(name+" (asked "+Intent.Asked.Count+", read "+Desktop.Reads+")");passed++;Console.WriteLine("PASS "+name);}
Popup Start(){
    Intent.Asked.Clear();Intent.ModelMs=60;Desktop.Reads=0;Desktop.ReadMs=5;Desktop.Title="Page";Desktop.Labels="Play | Next";Popup.Now+=10_000;
    var p=new Popup();p.Observe();return p;
}
const string Words="open the thing";
async Task Answered()=>await Task.Delay(150);
int Asked()=>Intent.Asked.Count;

var p=Start();p.Say(Words,true);await Answered();Popup.Now+=500;
Check(await p.Final(Words)==Words+" #1" && Desktop.Reads==1,"a young list needs no second look");

p=Start();p.Say(Words,true);await Answered();Popup.Now+=1000;
Check(await p.Final(Words)==Words+" #1" && Asked()==1 && Desktop.Reads==2,"an old list that reads the same keeps the early answer");

p=Start();p.Say(Words,true);await Answered();Popup.Now+=1000;Desktop.Labels="Pause | Next";
Check(await p.Final(Words)==Words+" #2" && Intent.Asked[1].Contains("Pause"),"changed controls ask the model again, with the new list");

p=Start();p.Say(Words,true);await Answered();Popup.Now+=1000;Desktop.Title="Other page";
Check(await p.Final(Words)==Words+" #2" && Intent.Asked[1].StartsWith("Other page"),"a changed title asks again");

p=Start();p.Say(Words,true);await Answered();Popup.Now+=1000;p.Talked("something new");
Check(await p.Final(Words)==Words+" #2","a new exchange asks again");

p=Start();p.Say(Words,true);await Answered();Popup.Now+=1000;
Check(await p.Final(Words+" now")==Words+" now #2","different final words ask again");

p=Start();p.Say(Words,true);await Answered();Popup.Now+=1000;Desktop.ReadMs=250;
var clock=System.Diagnostics.Stopwatch.StartNew();
Check(await p.Final(Words)==Words+" #2" && !Intent.Asked[1].Contains("Visible") && clock.ElapsedMilliseconds<220,"a slow read is not waited for, and the model is asked as before");

p=Start();Intent.ModelMs=300;p.Say(Words,true);await Task.Delay(50);Popup.Now+=800;
var final=p.Final(Words);await Task.Delay(50);Popup.Now+=300;
Check(await final==Words+" #1" && Asked()==1 && Desktop.Reads==2,"a list that expires while the answer is on its way is read again, not asked again");

p=Start();Intent.ModelMs=300;p.Say(Words,true);await Task.Delay(50);Popup.Now+=800;
final=p.Final(Words);await Task.Delay(50);Popup.Now+=300;Desktop.Labels="Pause";
Check(await final==Words+" #2" && Intent.Asked[1].Contains("Pause"),"unless the controls changed meanwhile");

p=Start();Intent.ModelMs=300;p.Say(Words,true);await Task.Delay(50);Popup.Now+=1000;
final=p.Final(Words);await Task.Delay(50);Popup.Now+=1000;Desktop.Labels="Pause";
Check(await final==Words+" #2" && Desktop.Reads==3,"a list that expires twice is checked twice");

p=Start();p.Say(Words);await Task.Delay(500);Popup.Now+=1000;p.Say(Words,true);await Task.Delay(50);Popup.Now+=300;
Check(Desktop.Reads==2 && await p.Final(Words)==Words+" #1" && Asked()==1 && Desktop.Reads==2,"the pause refreshes the list, so the final turn is instant");

p=Start();Popup.Now+=1000;p.Say(Words,true);await Answered();
Check(await p.Final(Words)==Words+" #1" && Desktop.Reads==1 && !Intent.Asked[0].Contains("Visible"),"an answer that used no list is kept as before");

p=Start();p.Say(Words,true);await Answered();Popup.Now+=700;p.Observe();
Check(await p.Final(Words)==Words+" #1" && Asked()==1,"a newer list that reads the same keeps the answer");

p=Start();p.Say(Words,true);await Answered();Popup.Now+=100;
p.Invalidate();Desktop.Labels="Only the new controls";
Check(await p.Final(Words)==Words+" #2" && Desktop.Reads==2 && Intent.Asked[1].Contains("Only the new controls"),
    "invalidation retires even a young preview before the final request");

p=Start();p.Say(Words,true);await Answered();
p.Invalidate();Desktop.Labels="Replacement";p.Observe();
Check(await p.Final(Words)==Words+" #2" && Desktop.Reads==2 && Intent.Asked[1].Contains("Replacement"),
    "a refresh in the same clock tick cannot reuse a prediction for different labels");

p=Start();p.Say(Words,true);await Answered();Popup.Now-=1;Desktop.Labels="Corrected clock";
Check(await p.Final(Words)==Words+" #2" && Desktop.Reads==2 && Intent.Asked[1].Contains("Corrected clock"),
    "a preview with a future timestamp cannot validate a prediction");
Console.WriteLine(passed+" checks passed.");
