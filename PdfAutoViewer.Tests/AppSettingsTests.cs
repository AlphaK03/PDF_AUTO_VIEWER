using System.Text.Json;
using PdfAutoViewer.Core;
using Xunit;

namespace PdfAutoViewer.Tests;

/// <summary>
/// Verifies the default value and serialization of the configuration.
/// Document and interface languages are persisted independently; these tests guarantee
/// that its default value is stable and that it survives a save/load round-trip.
/// </summary>
public class AppSettingsTests
{
    [Fact]
    public void PreferredLanguage_ByDefault_IsSPA()
        => Assert.Equal(LanguagePreference.SPA, new AppSettings().PreferredLanguage);

    [Theory]
    [InlineData(LanguagePreference.Any)]
    [InlineData(LanguagePreference.SPA)]
    [InlineData(LanguagePreference.ENG)]
    public void Serialization_PreservesPreferredLanguage(LanguagePreference language)
    {
        var original = new AppSettings { PreferredLanguage = language };

        var json     = JsonSerializer.Serialize(original);
        var restored = JsonSerializer.Deserialize<AppSettings>(json)!;

        Assert.Equal(language, restored.PreferredLanguage);
    }

    [Fact]
    public void EffectiveWatchFolder_ReturnsNonEmptyPath()
        => Assert.False(string.IsNullOrWhiteSpace(new AppSettings().EffectiveWatchFolder));

    [Fact]
    public void LegacySettings_DefaultToSpanishInterface_WithoutChangingDocumentPreference()
    {
        var settings = JsonSerializer.Deserialize<AppSettings>("{\"PreferredLanguage\":2}")!;
        Assert.Equal(InterfaceLanguage.Spanish, settings.InterfaceLanguage);
        Assert.Equal(LanguagePreference.ENG, settings.PreferredLanguage);
    }

    [Theory]
    [InlineData(InterfaceLanguage.Spanish)]
    [InlineData(InterfaceLanguage.English)]
    public void Serialization_PreservesIndependentInterfaceLanguage(InterfaceLanguage language)
    {
        var original = new AppSettings { InterfaceLanguage = language, PreferredLanguage = LanguagePreference.Any };
        var restored = JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(original))!;
        Assert.Equal(language, restored.InterfaceLanguage);
        Assert.Equal(LanguagePreference.Any, restored.PreferredLanguage);
    }

    [Fact]
    public void InterfaceLanguageChanged_NotifiesOnlyWhenLanguageChanges()
    {
        var settings = new AppSettings();
        int changes = 0;
        settings.InterfaceLanguageChanged += (_, _) => changes++;
        settings.InterfaceLanguage = InterfaceLanguage.English;
        settings.InterfaceLanguage = InterfaceLanguage.English;
        Assert.Equal(1, changes);
        Assert.Equal(LanguagePreference.SPA, settings.PreferredLanguage);
    }
}
