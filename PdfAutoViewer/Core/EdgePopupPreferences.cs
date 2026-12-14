using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace PdfAutoViewer.Core;

/// <summary>Changes only the test origin's normal site permission, while Edge is stopped.</summary>
internal sealed class EdgePopupPreferences
{
    internal const string Pattern = "https://googlechrome.github.io:443,*";
    private readonly string _userData;
    private readonly string _stateFile;
    private readonly Func<bool> _edgeRunning;
    internal sealed record Outcome(bool Pending, string Detail, bool Error = false);
    private sealed record OwnedPermission(string File, string? Original, string Written);

    public EdgePopupPreferences() : this(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "Edge", "User Data"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PdfAutoViewer", "edge-popup-state.json"),
        IsEdgeRunning) { }

    internal EdgePopupPreferences(string userData, string stateFile, Func<bool> edgeRunning)
    {
        _userData = Path.GetFullPath(userData);
        _stateFile = stateFile;
        _edgeRunning = edgeRunning;
    }

    internal Outcome Configure(bool allow)
    {
        try
        {
            var owned = File.Exists(_stateFile)
                ? JsonSerializer.Deserialize<List<OwnedPermission>>(File.ReadAllText(_stateFile))
                    ?? throw new IOException("Invalid popup undo state.") : [];
            if (!allow && owned.Count == 0) return new(false, "Edge pop-up permission unchanged; no app-owned change.");
            if (_edgeRunning()) return Waiting();
            if (allow) return Allow(owned);
            foreach (var permission in owned.ToArray())
            {
                CheckProfilePath(permission.File);
                var bytes = File.ReadAllBytes(permission.File);
                var root = JsonNode.Parse(bytes) as JsonObject ?? throw new IOException("Invalid Edge preferences.");
                var exceptions = Exceptions(root, false);
                var current = exceptions?[Pattern];
                if (Same(current, permission.Written))
                {
                    if (permission.Original is null) exceptions!.Remove(Pattern);
                    else exceptions![Pattern] = JsonNode.Parse(permission.Original);
                    if (!Write(permission.File, bytes, root)) return Waiting();
                }
                // A later user change is preserved, never replaced by an older snapshot.
                owned.Remove(permission);
                SaveState(owned);
            }
            return new(false, "Edge test pop-up permission reverted; reapplies on app restart.");
        }
        catch (Exception ex) { return new(false, "Edge test pop-up permission error: " + ex.Message, true); }
    }

    private Outcome Allow(List<OwnedPermission> owned)
    {
        string profile = "Default";
        string localState = Path.Combine(_userData, "Local State");
        if (File.Exists(localState))
            profile = JsonNode.Parse(File.ReadAllText(localState))?["profile"]?["last_used"]?.GetValue<string>() ?? profile;
        if (profile != "Default" && (!profile.StartsWith("Profile ", StringComparison.Ordinal) ||
            !int.TryParse(profile[8..], out _))) throw new IOException("Unsupported Edge profile folder.");
        string file = Path.Combine(_userData, profile, "Preferences");
        CheckProfilePath(file);
        var bytes = File.ReadAllBytes(file);
        var root = JsonNode.Parse(bytes) as JsonObject ?? throw new IOException("Invalid Edge preferences.");
        var exceptions = Exceptions(root, false);
        var current = exceptions?[Pattern];
        var previous = owned.Find(x => string.Equals(x.File, file, StringComparison.OrdinalIgnoreCase));
        if (current?["setting"]?.GetValue<int>() == 1)
            return new(false, "Edge test pop-up permission allowed in profile " + profile + ".");
        if (previous is not null && !Same(current, previous.Written) && !Same(current, previous.Original))
            return new(false, "Edge test pop-up permission changed manually; preserved.", true);
        if (_edgeRunning()) return Waiting();
        string? original = previous?.Original ?? current?.ToJsonString();
        var entry = new JsonObject
        {
            ["setting"] = 1,
            ["last_modified"] = (DateTime.UtcNow.ToFileTimeUtc() / 10).ToString(System.Globalization.CultureInfo.InvariantCulture)
        };
        exceptions = Exceptions(root, true)!;
        exceptions[Pattern] = entry;
        if (previous is not null) owned.Remove(previous);
        owned.Add(new(file, original, entry.ToJsonString()));
        SaveState(owned); // Save the exact prior site permission before changing it.
        if (!Write(file, bytes, root)) return Waiting();
        return new(false, "Edge test pop-up permission allowed in profile " + profile + ".");
    }

    private bool Write(string file, byte[] original, JsonObject root)
    {
        if (_edgeRunning()) return false;
        string temp = file + ".pdf-flow-" + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, root.ToJsonString());
            if (_edgeRunning() || !SHA256.HashData(original).SequenceEqual(SHA256.HashData(File.ReadAllBytes(file)))) return false;
            File.Replace(temp, file, null); // Same directory, atomic replacement, retain destination permissions.
            return true;
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    private void CheckProfilePath(string file)
    {
        string full = Path.GetFullPath(file);
        if (!full.StartsWith(_userData + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
            Path.GetFileName(full) != "Preferences") throw new IOException("Invalid Edge preferences path.");
    }

    private void SaveState(List<OwnedPermission> owned)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_stateFile)!);
        string temp = _stateFile + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(owned));
        File.Move(temp, _stateFile, true);
    }

    private static bool Same(JsonNode? node, string? json) =>
        json is null ? node is null : JsonNode.DeepEquals(node, JsonNode.Parse(json));

    private static JsonObject? Exceptions(JsonObject root, bool create)
    {
        var node = root;
        foreach (string name in new[] { "profile", "content_settings", "exceptions", "popups" })
        {
            if (node[name] is null)
            {
                if (!create) return null;
                node[name] = new JsonObject();
            }
            node = node[name] as JsonObject ?? throw new IOException("Invalid Edge site permissions format.");
        }
        return node;
    }

    private static Outcome Waiting() => new(true, "Edge test pop-up permission waiting for Edge to close completely.");

    private static bool IsEdgeRunning()
    {
        using var current = Process.GetCurrentProcess();
        foreach (var process in Process.GetProcessesByName("msedge"))
        {
            using (process)
            {
                try { if (process.SessionId == current.SessionId && !process.HasExited) return true; }
                catch { return true; }
            }
        }
        return false;
    }
}
