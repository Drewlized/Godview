using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>
/// Looks into the files of a job, one after the other, and goes on with what it found. Only the AI on this PC sees them,
/// also when another one is chosen for answers. Nothing is changed here.
/// </summary>
public partial class Popup
{
    // The tests have their own.
    internal static Func<string,CancellationToken,Task<InsideText>> InsideLook=InsideFile.Read,InsideWhole=InsideFile.Whole;
    async Task<DirectStep> LookInside(DirectStep step,CancellationToken token)
    {
        var files=step.Inside!;var found=new InsideFound[files.Length];
        Task<string> Ask(string rules,string question,string? picture,string grammar,int tokens,CancellationToken stop)=>brain.Short(question,picture,grammar,tokens,stop,rules);
        for(int i=0;i<files.Length;i++){
            await TaskCheckpoint(token);
            State(2,files.Length==1?"Reading":$"Reading {i+1} of {files.Length}");
            string path=files[i];
            // Before it is read. A name made from an older text must not go to a file that changed since.
            var stamp=ExplorerJobs.Stamp(path);
            using var limit=CancellationTokenSource.CreateLinkedTokenSource(token);
            try{
                InsideText text;
                if(InsideDocument.Readable(path)){
                    limit.CancelAfter(TimeSpan.FromSeconds(step.Papers==""?25:60));
                    // A reader of Windows can hang on a damaged file. It must not hold up the others.
                    try{text=await Task.Run(()=>(step.Papers==""?InsideLook:InsideWhole)(path,limit.Token),limit.Token).WaitAsync(limit.Token);}
                    catch(OperationCanceledException) when(!token.IsCancellationRequested){text=new("",Why:"it took too long to read");}
                    // One damaged file must not end the job for the others.
                    catch(Exception e) when(e is System.Text.RegularExpressions.RegexMatchTimeoutException or ArithmeticException or FormatException){text=new("",Why:"it is damaged");}
                }
                else text=new("",Why:$"I can’t look into {(Path.GetExtension(path) is {Length:>1} ending?ending.ToLowerInvariant():"such")} files");
                if(step.Papers!=""){found[i]=new(path,""){Stamp=stamp,Paper=await InsidePaper.Read(text,Ask,step.Papers=="which",token)};continue;}
                var (name,why)=step.Folders?await InsideKinds.Folder(text,Ask,token):await InsideNaming.Name(text,Ask,token);
                found[i]=new(path,name,why){Stamp=stamp};
            }
            // Without the AI there is no name for the others either.
            catch(Exception e) when(e is IOException or HttpRequestException or InvalidOperationException && !token.IsCancellationRequested){
                return DirectStep.Say("The AI on this PC didn’t answer, so I changed nothing. I don’t send files to an AI on the internet.");
            }
        }
        await TaskCheckpoint(token);
        return await Safely(()=>step.Then!(found),token);
    }
}
