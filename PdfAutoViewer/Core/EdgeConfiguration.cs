namespace PdfAutoViewer.Core;

/// <summary>Silent startup and temporary undo; all feedback goes to session activity.</summary>
internal sealed class EdgeConfiguration : IDisposable
{
    private readonly EdgePolicyManager _policies = new();
    private readonly EdgePopupPreferences _popups = new();
    private readonly ActivityLog _activity;
    private readonly System.Windows.Forms.Timer _retry = new() { Interval = 3000 };
    private bool _allowPopups;
    private string? _lastPopupDetail;

    public EdgeConfiguration(ActivityLog activity)
    {
        _activity = activity;
        _retry.Tick += (_, _) => ConfigurePopups();
    }

    public void Start(AppSettings settings)
    {
        ConfigureDownloads(settings.LockEdgeDownloadsOnStartup);
        _allowPopups = settings.AllowEdgeTestPopupsOnStartup;
        ConfigurePopups();
    }

    public void Undo()
    {
        ConfigureDownloads(false);
        _allowPopups = false;
        ConfigurePopups();
    }

    private void ConfigureDownloads(bool enable)
    {
        // Popup policies previously created by this app are removed, not replaced with a machine list.
        var result = _policies.Apply(new AppSettings
        {
            LockEdgeDownloadsOnStartup = enable,
            AllowEdgeTestPopupsOnStartup = false
        });
        var feature = result.Downloads;
        _activity.Add("Microsoft Edge", feature.Error is null ? ActivityKind.Configuration : ActivityKind.ConfigurationError,
            feature.Error is not null ? "Edge downloads error: " + feature.Error
                : enable ? "Edge downloads configured" : "Edge downloads disabled");
        if (result.Popups.Error is not null)
            _activity.Add("Microsoft Edge", ActivityKind.ConfigurationError, "Edge test pop-ups error: " + result.Popups.Error);
    }

    private void ConfigurePopups()
    {
        var result = _popups.Configure(_allowPopups);
        if (result.Detail != _lastPopupDetail)
        {
            _activity.Add("Microsoft Edge", result.Error ? ActivityKind.ConfigurationError : ActivityKind.Configuration, result.Detail);
            _lastPopupDetail = result.Detail;
        }
        _retry.Enabled = result.Pending;
    }

    public void Dispose() => _retry.Dispose();
}
