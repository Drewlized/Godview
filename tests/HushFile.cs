using System.Security.Cryptography;
// Hush for the tests: the file named in HUSH, or fetched once from its own page as speech-models.txt says. It is never in git.
static class HushFile
{
    internal static string Get()
    {
        if(Environment.GetEnvironmentVariable("HUSH") is {Length:>0} given)return given;
        string folder=AppContext.BaseDirectory;
        while(!File.Exists(Path.Combine(folder,"src","speech-models.txt")))folder=Path.GetDirectoryName(folder)??throw new FileNotFoundException("speech-models.txt");
        var line=File.ReadLines(Path.Combine(folder,"src","speech-models.txt")).Select(l=>l.Split(' ')).Single(l=>l.Length==5 && l[2]=="hush");
        string file=Path.Combine(Path.GetTempPath(),line[3]);
        if(File.Exists(file) && Hash(File.ReadAllBytes(file))==line[0])return file;
        using var web=new HttpClient();var got=web.GetByteArrayAsync(line[4]).GetAwaiter().GetResult();
        if(Hash(got)!=line[0])throw new InvalidDataException("Hush: wrong checksum");
        File.WriteAllBytes(file,got);return file;
    }
    static string Hash(byte[] data)=>Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();
}
