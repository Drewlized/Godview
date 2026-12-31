using System;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

public partial class Popup{
    // Only the engine on this PC, only when it is loaded already, and only on the graphics card: there it takes a twentieth
    // of a second. Everything else keeps today's way, which needs no such answer.
    partial void NameAsker(ref Func<string,string,string,CancellationToken,Task<string>>? ask){
        if(brain.Online==null && brain.Model!="2B" && brain.Ready && !brain.Backend.StartsWith("CPU",StringComparison.Ordinal))ask=brain.FastKind;
    }
}
