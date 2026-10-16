using System.Runtime.ExceptionServices;
using PdfAutoViewer.Core;
using PdfAutoViewer.UI;
using Xunit;

namespace PdfAutoViewer.Tests;

public class InterfaceLanguageTests
{
    [Fact]
    public void OpenWindows_UpdateLanguage_WithoutChangingDocumentSelectionOrWindowSize()
    {
        RunSta(() =>
        {
            var settings = new AppSettings { PreferredLanguage = LanguagePreference.ENG };
            using var status = new StatusForm(settings, new ActivityLog());
            using var warning = new ClosingWarningForm("Instruction.pdf", DateTime.UtcNow.AddMinutes(5), settings);
            using var error = new ErrorPopupForm(settings);
            error.AddError(new PdfError(PdfErrorKind.ViewerFailed, "Instruction.pdf", "technical detail", DateTime.Now));
            using var log = new ActivityLogForm(new ActivityLog(), settings);
            foreach (var form in new Form[] { status, warning, error, log }) _ = form.Handle;

            Assert.Equal(new Size(390, 232), status.ClientSize);
            Assert.Equal(UiText.AppName, status.Text);
            var toggle = Assert.Single(status.Controls.OfType<CheckBox>());
            Assert.Equal(new Size(84, 24), toggle.Size);
            var title = Assert.Single(status.Controls.OfType<Label>(), label => label.Text == UiText.AppName);
            Assert.True(title.Right + 6 <= toggle.Left, "The interface switch must not overlap the title");
            Assert.True(toggle.Bottom < 44, "The interface switch must stay in the header");
            Assert.False(toggle.Checked);
            Assert.Contains(status.Controls.OfType<Label>(), label => label.Text == "Idioma de documentos");
            Assert.Contains(warning.Controls.OfType<Label>(), label => label.Text == "Se cerrará en:");
            Assert.Contains(error.Controls.OfType<Label>(), label => label.Text == "No se pudo abrir el documento");

            settings.InterfaceLanguage = InterfaceLanguage.English;

            Assert.True(toggle.Checked);
            Assert.Contains(status.Controls.OfType<Label>(), label => label.Text == "Preferred document language");
            Assert.Contains(warning.Controls.OfType<Label>(), label => label.Text == "Will close in:");
            Assert.Contains(error.Controls.OfType<Label>(), label => label.Text == "The document could not be opened");
            Assert.StartsWith("Session activity", log.Text);
            Assert.Equal(LanguagePreference.ENG, settings.PreferredLanguage);
            Assert.Equal(new Size(390, 232), status.ClientSize);
            Assert.Equal(UiText.AppName, status.Text);

            settings.InterfaceLanguage = InterfaceLanguage.Spanish;
            Assert.False(toggle.Checked);
            Assert.StartsWith("Actividad de sesión", log.Text);
        });
    }

    [Fact]
    public void ActivityTranslation_PreservesDocumentNamesAndTechnicalDetails()
    {
        var settings = new AppSettings();
        var entry = new ActivityEntry(DateTime.Now, "A.pdf", ActivityKind.NotOpened, "kept instead: B_ENG.pdf");
        Assert.Equal("se conservó: B_ENG.pdf", UiText.ActivityDetail(settings, entry));
        Assert.Equal("technical detail", UiText.ActivityDetail(settings, entry with { Kind = ActivityKind.Error, Detail = "technical detail" }));
        settings.InterfaceLanguage = InterfaceLanguage.English;
        Assert.Equal(entry.Detail, UiText.ActivityDetail(settings, entry));
    }

    private static void RunSta(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception ex) { failure = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(15)), "UI test did not finish");
        if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
    }
}
