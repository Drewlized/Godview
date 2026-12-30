using System;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>Finds a file from a description, lists what fits, and opens only the one the person chose.</summary>
public partial class Popup
{
    IFiles files=new PcFiles();

    async Task<string> FilesTurn(string q,FileRequest request,CancellationToken token)
    {
        windowsPrivate=true;
        State(2,"Looking for the file");
        var (found,partial)=await files.Find(request,token);
        token.ThrowIfCancellationRequested();
        var list=new FileList(request,await Task.Run(()=>FileMatches.Rank(request,found),token).WaitAsync(token),0,partial);
        // One file with that name after a complete search needs no question. A guess, a choice or a gap does.
        if(request.Open && list.Single && list.Matches.Exact && !partial)return await OpenFile(q,list.Matches.Files[0],token);
        return OfferFiles(list);
    }
    string OfferFiles(FileList list)
    {
        windowsPrivate=true;
        if(list.Matches.Files.Length>0)Ask(new(null,0,null,false,Files:list),90);
        return list.Text(DateTime.Now);
    }
    // Null when the reply was about something else.
    async Task<string?> FileReply(string q,string cmd,FileList list,CancellationToken token,bool click)
    {
        var (kind,file)=list.Choose(cmd);
        switch(kind){
            case FileList.Reply.Open:return await OpenFile(q,file!,token,click);
            case FileList.Reply.No:return "Okay. I opened nothing.";
            case FileList.Reply.Repeat:return OfferFiles(list);
            case FileList.Reply.More:
                if(list.Start+FileList.Size<list.Matches.Files.Length)return OfferFiles(list with{Start=list.Start+FileList.Size});
                return "That’s all of them. "+OfferFiles(list);
            case FileList.Reply.Named or FileList.Reply.Maybe:
                bool? other=await NamesSomethingElse(q,cmd,token);
                if(other==true && !Regex.IsMatch(cmd,@"^\W*(?:open|play|show)\b",RegexOptions.IgnoreCase))other=null; // Only the name, as an answer.
                if(other==true)return null;
                if(kind==FileList.Reply.Named && other==false)return await OpenFile(q,file!,token,click);
                return OfferFiles(file==null?list:list.Only(file));
            default:return null;
        }
    }
    // An app, a site, a folder or a Windows page with these words. Null when that could not be checked in time.
    static async Task<bool?> NamesSomethingElse(string q,string cmd,CancellationToken token)
    {
        string ask=Regex.IsMatch(cmd,@"^\W*(?:open|play|show)\b",RegexOptions.IgnoreCase)?cmd:"open "+cmd;
        if(FileList.Command(ask) || Desktop.Destination(ask)!=null || Desktop.FolderName(ask)!=null || WindowsSettings.Parse(ask,false)!=null)return true;
        try{return await Task.Run(()=>Apps.AppRequest(ask),token).WaitAsync(TimeSpan.FromSeconds(3),token)!=null;}
        catch(TimeoutException){return null;}
    }
    async Task<string> OpenFile(string q,FoundFile file,CancellationToken token,bool click=false)
    {
        windowsPrivate=true;
        await AllowWindowsStep(q,$"Open “{file.Name}” from {file.Where}?","Open",token,click);
        await TaskCheckpoint(token);RequireReadyToDispatch();State(2,"Opening");
        return await Task.Run(()=>files.Open(file),token) ?? $"Opening “{file.Name}” from {file.Where}.";
    }
}
