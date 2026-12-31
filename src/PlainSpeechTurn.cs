using System;
using System.Linq;
namespace DrewOrbit;
public partial class Popup{
    partial void Answering(ref bool answering)=>answering=WindowsQuestionOpen || secondLook || heardOpen!=null;
    partial void KnownVideoPage(ref bool yes)=>yes=Desktop.VideoWindow(Desktop.Target(previous));
    partial void KnownParts(string words,ref bool yes)=>yes=SeveralThings.Maybe(words) && SeveralThings.Read(words,PartApp)!=null;
    // The apps and websites that a sentence can name.
    static partial void KnownName(string said,ref string? name)=>
        name=Intent.Sites.Keys.FirstOrDefault(k=>k.Replace(" ","").Equals(said.Replace(" ",""),StringComparison.OrdinalIgnoreCase)) ?? Intent.CanonicalApp(said);
}
