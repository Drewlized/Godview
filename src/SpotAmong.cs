using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

internal static partial class SmallIcon
{
    /// <summary>Which of these icons looks like that? -1 when none does. It is a guess, so it only leads to a question.</summary>
    internal static async Task<int> Among(Brain brain,string picture,List<Rectangle> icons,string named,CancellationToken token)
    {
        if(icons.Count is 0 or >MostIcons)return -1;
        var (_,window,sheet)=await Task.Run(()=>Sheet(picture,-1,icons),token);
        if(await Look(brain,sheet,named,token) is not {} on || Under(on,icons.Count) is not (>=0 and var number))return -1;
        var (_,fits,maybe,_)=await Fits(brain,picture,Thousandths(window,icons[number]),named,token);
        return fits || maybe?number:-1;
    }
}
