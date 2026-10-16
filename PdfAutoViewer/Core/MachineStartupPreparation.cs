using System.Diagnostics;
using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Win32;

namespace PdfAutoViewer.Core;

/// <summary>Elevated portable launches prepare the machine; normal user launches never elevate.</summary>
internal static class MachineStartupPreparation
{
    internal static bool NeedsPreparation(bool elevated, bool publishedSingleFile,
                                         bool sharedLocation, bool startupRegistered) =>
        elevated && publishedSingleFile && (!sharedLocation || !startupRegistered);

    public static bool ShouldPrepareAutomatically()
    {
        // Checking the token does not request elevation. Keep development runs
        // and the already-prepared shared app out of the preparation flow.
        if (!IsElevated() || !IsPublishedSingleFile()) return false;
        var plan = CreateCurrentPlan();
        bool shared = string.Equals(plan.Source, plan.Destination, StringComparison.OrdinalIgnoreCase);
        return NeedsPreparation(true, true, shared, shared && new StartupManager().IsStartupEnabled());
    }

    private static bool IsElevated()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }

    private static bool IsPublishedSingleFile() =>
        !File.Exists(Path.Combine(AppContext.BaseDirectory, "PdfAutoViewer.dll"));

    private static DeploymentPlan CreateCurrentPlan() => CreatePlan(Application.ExecutablePath,
        Environment.GetEnvironmentVariable("ProgramW6432")
            ?? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));

    public static int Run()
    {
        if (!IsElevated())
        {
            MessageBox.Show("Cierre esta ventana y abra el EXE con clic derecho > Ejecutar como administrador. " +
                "El Operador no necesita permisos de administrador.",
                "Philips Document Flow (PDF)", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return 1;
        }

        try
        {
            // This mode distributes one published file, not a development apphost
            // whose DLLs and runtime files would be left in the original profile.
            if (!IsPublishedSingleFile())
                throw new InvalidOperationException("Use la version publicada de un solo archivo (Fixed o Light).");

            var plan = CreateCurrentPlan();
            Prepare(plan);
            MessageBox.Show("Preparación completada.\n\n" +
                "La app se abrirá automáticamente cuando Operador inicie una sesión nueva." +
                "\nNo necesita abrir ningún archivo ni permisos de administrador.\n\n" + plan.Destination,
                "Philips Document Flow (PDF)",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return 0;
        }
        catch (Exception ex)
        {
            MessageBox.Show("No se pudo completar la preparacion:\n\n" + ex.Message,
                "Philips Document Flow (PDF)", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }

    internal sealed record DeploymentPlan(string Source, string Destination, string RunCommand);

    internal static DeploymentPlan CreatePlan(string source, string programFiles)
    {
        if (string.IsNullOrWhiteSpace(programFiles))
            throw new InvalidOperationException("No se pudo resolver Program Files.");
        string destination = Path.Combine(Path.GetFullPath(programFiles), "PdfAutoViewer", "PdfAutoViewer.exe");
        string command = StartupManager.BuildStartupValue(destination);
        if (command.Length > 260) throw new InvalidOperationException("La ruta excede el limite de Run.");
        return new DeploymentPlan(Path.GetFullPath(source), destination, command);
    }

    private static void Prepare(DeploymentPlan plan)
    {
        string directory = Path.GetDirectoryName(plan.Destination)!;
        foreach (var target in new[] { directory, plan.Destination })
        {
            if ((File.Exists(target) || Directory.Exists(target)) &&
                (File.GetAttributes(target) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("El destino no puede ser un enlace: " + target);
        }

        foreach (var process in Process.GetProcessesByName("PdfAutoViewer"))
        {
            using (process)
            {
                if (process.Id != Environment.ProcessId &&
                    string.Equals(process.MainModule?.FileName, plan.Destination, StringComparison.OrdinalIgnoreCase))
                    throw new IOException("Salir de la app compartida desde la bandeja en todas las sesiones y repetir.");
            }
        }

        Directory.CreateDirectory(directory);
        new DirectoryInfo(directory).SetAccessControl(CreateDirectoryPermissions());
        if (!string.Equals(plan.Source, plan.Destination, StringComparison.OrdinalIgnoreCase))
            File.Copy(plan.Source, plan.Destination, overwrite: true);
        new FileInfo(plan.Destination).SetAccessControl(CreateFilePermissions());
        using (var source = File.OpenRead(plan.Source))
        using (var destination = File.OpenRead(plan.Destination))
            if (!System.Security.Cryptography.SHA256.HashData(source).SequenceEqual(
                    System.Security.Cryptography.SHA256.HashData(destination)))
                throw new IOException("La copia no coincide con el origen. No se registrara el inicio.");

        const string runPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string approvedPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        var view = Environment.Is64BitOperatingSystem ? RegistryView.Registry64 : RegistryView.Registry32;
        using (var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view))
        {
            using var run = machine.CreateSubKey(runPath);
            run.SetValue("PdfAutoViewer", plan.RunCommand, RegistryValueKind.String);
            if (!string.Equals(run.GetValue("PdfAutoViewer") as string, plan.RunCommand, StringComparison.Ordinal))
                throw new IOException("No se pudo verificar HKLM Run.");
            using var approved = machine.OpenSubKey(approvedPath, writable: true);
            approved?.DeleteValue("PdfAutoViewer", throwOnMissingValue: false);
        }
        if (Environment.Is64BitOperatingSystem)
        {
            using var oldMachine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32);
            using var oldRun = oldMachine.OpenSubKey(runPath, writable: true);
            oldRun?.DeleteValue("PdfAutoViewer", throwOnMissingValue: false);
        }

        // Clean only this application's entries in loaded profiles. Unloaded
        // profiles are left alone and called out in the deployment guide.
        var cleanupFailures = new List<string>();
        foreach (string sid in Registry.Users.GetSubKeyNames())
        {
            if (!System.Text.RegularExpressions.Regex.IsMatch(sid, @"^S-1-(5-21|12-1)-[0-9-]+$")) continue;
            try
            {
                foreach (string path in new[] { runPath, approvedPath, approvedPath + "32" })
                {
                    using var userKey = Registry.Users.OpenSubKey($@"{sid}\{path}", writable: true);
                    userKey?.DeleteValue("PdfAutoViewer", throwOnMissingValue: false);
                }
            }
            catch (Exception ex) { cleanupFailures.Add(sid + ": " + ex.Message); }
        }
        if (cleanupFailures.Count > 0)
            MessageBox.Show("La copia y HKLM estan preparados, pero TI debe revisar entradas anteriores:\n\n" +
                string.Join("\n", cleanupFailures), "Philips Document Flow (PDF)",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    internal static DirectorySecurity CreateDirectoryPermissions()
    {
        var acl = new DirectorySecurity();
        acl.SetOwner(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null));
        acl.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        AddPermissions(acl, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit);
        return acl;
    }

    internal static FileSecurity CreateFilePermissions()
    {
        var acl = new FileSecurity();
        acl.SetOwner(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null));
        acl.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        AddPermissions(acl, InheritanceFlags.None);
        return acl;
    }

    private static void AddPermissions(FileSystemSecurity acl, InheritanceFlags inheritance)
    {
        foreach (var sid in new[] { WellKnownSidType.BuiltinAdministratorsSid, WellKnownSidType.LocalSystemSid,
                                   WellKnownSidType.BuiltinUsersSid })
        {
            var rights = sid == WellKnownSidType.BuiltinUsersSid ? FileSystemRights.ReadAndExecute : FileSystemRights.FullControl;
            acl.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(sid, null), rights,
                inheritance, PropagationFlags.None, AccessControlType.Allow));
        }
    }
}
