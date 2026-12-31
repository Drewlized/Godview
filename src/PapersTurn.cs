using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// "Check my pantry list and add what I'm out of to my shopping list": the files are looked up and read before anything is planned. See Papers.
public partial class Popup
{
    /// <summary>Null means "not mine, carry on". Then nothing was changed.</summary>
    async Task<string?> PapersTurn(string q,IntPtr target,CancellationToken token)
    {
        // PlainSteps is always answered on this PC, so what stands in the files does not leave it.
        if(!LongerJobs.On || !Papers.Worth(q))return null;
        // The newest download is one file that the file jobs know by themselves.
        if(DownloadRequest.Read(Actions.CommandText(q),DownloadTalk.On,FrontApp.Other)!=null)return null;
        if(WholeJob.ForLater(q))return LaterJob;
        cancelKey=cancelKey||RegisterHotKey(handle,2,0x4000,27);
        Paper[]? papers;
        try{
            var places=await DirectTurns.Sta(()=>Papers.Main.Select(n=>(n,explorer.Place(n)??"")).Where(p=>p.Item2!="").ToArray()).WaitAsync(TimeSpan.FromSeconds(4),token);
            papers=await Task.Run(()=>Papers.Look(q,places,ExplorerJobs.Barred),token).WaitAsync(TimeSpan.FromSeconds(6),token);
        }catch(Exception e)when(e is TimeoutException or System.IO.IOException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException){return null;}
        if(papers is not {Length:>0} || papers.All(p=>p.Kind=="folder") && !Papers.Several(q))return null;
        static string Stem(Paper p)=>System.IO.Path.GetFileNameWithoutExtension(p.Path);
        string front=Desktop.Name(target);bool page=Desktop.Browser(target);
        // The text in front has its own way, which sees the words that are not saved yet.
        if(!page && papers.Any(p=>p.Kind!="folder" && Regex.IsMatch(front,@"^\*?"+Regex.Escape(Stem(p))+@"(?![\p{L}\p{N}])",RegexOptions.IgnoreCase)))return null;
        State(2,"Looking");Thread(q,"Reading "+string.Join(", ",papers.Take(4).Select(p=>p.Name))+(papers.Length>4?$" and {papers.Length-4} more":"")+"…");
        // The words of files and pages are in this. They stay out of the next request to a model.
        windowsPrivate=true;
        if(await Task.Run(()=>papers.FirstOrDefault(p=>p.Kind!="folder" && Desktop.Unsaved(Stem(p))),token) is {} waiting)return $"“{waiting.Name}” has words that aren’t saved yet. Save it, then ask again. I changed nothing.";
        if(page && Papers.OnPage(q,Short(front))){
            string text=Regex.Replace(await Desktop.ReadPage(target,token),"(?m)^Text: ","");
            // Half of a page would give half of an answer that looks complete.
            if(text.Length>9000)return null;
            if(text!="")papers=[new(Short(front),"","page",text,[]),..papers];
        }
        // Which ones are meant can't be told from anything that was read. A guess would move or change the wrong thing.
        if(Papers.Unsure(q,papers,DateTime.Now) is {} part)return $"I’m not sure what “{part}” means here, so I changed nothing. Can you say it in other words?";
        string prompt=Papers.Prompt(q,papers,DateTime.Now),answer="",why="";PaperStep[] steps=[];
        for(int turn=0;turn<3;turn++){
            State(2,"Thinking");
            answer=await brain.PlainSteps(Papers.Rules,turn==0?prompt:$"{prompt}\nYou answered: {answer}\nThat can't be used. {why} Give another answer.",token,q);
            token.ThrowIfCancellationRequested();
            (steps,why)=Papers.Read(answer,q,papers,DateTime.Now);
            Flow(0,"papers "+(why!=""?"not used: "+Regex.Replace(why,"“[^”]*”","…"):string.Join("+",steps.Select(s=>s.Do))));
            if(why=="")break;
        }
        if(steps.Length==0)return null;
        string plan=string.Join("\n",steps.Select((s,i)=>(steps.Length>1?$"{i+1}. ":"")+Papers.Tell(s)));
        // One question for the whole job before something of the person changes. What only makes something new needs none, and all of it goes back with one "undo".
        if(steps.Any(Papers.Touches) || steps.Any(s=>s.Do=="files" && s.Lines.Length>10) || Navigate.IsChecked!=true)await AskInJob(q,plan+"\n\nIs that right?","Allow job",token);
        else{Thread(q,plan);await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);}
        UndoLog.Begin(TaskHistoryRules.Keep(q).Text);
        string said="",made="";
        for(int i=0;i<steps.Length;i++){
            await TaskCheckpoint(token);RequireReadyToDispatch();State(2,"Acting");
            var s=steps[i];
            if(steps.Length>1)Thread($"Step {i+1} of {steps.Length}",Papers.Tell(s));
            string stopped=i+1<steps.Length?" I stopped there.":"";
            if(Papers.Touches(s) && await Task.Run(()=>Desktop.ShownIn(Stem(s.On!)),token))return (said+$"“{s.On!.Name}” is open in another window. Close it there, then ask again."+stopped).Trim();
            string place=await DirectTurns.Sta(()=>explorer.Place(s.Place is "" or null?"documents":s.Place)??"").WaitAsync(TimeSpan.FromSeconds(4),token);
            var (done,text,undo,path)=await Task.Run(()=>Papers.Carry(s,_=>place==""?null:place,ExplorerJobs.Barred,()=>{token.ThrowIfCancellationRequested();RequireReadyToDispatch();}),token);
            if(undo!=null)UndoLog.Add(new("setting",s.Do switch{"files"=>$"{(s.Copy?"copied":"moved")} files to “{s.Name}”","new_list" or "new_table"=>$"made “{System.IO.Path.GetFileName(path)}”",_=>$"changed “{s.On!.Name}”"}){Back=ct=>Task.Run(()=>{
                try{return undo();}catch(Exception e)when(e is System.IO.IOException or UnauthorizedAccessException){return "Windows did not let me change it";}},ct)});
            said+=text+" ";if(path!="")made=path;
            if(!done)return (said.Trim()+stopped).Trim();
        }
        if(made.EndsWith(".txt",StringComparison.OrdinalIgnoreCase)){
            await TaskCheckpoint(token);RequireReadyToDispatch();
            try{await DirectTurns.Sta(()=>explorer.OpenFile(made)).WaitAsync(TimeSpan.FromSeconds(6),token);}
            catch(Exception e)when(e is TimeoutException or System.ComponentModel.Win32Exception or System.IO.IOException or InvalidOperationException && e is not OperationCanceledException){}
        }
        return said.Trim();
    }
}
