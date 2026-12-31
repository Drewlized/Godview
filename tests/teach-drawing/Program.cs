using System.Drawing;
using System.Text.Json;
using DrewOrbit;

int passed=0;
void Check(bool ok,string what){if(!ok)throw new Exception("FAIL "+what);passed++;}

// Requests that draw.
foreach(string yes in new[]{"circle the export button","Circle this","can you circle all the errors please","draw an arrow from the inbox to the archive folder",
    "draw a red line under the total","sketch the route between the two stations on my screen","draw on my screen how to export this","put a box around the save button",
    "underline the total on my screen","show me how to export this with arrows","teach me how to add a layer by drawing","how do I export this? draw it on my screen",
    "where do I change the font, draw me","annotate this chart","mark up this page","draw two arrows pointing at the menus","make a circle around the picture button"})
    Check(TeachRequest.Read(yes,false)?.Kind==TeachKind.Draw,"draws: "+yes);
// Requests that belong to something else.
foreach(string no in new[]{"draw a circle in Paint","draw a cat","draw a picture of a dog on my screen","how do I draw a circle","how do I draw a line on the page in Word","don't draw on my screen",
    "never circle the button","underline the title","outline the essay","circle back to that email","add a line to the document","add a line under the title","put the window on my screen",
    "make a box in Figma","show me how to export","click the export button","mark this as read","what is on my screen","open paint and draw a circle on the page","clear the drawings","remove the lines",""})
    Check(TeachRequest.Read(no,false)==null,"does not draw: "+no);
foreach(string clear in new[]{"clear the drawings","erase that","remove the arrows","clear all the marks please","wipe the screen","hide your annotations from my screen","get rid of the circles"})
    Check(TeachRequest.Read(clear,true)?.Kind==(clear=="erase that"?null:TeachKind.Clear),"clearing: "+clear);
Check(TeachRequest.Read("don't clear the drawings",true)==null,"a refusal clears nothing");
foreach(string stop in new[]{"stop drawing","Stop drawing.","please stop drawing on my screen","stop the drawing","cancel that drawing","no more drawings","okay stop drawing arrows"})
    foreach(bool shown in new[]{true,false})
        Check(TeachRequest.Read(stop,shown)?.Kind==TeachKind.Clear,$"stops, shown={shown}: {stop}");
foreach(string own in new[]{"delete the lines","remove the boxes","delete my circles","stop drawing attention to it","don't stop drawing","stop","stop the video"})
    Check(TeachRequest.Read(own,true)?.Kind!=TeachKind.Clear,"is not about the drawing: "+own);
Check(TeachRequest.Read("remove your lines",true)?.Kind==TeachKind.Clear,"GODVIEW's own lines are cleared");

// A busy or closing app.
foreach(var failure in new Exception[]{new TimeoutException(),new UnauthorizedAccessException(),new System.Runtime.InteropServices.COMException(),new System.ComponentModel.Win32Exception(5),new ArgumentException(),new NullReferenceException(),new OperationCanceledException()}){
    Check(await TeachCheck.Ask(async()=>{await Task.Yield();throw failure;},default)==null,"no answer, later: "+failure.GetType().Name);
    Check(await TeachCheck.Ask(()=>throw failure,default)==null,"no answer, at once: "+failure.GetType().Name);
}
Check(await TeachCheck.Ask(()=>Task.FromResult<bool?>(true),default)==true,"an answer passes through");
bool cancelled=false;
try{await TeachCheck.Ask(()=>throw new OperationCanceledException(),new CancellationToken(true));}catch(OperationCanceledException){cancelled=true;}
Check(cancelled,"a cancelled request stays cancelled");
TeachCheck.Next Last(params bool?[] looks){var c=new TeachCheck();var n=TeachCheck.Next.Keep;foreach(var l in looks)n=c.Take(l);return n;}
Check(Last(true,true)==TeachCheck.Next.Keep && Last(false)==TeachCheck.Next.LookAgain && Last(false,true)==TeachCheck.Next.Keep,"one odd answer is looked at again");
Check(Last(false,false)==TeachCheck.Next.Clear && Last(false,null,false)==TeachCheck.Next.Clear,"a moved control clears the drawing");
Check(Last(null,null)==TeachCheck.Next.Keep && Last(null,null,null)==TeachCheck.Next.Clear && Last(null,null,true,null)==TeachCheck.Next.Keep,"an app that stays silent clears the drawing");
Check(TeachRequest.Read("also circle the save button",true)?.Kind==TeachKind.Add,"also adds");
Check(TeachRequest.Read("draw another arrow from the menu to the list",true)?.Kind==TeachKind.Add,"another adds");
Check(TeachRequest.Read("also circle the save button",false)?.Kind==TeachKind.Draw,"nothing to add to starts new");
Check(TeachRequest.Read("circle the save button",true)?.Kind==TeachKind.Draw,"a new drawing replaces the old one");
Check(TeachRequest.Read("draw a red circle around the total",false)?.Color=="red","color is read");
Check(TeachRequest.Read("circle the total in green",false)?.Color=="green","color at the end is read");
Check(TeachRequest.Read("circle the red button",false)?.Color=="","the target's color is not the pen's");

// The model's reply.
var ids=new HashSet<int>{3,12,20};
TeachPlan Plan(params object[] marks)=>TeachPlan.Parse(JsonSerializer.Serialize(new{say="Here is how.",marks}),ids);
Check(Plan("circle #12 | Open this first") is {Say:"Here is how.",Dropped:0,Marks:[{Shape:"circle",Caption:"Open this first",Targets:[{Control:12}]}]},"a control mark");
Check(Plan("ARROW 12 20","arrow (100, 200) 400,500 | Drag","path 1,2 30,40 50,60 | Route").Marks.Length==3,"small format differences are accepted");
Check(Plan("path 0,0 500,500 1000,1000").Marks[0].Targets[2]==new TeachTarget(0,1000,1000),"points reach the window's edge");
foreach(string bad in new[]{"circle #99 | Guess","circle","circle | x","arrow #3 #3","arrow 1,1 2,2 3,3","line #3","path 1,1 2,2","path #3 #12 #20","box #3 #12","text #3","text 1,1 |  ","circle 1001,5","circle -4,5","circle 5","star #3","click #3","underline 5,5","path "+string.Join(" ",Enumerable.Range(0,13).Select(i=>i+",1"))})
    Check(Plan(bad) is {Marks.Length:0,Dropped:1},"refused: "+bad);
Check(Plan("circle #3",7,null!,"circle #3") is {Marks.Length:1,Dropped:3},"repeats and other types are dropped and counted");
Check(Plan(Enumerable.Range(0,9).Select(i=>(object)$"circle {i*100},50").ToArray()) is {Marks.Length:TeachPlan.MaxMarks,Dropped:4},"the number of marks is bounded");
Check(TeachPlan.Parse("{}",ids) is {Say:"",Marks.Length:0},"an empty reply draws nothing");
foreach(string broken in new[]{"","[]","not json","{\"marks\":["}){
    bool refused=false;try{TeachPlan.Parse(broken,ids);}catch(JsonException){refused=true;}
    Check(refused,"broken reply is refused: "+broken);
}
Check(TeachPlan.Clean("a\u202Eb\u0000\n  c",20)=="ab c","hidden characters are removed");
Check(TeachPlan.Clean(new string('x',90),48).Length==48,"captions are bounded");

// Placement. Several windows, scales and a display to the left of the main one.
Size Measure(string text)=>new(Math.Min(340,24+9*text.Length),40);
var none=Array.Empty<TeachShape>();
int layouts=0;
foreach(double scale in new[]{1d,1.5,2.5})
foreach(var window in new[]{new Rectangle(0,0,1920,1080),new Rectangle(-1080,-300,1080,1920),new Rectangle(100,100,420,320),new Rectangle(-8,-8,1936,1056)}){
    var visible=Rectangle.Intersect(window,window.X==-8?new Rectangle(0,0,1920,1040):window);
    var controls=new Dictionary<int,Rectangle>{
        [3]=new(visible.Left,visible.Top,60,24),[12]=new(visible.Right-70,visible.Bottom-30,70,30),
        [20]=new(visible.Left+visible.Width/2-40,visible.Top+visible.Height/2-12,80,24),[7]=visible,[8]=new(visible.Right+50,0,20,20)};
    foreach(string[] lines in new[]{new[]{"circle #3 | First","arrow #12 | Then this","box #20 | Last"},new[]{"arrow #3 #12 | Drag here","underline #20 | Read this"},
        new[]{"path 100,100 300,800 600,200 900,900 | Follow this","text 500,500 | Here"},new[]{"circle 0,0 | Corner","circle 1000,1000 | Corner","line 0,500 1000,500","box 200,200 400,400 | Area"},new[]{"arrow #7 | All of it"}}){
        var marks=TeachPlan.Parse(JsonSerializer.Serialize(new{marks=lines}),controls.Keys.ToHashSet()).Marks;
        Check(marks.Length==lines.Length,"layout input is valid");
        var shapes=TeachLayout.Arrange(marks,controls,window,visible,scale,Measure,none,"",true);
        Check(shapes.Length==lines.Length,$"every mark is placed {window} {scale} {lines[0]}");
        Check(shapes.All(s=>visible.Contains(s.Area) && (s.Plate.IsEmpty || visible.Contains(s.Plate))),$"marks stay inside the window {window} {scale} {lines[0]}");
        Check(shapes.SelectMany(s=>s.Line).All(p=>Rectangle.Inflate(visible,1,1).Contains(p)),$"lines stay inside the window {window} {scale} {lines[0]}");
        var plates=shapes.Where(s=>!s.Plate.IsEmpty).Select(s=>s.Plate).ToArray();
        Check(!plates.Where((p,i)=>plates.Skip(i+1).Any(p.IntersectsWith)).Any(),"captions never cover each other");
        Check(shapes.All(s=>s.Caption=="" == s.Plate.IsEmpty),"a caption without room is left out");
        Check(visible.Contains(TeachLayout.Extent(shapes,visible,scale)),"the overlay stays inside the window");
        layouts++;
    }
    Check(TeachLayout.Arrange([new("circle",[new(8,0,0)],"x")],controls,window,visible,scale,Measure,none,"",true).Length==0,"a control outside the view is not marked");
}
{
    var window=new Rectangle(0,0,1920,1080);
    var controls=new Dictionary<int,Rectangle>{[3]=new(300,300,100,30),[12]=new(900,600,120,40),[20]=new(1500,200,80,30)};
    TeachShape[] Draw(IReadOnlyList<TeachShape> old,params string[] lines)=>TeachLayout.Arrange(TeachPlan.Parse(JsonSerializer.Serialize(new{marks=lines}),controls.Keys.ToHashSet()).Marks,controls,window,window,1,Measure,old,"red",true);
    var circle=Draw(none,"circle #3 | Save")[0];
    Check(circle.Area.Contains(controls[3]) && circle.Caption=="Save" && circle.Color=="red" && !circle.Plate.IntersectsWith(controls[3]),"one mark goes around its target without a number");
    var arrow=Draw(none,"arrow #3 #12")[0];
    Check(!controls[3].Contains(arrow.Line[0]) && !controls[12].Contains(arrow.Line[1]) && Rectangle.Inflate(controls[12],8,8).Contains(arrow.Line[1]),"an arrow stops at the target's edge");
    var tip=Draw(none,"arrow #3 | Here")[0].Line[1];
    Check(!controls[3].Contains(tip) && Rectangle.Inflate(controls[3],8,8).Contains(tip),"a single arrow points at the target without covering it");
    var steps=Draw(none,"circle #3 | Open","circle #12 | Choose","circle #20");
    Check(steps.Select(s=>s.Caption).SequenceEqual(["1. Open","2. Choose","3"]),"several marks are numbered in order");
    var crossing=Draw(none,"circle #3 | Open this first","arrow #3 #12 | Drag it here");
    Check(!Enumerable.Range(0,201).Any(i=>crossing[0].Plate.Contains(crossing[1].Line[0].X+(crossing[1].Line[1].X-crossing[1].Line[0].X)*i/200,crossing[1].Line[0].Y+(crossing[1].Line[1].Y-crossing[1].Line[0].Y)*i/200)),"captions keep clear of other arrows");
    var more=Draw(steps,"circle 500,900 | Finish");
    Check(more.Length==1 && more[0].Caption=="4. Finish","an added mark continues the numbers");
    Check(!steps.Any(s=>s.Plate.IntersectsWith(more[0].Plate)),"an added caption avoids earlier ones");
    Check(Draw(Enumerable.Repeat(circle,TeachLayout.MaxShapes).ToArray(),"circle #12").Length==0,"the total is bounded");
    Check(TeachLayout.Watch(TeachPlan.Parse("{\"marks\":[\"arrow #12 #3\"]}",controls.Keys.ToHashSet()).Marks,steps,controls).SequenceEqual([12,3]),"used controls are watched");
    Check(TeachLayout.Watch(TeachPlan.Parse("{\"marks\":[\"circle 500,555\"]}",controls.Keys.ToHashSet()).Marks,Draw(none,"circle 500,555"),controls)[0]==12,"a free mark watches the nearest control");
    if(args.Length>0)File.WriteAllText(args[0],JsonSerializer.Serialize(Draw(none,"circle #3 | Open this first","arrow #3 #12 | Drag it here","arrow #20 | Then press this","path 100,700 180,850 260,700 340,850 | Freehand").Select(s=>new{s.Kind,s.Caption,a=new[]{s.Area.X,s.Area.Y,s.Area.Right,s.Area.Bottom},p=new[]{s.Plate.X,s.Plate.Y,s.Plate.Right,s.Plate.Bottom},line=s.Line.Select(p=>new[]{p.X,p.Y})})));
}
Console.WriteLine($"PASS {passed} teaching drawing checks, {layouts} layouts");
