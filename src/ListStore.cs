using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;

namespace DrewOrbit;

/// <summary>Keeps the lists on this PC, readable only for this Windows account. Nothing is sent.</summary>
internal sealed class ListStore(string path)
{
    readonly object gate=new();
    ListBook Load()
    {
        byte[] bytes;
        try{bytes=File.ReadAllBytes(path);}catch(Exception e) when(e is FileNotFoundException or DirectoryNotFoundException){return new();}
        var plain=ProtectedData.Unprotect(bytes,null,DataProtectionScope.CurrentUser);
        var book=JsonSerializer.Deserialize<ListBook>(plain) ?? throw new InvalidDataException("Invalid lists.");
        if(book.Lists==null || book.Lists.Any(l=>l.Value==null || l.Value.Any(string.IsNullOrWhiteSpace)))throw new InvalidDataException("Invalid lists.");
        book.Lists=new(book.Lists,StringComparer.OrdinalIgnoreCase);return book;
    }
    void Save(ListBook book)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            byte[] sealedBook=ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(book),null,DataProtectionScope.CurrentUser);
            // On the disk before it takes the place of the old one, or a power cut could leave an empty file.
            using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){file.Write(sealedBook);file.Flush(true);}
            File.Move(temp,path,true);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    internal bool Ours(ListAsk ask){if(ask.Mine)return true;lock(gate)return Load().Ours(ask);}
    internal string? Question(ListAsk ask){lock(gate)return Load().Question(ask);}
    internal string Do(ListAsk ask)
    {
        lock(gate){
            // A file that can't be read is never written over.
            var book=Load();var (reply,changed)=book.Do(ask);
            if(changed)Save(book);
            return reply;
        }
    }
}
