using DrewOrbit;
using Scope=DrewOrbit.LocalModelSetup.Scope;

internal static class SetupChecks
{
    internal static async Task Run(Action<bool,string> check)
    {
        // As shipped, Balanced never brings the large model along.
        Brain.LargeInBalanced=false;
        var light=new LocalModelSetup("Balanced","4B",Scope.Profile);var brought=new List<string>();
        await light.Run((step,progress,ct)=>{brought.Add(step.Suffix??"runtime");return Task.CompletedTask;},_=>{},default);
        check(string.Join("|",brought)=="runtime|-4B" && light.Bytes==31227265+2951255968,"Balanced sets up only the medium model");
        // The three step setup it can have, for the order of the steps and for stopping between them.
        Brain.LargeInBalanced=true;
        const long runtime=31227265,small=1552463168,medium=2951255968,vision=5780074528,deep=14074000992;
        foreach(var (profile,model,suffixes,bytes) in new[]{
            ("Gaming","2B","runtime|-2B",small),
            ("Balanced","4B","runtime|-4B|-27B",medium+deep),
            ("Maximum","27B","runtime|-27B",deep),
            ("Manual","4B","runtime|-4B",medium),
            ("Manual","8B","runtime|",vision),
            ("Manual","Qwen4","runtime|-Qwen4",ModelSafety.Q4Bytes),
            ("Manual","Qwen4 CPU","runtime|-Qwen4",ModelSafety.Q4Bytes)
        }){
            var plan=new LocalModelSetup(profile,model,Scope.Profile);
            var calls=new List<string>();
            var messages=new List<string>();
            await plan.Run((step,progress,ct)=>{
                calls.Add(step.Suffix??"runtime");
                progress(new("fixture",0,step.Bytes,"Verifying"));
                return Task.CompletedTask;
            },messages.Add,default);
            check(string.Join("|",calls)==suffixes && plan.Bytes==runtime+bytes &&
                messages.Count==2*calls.Count && messages[^1].Contains($"{calls.Count}/{calls.Count}"),
                profile+" "+model+" setup order, full bytes and progress");
        }
        check(new LocalModelSetup("Balanced","4B",Scope.Model).Bytes==medium &&
              new LocalModelSetup("Balanced","4B",Scope.Runtime).Bytes==runtime,
              "individual repairs stay scoped to the requested component");
        foreach(var (profile,model) in new[]{("Manual","unlisted"),("Balanced","8B"),("unknown","4B")}){
            bool rejected=false;
            try{_=new LocalModelSetup(profile,model,Scope.Profile);}catch(ArgumentException){rejected=true;}
            check(rejected,"reject unknown or inconsistent selection before setup "+profile+" "+model);
        }
        var balanced=new LocalModelSetup("Balanced","4B",Scope.Profile);
        foreach(int at in new[]{0,1,2,3}){
            using var cancel=new CancellationTokenSource();
            if(at==0)cancel.Cancel();
            int count=0;
            bool stopped=false;
            try{
                await balanced.Run((step,report,ct)=>{
                    if(++count==at)cancel.Cancel();
                    return Task.CompletedTask;
                },_=>{},cancel.Token);
            }catch(OperationCanceledException){stopped=true;}
            check(stopped && count==at,"cancel after step "+at+" cannot continue or publish success");
        }
        int attempted=0;
        bool failed=false;
        try{
            await balanced.Run((step,report,ct)=>{
                if(++attempted==2)throw new InvalidDataException("fixture");
                return Task.CompletedTask;
            },_=>{},default);
        }catch(InvalidDataException){failed=true;}
        check(failed && attempted==2,"first model verification failure stops before larger transfer");
    }
}
