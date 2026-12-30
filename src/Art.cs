using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// A private, one-job GPU worker. This uses local weights only, without the HTTP
// server, shell, downloads, external plug-ins or a prompt stored in PNG metadata.
internal static class Art
{
    const string Diffusion = "z_image_turbo-Q4_K.gguf";
    const string Encoder = "Qwen3-4B-Instruct-2507-Q4_K_M.gguf";
    const string Decoder = "ae.safetensors";
    static readonly string Root = Path.Combine(AppContext.BaseDirectory, "art");
    static readonly SemaphoreSlim Gate = new(1, 1);
    static readonly Dictionary<string, DateTime> Checked = new();
    // Publisher hashes for the models and per-file hashes from the verified ZIP.
    static readonly (string File, long Size, string Hash)[] Files =
    [
        (Diffusion, 3864250304, "14B375AB4F226BC5378F68F37E899EF3C2242B8541E61E2BC1AFF40976086FBD"),
        (Encoder, 2497281120, "3605803B982CB64AEAD44F6C1B2AE36E3ACDB41D8E46C8A94C6533BC4C67E597"),
        ("ae.safetensors", 335304388, "AFC8E28272CD15DB3919BACDB6918CE9C1ED22E96CB12C4D5ED0FBA823529E38"),
        ("ggml-base.dll", 777216, "9DA3EF43D43C062FD54EE0DF498A823883A72C41C6DC67835536430A95AEEBAC"),
        ("ggml-cpu-alderlake.dll", 1035264, "65E6112DEB476D4C635C9E68DC712B9179DED2C5EC420C49033C7880D702D5E1"),
        ("ggml-cpu-cannonlake.dll", 1085440, "3CC89D2E2A441CF89C4BB4A27F95D563002294BD163F0EBBE05C3A6B42608609"),
        ("ggml-cpu-cascadelake.dll", 1086464, "8A5909CCB94B81B12E0DE786C2CA9CB2371577F97FE1559F97F2E1F0335AC176"),
        ("ggml-cpu-haswell.dll", 1040896, "876B32E29B6A2C8DFC51D595EE2150BD0372BB7895CA0816A9EC019F02A07E03"),
        ("ggml-cpu-icelake.dll", 1086464, "F7030A472B94C9F7BD0D3E637DB27E9EB99D3B5E9D0CAE98D01185801E173B39"),
        ("ggml-cpu-sandybridge.dll", 1060352, "D9AD1BFB22329F38727D8366D2925C097D2D3B137D7990273A1CB7580ED9EFA3"),
        ("ggml-cpu-skylakex.dll", 1085440, "CD69273260AD209DB925EFBA8295E232CA67D177CA50A5A0D79270C0663E1743"),
        ("ggml-cpu-sse42.dll", 897024, "E9D340E4EB54FA8856E2B45CDDACB7D10F6801904E0D2EC519AA2568F62760B6"),
        ("ggml-cpu-x64.dll", 897536, "53F2E4B87461D42F5BD08ADFA0B02B9B813A727EB12045185DF071BEE50B24EA"),
        ("ggml-vulkan.dll", 7754240, "3EB35294DD829EE88E22EF06FC0A796B01BF7AEAE4AF41CC1A064349B51476EE"),
        ("ggml.dll", 58368, "6021F52511FCC4915CADDB6560B7CA0510844AC511D5B60E4DEA60E2C51682C6"),
        ("sd-cli.exe", 1988096, "37A17B0A35D04661DB855B5276B72CE7555D85AA5499D484471FD1C5B701F784"),
        ("stable-diffusion.dll", 41529344, "337E2A176F9DD5946C08DC5D0774287BEEF8ED79604B171779E26E8DFD0EFAEB"),
    ];

    public static bool Available => Files.All(f => File.Exists(Path.Combine(Root, f.File)));

    // A fast path for direct requests, deliberately excluding questions about
    // image generation, screenshots, actions in other apps and quoted examples.
    public static string? Prompt(string request)
    {
        const string prefix = @"^\s*(?:(?:okay|ok|hey|orbit|drew|so|well|um|now|please|actually|just|go ahead and|can you|could you|would you|will you|would you mind|i want you to|i need you to|i['’]d like you to|i was wondering if you could)[,\s]+){0,10}";
        const string medium = @"(?:image|picture|portrait|illustration|logo|photo(?:graph)?|poster|drawing|painting|artwork|sketch|wallpaper|render|digital art|art)";
        const string detail = @"(?:(?:a|an|the|some|another)\s+)?(?<style>(?:(?:beautiful|detailed|futuristic|digital|epic|cinematic|neon|realistic|photorealistic|watercolor|cool|widescreen|wide|square|vertical|anime|vector|pixel|3d|hd|4k|desktop|phone|landscape|ai|new|stunning|high[ -]resolution)\s+){0,5})";
        const string action = @"(?:(?:(?:make|create|generate|design|render|draw|paint|sketch|generate for)\s+(?:me\s+)?|i(?: want| need|['’]d like)\s+)" + detail + "(?<medium>" + medium + @")\s*(?:(?:of|with|featuring|depicting|showing|for|about|that shows)\s+|[:,-]\s*)|(?:draw|paint|sketch|illustrate)\s+(?:me\s+)?)";
        var m = Regex.Match(request, prefix+action+@"(?<subject>.+?)\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(150));
        if (!m.Success) return null;
        string subject = Regex.Replace(m.Groups["subject"].Value, @"(?i)[,\s]+(?:for me|please)[!.?]*$", "").Trim().TrimEnd('?');
        if (subject.Length < 2 || Regex.IsMatch(subject, @"(?i)^(?:(?:a|the|my)\s+)?(?:card|curtains|blinds|money|conclusion|attention|canvas|line in|window|picture of what)\b")) return null;
        string style = m.Groups["style"].Value.Trim(), kind = m.Groups["medium"].Value.ToLowerInvariant();
        if (kind is "image" or "picture" or "art" or "artwork" or "render") kind = "";
        string extra = (style + " " + kind).Trim();
        return extra.Length == 0 ? subject : subject + ", " + extra;
    }

    static void Verify(CancellationToken token)
    {
        if (!Available) throw new FileNotFoundException("The local image pack is incomplete.");
        if (Directory.EnumerateFiles(Root, "*.dll").Any(path => !Files.Any(x => string.Equals(x.File, Path.GetFileName(path), StringComparison.OrdinalIgnoreCase))))
            throw new InvalidDataException("The image pack contains an unexpected library.");
        byte[] chunk = new byte[2 * 1024 * 1024];
        foreach (var f in Files)
        {
            var info = new FileInfo(Path.Combine(Root, f.File));
            if (info.Length != f.Size || (info.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("An image pack file is invalid. Restore the original pack.");
            if (Checked.TryGetValue(info.Name, out var stamp) && stamp == info.LastWriteTimeUtc) continue;
            using var stream = info.OpenRead();
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            int read;
            while ((read = stream.Read(chunk)) != 0)
            {
                token.ThrowIfCancellationRequested();
                hash.AppendData(chunk.AsSpan(0, read));
            }
            if (Convert.ToHexString(hash.GetHashAndReset()) != f.Hash)
                throw new InvalidDataException("The image pack failed its SHA-256 check. Restore the original pack.");
            Checked[info.Name] = info.LastWriteTimeUtc;
        }
    }

    static string CardResting => GraphicsGuard.Notice + " Making images needs the card, so please try again after that.";

    public static async Task<string> Generate(string prompt, CancellationToken token, Func<Task>? makeRoom = null)
    {
        prompt = prompt.Trim();
        if (prompt.Length is < 2 or > 2500 || prompt.IndexOfAny(['\0','<','>']) >= 0)
            throw new ArgumentException("Describe the picture in plain text, up to 2,500 characters.");
        if (Regex.IsMatch(prompt, @"(?i)\b(?:porn\w*|nsfw|nud[ei]\w*|undressed|naked|topless|sexually explicit|sexualized|fetish\w*|genitals?)\b"))
            throw new ArgumentException("Please use a non-explicit picture description.");

        await Gate.WaitAsync(token).ConfigureAwait(false);
        string? scratch = null;
        try
        {
            await GraphicsGuard.Started.WaitAsync(token).ConfigureAwait(false);
            if (GraphicsGuard.Paused) throw new IOException(CardResting);
            if (CardWatch.Aside) throw new IOException("Another program needs the graphics card, and making images needs it too. Please try again when that program is closed.");
            await Task.Run(() => Verify(token), token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            var (w,h) = Regex.IsMatch(prompt, @"(?i)\b(?:phone wallpaper|vertical|portrait orientation|9[: ]16)\b") ? (720,1280) :
                        Regex.IsMatch(prompt, @"(?i)\b(?:widescreen|horizontal|panoram\w*|wallpaper|16[: ]9|landscape orientation)\b") ? (1280,720) :
                        (1024,1024);
            string name = $"Godview {DateTime.Now:yyyy-MM-dd HHmmss} {Guid.NewGuid().ToString("N")[..8]}.png";
            scratch = Directory.CreateTempSubdirectory("Godview-art-").FullName;
            string raw = Path.Combine(scratch, "frame.png");
            string promptPath = Path.Combine(scratch, "description.txt");
            await File.WriteAllTextAsync(promptPath, prompt, new UTF8Encoding(false), token).ConfigureAwait(false);
            var start = new ProcessStartInfo(Path.Combine(Root, "sd-cli.exe"))
            {
                UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Root,
                RedirectStandardOutput = true, RedirectStandardError = true
            };
            foreach (var arg in new[]{
                "--diffusion-model",Diffusion, "--llm",Encoder, "--vae",Decoder,
                "--backend","vulkan0", "--max-vram","6.0", "--auto-fit","on", "-t","6",
                "--attn-type","flash", "--cfg-scale","1", "--steps","8", "--seed","-1",
                "-W",w.ToString(), "-H",h.ToString(), "--disable-image-metadata",
                "--output",raw, "--prompt-file",promptPath })
                start.ArgumentList.Add(arg);
            start.Environment["GGML_VK_VISIBLE_DEVICES"] = "0";
            start.Environment.Remove("GGML_BACKEND_PATH");
            start.Environment["HF_HUB_OFFLINE"] = "1";
            start.Environment["HTTP_PROXY"] = start.Environment["HTTPS_PROXY"] = "http://127.0.0.1:1";
            using var turn = await GraphicsTurn.Take(token, others: TimeSpan.FromSeconds(45)).ConfigureAwait(false);
            // Nothing else can load from here on, so two models never share the card.
            if (makeRoom != null) await makeRoom().ConfigureAwait(false);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromMinutes(3));
            using var stop = GraphicsGuard.WhenPaused(timeout.Cancel);
            token.ThrowIfCancellationRequested();
            if (GraphicsGuard.Paused) throw new IOException(CardResting);
            using var gpu = Process.Start(start) ?? throw new IOException("Could not start the local image worker.");
            bool stuck = false;
            // Drain both streams to avoid blocking a long render, without retaining the prompt in a log.
            var stdout = gpu.StandardOutput.BaseStream.CopyToAsync(Stream.Null);
            var stderr = gpu.StandardError.BaseStream.CopyToAsync(Stream.Null);
            try
            {
                await gpu.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                if (!gpu.HasExited) try { gpu.Kill(true); } catch (InvalidOperationException) { }
                stuck = !await ModelRetirement.Within(gpu.WaitForExitAsync(), 5000).ConfigureAwait(false);
                if (stuck) GraphicsGuard.EngineLost();
                token.ThrowIfCancellationRequested();
                if (GraphicsGuard.Paused) throw new IOException(CardResting);
                throw new TimeoutException("The image took too long. Try again after closing other GPU apps.");
            }
            finally { if (!stuck) await Task.WhenAll(stdout,stderr).ConfigureAwait(false); }
            token.ThrowIfCancellationRequested();
            if (gpu.ExitCode != 0 || !File.Exists(raw)) throw new IOException("The image worker stopped. Free some GPU memory and try again.");
            using (var png = File.OpenRead(raw))
            {
                byte[] header = new byte[24];
                png.ReadExactly(header);
                if (BinaryPrimitives.ReadUInt64BigEndian(header) != 0x89504e470d0a1a0a ||
                    BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(16)) != w ||
                    BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(20)) != h)
                    throw new InvalidDataException("The local renderer did not create a valid image.");
            }
            string pictures = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures, Environment.SpecialFolderOption.DoNotVerify);
            if (string.IsNullOrWhiteSpace(pictures)) pictures = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Pictures");
            string folder = Directory.CreateDirectory(Path.Combine(pictures, Edition.Pictures)).FullName;
            string result = Path.Combine(folder, name);
            token.ThrowIfCancellationRequested();
            File.Move(raw, result);
            return result;
        }
        finally
        {
            Gate.Release();
            if (scratch is not null)
            {
                try
                {
                    File.Delete(Path.Combine(scratch, "description.txt"));
                    File.Delete(Path.Combine(scratch, "frame.png"));
                    Directory.Delete(scratch);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
