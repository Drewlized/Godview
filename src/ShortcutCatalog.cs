using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// Reference data only. Even an entry without a warning is never permission to send keys.
internal sealed record ShortcutHint(string Name, string Action, string Keys, string Focus,
    string Confirmation, string Source)
{
    internal bool RequiresConfirmation => Confirmation != "none";
}

internal sealed class ShortcutCatalog
{
    const string Header = "kind\tid\tname\taction\tkeys\twords\tfocus\tconfirmation\tsource";
    readonly Dictionary<(string Kind, string Id, string Words), ShortcutHint> index = new();

    static string Normalize(string words) => Regex.Replace(words.Trim().ToLowerInvariant(), @"\s+", " ");

    internal ShortcutCatalog(TextReader reader)
    {
        if (reader.ReadLine() != Header) throw new InvalidDataException("Unknown shortcut format.");
        int line = 1;
        while (reader.ReadLine() is string row)
        {
            line++;
            string[] f = row.Split('\t');
            if (f.Length != 9 || f.Any(string.IsNullOrWhiteSpace) || f[0] is not ("app" or "site")
                || f[7] is not ("none" or "send" or "buy" or "delete" or "publish" or "close" or "end")
                || !Uri.TryCreate(f[8], UriKind.Absolute, out var uri) || uri.Scheme != "https")
                throw new InvalidDataException($"Invalid shortcut on line {line}.");

            var hint = new ShortcutHint(f[2], f[3], f[4], f[6], f[7], f[8]);
            foreach (string words in f[5].Split('|'))
                if (string.IsNullOrWhiteSpace(words) || !index.TryAdd((f[0], Normalize(f[1]), Normalize(words)), hint))
                    throw new InvalidDataException($"Missing or ambiguous shortcut phrase on line {line}.");
        }
    }

    // The caller must identify the foreground target independently. Never guess from a window title.
    // "any" means anywhere in that target. Other entries need the exact focus condition from the table.
    internal ShortcutHint? Find(string kind, string id, string words, string? focus = null)
    {
        if (!index.TryGetValue((Normalize(kind), Normalize(id), Normalize(words)), out var hint))
            return null;
        return hint.Focus == "any" || string.Equals(hint.Focus, focus, StringComparison.OrdinalIgnoreCase)
            ? hint : null;
    }
}
