using PdfAutoViewer.Core;

namespace PdfAutoViewer.UI;

/// <summary>
/// Main window of the application. Shows whether the download monitor is
/// active and which folder is being watched, and lets the user choose the
/// preferred document language and the independent interface language.
///
/// Closing the window (×) hides it instead of exiting the app.
/// Double-clicking the tray icon brings it back.
/// </summary>
public sealed class StatusForm : Form
{
    private readonly AppSettings _settings;
    private readonly Action? _undoEdgeChanges;

    private Label _folderLabel = null!;
    private ComboBox _langCombo = null!;
    private System.Windows.Forms.Timer _refreshTimer = null!;

    // Session activity (diagnostics / test evidence); null hides the Log button.
    private readonly ActivityLog? _activity;
    private ActivityLogForm? _activityForm;

    public StatusForm(AppSettings settings, ActivityLog? activity = null, Action? undoEdgeChanges = null)
    {
        _settings = settings;
        _activity = activity;
        _undoEdgeChanges = undoEdgeChanges;

        BuildLayout();

        // Refresh the displayed folder path every 2 seconds
        _refreshTimer = new System.Windows.Forms.Timer { Interval = 2000 };
        _refreshTimer.Tick += (_, _) => RefreshDisplay();
        _refreshTimer.Start();

        RefreshDisplay();
    }

    public void RefreshDisplay()
    {
        string folder = _settings.EffectiveWatchFolder;
        _folderLabel.Text = folder.Length > 50 ? "…" + folder[^48..] : folder;

    }

    // ── Layout ─────────────────────────────────────────────────────────────

    private void BuildLayout()
    {
        Text            = "Philips Document Flow (PDF)";
        // Window / taskbar icon: reuse the executable's embedded app.ico (blue "PDF").
        Icon            = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        ClientSize      = new Size(390, 232);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox     = false;
        StartPosition   = FormStartPosition.CenterScreen;
        BackColor       = Color.FromArgb(240, 242, 245);

        // ── Header ────────────────────────────────────────────────────
        var titleLabel = new Label
        {
            Text      = "Philips Document Flow (PDF)",
            Font      = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(26, 26, 46),
            AutoSize  = true,
            Location  = new Point(14, 7),
        };

        // Version is read from the assembly so it has a single source of truth
        // (defined as <Version> in the .csproj).
        var appVersion = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
        var versionLabel = new Label
        {
            Text      = $"v{appVersion!.Major}.{appVersion.Minor}",
            Font      = new Font("Segoe UI", 8f),
            ForeColor = Color.Silver,
            AutoSize  = true,
            Location  = new Point(14, 27),
        };

        var separator = new Panel
        {
            Location  = new Point(0, 44),
            Size      = new Size(390, 1),
            BackColor = Color.FromArgb(220, 225, 230),
        };

        // ── Status card ───────────────────────────────────────────────
        var card = new Panel
        {
            Location    = new Point(12, 54),
            Size        = new Size(366, 62),
            BackColor   = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
        };

        var monitorLabel = new Label
        {
            Text      = "Downloads monitor",
            Font      = new Font("Segoe UI", 10f, FontStyle.Bold),
            ForeColor = Color.FromArgb(26, 26, 46),
            AutoSize  = true,
            Location  = new Point(10, 8),
        };

        _folderLabel = new Label
        {
            Font      = new Font("Segoe UI", 9f),
            ForeColor = Color.Gray,
            AutoSize  = true,
            Location  = new Point(10, 32),
        };

        card.Controls.AddRange([monitorLabel, _folderLabel]);

        // ── Language selector ─────────────────────────────────────────
        var langTitle = new Label
        {
            Text      = "Preferred language",
            Font      = new Font("Segoe UI", 10f, FontStyle.Bold),
            ForeColor = Color.FromArgb(26, 26, 46),
            AutoSize  = true,
            Location  = new Point(14, 128),
        };

        _langCombo = new ComboBox
        {
            Location      = new Point(14, 152),
            Width         = 250,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font          = new Font("Segoe UI", 9f),
        };
        _langCombo.Items.AddRange(["", "", ""]);
        _langCombo.SelectedIndex = _settings.PreferredLanguage switch
        {
            LanguagePreference.SPA => 1,
            LanguagePreference.ENG => 2,
            _                      => 0,
        };
        _langCombo.SelectedIndexChanged += OnLanguageChanged;

        var hint = new Label
        {
            Text      = "If both languages are downloaded at once, the preferred one opens.",
            Font      = new Font("Segoe UI", 8f),
            ForeColor = Color.Gray,
            AutoSize  = true,
            Location  = new Point(14, 180),
        };

        var separator2 = new Panel
        {
            Location  = new Point(0, 198),
            Size      = new Size(390, 1),
            BackColor = Color.FromArgb(220, 225, 230),
        };

        // ── Hide button ───────────────────────────────────────────────
        var hideBtn = new Button
        {
            Text      = "Hide  ↓",
            Location  = new Point(294, 204),
            Size      = new Size(84, 24),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(236, 240, 241),
            ForeColor = Color.FromArgb(60, 60, 60),
            Font      = new Font("Segoe UI", 9f),
        };
        hideBtn.Click += (_, _) => Hide();

        Controls.AddRange([titleLabel, versionLabel, separator, card,
                           langTitle, _langCombo, hint, separator2, hideBtn]);

        var interfaceSwitch = new InterfaceLanguageSwitch
        {
            Appearance = Appearance.Button,
            AutoSize = false,
            Location = new Point(294, 10),
            Size = new Size(84, 24),
            FlatStyle = FlatStyle.Flat,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 8f, FontStyle.Bold),
            ForeColor = Color.FromArgb(60, 60, 60),
            BackColor = BackColor,
            Checked = !UiText.IsSpanish(_settings),
        };
        interfaceSwitch.FlatAppearance.BorderColor = Color.FromArgb(210, 215, 220);
        var languageTip = new ToolTip();
        Disposed += (_, _) => languageTip.Dispose();
        bool refreshingInterface = false;
        interfaceSwitch.CheckedChanged += (_, _) =>
        {
            if (refreshingInterface) return;
            _settings.InterfaceLanguage = interfaceSwitch.Checked
                ? InterfaceLanguage.English : InterfaceLanguage.Spanish;
            _settings.Save();
        };
        Controls.Add(interfaceSwitch);

        // Temporary demonstration control; normal startup configuration remains invisible.
        Button? undoEdge = null;
        if (_undoEdgeChanges is not null)
        {
            undoEdge = new Button
            {
                Name = "UndoEdgeChanges",
                Location = new Point(14, 204),
                Size = new Size(200, 24),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(236, 240, 241),
                ForeColor = Color.FromArgb(60, 60, 60),
                Font = new Font("Segoe UI", 8.5f),
            };
            undoEdge.Click += (_, _) => _undoEdgeChanges();
            Controls.Add(undoEdge);
        }

        Button? logBtn = null;
        // Small, unobtrusive diagnostics button: session activity log.
        if (_activity is not null)
        {
            logBtn = new Button
            {
                Text      = "Log",
                Location  = new Point(224, 204),
                Size      = new Size(64, 24),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(236, 240, 241),
                ForeColor = Color.Gray,
                Font      = new Font("Segoe UI", 8f),
            };
            logBtn.Click += (_, _) => ShowActivityLog();
            Controls.Add(logBtn);
        }

        UiText.Bind(_settings, this, () =>
        {
            monitorLabel.Text = UiText.Get(_settings, "Monitor de Descargas", "Downloads monitor");
            langTitle.Text = UiText.Get(_settings, "Idioma de documentos", "Preferred document language");
            hint.Text = UiText.Get(_settings,
                "Si se descargan ambos idiomas, se abre el preferido.",
                "When both languages arrive, the preferred one opens.");
            hideBtn.Text = UiText.Get(_settings, "Ocultar ↓", "Hide ↓");
            interfaceSwitch.Text = UiText.IsSpanish(_settings) ? "[ES] / EN" : "ES / [EN]";
            refreshingInterface = true;
            interfaceSwitch.Checked = !UiText.IsSpanish(_settings);
            refreshingInterface = false;
            interfaceSwitch.AccessibleName = UiText.Get(_settings, "Idioma de la interfaz", "Interface language");
            interfaceSwitch.AccessibleDescription = UiText.Get(_settings,
                "Español. Activar para cambiar a inglés.", "English. Deactivate to switch to Spanish.");
            languageTip.SetToolTip(interfaceSwitch, UiText.Get(_settings,
                "Idioma de la app", "App language"));
            if (undoEdge is not null) undoEdge.Text = UiText.Get(_settings, "Deshacer cambios de Edge", "Undo Edge changes");
            if (logBtn is not null) logBtn.Text = UiText.Get(_settings, "Registro", "Log");
            // Updating item labels must not save or change the document preference.
            _langCombo.SelectedIndexChanged -= OnLanguageChanged;
            int selected = _langCombo.SelectedIndex;
            _langCombo.Items[0] = UiText.Get(_settings, "Cualquiera (abrir ambos)", "Any (open both)");
            _langCombo.Items[1] = UiText.Get(_settings, "Español (_SPA)", "Spanish (_SPA)");
            _langCombo.Items[2] = UiText.Get(_settings, "Inglés (_ENG)", "English (_ENG)");
            _langCombo.SelectedIndex = selected;
            _langCombo.SelectedIndexChanged += OnLanguageChanged;
            RefreshDisplay();
        });
    }

    private void ShowActivityLog()
    {
        if (_activityForm is null || _activityForm.IsDisposed)
        {
            _activityForm = new ActivityLogForm(_activity!, _settings);
            _activityForm.FormClosed += (_, _) => { _activityForm?.Dispose(); _activityForm = null; };
        }
        _activityForm.Show();
        _activityForm.BringToFront();
        _activityForm.Activate();
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        _settings.PreferredLanguage = _langCombo.SelectedIndex switch
        {
            1 => LanguagePreference.SPA,
            2 => LanguagePreference.ENG,
            _ => LanguagePreference.Any,
        };
        _settings.Save();
    }

    // ── Overrides ──────────────────────────────────────────────────────────

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // Hide instead of closing so the user can restore it from the tray
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
        }
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _refreshTimer?.Dispose();
        base.Dispose(disposing);
    }
}
