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
            var toggle = Assert.Single(status.Controls.OfType<InterfaceLanguageSwitch>());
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

    [Fact]
    public void TemporaryUndoButton_IsTheOnlyEdgeControl_AndFitsExistingWindow()
    {
        RunSta(() =>
        {
            int clicks = 0;
            var settings = new AppSettings();
            using var form = new StatusForm(settings, new ActivityLog(), () => clicks++);
            form.Show();
            var button = Assert.Single(form.Controls.OfType<Button>(), x => x.Name == "UndoEdgeChanges");
            Assert.Equal("Deshacer cambios de Edge", button.Text);
            Assert.Equal(new Size(390, 232), form.ClientSize);
            Assert.Single(form.Controls.OfType<CheckBox>());
            Assert.True(button.Right < 224);
            button.PerformClick();
            Assert.Equal(1, clicks);
            var capture = Environment.GetEnvironmentVariable("PDF_VIEWER_UI_CAPTURE_DIR");
            if (!string.IsNullOrEmpty(capture))
            {
                Directory.CreateDirectory(capture);
                foreach (var language in new[] { InterfaceLanguage.Spanish, InterfaceLanguage.English })
                {
                    settings.InterfaceLanguage = language;
                    form.Refresh();
                    using var bitmap = new Bitmap(form.Width, form.Height);
                    form.DrawToBitmap(bitmap, form.ClientRectangle with { Width = form.Width, Height = form.Height });
                    bitmap.Save(Path.Combine(capture, "edge-demo-" + language + ".png"));
                }
            }
        });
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
