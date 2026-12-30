using System;
using System.Linq;
using System.Threading.Tasks;

namespace DrewOrbit;

public partial class Popup
{
    (Place Where,int Page,long Until)? shownAbilities;
    bool onlySuggested;

    Place PlaceOf(IntPtr h)=>h==0?Place.Anywhere:AbilityQuestion.From(Desktop.ProcessOf(h),Desktop.Browser(h),Desktop.VideoWindow(h));

    /// <summary>Shows a few examples in the card under the bar. False means that the words ask something else.</summary>
    bool AbilitiesTurn(string q,IntPtr target)
    {
        var last=shownAbilities is {} seen && Now<seen.Until?shownAbilities:null;
        if(AbilityQuestion.Read(q,last!=null) is not {} question)return false;
        var here=PlaceOf(target);
        var where=question.Where??(question.More && last!=null?last.Value.Where:here);
        // Asking again, in any words, brings the next few.
        int page=last is {} before && before.Where==where?before.Page+1:0;
        shownAbilities=(where,page,Now+120000);
        string list=string.Join("\n",Abilities.Examples(where,Navigate.IsChecked==true,page).Select(s=>"“"+s+"”"))+"\nAsk “what else?” for more.";
        string title=where switch{Place.YouTube=>"On YouTube you can say",Place.Browser=>"In your browser you can say",Place.Files=>"In File Explorer you can say",
            Place.Text=>"Where you write you can say",_=>"You can say"};
        // Asked from the open menu, the answer still belongs in the small card.
        SetMini(true);
        Thread(q,list);
        FillCard(title,list,30000);
        SyncCard();
        Caption("Here are some things you can say.");
        return true;
    }

    string NoSafeStep(string? text,IntPtr target)
    {
        const string problem="I couldn’t choose a safe step. Try naming the exact control.";
        return text==null?problem:Suggest(text,target,problem)??problem;
    }

    /// <summary>The closest thing to a request that was not understood, or null. It only shows words: a yes does not run it.</summary>
    string? Suggest(string q,IntPtr target,string? problem)
    {
        if(check || fieldMode)return null;
        if(Abilities.Closest(q,PlaceOf(target),Navigate.IsChecked==true,problem!=null) is not {} near)return null;
        string answer=problem==null?Abilities.NotSure(near):Abilities.Instead(problem,near);
        Ask(new(null,0,null,false,Each:new(answer,_=>Task.FromResult(Abilities.SayIt(near)),OnlyWords:true)),45);
        // The model reads the last exchange. A suggestion there could turn the next words into that action.
        onlySuggested=true;
        return answer;
    }
}

public static partial class Desktop
{
    internal static string ProcessOf(IntPtr h){try{return ProcessName(Check(h));}catch(Exception){return "";}}
}
