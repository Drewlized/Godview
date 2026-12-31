using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DrewOrbit;

// Vocabulary only. Even a single candidate is neither target evidence nor permission.
internal sealed class IconNames
{
    internal sealed record Entry(string Category, IReadOnlyList<string> Labels,
        IReadOnlyList<string> Spoken, IReadOnlyList<string> Risks);

    private readonly ILookup<string, Entry> index;
    internal IReadOnlyList<Entry> Entries { get; }

    internal IconNames(TextReader data)
    {
        if (data.ReadLine() != "category\tlabels\tspoken\trisks")
            throw new InvalidDataException("Unexpected icon header.");
        var rows = new List<Entry>();
        while (data.ReadLine() is string line)
        {
            var fields = line.Split('\t');
            if (fields.Length != 4 || fields.Any(string.IsNullOrWhiteSpace))
                throw new InvalidDataException($"Invalid icon row {rows.Count + 2}.");
            var labels = fields[1].Split('|', StringSplitOptions.TrimEntries);
            var spoken = fields[2].Split('|', StringSplitOptions.TrimEntries);
            string[] risks = fields[3] == "-" ? [] : fields[3].Split(',');
            if (labels.Concat(spoken).Any(string.IsNullOrWhiteSpace) ||
                risks.Any(r => r is not ("send" or "buy" or "delete" or "publish" or "end" or "sensitive")))
                throw new InvalidDataException($"Invalid icon alias or risk on row {rows.Count + 2}.");
            rows.Add(new(fields[0], Array.AsReadOnly(labels), Array.AsReadOnly(spoken), Array.AsReadOnly(risks)));
        }
        Entries = rows.AsReadOnly();
        index = rows.SelectMany(row => row.Labels.Concat(row.Spoken).Select(Key).Distinct(StringComparer.OrdinalIgnoreCase)
                .Select(alias => (alias, row)))
            .ToLookup(pair => pair.alias, pair => pair.row, StringComparer.OrdinalIgnoreCase);
    }

    // Match complete names only. Preserve every collision, even within one application category.
    internal IEnumerable<Entry> Lookup(string name) => index[Key(name)];

    private static string Key(string value) =>
        string.Join(" ", value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
