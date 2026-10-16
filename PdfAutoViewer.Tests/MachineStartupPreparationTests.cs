using System.Security.AccessControl;
using System.Security.Principal;
using PdfAutoViewer.Core;
using Xunit;

namespace PdfAutoViewer.Tests;

public class MachineStartupPreparationTests
{
    [Theory]
    [InlineData(false, true, false, false, false)] // Operator never prepares or elevates.
    [InlineData(false, true, true, true, false)]
    [InlineData(true, true, false, false, true)] // Right-click, run as admin from the package.
    [InlineData(true, true, false, true, true)] // Elevated new package updates the shared copy.
    [InlineData(true, true, true, true, false)] // Shared autostart does not prepare again.
    [InlineData(true, true, true, false, true)] // Repair from an elevated shared executable.
    [InlineData(true, false, false, false, false)] // Development run does not deploy.
    public void AutomaticPreparation_RequiresAnElevatedPublishedLaunch(
        bool elevated, bool published, bool shared, bool registered, bool expected)
        => Assert.Equal(expected, MachineStartupPreparation.NeedsPreparation(elevated, published, shared, registered));

    [Fact]
    public void SharedPlan_UsesProgramFilesInsteadOfTheAdministratorProfile()
    {
        var plan = MachineStartupPreparation.CreatePlan(
            @"C:\Users\Administrador\Downloads\PdfAutoViewer-fixed-x86.exe", @"C:\Program Files");
        Assert.Equal(@"C:\Program Files\PdfAutoViewer\PdfAutoViewer.exe", plan.Destination);
        Assert.Equal("\"C:\\Program Files\\PdfAutoViewer\\PdfAutoViewer.exe\"", plan.RunCommand);
        Assert.DoesNotContain("Administrador", plan.Destination);
    }

    [Fact]
    public void SharedPlan_RejectsMissingProgramFilesInsteadOfUsingAUserFolder()
        => Assert.Throws<InvalidOperationException>(() =>
            MachineStartupPreparation.CreatePlan(@"C:\Source\app.exe", ""));

    [Fact]
    public void SharedPermissions_AllowOperatorsToExecuteButNotChangeTheApplication()
    {
        foreach (FileSystemSecurity acl in new FileSystemSecurity[] {
                     MachineStartupPreparation.CreateDirectoryPermissions(),
                     MachineStartupPreparation.CreateFilePermissions() })
        {
            Assert.True(acl.AreAccessRulesProtected);
            var rules = acl.GetAccessRules(true, false, typeof(SecurityIdentifier))
                .Cast<FileSystemAccessRule>().ToList();
            var users = Assert.Single(rules, r => r.IdentityReference.Value == "S-1-5-32-545");
            Assert.Equal(AccessControlType.Allow, users.AccessControlType);
            Assert.Equal(FileSystemRights.ReadAndExecute,
                users.FileSystemRights & FileSystemRights.ReadAndExecute);
            Assert.Equal((FileSystemRights)0,
                users.FileSystemRights & (FileSystemRights.Write | FileSystemRights.Delete | FileSystemRights.ChangePermissions));
            Assert.Contains(rules, r => r.IdentityReference.Value == "S-1-5-32-544" &&
                (r.FileSystemRights & FileSystemRights.FullControl) == FileSystemRights.FullControl);
            Assert.Contains(rules, r => r.IdentityReference.Value == "S-1-5-18" &&
                (r.FileSystemRights & FileSystemRights.FullControl) == FileSystemRights.FullControl);
        }
    }
}
