using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;

record MemoryItem(Guid Id, string Text, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt,
    string Source, bool LocalReply = false, string Kind = "");
record MemoryFile(int Version, List<MemoryItem> Items);

sealed class MemoryStore
{
    readonly string path;
    readonly bool enabled;

    public MemoryStore(string path, bool enabled)
    {
        this.path = Path.GetFullPath(path);
        this.enabled = enabled;
    }

    FileStream Lease()
    {
        if (!enabled) throw new InvalidOperationException("Memory is disabled.");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        return new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    }

    List<MemoryItem> Load()
    {
        byte[] bytes;
        try
        {
            using var stream = File.OpenRead(path);
            if (stream.Length > 4 * 1024 * 1024) throw new InvalidDataException("Memory file exceeds the size limit.");
            bytes = new byte[stream.Length];
            stream.ReadExactly(bytes);
        }
        catch (FileNotFoundException) { return new(); }

        var plain = ProtectedData.Unprotect(bytes, null, DataProtectionScope.CurrentUser);
        try
        {
            var file = JsonSerializer.Deserialize<MemoryFile>(plain);
            if (file?.Version != 2 || file.Items == null || file.Items.Count > 500 ||
                file.Items.Any(x => x == null || x.Id == Guid.Empty || string.IsNullOrWhiteSpace(x.Text) ||
                    x.Text.Length > 500 || x.Source != "user-explicit") ||
                file.Items.Select(x => x.Id).Distinct().Count() != file.Items.Count)
                throw new InvalidDataException("Invalid memory.");
            return file.Items;
        }
        finally { CryptographicOperations.ZeroMemory(plain); }
    }

    void Save(List<MemoryItem> items)
    {
        var plain = JsonSerializer.SerializeToUtf8Bytes(new MemoryFile(2, items));
        byte[] bytes;
        try { bytes = ProtectedData.Protect(plain, null, DataProtectionScope.CurrentUser); }
        finally { CryptographicOperations.ZeroMemory(plain); }
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes);
                stream.Flush(true);
            }
            File.Move(temp, path, true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    static string Check(string text)
    {
        text = text?.Trim() ?? "";
        if (text.Length == 0 || text.Length > 500) throw new ArgumentException("Use 1 to 500 characters.");
        return text;
    }

    public IReadOnlyList<MemoryItem> List()
    {
        using var lease = Lease();
        return Load().AsReadOnly();
    }

    public MemoryItem Add(string text, bool localReply = false, string kind = "")
    {
        text = Check(text);
        using var lease = Lease();
        var items = Load();
        if (items.Count >= 500) throw new InvalidOperationException("Memory is full.");
        var now = DateTimeOffset.UtcNow;
        var item = new MemoryItem(Guid.NewGuid(), text, now, now, "user-explicit", localReply, kind);
        items.Add(item);
        Save(items);
        return item;
    }

    public bool Delete(Guid id, MemoryItem? expected = null)
    {
        using var lease = Lease();
        var items = Load();
        if (items.RemoveAll(x => x.Id == id && (expected == null || expected == x)) == 0) return false;
        Save(items);
        return true;
    }

    public bool Replace(Guid id, string text, bool localReply = false, MemoryItem? expected = null, string kind = "")
    {
        text = Check(text);
        using var lease = Lease();
        var items = Load();
        int i = items.FindIndex(x => x.Id == id);
        if (i < 0 || (expected != null && items[i] != expected)) return false;
        // The PC clock can move backwards between saving and editing an entry.
        var now = DateTimeOffset.UtcNow;
        items[i] = items[i] with { Text = text, LocalReply = localReply, Kind = kind, UpdatedAt = now < items[i].CreatedAt ? items[i].CreatedAt : now };
        Save(items);
        return true;
    }

    public void Clear(IEnumerable<MemoryItem>? expected = null)
    {
        using var lease = Lease();
        var items = Load();
        if (expected != null && !items.SequenceEqual(expected))
            throw new InvalidOperationException("The list changed. Reload entries before clearing it.");
        Save(new());
    }

    public IReadOnlyList<MemoryItem> Search(string text)
    {
        text = Check(text);
        using var lease = Lease();
        return Load().Where(x => x.Text.Contains(text, StringComparison.OrdinalIgnoreCase)).ToList().AsReadOnly();
    }
}
