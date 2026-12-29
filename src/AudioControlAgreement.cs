using System;
using System.Text.RegularExpressions;

namespace DrewOrbit;

internal static class AudioControlAgreement
{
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
