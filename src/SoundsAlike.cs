using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>Suggest a correction from one current set of possible names. Never executes a command.</summary>
internal static class SoundsAlike
{
    // A similarity on [0,1], not a calibrated probability. A label alone cannot
    // establish the effect of an action, even when it looks harmless.
    internal sealed record Suggestion(string Name, double Confidence)
    {
        internal bool RequiresConfirmation => true;
    }

    static readonly Regex Request = new(
        @"^(?:please )?(?:open|launch|switch to|minimi[sz]e|maximi[sz]e|restore|close|quit|exit|click|press|tap|select|choose) (?:the )?(?<target>[a-z ]+?)(?: please)?[.!]?$",
        RegexOptions.CultureInvariant);
    static readonly Regex Reserved = new(
        @"\b(?:stop|halt|abort|cancel|wait|enough|no|not|never|dont|yes|confirm|except|without|instead|unless|if|or|and|then|but|type|write|dictate|search|find|say|literal|literally|quote|spell|text|message|this|that|these|those|it|them|all|everything|anything|other|here|there|my|your|one|two|three|four|five|six|seven|eight|nine|ten|first|second|third|last)\b");
    static readonly Regex Plain = new(
        @"^(?:tabs?|windows?|pages?|files?|folders?|links?|videos?|pictures?|photos?|images?|settings?|music|screen|menu|door|browser|desktop|email|mail|inbox|apps?|programs?|games?|notes?|documents?|downloads?|left|right|top|bottom|home|back|next|previous|up|down)$");

    // For complete utterances. Unframed speech might be dictation or a discussion.
    internal static Suggestion? Find(string heard, IEnumerable<string> names)
    {
        if (string.IsNullOrWhiteSpace(heard) || heard.Length > 120 ||
            StopRequest.Is(heard) || StopRequest.Enough(heard)) return null;
        var request = Request.Match(Words(heard));
        return request.Success ? FindTarget(request.Groups["target"].Value, names) : null;
    }

    // Only for a target already isolated by an intent parser, or a command
    // from a confirmed command-only context. Keep duplicate targets in names.
    internal static Suggestion? FindTarget(string target, IEnumerable<string> names)
    {
        if (string.IsNullOrWhiteSpace(target) || target.Length > 48) return null;
        string said = Words(target);
        if (!Eligible(said) || Plain.IsMatch(said) || StopRequest.Is(said) || StopRequest.Enough(said))
            return null;

        string key = said.Replace(" ", "");
        string sound = Pronunciation(said);
        string joined = said == key ? sound : Pronunciation(key);
        Suggestion? best = null;
        double second = 0;
        foreach (string name in names)
        {
            if (string.IsNullOrWhiteSpace(name) || name.Length > 48) continue;
            string candidate = Words(name);
            if (candidate.Replace(" ", "") == key) return null; // Already an exact target.
            if (!Eligible(candidate)) continue;
            double score = Score(key, sound, joined, candidate);
            if (score > (best?.Confidence ?? 0))
            {
                second = best?.Confidence ?? 0;
                best = new(name, score);
            }
            else second = Math.Max(second, score);
        }
        return best != null && best.Confidence >= .90 && best.Confidence - second >= .08 ? best : null;
    }

    static string Words(string value) => Regex.Replace(value.Trim().ToLowerInvariant(), " +", " ");

    // Don't erase operators, digits or punctuation that distinguish real controls.
    static bool Eligible(string value) =>
        Regex.IsMatch(value, @"\A[a-z]+(?: [a-z]+){0,3}\z") &&
        value.Replace(" ", "").Length >= 3 && !Reserved.IsMatch(value);

    static double Score(string key, string sound, string joined, string candidate)
    {
        string other = Pronunciation(candidate);
        string letters = candidate.Replace(" ", "");
        if (sound.Length >= 2 && (sound == other || joined == other ||
            (letters != candidate && joined == Pronunciation(letters)))) return .97;
        // CloseName folds almost all vowels together. For short labels that
        // would make "cut" and "cat" interchangeable.
        if (Math.Min(key.Length, letters.Length) < 5) return 0;
        return CloseName.Alike(key, letters);
    }

    // Keep vowel groups distinct for short homophones. Apply word-boundary
    // rules before joining pieces split by the speech recognizer.
    static string Pronunciation(string value)
    {
        string s = Regex.Replace(value, @"\b(?:k(?=n)|w(?=r)|g(?=n))", "");
        s = Regex.Replace(s, @"mb\b", "m");
        s = Regex.Replace(s, @"c(?=[eiy])", "s").Replace("ck", "k").Replace("tch", "č").Replace("ch", "č")
            .Replace("c", "k").Replace("ph", "f").Replace("eigh", "ai").Replace("igh", "I")
            .Replace("aw", "au").Replace("ay", "ai").Replace("ey", "ai")
            .Replace("ea", "ee").Replace("oa", "O").Replace("z", "s");
        s = Regex.Replace(s, @"([bcdfghjklmnpqrstvwxyz]{2}|oo[kp]|is)e\b", "$1");
        s = Regex.Replace(s, @"all\b", "aul");
        s = Regex.Replace(s, @"(au|ee|ai|O|I)([a-z])e\b", "$1$2");
        s = Regex.Replace(s, @"(?<=[a-z])[aeiou]([bcdfghjklmnpqrstvwxyz])e\b",
            m => (m.Value[0] switch { 'a' => "ai", 'e' => "ee", _ => m.Value[..1].ToUpperInvariant() }) + m.Groups[1].Value);
        return Regex.Replace(s.Replace(" ", ""), @"([bcdfghjklmnpqrstvwxyz])\1+", "$1");
    }
}
