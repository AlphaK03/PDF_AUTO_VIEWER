using System.Text.Json.Nodes;
using PdfAutoViewer.Core;
using Xunit;

namespace PdfAutoViewer.Tests;

public sealed class EdgePopupPreferencesTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "PdfFlowPopupTests-" + Guid.NewGuid());
    private readonly string _file;
    private readonly string _state;
    private bool _running;

    public EdgePopupPreferencesTests()
    {
        Directory.CreateDirectory(Path.Combine(_root, "Default"));
        _file = Path.Combine(_root, "Default", "Preferences");
        _state = Path.Combine(_root, "state.json");
        File.WriteAllText(_file, """{"profile":{"content_settings":{"exceptions":{"popups":{"https://other.example:443,*":{"setting":1}}}}},"unrelated":{"keep":"unchanged"}}""");
    }

    private EdgePopupPreferences Create() => new(_root, _state, () => _running);
    private JsonObject Read() => JsonNode.Parse(File.ReadAllText(_file))!.AsObject();
    private static JsonObject Popups(JsonObject root) => root["profile"]!["content_settings"]!["exceptions"]!["popups"]!.AsObject();

    [Fact]
    public void AddsOnlyTestOrigin_PreservingOtherSitesAndSettings()
    {
        var original = Read();
        var result = Create().Configure(true);
        Assert.False(result.Pending);
        Assert.False(result.Error);
        var actual = Read();
        Assert.Equal(1, Popups(actual)[EdgePopupPreferences.Pattern]!["setting"]!.GetValue<int>());
        Popups(actual).Remove(EdgePopupPreferences.Pattern);
        Assert.True(JsonNode.DeepEquals(original, actual));
    }

    [Fact]
    public void RunningEdge_IsNotModified_ThenPermissionIsSavedWhenItCloses()
    {
        var before = File.ReadAllBytes(_file);
        _running = true;
        var manager = Create();
        Assert.True(manager.Configure(true).Pending);
        Assert.Equal(before, File.ReadAllBytes(_file));
        Assert.False(File.Exists(_state));
        _running = false;
        Assert.False(manager.Configure(true).Error);
        Assert.NotNull(Popups(Read())[EdgePopupPreferences.Pattern]);
    }

    [Fact]
    public void UndoRestoresPreviousBlockedPermission_AndNextStartAllowsItAgain()
    {
        var root = Read();
        Popups(root)[EdgePopupPreferences.Pattern] = new JsonObject { ["setting"] = 2, ["last_modified"] = "old" };
        File.WriteAllText(_file, root.ToJsonString());
        Assert.False(Create().Configure(true).Error);
        Assert.False(Create().Configure(false).Error);
        Assert.True(JsonNode.DeepEquals(root, Read()));
        Assert.False(Create().Configure(true).Error);
        Assert.Equal(1, Popups(Read())[EdgePopupPreferences.Pattern]!["setting"]!.GetValue<int>());
    }

    [Fact]
    public void PreExistingUserPermission_IsNotRemovedByUndo()
    {
        var root = Read();
        Popups(root)[EdgePopupPreferences.Pattern] = new JsonObject { ["setting"] = 1 };
        File.WriteAllText(_file, root.ToJsonString());
        Create().Configure(true);
        Create().Configure(false);
        Assert.True(JsonNode.DeepEquals(root, Read()));
    }

    [Fact]
    public void RepeatedStartupDoesNotChangePermissionAgain()
    {
        var manager = Create();
        manager.Configure(true);
        var first = File.ReadAllBytes(_file);
        manager.Configure(true);
        Assert.Equal(first, File.ReadAllBytes(_file));
    }

    [Fact]
    public void ManualChangeAfterApply_IsPreservedByUndo()
    {
        Create().Configure(true);
        var root = Read();
        Popups(root)[EdgePopupPreferences.Pattern] = new JsonObject { ["setting"] = 2, ["last_modified"] = "changed" };
        File.WriteAllText(_file, root.ToJsonString());
        Create().Configure(false);
        Assert.True(JsonNode.DeepEquals(root, Read()));
    }

    [Fact]
    public void UndoAlsoWaitsForEdgeToClose()
    {
        var manager = Create();
        manager.Configure(true);
        var before = File.ReadAllBytes(_file);
        _running = true;
        Assert.True(manager.Configure(false).Pending);
        Assert.Equal(before, File.ReadAllBytes(_file));
        _running = false;
        Assert.False(manager.Configure(false).Error);
        Assert.Null(Popups(Read())[EdgePopupPreferences.Pattern]);
    }

    [Fact]
    public void UsesLastUsedProfile_WithoutChangingDefaultProfile()
    {
        var original = File.ReadAllBytes(_file);
        string folder = Path.Combine(_root, "Profile 1");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "Preferences"), "{}");
        File.WriteAllText(Path.Combine(_root, "Local State"), """{"profile":{"last_used":"Profile 1"}}""");
        Assert.False(Create().Configure(true).Error);
        Assert.Equal(original, File.ReadAllBytes(_file));
        var target = JsonNode.Parse(File.ReadAllText(Path.Combine(folder, "Preferences")))!.AsObject();
        Assert.Equal(1, Popups(target)[EdgePopupPreferences.Pattern]!["setting"]!.GetValue<int>());
    }

    [Fact]
    public void CorruptPreferences_AreReportedWithoutOverwritingFile()
    {
        File.WriteAllText(_file, "invalid-json");
        Assert.True(Create().Configure(true).Error);
        Assert.Equal("invalid-json", File.ReadAllText(_file));
    }

    public void Dispose() => Directory.Delete(_root, true);
}
