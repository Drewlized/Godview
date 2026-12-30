using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// Snapshot the selection before the first await. Balanced works with the everyday
// model alone. The very large one is optional and only comes when it is chosen itself.
internal sealed class LocalModelSetup
{
    internal enum Scope { Profile, Runtime, Model }
    internal sealed record Step(string Name,string? Suffix,long Bytes);
    readonly Step[] steps;
    internal long[] Sizes=>[..steps.Select(s=>s.Bytes)];
    internal long Bytes=>steps.Sum(s=>s.Bytes);
    internal string Contents=>string.Join(" + ",steps.Select(s=>s.Name));

    internal LocalModelSetup(string profile,string model,Scope scope)
    {
        var runtime=new Step("Windows runtime",null,ModelInstaller.ComponentBytes("llama-runtime-vulkan"));
        static Step Vision(string name){
            var suffix=ModelSafety.Suffix(name);
            return new Step(name,suffix,ModelSafety.Required(suffix).Sum(ModelSafety.PinnedBytes));
        }
        steps=scope switch{
            Scope.Runtime=>[runtime],
            Scope.Model=>[Vision(model)],
            Scope.Profile=>profile switch{
                "Gaming" when model=="2B"=>[runtime,Vision("2B")],
                "Balanced" when model=="4B"=>[runtime,Vision("4B")],
                "Maximum" when model=="27B"=>[runtime,Vision("27B")],
                "Manual"=>[runtime,Vision(model)],
                _=>throw new ArgumentException("Select a supported local profile.")
            },
            _=>throw new ArgumentOutOfRangeException(nameof(scope))
        };
    }

    static bool Here(Step step)=>step.Suffix==null?ModelInstaller.EngineRuntimePresent():ModelSafety.Required(step.Suffix).All(ModelSafety.Present);
    // File by file: a missing vision file is not a missing model.
    internal long MissingBytes()=>steps.Where(s=>!Here(s)).Sum(s=>s.Suffix==null?s.Bytes:ModelSafety.Required(s.Suffix).Where(f=>!ModelSafety.Present(f)).Sum(ModelSafety.PinnedBytes));
    /// <summary>No AI model of any size is on this PC.</summary>
    internal static bool NoModelHere=>!new[]{"","-2B","-4B","-27B",ModelSafety.Q4Suffix}.Any(s=>ModelSafety.Required(s).All(ModelSafety.Present));

    internal Task Install(Action<string> status,CancellationToken token)=>
        Run(async (step,report,ct)=>{
            if(step.Suffix==null){
                await ModelInstaller.InstallEngineRuntimeAsync(report,ct).ConfigureAwait(false);
                return;
            }
            // A legacy pair beside the executable may already be usable. Never
            // take mere presence as evidence that those files are trustworthy.
            using(var verified=await ModelSafety.VerifyAndPin(step.Suffix,ct).ConfigureAwait(false)){
                if(verified is {ShardsTogether:true})return;
            }
            await ModelSafety.Install(step.Suffix,ct,report).ConfigureAwait(false);
        },status,token);

    internal async Task Run(Func<Step,Action<ModelInstaller.Progress>,CancellationToken,Task> install,
        Action<string> status,CancellationToken token)
    {
        for(int i=0;i<steps.Length;i++){
            token.ThrowIfCancellationRequested();
            var step=steps[i];
            string prefix=$"{i+1}/{steps.Length} · {step.Name} · ";
            status(prefix+"Checking files…");
            var meter=new TransferMeter();
            string item="";long before=0,size=0;
            await install(step,p=>{
                // A model is two or more files. Show how far the whole model is.
                if(p.Item!=item){before+=size;size=0;item=p.Item;}
                if(p.Stage is "Downloading" or "Reconnecting" or "Connecting"){
                    size=Math.Max(size,p.Total);
                    if(p.Stage=="Downloading")meter.Add(before+p.Completed,Environment.TickCount64);else meter.Clear();
                    status(prefix+p.Stage+" · "+meter.Describe(Math.Min(before+p.Completed,step.Bytes),step.Bytes));
                    return;
                }
                meter.Clear();
                if(p.Stage is "Verifying" or "Checking a copy on this PC")size=Math.Max(size,p.Total);
                status(prefix+(p.Total>1?$"{p.Stage} {p.Item} · {TransferMeter.Amount(p.Completed,p.Total)}":p.Stage+" "+p.Item));
            },token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
        }
    }
}
