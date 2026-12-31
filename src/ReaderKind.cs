using System;
using System.IO;

namespace DrewOrbit;

// Without the kind of model, the speech library loads the whole encoder once only to read its kind,
// and then a second time. That was half of the wait before Godview could hear. A wrong kind would
// end the program, so it is taken from the notes at the end of the model file itself.
internal static class ReaderKind
{
    internal static string Of(string encoder)
    {
        try{
            using var file=new FileStream(encoder,FileMode.Open,FileAccess.Read,FileShare.Read);
            var end=new byte[Math.Min(4096,file.Length)];
            file.Seek(-end.Length,SeekOrigin.End);file.ReadExactly(end);
            // The bytes between are the field and the length of the name. The r begins the next note.
            return end.AsSpan().IndexOf("model_type\x12\nzipformer2r"u8)>=0?"zipformer2":"";
        }catch(Exception e)when(e is IOException or UnauthorizedAccessException){return "";}
    }
}
