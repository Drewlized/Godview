using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace DrewOrbit;

// Copied into the same test build. The app's own window takes the request through Popup.Operate, from the first look to the press.
public partial class Popup{
    static readonly bool Wide=Environment.GetEnvironmentVariable("ICON_PRESS_WIDE")=="1";
    internal static void RunIconRequests(){fieldMode=true;new Application{ShutdownMode=ShutdownMode.OnMainWindowClose}.Run(new Popup());}
    async Task IconRequests(){
        Operator.Locate=ScreenText.Locate; // The app sets this when it starts; its test mode returns before that line.
        using var app=Process.Start(new ProcessStartInfo(Environment.ProcessPath!,"window"){UseShellExecute=false})!;
        try{
            nint h=0;
            for(int i=0;i<400 && h==0;i++){await Task.Delay(50);app.Refresh();h=app.MainWindowHandle;}
            await Task.Delay(700);
            Task Order(string what)=>Task.Run(()=>IconPress.Order(what));
            // One whole request. The question is the text that was shown, or nothing.
            async Task<(string Answer,string Asked,string Pressed,long Ms)> Request(string goal,bool yes=true,bool automatic=true,Func<Task>? whenAsked=null){
                Navigate.IsChecked=automatic;
                // The made-up model changes its mind about the same picture between two tests. The real one doesn't.
                if(!Remembers)SmallIcon.Forget();
                for(int i=0;i<20 && Desktop.Target(0)!=h;i++){try{Desktop.FrontForTest(h);}catch(InvalidOperationException){}await Task.Delay(100);}
                int before=IconPress.Pressed().Length;string asked="";
                using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(40));
                var clock=Stopwatch.StartNew();
                var run=Operate(goal,h,stop.Token,0);
                while(!run.IsCompleted){
                    if(mode==4 && consent is {Task.IsCompleted:false}){
                        asked=Answer.Text;
                        if(whenAsked!=null)await whenAsked();
                        if(yes)Accept(this,new());else stop.Cancel();
                    }
                    await Task.Delay(15);
                }
                string answer;try{answer=await run;}catch(Exception e){answer=e.GetType().Name+": "+e.Message;}
                long ms=clock.ElapsedMilliseconds;ClearTarget();consent=null;State(0);await Task.Delay(200);
                return (answer,asked,string.Join(",",IconPress.Pressed().Skip(before)),ms);
            }
            void Is(bool ok,string what,(string Answer,string Asked,string Pressed,long Ms) r)=>
                IconPress.Check(ok,what,$"answer «{r.Answer}», question «{r.Asked.ReplaceLineEndings(" ")}», pressed «{r.Pressed}», {r.Ms} ms");
            if(Timed){await TimeRequests(goal=>Request(goal));return;}
            foreach(string name in new[]{"moon","bug","gear"}){
                var r=await Request($"click the {name} icon");Is(r.Pressed==name && r.Asked=="" && r.Answer.Contains(name+" icon”, and the window changed"),$"“Click the {name} icon” presses it once without a question",r);}
            var one=await Request("click the star icon");Is(one.Pressed=="star" && one.Asked.Contains("star"),"Two stars: asks, and a yes presses one",one);
            one=await Request("click the star icon",yes:false);Is(one.Pressed=="" && one.Asked!="","Two stars: without a yes nothing is pressed",one);
            Is(one.Asked.Contains("more than one"),"The question says that there are several",one);
            if(!Wide){
                one=await Request("click the one next to Letter");Is(one.Pressed=="star" && one.Asked=="" && IconPress.Where.Y==460,"“The one next to Letter” after the question about stars",one);
                foreach(string row in new[]{"Report","Letter","Invoice"}){
                    one=await Request("click the star icon next to "+row);Is(one.Pressed=="star" && one.Asked=="" && IconPress.Where.Y==(row=="Report"?420:row=="Letter"?460:500),$"“The star next to {row}”: that one, without a question",one);}
                one=await Request("click the star icon to the left of Letter");Is(one.Pressed=="" && one.Asked=="","On that side there is none: nothing pressed",one);
                one=await Request("click the star icon next to Budget");Is(one.Pressed=="" && one.Asked=="" && one.Answer.Contains("Budget"),"Words that aren't there: says so",one);
                one=await Request("click the bug icon next to Letter");Is(one.Pressed=="" && one.Asked=="","Another icon beside those words: nothing pressed",one);
            }
            one=await Request("click the left moon icon",yes:false);Is(one.Pressed=="" && one.Asked!="","A direction that isn't seen in the icon: asks",one);
            foreach(string says in new[]{"Accept icon","Install icon","Block"}){
                MadeUpModel.Says=says;one=await Request("click the gear icon",yes:false);MadeUpModel.Says=null;
                Is(one.Pressed=="" && one.Asked!="",$"An icon that looks like “{says}”: asks",one);}
            MadeUpModel.Odd=true;MadeUpModel.Says="Odd shape";
            one=await Request("click the flag icon");Is(one.Pressed=="flag" && one.Asked=="","The model names it differently, the program's tooltip says “Flag Tool”: pressed",one);
            one=await Request("click the bug icon");Is(one.Pressed=="" && one.Asked=="","The tooltip says “Delete layer”: nothing pressed",one);
            one=await Request("click the gear icon");Is(one.Pressed=="" && one.Asked=="" && one.Answer.Contains("for sure"),"The tooltip says something else: nothing pressed",one);
            one=await Request("click the house icon",yes:false);Is(one.Pressed=="" && one.Asked.Contains("“Build house”"),"The tooltip says more than the name: asks with those words",one);
            MadeUpModel.Says="Trash can";
            one=await Request("click the flag icon",yes:false);Is(one.Pressed=="" && one.Asked!="","The tooltip fits, but it looks like a trash can: asks",one);
            MadeUpModel.Odd=false;MadeUpModel.Says=null;
            one=await Request("click the moon icon",automatic:false);Is(one.Pressed=="moon" && one.Asked!="","Automatic actions off: asks first",one);
            one=await Request("click the moon icon",automatic:false,whenAsked:()=>Order("swap"));Is(one.Pressed=="" && one.Asked!="","The icon changed while the question was open: a yes presses nothing",one);await Order("swap");
            one=await Request("click the rocket icon");Is(one.Pressed=="" && one.Asked=="" && one.Answer.Contains("can’t see"),"An icon that isn't there: says so",one);
            one=await Request("click the trash can icon",yes:false);Is(one.Pressed=="","The trash can isn't pressed by itself",one);
            var hand=System.Windows.Forms.Cursor.Position;
            Took.Listener=step=>{if(step=="window watched")System.Windows.Forms.Cursor.Position=new(hand.X+180,hand.Y+140);};
            try{one=await Request("click the moon icon");}finally{Took.Listener=null;}
            Is(one.Pressed=="" && one.Asked=="","A hand moves the mouse after the last reading and before the click: nothing pressed",one);System.Windows.Forms.Cursor.Position=hand;
            await Order("risky");one=await Request("click the moon icon");Is(one.Pressed=="","The word Delete beside the icon: nothing pressed",one);await Order("calm");
            one=await Request("click the moon icon");Is(one.Pressed=="moon" && one.Asked=="","Afterwards the same request works again",one);
        }catch(Exception e){IconPress.Check(false,"The requests ran to the end",e.ToString());}
        finally{app.Kill();}
    }
}
