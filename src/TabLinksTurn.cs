using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>Collects the links of the open tabs and puts them where the person said. It writes into a draft, and never sends one.</summary>
public partial class Popup
{
    // Null means the words belong to another route.
    async Task<string?> TabLinksTurn(string q,string cmd,IntPtr target,CancellationToken token)
    {
        if(TabLinksRequest.Read(cmd) is not {} request || Intent.IsDiscussion(q))return null;
        if(Navigate.IsChecked!=true)return "Automatic actions are off, so I can’t go through your tabs. Turn them on in the settings first.";
        // What is open stays out of the next request to a model.
        windowsPrivate=true;
        IntPtr browser=await Task.Run(()=>Desktop.TabsWindow(target),token).WaitAsync(TimeSpan.FromSeconds(4),token);
        if(browser==0)return "I don’t see an open browser window.";
        if(request.Into==TabLinksRequest.Place.Here && (target==0 || !await Task.Run(()=>Desktop.InTextBox(target,token),token).WaitAsync(TimeSpan.FromSeconds(4),token)))
            return "Click into the text where the links should go, then ask again.";
        var card=await Task.Run(()=>Desktop.WindowCardOf(browser),token).WaitAsync(TimeSpan.FromSeconds(4),token);
        if(card==null)return "I couldn’t look at that browser window.";
        if(SourceReader.Refusal(card) is {} no)return no+" I collected nothing.";
        if(PrivateWindow.Refusal(card.App,await Desktop.SourceEyes.Private(card,token)) is {} hidden)return hidden+" I collected nothing.";
        await TaskCheckpoint(token);
        State(2,"Reading your tabs");
        void Tell(int i)=>_=Dispatcher.BeginInvoke(()=>{if(!token.IsCancellationRequested)State(2,"Reading tab "+i);});
        var (tabs,problem)=await Uncovered(browser,token,()=>Desktop.CollectTabs(browser,token,RequireReadyToDispatch,Tell));
        // Half a list looks like a whole one, so nothing is written then.
        if(problem!=null)return problem+" I collected nothing.";
        var use=request.Use(tabs);string left=TabLinksRequest.Left(tabs),text=request.Write(tabs);
        if(use.Length==0)return "I found no "+request.Things(2)+" to collect."+left;
        await TaskCheckpoint(token);
        string count=use.Length+" "+request.Things(use.Length);
        if(request.Into==TabLinksRequest.Place.File){
            string folder=Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),name="Open tabs "+DateTime.Now.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
            string path=Path.Combine(folder,name+".txt");
            for(int i=2;File.Exists(path) || Directory.Exists(path);i++)path=Path.Combine(folder,$"{name} ({i}).txt");
            try{
                using(var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))file.Write(new UTF8Encoding(true).GetPreamble().Concat(new UTF8Encoding(false).GetBytes(text+"\r\n")).ToArray());
            }catch(Exception e) when(e is IOException or UnauthorizedAccessException){return "Windows didn’t let me save the list in Documents."+left;}
            DirectTurns.Finish(new("save the open tabs",[new(Path.GetFileName(path),JobState.Done,"")],[new("made","",path,Stamp:UndoLog.Stamp(path))]));
            return $"Saved {count} as “{Path.GetFileName(path)}” in Documents.{left} Say “undo that” to take it away again.";
        }
        CopyText.Put(text);
        if(request.Into==TabLinksRequest.Place.Clipboard)return $"Copied {count}. Paste them where you want them.{left}";
        if(request.Into==TabLinksRequest.Place.Mail)return $"Copied {count}. Open the new message, click into it and say “paste it”.{left}";
        // Pasted as one piece, never typed: in a chat, a typed new line would send the first one.
        await Task.Delay(120,token);
        string done=await KeyTurn(q,new("Ctrl+V",'V',true),target,token);
        return done+$" {char.ToUpper(count[0])+count[1..]}, nothing was sent.{left}";
    }
}
