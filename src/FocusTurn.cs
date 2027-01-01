using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

public partial class Popup{
    bool PrivateInput(string? value)=>CredentialText.Contains(value) ||
        CredentialText.Contains(value,true) && Desktop.CredentialFieldFocused(previous);
    sealed record WindowChoice(string Words,string[] Options,Desktop.FocusIdentity[] Identities,nint Prior,long Asked);
    WindowChoice? windowChoice;

    async Task<string?> RequestedFocus(string words,nint prior,bool spoken,CancellationToken token,int traceId){
        var choice=windowChoice;
        windowChoice=null;
        Desktop.FocusIdentity? selected=null;
        Desktop.FocusIdentity[] identities=[];
        if(choice!=null && Now-choice.Asked<30000){
            string answer=Actions.CommandText(words).Trim(' ','.','?','!');
            int index=Array.FindIndex(choice.Options,o=>string.Equals(o,answer,StringComparison.OrdinalIgnoreCase));
            if(index>=0)selected=choice.Identities[index];
            if(selected!=null){words=choice.Words;prior=choice.Prior;}
        }
        Task<int> Choose(string[] labels){
            windowChoice=new(words,labels,identities,prior,Now);
            return Task.FromResult(-1);
        }
        return await Desktop.RouteFocus(words,prior,Choose,question=>ConfirmDirect(words,question,spoken,token),token,
            ids=>identities=ids,selected,(h,request)=>Operate(words,h,token,traceId,ownerAction:request,ownerSpoken:spoken));
    }
}
