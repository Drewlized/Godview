using System;
using System.Text.RegularExpressions;

using System.Threading;
using System.Threading.Tasks;
using Whisper.net;

namespace DrewOrbit;

internal static class AudioControlAgreement
{
    internal static async Task<string> Read(WhisperFactory factory,float[] audio,bool contrast,CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var builder=factory.CreateBuilder().WithLanguage("en").WithThreads(8)
            .WithNoContext().WithAudioContextSize(1500).WithTemperature(0).WithTemperatureInc(0)
            .WithProbabilities().WithSingleSegment().WithMaxTokensPerSegment(24);
        if(contrast)
            builder.WithPrompt("mute, unmute, and mute, newt, a newt, nude, the mute, do not mute, do not unmute.");
        await using var processor=builder.Build();
        string? result=null;
        await foreach(var s in processor.ProcessAsync(audio,ct))
        {
            if(result!=null || s.NoSpeechProbability>.75 && s.Probability<.5)return "";
            result=s.Text.Trim();
        }
        ct.ThrowIfCancellationRequested();
        return result??"";
    }

    // This pass can only veto, never supply a command or change its polarity.
    internal static bool Veto(string word,string free) =>
        string.IsNullOrWhiteSpace(free) ||
        Regex.IsMatch(free,@"[?""“”]|\b(?:and|newts?|not|never|no|don't|don’t|cannot|say|quote|stop|cancel)\b",
            RegexOptions.IgnoreCase|RegexOptions.CultureInvariant) ||
        IsCandidate(free) && Resolve(word,free).Length==0;

    internal static float[] Resample(float[] source,double speed)
    {
        if(source.Length<2)return Array.Empty<float>();
        var samples=new float[(int)((source.Length-1)/speed)];
        for(int i=0;i<samples.Length;i++)
        {
            double position=i*speed;
            int j=(int)position;
            samples[i]=source[j]+(source[j+1]-source[j])*(float)(position-j);
        }
        return samples;
    }

    // Route ambiguous punctuation to the veto too. A question must never
    // fall through as an ordinary, unverified primary transcript.
    internal static bool IsCandidate(string text) =>
        Regex.IsMatch(text.Trim(), @"\A(?:un)?mute[\s.,!?]*\z",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    internal static string Resolve(string primary, string verifier)
    {
        static string Key(string value) => value.Trim().TrimEnd('.', ',', '!');
        var key = Key(primary);
        if (!key.Equals("mute", StringComparison.OrdinalIgnoreCase) &&
            !key.Equals("unmute", StringComparison.OrdinalIgnoreCase)) return "";
        return key.Equals(Key(verifier), StringComparison.OrdinalIgnoreCase) ? primary : "";
    }
}
