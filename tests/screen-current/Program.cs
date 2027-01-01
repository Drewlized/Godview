using System.Drawing;
namespace DrewOrbit;

// The dispatcher, windows, output and model are entirely synthetic.
static class Desktop {
    internal record Snapshot(nint Window,int Revision);
    internal record Pointing(nint Window);
    internal static nint Active;
    internal static int Revision;
    internal static bool Current(Snapshot view)=>view.Revision==Revision;
    internal static nint Target(nint previous)=>Active;
    internal static bool Viewable(nint window)=>window!=0;
}
static class LivePlanner { internal static string Key(string q)=>q; }

public partial class Popup {
    sealed class SpeechTurn {
        internal readonly List<string> Words=[];
        internal void Push(string text)=>Words.Add(text);
    }
    sealed class Memory {
        internal string? Saved;
        internal void RememberScreen(string question,string answer)=>Saved=answer;
    }
    sealed class Display { internal string Text=""; }
    readonly Display Answer=new();
    readonly Memory brain=new();
    readonly List<string> captions=[];
    readonly List<Rectangle> marks=[];
    int cuts;
    const long Now=100;
    readonly nint previous=1;
    void PointAnswer(Rectangle area,nint window,string label)=>marks.Add(area);
    void CutReply()=>cuts++;
    void Caption(string text)=>captions.Add(text);
    void Thread(string q,string message){}
    void Flow(int id,string message){}
    bool AsksAboutScreen(string question)=>true;
    nint AskedWindow(string q,nint target,Desktop.Pointing? point)=>point?.Window??target;

    // Hold the answer until the test changes the active target or the captured view.
    readonly TaskCompletionSource<ScreenResult?> pending=new(TaskCreationOptions.RunContinuationsAsynchronously);
    Action<string,Rectangle,string,Desktop.Snapshot> publish=null!;
    Task<ScreenResult?> AnswerFrom(string q,nint window,Desktop.Pointing? point,
        Action<string,Rectangle,string,Desktop.Snapshot> show,CancellationToken token,bool requested=false){
        publish=show;
        return pending.Task;
    }

    static async Task Main(){
        const string question="What is this?",partialText="First part",finalText="Complete answer";
        const string changed="The window changed. Ask me again about the current view.";
        var area=new Rectangle(10,20,100,30);
        int passed=0;
        foreach(bool early in new[]{false,true})
        foreach(string scene in new[]{"stable","target changed","view changed","changed after partial",
            "pointed window","pointed view changed","changed at final","switched back","wrong final view","missing final view"}){
            string name=(early?"early ":"ordinary ")+scene;
            void Check(bool condition,string what){
                if(!condition)throw new Exception(name+": "+what);
            }
            var p=new Popup();
            p.screenTopic=new("Earlier question","Earlier answer",1,Now,area,"old");
            var speech=new SpeechTurn();
            Desktop.Active=1;
            Desktop.Revision=1;
            Desktop.Pointing? point=scene.StartsWith("pointed")?new(2):null;
            nint window=point?.Window??1;
            var view=new Desktop.Snapshot(window,1);
            if(early){
                var e=p.earlyAnswer=new EarlyAnswer(question,window,new());
                e.Work=p.AnswerFrom(question,window,point,e.Write,e.Cancel.Token);
            }
            bool finalOnly=scene is "changed at final" or "wrong final view" or "missing final view";
            bool after=scene=="changed after partial" || finalOnly;
            bool stable=scene is "stable" or "pointed window";
            if(early)p.publish(partialText,area,"value",view);
            void Change(){
                if(scene.Contains("view changed"))Desktop.Revision++;
                else if(scene!="stable")Desktop.Active=3;
            }
            // An early partial may already be buffered when the final question arrives.
            if(early && !after)Change();
            var answer=p.ScreenAnswer(question,1,point,speech,CancellationToken.None,1);
            Check(!answer.IsCompleted,"answer did not wait for the result");
            if(!early){
                if(!after)Change();
                p.publish(partialText,area,"value",view);
            }
            if(after && !scene.EndsWith("final view"))Change();
            if(!stable && !finalOnly)p.publish("stale update",area,"value",view);
            if(scene=="switched back"){
                Desktop.Active=1;
                p.publish("revived update",area,"value",view);
            }
            string[] expected=stable || after?[partialText]:[];
            Check(speech.Words.SequenceEqual(expected) && p.captions.SequenceEqual(expected) &&
                p.Answer.Text==(expected.FirstOrDefault()??""),"unexpected partial output");
            var finalView=scene switch{"wrong final view"=>new Desktop.Snapshot(9,1),"missing final view"=>null,_=>view};
            p.pending.SetResult(new(finalText,area,"value",false,false,window,finalView));
            var result=await answer;
            Check(result==(stable?finalText:changed),"wrong final answer: "+result);
            Check(p.brain.Saved==(stable?finalText:null) &&
                (stable?p.screenTopic?.Answer==finalText && p.screenTopic.Window==window:p.screenTopic==null),
                "wrong follow-up or memory");
            Rectangle[] expectedMarks=stable?[area]:after?[area,Rectangle.Empty]:[];
            Check(p.marks.SequenceEqual(expectedMarks) && p.cuts==(after?1:0),"wrong highlight or speech cancellation");
            Console.WriteLine("PASS "+name);
            passed++;
        }
        Console.WriteLine($"{passed} passed");
    }
}
