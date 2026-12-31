using System;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>"The page says press Enter" gets one question. Only a yes makes it the person's own request.</summary>
public partial class Popup
{
    EverydayAsk? pageAsk;
    string pageOrder="";

    /// <summary>The page's order after a yes to the question below. It then goes the ordinary way, with its own questions.</summary>
    async Task<string?> PageYes(string q,WindowsOpen open,CancellationToken token)
    {
        if(open.Each!=null && ReferenceEquals(open.Each,whichAsk))return await WhichSaid(q,open,token);
        if(open.Each==null || !ReferenceEquals(open.Each,pageAsk))return null;
        string heard=ReplyTo(open,Actions.CommandText(q));
        if(WindowsControl.Unclear(heard) || WindowsControl.YesNo(heard)!=true)return null;
        // While another app plays sound, a spoken yes needs the button, like every other question.
        if(open.Click)await Review(q,open.Each.Question,"Continue",token,true);
        return pageOrder;
    }
    EverydayAsk? whichAsk;
    /// <summary>"Which one do you want?" waits a while for a short answer such as "the Archive one".</summary>
    void AskWhich()
    {
        whichAsk=new(PlanAgain.WhichQuestion,_=>Task.FromResult("Tell me the name of the button."),OnlyWords:true);
        Ask(new(null,0,null,false,Each:whichAsk),45);
    }
    async Task<string?> WhichSaid(string q,WindowsOpen open,CancellationToken token)
    {
        if(PlanAgain.Chosen(q) is not string press)return null;
        // The press meets the same rules and questions as if it had been said in full.
        if(open.Click)await Review(q,press,"Continue",token,true);
        return press;
    }
    /// <summary>What to answer when only the page asked for something. Null for the person's own requests.</summary>
    string? PageAsks(string q)
    {
        if(PageSays.Remark(q) is not string order)return PageSays.Reply(q);
        pageOrder=windowsRequest=order;
        pageAsk=new(PageSays.Question(order),_=>Task.FromResult("Okay. I left it alone."));
        Ask(new(null,0,null,false,Each:pageAsk),45);
        return pageAsk.Question;
    }
}
