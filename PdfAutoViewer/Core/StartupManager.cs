using Microsoft.Win32;
using System.Windows.Forms;

namespace PdfAutoViewer.Core;

/// <summary>
/// Uses an administrator-prepared machine registration when present, without
/// modifying it or creating a competing user entry. Portable, single-user use
/// falls back to HKCU and never requests administrator rights.
///
/// Windows decides what to launch at sign-in from two places:
///   • Run\PdfAutoViewer                      — WHAT to launch (the quoted .exe path).
///   • Explorer\StartupApproved\Run\PdfAutoViewer — whether that entry is switched
///     ON or OFF (the toggle in Settings → Apps → Startup / Task Manager).
/// Machine startup is provisioned explicitly by TI. Daily launches only read
/// its registration and approval state. The legacy HKCU fallback still repairs
/// its own user registration for portable use without machine preparation.
/// </summary>
public sealed class StartupManager
{
    private const string RunKeyPath        = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ApprovedKeyPath   = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    private const string StartupValueName  = "PdfAutoViewer";

    private readonly Action<string, Exception?>? _logger;
    private readonly IStartupStore _store;
    private readonly Func<string> _executablePath;

    public StartupManager(Action<string, Exception?>? logger = null)
        : this(new WindowsStartupStore(), GetExecutablePath, logger)
    {
    }

    internal StartupManager(IStartupStore store, Func<string> executablePath,
                            Action<string, Exception?>? logger = null)
    {
        _store = store;
        _executablePath = executablePath;
        _logger = logger;
    }

    /// Machine deployments are read-only. Otherwise registers (or refreshes)
    /// startup for this user and verifies it. Failures are logged, never thrown.
    public void EnableStartup()
    {
        try
        {
            var machine = _store.ReadMachine();
            if (machine is not null)
            {
                // A broken/disabled machine deployment must be repaired by TI.
                // Do not silently replace it with a path inside another profile.
                if (!MatchesExecutable(machine.Command) || machine.Disabled)
                    _logger?.Invoke("Startup", new InvalidOperationException(
                        "Machine startup is disabled or points to a different executable. " +
                        "Use the shared executable and ask TI to verify the machine registration."));
                return;
            }
            _store.RegisterUser(BuildStartupValue(_executablePath()));

            if (!IsStartupEnabled())
                _logger?.Invoke("Startup", new InvalidOperationException(
                    "The startup entry was written but could not be read back as enabled."));
        }
        catch (Exception ex)
        {
            _logger?.Invoke("Startup", ex);
        }
    }

    /// True when the selected machine/user entry points to this executable and
    /// is not switched off. This does not prove a successful Windows logon launch.
    public bool IsStartupEnabled()
    {
        try
        {
            var machine = _store.ReadMachine();
            if (machine is not null)
                return MatchesExecutable(machine.Command) && !machine.Disabled;
            return MatchesExecutable(_store.ReadUserCommand()) && !_store.IsUserDisabled();
        }
        catch (Exception ex)
        {
            _logger?.Invoke("Startup", ex);
            return false;
        }
    }

    private bool MatchesExecutable(string? command) =>
        string.Equals(command, BuildStartupValue(_executablePath()), StringComparison.OrdinalIgnoreCase);

    internal sealed record MachineRegistration(string Command, bool Disabled);

    internal interface IStartupStore
    {
        MachineRegistration? ReadMachine();
        string? ReadUserCommand();
        bool IsUserDisabled();
        void RegisterUser(string command);
    }

    private sealed class WindowsStartupStore : IStartupStore
    {
        public MachineRegistration? ReadMachine()
        {
            // The shipped application is x86, while preparation may run in
            // 64-bit PowerShell. Explicit views avoid missing the HKLM entry.
            RegistryView[] views = Environment.Is64BitOperatingSystem
                ? [RegistryView.Registry64, RegistryView.Registry32]
                : [RegistryView.Registry32];
            foreach (var view in views)
            {
                using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
                using var run = machine.OpenSubKey(RunKeyPath);
                if (run?.GetValue(StartupValueName) is not string command) continue;
                string approvalPath = Environment.Is64BitOperatingSystem && view == RegistryView.Registry32
                    ? ApprovedKeyPath + "32" : ApprovedKeyPath;
                using var approved = machine.OpenSubKey(approvalPath);
                using var userApproved = Registry.CurrentUser.OpenSubKey(approvalPath);
                return new MachineRegistration(command,
                    Disabled(approved) || Disabled(userApproved));
            }
            return null;
        }

        public string? ReadUserCommand()
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
            return key?.GetValue(StartupValueName) as string;
        }

        public bool IsUserDisabled()
        {
            using var approved = Registry.CurrentUser.OpenSubKey(ApprovedKeyPath);
            return Disabled(approved);
        }

        public void RegisterUser(string command)
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath);
            key.SetValue(StartupValueName, command, RegistryValueKind.String);
            using var approved = Registry.CurrentUser.OpenSubKey(ApprovedKeyPath, writable: true);
            if (Disabled(approved)) approved!.DeleteValue(StartupValueName, throwOnMissingValue: false);
        }

        private static bool Disabled(RegistryKey? key) =>
            key?.GetValue(StartupValueName) is byte[] state && IsDisabledState(state);
    }

    public static string BuildStartupValue(string executablePath)
    {
        if (string.IsNullOrWhiteSpace(executablePath))
            return string.Empty;

        var trimmed = executablePath.Trim();
        return trimmed.StartsWith('"') ? trimmed : $"\"{trimmed}\"";
    }

    /// StartupApproved values are 12 bytes; the lowest bit of the first byte
    /// marks the entry as disabled (0x02/0x06 = on, 0x03/0x07 = off).
    internal static bool IsDisabledState(byte[] state) =>
        state.Length > 0 && (state[0] & 0x01) != 0;

    private static string GetExecutablePath()
    {
        try
        {
            return Path.GetFullPath(Application.ExecutablePath);
        }
        catch
        {
            return Path.GetFullPath(Environment.ProcessPath ?? string.Empty);
        }
    }
}
