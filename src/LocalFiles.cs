using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace DrewOrbit;

internal static class LocalFiles
{
    internal static void Write(string path,Action<Stream> write)
    {
        string full=Path.GetFullPath(path);
        string directory=Path.GetDirectoryName(full)!;
        Directory.CreateDirectory(directory);
        string temporary=Path.Combine(directory,$".{Path.GetFileName(full)}.{Guid.NewGuid():N}.tmp");
        try
        {
            using(var stream=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None,4096,FileOptions.WriteThrough))
            {
                write(stream);
                stream.Flush(true);
            }
            Publish(temporary,full);
        }
        finally
        {
            try{File.Delete(temporary);}
            catch(Exception e)when(e is IOException or UnauthorizedAccessException){}
        }
    }

    // The caller flushes a same-directory temporary file and holds its write lock.
    // Never overwrite a concurrent first save or follow a link into another file.
    internal static void Publish(string temporary,string path)
    {
        if(!File.Exists(path)){File.Move(temporary,path);return;}
        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
            throw new IOException("Cannot replace a linked file.");
        File.Replace(temporary,path,path+".previous");
    }

    internal static bool Readable(string path,long? bytes=null)
    {
        try
        {
            using var file=File.OpenRead(path);
            return file.Length>0 && (bytes==null || file.Length==bytes) && file.ReadByte()>=0;
        }
        catch(Exception e)when(e is IOException or UnauthorizedAccessException){return false;}
    }

    // Never salvage permissions, capture devices, commands or online choices
    // from a malformed document. Only fully parsed display values are eligible.
    internal static T Appearance<T>(ReadOnlySpan<byte> data) where T:class
    {
        var values=new JsonObject();
        if(data.StartsWith(new byte[]{0xef,0xbb,0xbf}))data=data[3..];
        var reader=new Utf8JsonReader(data);
        try
        {
            if(!reader.Read() || reader.TokenType!=JsonTokenType.StartObject)return JsonSerializer.Deserialize<T>("{}")!;
            while(reader.Read() && reader.TokenType==JsonTokenType.PropertyName)
            {
                string key=reader.GetString()!;
                if(!reader.Read())break;
                if(key is "Colors" or "Skin" or "Design" or "MiniStyle")
                {
                    if(reader.TokenType==JsonTokenType.Number && reader.TryGetInt32(out int n))values[key]=n;
                }
                else if(key is "Dust" or "Slow" or "Glow" or "ListenGlow" or "AnimateGlow" or "FollowWindowsMotion")
                {
                    if(reader.TokenType is JsonTokenType.True or JsonTokenType.False)values[key]=reader.GetBoolean();
                }
                reader.Skip();
            }
        }
        catch(Exception e)when(e is JsonException or InvalidOperationException){/* A torn final value cannot invalidate earlier fields. */}
        return values.Deserialize<T>()!;
    }
}
