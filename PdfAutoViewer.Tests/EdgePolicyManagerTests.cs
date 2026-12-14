using PdfAutoViewer.Core;
using Xunit;

namespace PdfAutoViewer.Tests;

public class EdgePolicyManagerTests
{
    private static EdgePolicyManager.PolicyValue DirectoryValue(string folder) =>
        new(EdgePolicyManager.PolicyPath, "DownloadDirectory", folder);

    [Fact]
    public void Startup_AppliesOnlyExpectedUserPolicies_AndDoesNotDuplicatePopupEntry()
    {
        var store = new FakeStore();
        var manager = new EdgePolicyManager(store);
        var settings = new AppSettings();
        Assert.False(manager.Apply(settings).HasErrors);
        Assert.False(manager.Apply(settings).HasErrors);
        Assert.Equal(3, store.User.Count);
        Assert.Equal(DirectoryValue(settings.EffectiveWatchFolder), store.User.Single(x => x.Name == "DownloadDirectory"));
        Assert.Equal(0, store.User.Single(x => x.Name == "PromptForDownloadLocation").Number);
        Assert.Equal(EdgePolicyManager.TestOrigin, store.User.Single(x => x.Path == EdgePolicyManager.PopupPath).Text);
        Assert.Equal(3, store.Writes);
    }

    [Fact]
    public void Undo_AfterManagerRestart_RemovesOnlyOwnedValues_AndPreservesOtherSites()
    {
        var store = new FakeStore();
        var other = new EdgePolicyManager.PolicyValue(EdgePolicyManager.PopupPath, "1", "https://other.example");
        store.User.Add(other);
        Assert.False(new EdgePolicyManager(store).Apply(new()).HasErrors);
        Assert.Equal(4, store.User.Count);
        var disabled = new AppSettings { LockEdgeDownloadsOnStartup = false, AllowEdgeTestPopupsOnStartup = false };
        Assert.False(new EdgePolicyManager(store).Apply(disabled).HasErrors);
        Assert.Equal(other, Assert.Single(store.User));
        Assert.Empty(store.Owned);
        new EdgePolicyManager(store).Apply(disabled);
        Assert.Equal(other, Assert.Single(store.User));
    }

    [Fact]
    public void ExistingMatchingPolicies_AreNotAdoptedOrDeletedByUndo()
    {
        var store = new FakeStore();
        store.User.Add(DirectoryValue(new AppSettings().EffectiveWatchFolder));
        store.User.Add(new(EdgePolicyManager.PolicyPath, "PromptForDownloadLocation", Number: 0));
        store.User.Add(new(EdgePolicyManager.PopupPath, "4", EdgePolicyManager.TestOrigin));
        var manager = new EdgePolicyManager(store);
        Assert.False(manager.Apply(new()).HasErrors);
        Assert.Empty(store.Owned);
        manager.Apply(new() { LockEdgeDownloadsOnStartup = false, AllowEdgeTestPopupsOnStartup = false });
        Assert.Equal(3, store.User.Count);
        Assert.Equal(0, store.Writes);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ConflictingPolicy_IsPreserved_AndReportedBeforeDownloadWrites(bool machine)
    {
        var store = new FakeStore();
        var conflict = DirectoryValue(@"C:\IT Downloads");
        (machine ? store.Machine : store.User).Add(conflict);
        var result = new EdgePolicyManager(store).Apply(new() { AllowEdgeTestPopupsOnStartup = false });
        Assert.NotNull(result.Downloads.Error);
        Assert.Equal(conflict, Assert.Single(machine ? store.Machine : store.User));
        Assert.Equal(0, store.Writes);
    }

    [Fact]
    public void ExternalChange_AfterApply_IsNotOverwrittenOrDeleted()
    {
        var store = new FakeStore();
        var manager = new EdgePolicyManager(store);
        manager.Apply(new());
        store.User.RemoveAll(x => x.Name == "DownloadDirectory");
        var external = DirectoryValue(@"C:\Updated by IT");
        store.User.Add(external);
        Assert.NotNull(manager.Apply(new()).Downloads.Error);
        manager.Apply(new() { LockEdgeDownloadsOnStartup = false, AllowEdgeTestPopupsOnStartup = false });
        Assert.Equal(external, Assert.Single(store.User));
    }

    [Fact]
    public void MachinePopupList_IsNotReplacedByUserException()
    {
        var store = new FakeStore();
        store.Machine.Add(new(EdgePolicyManager.PopupPath, "1", "https://company.example"));
        var result = new EdgePolicyManager(store).Apply(new() { LockEdgeDownloadsOnStartup = false });
        Assert.NotNull(result.Popups.Error);
        Assert.Empty(store.User);
    }

    [Fact]
    public void FailedRegistryWrite_IsReported_AndUndoCanCleanUpPartialChanges()
    {
        var store = new FakeStore { FailOnName = "PromptForDownloadLocation" };
        var manager = new EdgePolicyManager(store);
        Assert.NotNull(manager.Apply(new() { AllowEdgeTestPopupsOnStartup = false }).Downloads.Error);
        Assert.Single(store.User);
        store.FailOnName = null;
        Assert.False(manager.Apply(new() { LockEdgeDownloadsOnStartup = false, AllowEdgeTestPopupsOnStartup = false }).HasErrors);
        Assert.Empty(store.User);
        Assert.Empty(store.Owned);
    }

    [Fact]
    public void UnreadableOwnershipState_DoesNotModifyRegistry()
    {
        var store = new FakeStore { BrokenState = true };
        Assert.True(new EdgePolicyManager(store).Apply(new()).HasErrors);
        Assert.Empty(store.User);
    }

    [Fact]
    public void IndependentOptions_ArePersistedForNextStartup()
    {
        var settings = new AppSettings { LockEdgeDownloadsOnStartup = false, AllowEdgeTestPopupsOnStartup = true };
        var restored = System.Text.Json.JsonSerializer.Deserialize<AppSettings>(System.Text.Json.JsonSerializer.Serialize(settings))!;
        Assert.False(restored.LockEdgeDownloadsOnStartup);
        Assert.True(restored.AllowEdgeTestPopupsOnStartup);
    }

    [Fact]
    public void SilentStartupFailure_IsReportedOnlyThroughActivity()
    {
        var store = new FakeStore { FailOnName = "DownloadDirectory" };
        var activity = new ActivityLog();
        var result = new EdgePolicyManager(store).ApplyAndLog(new(), activity);
        Assert.True(result.HasErrors);
        Assert.Contains(activity.Snapshot(), x => x.Kind == ActivityKind.ConfigurationError);
        Assert.Contains(activity.Snapshot(), x => x.Kind == ActivityKind.Configuration);
    }

    [Fact]
    public void UndoButton_RemovesChangesForDemo_AndNextStartupReappliesThem()
    {
        var store = new FakeStore();
        var settings = new AppSettings();
        var activity = new ActivityLog();
        var manager = new EdgePolicyManager(store);
        manager.Apply(settings);
        manager.Undo(activity);
        Assert.True(settings.LockEdgeDownloadsOnStartup);
        Assert.True(settings.AllowEdgeTestPopupsOnStartup);
        Assert.Empty(store.User);
        Assert.Equal(2, activity.Snapshot().Count);
        Assert.False(new EdgePolicyManager(store).Apply(settings).HasErrors);
        Assert.Equal(3, store.User.Count);
    }

    [Fact]
    public void UndoReadFailure_PreservesPolicies_AndIsLogged()
    {
        var store = new FakeStore();
        var settings = new AppSettings();
        var activity = new ActivityLog();
        var manager = new EdgePolicyManager(store);
        manager.Apply(settings);
        store.BrokenState = true;
        manager.Undo(activity);
        Assert.True(settings.LockEdgeDownloadsOnStartup);
        Assert.True(settings.AllowEdgeTestPopupsOnStartup);
        Assert.Equal(3, store.User.Count);
        Assert.All(activity.Snapshot(), entry => Assert.Equal(ActivityKind.ConfigurationError, entry.Kind));
    }

    internal sealed class FakeStore : EdgePolicyManager.IPolicyStore
    {
        public List<EdgePolicyManager.PolicyValue> User { get; } = [];
        public List<EdgePolicyManager.PolicyValue> Machine { get; } = [];
        public List<EdgePolicyManager.PolicyValue> Owned { get; private set; } = [];
        public int Writes { get; private set; }
        public string? FailOnName { get; set; }
        public bool BrokenState { get; set; }
        public EdgePolicyManager.PolicyValue? ReadMachine(string path, string name) => Machine.Find(x => x.Path == path && x.Name == name);
        public EdgePolicyManager.PolicyValue? ReadUser(string path, string name) => User.Find(x => x.Path == path && x.Name == name);
        public List<EdgePolicyManager.PolicyValue> ReadMachineList(string path) => Machine.Where(x => x.Path == path).ToList();
        public List<EdgePolicyManager.PolicyValue> ReadUserList(string path) => User.Where(x => x.Path == path).ToList();
        public void WriteUser(EdgePolicyManager.PolicyValue value)
        {
            if (value.Name == FailOnName) throw new UnauthorizedAccessException("Registry access denied.");
            User.RemoveAll(x => x.Path == value.Path && x.Name == value.Name);
            User.Add(value); Writes++;
        }
        public void DeleteUser(string path, string name) => User.RemoveAll(x => x.Path == path && x.Name == name);
        public List<EdgePolicyManager.PolicyValue> LoadOwnedValues() => BrokenState ? throw new IOException("Invalid ownership file.") : Owned.ToList();
        public void SaveOwnedValues(List<EdgePolicyManager.PolicyValue> values) => Owned = values.ToList();
    }
}
