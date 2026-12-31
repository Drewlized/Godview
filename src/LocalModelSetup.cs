using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// Snapshot the selection before the first await. A complete setup covers every
// model that Brain.SelectSize can pick for the profile.
internal sealed class LocalModelSetup
{
    // The large model fills most of a 16 GB graphics card. Off until its memory use is proven safe.
    internal static bool LargeInBalanced=>false;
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
                "Balanced" when model=="4B"=>LargeInBalanced?[runtime,Vision("4B"),Vision("27B")]:[runtime,Vision("4B")],
                "Maximum" when model=="27B"=>[runtime,Vision("27B")],
                "Manual"=>[runtime,Vision(model)],
                _=>throw new ArgumentException("Select a supported local profile.")
            },
            _=>throw new ArgumentOutOfRangeException(nameof(scope))
        };
    }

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
            await install(step,p=>{
                string amount=p.Total>1?$" · {p.Completed/1048576d:N0} / {p.Total/1048576d:N0} MiB":"";
                status(prefix+p.Stage+" "+p.Item+amount);
            },token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
        }
    }
}
