using Microsoft.Win32;
using System.Text.Json;

namespace PdfAutoViewer.Core;

/// <summary>Applies current-user Edge policies; leaves other policy owners' values intact.</summary>
internal sealed class EdgePolicyManager
{
    internal const string PolicyPath = @"Software\Policies\Microsoft\Edge";
    internal const string PopupPath = PolicyPath + @"\PopupsAllowedForUrls";
    internal const string TestOrigin = "https://googlechrome.github.io";
    internal const string TestPage = TestOrigin + "/samples/pwa-testing/pwa-popup-test/";
    private readonly IPolicyStore _store;

    public EdgePolicyManager() : this(new WindowsPolicyStore()) { }
    internal EdgePolicyManager(IPolicyStore store) => _store = store;

    internal sealed record PolicyValue(string Path, string Name, string? Text = null, int? Number = null);
    internal sealed record FeatureResult(bool Enabled, string? Error = null);
    internal sealed record Result(FeatureResult Downloads, FeatureResult Popups)
    {
        public bool HasErrors => Downloads.Error is not null || Popups.Error is not null;
        public string Details => string.Join(Environment.NewLine,
            new[] { Downloads.Error, Popups.Error }.Where(x => x is not null));
    }

    internal Result Apply(AppSettings settings)
    {
        List<PolicyValue> owned;
        try { owned = _store.LoadOwnedValues(); }
        catch (Exception ex)
        {
            // An unreadable ownership file must not cause existing policies to be adopted or removed.
            return new(new(false, ex.Message), new(false, ex.Message));
        }
        FeatureResult Run(bool enabled, bool downloads)
        {
            try
            {
                if (!enabled) RemoveOwned(owned, downloads);
                else if (downloads) ConfigureDownloads(settings.EffectiveWatchFolder, owned);
                else ConfigurePopups(owned);
                return new(enabled);
            }
            catch (Exception ex) { return new(false, ex.Message); }
        }
        return new(Run(settings.LockEdgeDownloadsOnStartup, true),
                   Run(settings.AllowEdgeTestPopupsOnStartup, false));
    }

    internal Result ApplyAndLog(AppSettings settings, ActivityLog activity)
    {
        var result = Apply(settings);
        void Log(FeatureResult feature, string name) => activity.Add("Microsoft Edge",
            feature.Error is null ? ActivityKind.Configuration : ActivityKind.ConfigurationError,
            feature.Error is not null ? name + " error: " + feature.Error
                : name + (feature.Enabled ? " configured" : " disabled"));
        Log(result.Downloads, "Edge downloads");
        Log(result.Popups, "Edge test pop-ups");
        return result;
    }

    internal void Undo(ActivityLog activity) => ApplyAndLog(new AppSettings
    {
        LockEdgeDownloadsOnStartup = false,
        AllowEdgeTestPopupsOnStartup = false
    }, activity);

    private void ConfigureDownloads(string folder, List<PolicyValue> owned)
    {
        if (!Directory.Exists(folder)) throw new IOException("Downloads folder does not exist: " + folder);
        var desired = new[] { new PolicyValue(PolicyPath, "DownloadDirectory", folder),
                              new PolicyValue(PolicyPath, "PromptForDownloadLocation", Number: 0) };
        // Check both values before writing either, so a known conflict produces no partial update.
        foreach (var value in desired) CheckWritable(value, owned);
        foreach (var value in desired)
        {
            if (_store.ReadMachine(value.Path, value.Name) is not null) continue;
            WriteOwned(value, owned);
        }
    }

    private void CheckWritable(PolicyValue desired, List<PolicyValue> owned)
    {
        var machine = _store.ReadMachine(desired.Path, desired.Name);
        if (machine is not null)
        {
            if (machine != desired) throw new InvalidOperationException("A machine policy controls " + desired.Name + ". Contact IT.");
            return;
        }
        var current = _store.ReadUser(desired.Path, desired.Name);
        var previous = owned.Find(x => x.Path == desired.Path && x.Name == desired.Name);
        if (current is not null && current != desired && current != previous)
            throw new InvalidOperationException("An existing user policy controls " + desired.Name + ". Contact IT.");
    }

    private void WriteOwned(PolicyValue desired, List<PolicyValue> owned)
    {
        var current = _store.ReadUser(desired.Path, desired.Name);
        if (current == desired) return; // A pre-existing matching policy remains owned by its original owner.
        var previous = owned.Find(x => x.Path == desired.Path && x.Name == desired.Name);
        if (current is not null && current != previous)
            throw new InvalidOperationException("The policy changed outside the application: " + desired.Name);
        if (previous is not null) owned.Remove(previous);
        owned.Add(desired);
        _store.SaveOwnedValues(owned); // Persist ownership before writing; a failed write can safely be retried.
        _store.WriteUser(desired);
        if (_store.ReadUser(desired.Path, desired.Name) != desired)
            throw new IOException("The policy could not be verified: " + desired.Name);
    }

    private void ConfigurePopups(List<PolicyValue> owned)
    {
        var machine = _store.ReadMachineList(PopupPath);
        if (machine.Count != 0)
        {
            if (!machine.Any(x => x.Text == TestOrigin))
                throw new InvalidOperationException("A machine policy controls allowed pop-up sites. Contact IT.");
            return;
        }
        var current = _store.ReadUserList(PopupPath);
        if (current.Any(x => x.Text == TestOrigin)) return;
        int index = 1;
        while (current.Any(x => x.Name == index.ToString())) index++;
        WriteOwned(new(PopupPath, index.ToString(), TestOrigin), owned);
    }

    private void RemoveOwned(List<PolicyValue> owned, bool downloads)
    {
        var values = owned.Where(x => downloads
            ? x.Path == PolicyPath && x.Name is "DownloadDirectory" or "PromptForDownloadLocation"
            : x.Path == PopupPath && x.Text == TestOrigin).ToArray();
        foreach (var value in values)
        {
            // Never remove a policy that someone else changed after we applied it.
            if (_store.ReadUser(value.Path, value.Name) == value) _store.DeleteUser(value.Path, value.Name);
            owned.Remove(value);
            _store.SaveOwnedValues(owned);
        }
    }

    internal interface IPolicyStore
    {
        PolicyValue? ReadMachine(string path, string name);
        PolicyValue? ReadUser(string path, string name);
        List<PolicyValue> ReadMachineList(string path);
        List<PolicyValue> ReadUserList(string path);
        void WriteUser(PolicyValue value);
        void DeleteUser(string path, string name);
        List<PolicyValue> LoadOwnedValues();
        void SaveOwnedValues(List<PolicyValue> values);
    }

    private sealed class WindowsPolicyStore : IPolicyStore
    {
        private static readonly string StateFile = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PdfAutoViewer", "edge-policy-state.json");
        private static RegistryView NativeView => Environment.Is64BitOperatingSystem
            ? RegistryView.Registry64 : RegistryView.Registry32;
        private static PolicyValue? Read(RegistryKey root, string path, string name)
        {
            using var key = root.OpenSubKey(path);
            var data = key?.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            return data switch
            {
                string text when key!.GetValueKind(name) == RegistryValueKind.String => new(path, name, text),
                int number when key!.GetValueKind(name) == RegistryValueKind.DWord => new(path, name, Number: number),
                null => null,
                _ => throw new InvalidOperationException("Unsupported existing policy value: " + name)
            };
        }
        public PolicyValue? ReadMachine(string path, string name)
        {
            using var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, NativeView);
            return Read(root, path, name);
        }
        public PolicyValue? ReadUser(string path, string name)
        {
            using var root = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, NativeView);
            return Read(root, path, name);
        }
        private static List<PolicyValue> ReadList(RegistryKey root, string path)
        {
            using var key = root.OpenSubKey(path);
            return key?.GetValueNames().Select(name => Read(root, path, name)!).ToList() ?? [];
        }
        public List<PolicyValue> ReadMachineList(string path)
        {
            using var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, NativeView);
            return ReadList(root, path);
        }
        public List<PolicyValue> ReadUserList(string path)
        {
            using var root = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, NativeView);
            return ReadList(root, path);
        }
        public void WriteUser(PolicyValue value)
        {
            using var root = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, NativeView);
            using var key = root.CreateSubKey(value.Path);
            key.SetValue(value.Name, value.Number is int n ? (object)n : value.Text!,
                value.Number is not null ? RegistryValueKind.DWord : RegistryValueKind.String);
        }
        public void DeleteUser(string path, string name)
        {
            using var root = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, NativeView);
            using var key = root.OpenSubKey(path, writable: true);
            key?.DeleteValue(name, throwOnMissingValue: false);
        }
        public List<PolicyValue> LoadOwnedValues() => File.Exists(StateFile)
            ? JsonSerializer.Deserialize<List<PolicyValue>>(File.ReadAllText(StateFile))
                ?? throw new IOException("The Edge configuration state is invalid.") : [];
        public void SaveOwnedValues(List<PolicyValue> values)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(StateFile)!);
            string temporary = StateFile + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(values));
            File.Move(temporary, StateFile, overwrite: true);
        }
    }
}
