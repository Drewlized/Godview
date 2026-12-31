using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// Stands in for the person's folders, the search index and every opened file.
internal sealed class SpokenFiles(params string[] names):IFiles
{
    public Task<(FoundFile[] Files,bool Partial)> Find(FileRequest request,CancellationToken token)=>
        Task.FromResult((names.Select((n,i)=>new FoundFile(@"C:\Users\test\Downloads\"+n,DateTime.Today.AddHours(-2-i),DateTime.Today.AddHours(-2-i),Downloaded:true)).ToArray(),false));
    public string? Open(FoundFile file){SpokenProbe.Act("open:"+file.FileName);return null;}
}
