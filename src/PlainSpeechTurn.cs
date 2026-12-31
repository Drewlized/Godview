using System;
using System.Linq;
namespace DrewOrbit;
public partial class Popup{
    partial void Answering(ref bool answering)=>answering=WindowsQuestionOpen || secondLook || heardOpen!=null;
    partial void KnownVideoPage(ref bool yes)=>yes=Desktop.VideoWindow(Desktop.Target(previous));
    // "Go to YouTube and play some jazz" is one request for a video, found in one step. The same sentence with more in it is not.
    partial void KnownParts(string words,bool one,ref bool yes)=>yes=SeveralThings.Maybe(words) && SeveralThings.Read(words,PartApp) is {} parts && !(one && parts is [{Kind:PartKind.Site},{Kind:PartKind.Video}]) ||
        JobStepsOn && Navigate.IsChecked==true && JobParts.Read(words,part=>SeveralThings.Know(part,PartApp),DateTime.Now)!=null;
    // The apps and websites that a sentence can name.
    static partial void KnownName(string said,ref string? name)=>
        name=Intent.Sites.Keys.FirstOrDefault(k=>k.Replace(" ","").Equals(said.Replace(" ",""),StringComparison.OrdinalIgnoreCase)) ?? Intent.CanonicalApp(said);
}
