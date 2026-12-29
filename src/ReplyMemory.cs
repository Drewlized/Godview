using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

internal sealed class ReplyMemory(string path)
{
    internal static readonly string[] Choices = {
        "Private note", "Brief answers", "Detailed answers", "Metric units", "US customary units",
        "Reply in English", "Reply in Spanish", "Reply in French", "Reply in German"
    };

    // Only fixed, application-owned values can reach the model.
    internal static string Compose(IEnumerable<MemoryItem> items)
    {
        var preferences = items.Where(x => x.LocalReply)
            .Select(x => Array.IndexOf(Choices, x.Text)).Where(i => i > 0)
            .Distinct().GroupBy(i => i < 3 ? 1 : i < 5 ? 2 : 3)
            .Where(group => group.Count() == 1).Select(group => Choices[group.Single()]);
        return string.Join(". ", preferences);
    }

    internal async Task<string> Read(bool cloud, bool planning, bool visual, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (cloud || planning || visual || !System.IO.File.Exists(path)) return "";
        try
        {
            return await Task.Run(() => Compose(new MemoryStore(path, true).List()), token)
                .WaitAsync(TimeSpan.FromMilliseconds(300), token).ConfigureAwait(false);
        }
        catch (Exception e) when (e is System.IO.IOException or System.IO.InvalidDataException
            or System.Text.Json.JsonException or System.Security.Cryptography.CryptographicException
            or UnauthorizedAccessException or TimeoutException)
        {
            System.Diagnostics.Trace.WriteLine("Local preferences unavailable: " + e.GetType().Name);
            return "";
        }
    }
}
