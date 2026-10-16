using PdfAutoViewer.Core;
using Xunit;

namespace PdfAutoViewer.Tests;

public class StartupManagerTests
{
    private const string SharedExe = @"C:\Program Files\PdfAutoViewer\PdfAutoViewer.exe";

    [Fact]
    public void MachineDeployment_DailyLaunchDoesNotWriteUserRegistration()
    {
        var store = new FakeStore { Machine = new(StartupManager.BuildStartupValue(SharedExe), false) };
        var manager = new StartupManager(store, () => SharedExe);
        manager.EnableStartup();
        manager.EnableStartup();
        Assert.True(manager.IsStartupEnabled());
        Assert.Equal(0, store.UserWrites);
        Assert.Equal(0, store.UserReads);
    }

    [Theory]
    [InlineData(false, @"C:\Users\Administrador\Desktop\PdfAutoViewer.exe")]
    [InlineData(true, SharedExe)]
    public void BrokenOrDisabledMachineDeployment_IsReportedWithoutChangingRegistration(bool disabled, string path)
    {
        var store = new FakeStore { Machine = new(StartupManager.BuildStartupValue(path), disabled) };
        var errors = new List<Exception?>();
        var manager = new StartupManager(store, () => SharedExe, (_, ex) => errors.Add(ex));
        manager.EnableStartup();
        Assert.False(manager.IsStartupEnabled());
        Assert.Single(errors);
        Assert.Equal(0, store.UserWrites);
    }

    [Fact]
    public void PortableUse_WithoutMachineEntry_RegistersOnlyTheCurrentUser()
    {
        var store = new FakeStore();
        var manager = new StartupManager(store, () => @"C:\Portable App\PdfAutoViewer.exe");
        manager.EnableStartup();
        Assert.Equal("\"C:\\Portable App\\PdfAutoViewer.exe\"", store.UserCommand);
        Assert.Equal(1, store.UserWrites);
        Assert.True(manager.IsStartupEnabled());
    }

    [Fact]
    public void MachineRegistryReadFailure_DoesNotCreateCompetingUserEntry()
    {
        var store = new FakeStore { ReadFailure = new UnauthorizedAccessException() };
        var errors = new List<Exception?>();
        var manager = new StartupManager(store, () => SharedExe, (_, ex) => errors.Add(ex));
        manager.EnableStartup();
        Assert.Equal(0, store.UserWrites);
        Assert.Single(errors);
        Assert.False(manager.IsStartupEnabled());
    }

    private sealed class FakeStore : StartupManager.IStartupStore
    {
        public StartupManager.MachineRegistration? Machine { get; init; }
        public Exception? ReadFailure { get; init; }
        public string? UserCommand { get; private set; }
        public int UserWrites { get; private set; }
        public int UserReads { get; private set; }
        public StartupManager.MachineRegistration? ReadMachine()
        {
            if (ReadFailure is not null) throw ReadFailure;
            return Machine;
        }
        public string? ReadUserCommand() { UserReads++; return UserCommand; }
        public bool IsUserDisabled() { UserReads++; return false; }
        public void RegisterUser(string command) { UserWrites++; UserCommand = command; }
    }

    [Fact]
    public void BuildStartupValue_QuotesExecutablePath()
    {
        const string executablePath = @"C:\Program Files\PdfAutoViewer\PdfAutoViewer.exe";

        var startupValue = StartupManager.BuildStartupValue(executablePath);

        Assert.Equal("\"C:\\Program Files\\PdfAutoViewer\\PdfAutoViewer.exe\"", startupValue);
    }

    [Fact]
    public void BuildStartupValue_AlreadyQuoted_IsNotQuotedTwice()
        => Assert.Equal("\"C:\\A\\b.exe\"", StartupManager.BuildStartupValue("\"C:\\A\\b.exe\""));

    // Values as written by Windows in Explorer\StartupApproved\Run when the
    // user flips the toggle in Settings → Apps → Startup or Task Manager.
    [Theory]
    [InlineData(new byte[] { 0x02, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, false)] // enabled
    [InlineData(new byte[] { 0x06, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, false)] // enabled
    [InlineData(new byte[] { 0x03, 0x8E, 0x1C, 0x6A, 0, 0, 0, 0, 0, 0, 0, 0 }, true)] // disabled (+ timestamp)
    [InlineData(new byte[] { 0x07, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, true)]  // disabled
    [InlineData(new byte[0], false)]
    public void IsDisabledState_ReadsTheToggleBit(byte[] state, bool disabled)
        => Assert.Equal(disabled, StartupManager.IsDisabledState(state));
}
