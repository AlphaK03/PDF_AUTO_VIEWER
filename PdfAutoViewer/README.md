# Philips Document Flow (PDF)

> *Pop · Display · Flush* — the document appears, you read it, and it's gone.

**Version 2.2.0** · For full architecture, deployment and maintenance details see
the technical manual (LaTeX): [English](docs/Technical_Manual.tex) ·
[Español](docs/Manual_Tecnico.tex).

Windows desktop application that watches the user's Downloads folder and
automatically opens downloaded work instructions (WI / MPI) in PDF format using
a built-in viewer. When the document is closed it is deleted automatically to
keep the folder clean.

Designed for manufacturing environments where documents may be distributed in
two languages, identified by a suffix in the file name (`_SPA`, `_ENG`).

## Behavior

- PDFs always open in the **built-in viewer** (WebView2 / Chromium engine).
- PDFs are **deleted automatically** when the document is closed.
- **20-minute viewing limit**: a warning is shown at 15 minutes and the document
  closes by itself at 20.
- When both languages are downloaded at once, the **preferred language** opens;
  if only one arrives, that one opens. The document preference is selected
  from the main window independently of the interface language.
- The interface defaults to **Spanish**. The small **ES / EN** switch beside
  the application title changes the interface immediately, including the tray
  menu, activity log, errors and viewing-limit warnings. The choice is saved
  between sessions; the application name remains **Philips Document Flow (PDF)**.
- Hovering the switch shows **Idioma de la app** / **App language**. The former
  startup-registration message has been removed from the status window.
- When a document also arrives as a `.docx`-derived PDF (`_docx.pdf`), that copy
  **takes priority** over the native `.pdf` of the same document and language.
- If a **newer copy** of the open document is downloaded, it replaces the open
  version and the viewing-time limit restarts.
- The application uses machine startup (`HKLM`) when explicitly prepared by
  an administrator. Otherwise, portable use registers startup for the current
  user (`HKCU`).

## Continuous operation

Designed to run unattended (24/7):

- **Automatic startup**: one-time administrator preparation supports all users;
  without it, portable use registers startup for the current user. Daily use
  runs with the operator's normal privileges.
- **Single instance per Windows session**: prevents duplicate copies within the
  same session without blocking other sessions (VDI / multi-session hosts).
- **Error logging**: unhandled exceptions are written to
  `%LOCALAPPDATA%\PdfAutoViewer\app-error.log`; a transient error does not stop
  the application. Startup registration errors are also logged silently.
- Session activity is bounded to 200 events within 2 hours. Viewer/thread counts
  have no explicit cap, and diagnostic files do not rotate.

## Requirements

- Windows compatible with the published architecture: x86 for the target Wyse
  packages, or x64 for a matching publication.
- **Fixed:** .NET is bundled. **Light:** .NET 8 Desktop Runtime matching the EXE
  architecture is required (x86 for our Wyse packages).
- WebView2 Runtime available to the user running the application, for both packages.
- Development/builds need a [.NET 8-compatible SDK](https://dotnet.microsoft.com/download/dotnet/8.0);
  Operator does not need an SDK.

## Run the application

> Run the commands from the solution root (the folder that contains
> `PdfAutoViewer.sln`).

```bash
dotnet run --project PdfAutoViewer/PdfAutoViewer.csproj
```

### Running from VS Code (local SDK, no admin)

On corporate machines without administrator rights, the .NET 8 SDK can be
installed per-user (under `%USERPROFILE%\.dotnet`) and called directly, without
relying on a system-wide `dotnet` on the `PATH`. Use the VS Code integrated
terminal (PowerShell), from the project root:

```powershell
# Run the application
& "$env:USERPROFILE\.dotnet\dotnet.exe" run --project PdfAutoViewer

# Run the tests
& "$env:USERPROFILE\.dotnet\dotnet.exe" test PdfAutoViewer.Tests

# Build the executable (.exe)
& "$env:USERPROFILE\.dotnet\dotnet.exe" publish PdfAutoViewer/PdfAutoViewer.csproj -c Release -r win-x64 --self-contained false -o publish
```

Once `%USERPROFILE%\.dotnet` is on the user `PATH`, reopen VS Code and the short
form works in any new terminal:

```powershell
dotnet run  --project PdfAutoViewer
dotnet test PdfAutoViewer.Tests
```

## Build the executable (.exe)

Three publish options are available, from the smallest (requires .NET) to the
largest (fully self-contained). All commands use the per-user local SDK (no
administrator privileges required) and must be executed from the solution root.

> **Note**
>
> - **x64**: For 64-bit Windows.
> - **x86**: For 32-bit Windows (for example, Wyse terminals running Windows 10 x86).
> - The **WebView2 Runtime** must be installed on the target machine in all cases.

### 1. Simple `.exe`

Produces the executable plus its companion DLLs. Requires the .NET 8 Desktop
Runtime on the target machine.

#### x64

```powershell
& "$env:USERPROFILE\.dotnet\dotnet.exe" publish PdfAutoViewer/PdfAutoViewer.csproj -c Release -r win-x64 --self-contained false -o publish-x64
```

#### x86

```powershell
& "$env:USERPROFILE\.dotnet\dotnet.exe" publish PdfAutoViewer/PdfAutoViewer.csproj -c Release -r win-x86 --self-contained false -o publish-x86
```

---

### 2. Light version (single file)

Produces a single executable (~1.8 MB) with the WebView2 native libraries
embedded. Requires the .NET 8 Desktop Runtime on the target machine.

#### x64

```powershell
& "$env:USERPROFILE\.dotnet\dotnet.exe" publish PdfAutoViewer/PdfAutoViewer.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish-light-x64
```

#### x86

```powershell
& "$env:USERPROFILE\.dotnet\dotnet.exe" publish PdfAutoViewer/PdfAutoViewer.csproj -c Release -r win-x86 --self-contained false -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish-light-x86
```

---

### 3. Fixed version (standalone)

Bundles the .NET runtime into the executable, so no .NET installation is
required on the target machine.

`EnableCompressionInSingleFile` significantly reduces the final size while
slightly increasing the first startup time.

#### x64

```powershell
& "$env:USERPROFILE\.dotnet\dotnet.exe" publish PdfAutoViewer/PdfAutoViewer.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o publish-fixed-x64
```

#### x86

```powershell
& "$env:USERPROFILE\.dotnet\dotnet.exe" publish PdfAutoViewer/PdfAutoViewer.csproj -c Release -r win-x86 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o publish-fixed-x86
```

---

The `publish.bat` script generates the **Light x64** version by default.

For both **Light** and **Fixed** versions, the generated `.xml` and `.pdb` files
are optional and can be removed before deployment.

The solution `PdfAutoViewer.sln` can also be opened directly in Visual Studio
2022 or JetBrains Rider.

## Deployment notes (Windows 10)

The built-in viewer depends on the **WebView2 Runtime**. It is preinstalled on
Windows 11, but **not guaranteed on Windows 10**; since the application has no
alternative viewer, the document will not open if the runtime is missing. Before
deploying to Windows 10 terminals:

- **Verify the WebView2 Runtime is installed**; if not, install it (Evergreen
  Standalone Installer) or bundle the *Fixed Version* runtime with the app so it
  does not depend on the system.
- **Publish self-contained** (include the .NET runtime in the executable) to
  avoid depending on .NET 8 being installed. Requires Windows 10 version 1607 or
  later.
- Note that **Windows 10 reached end of support in October 2025**; confirm the
  update plan (ESU or migration to Windows 11).

## Project structure

```
PdfAutoViewer.sln              Visual Studio solution
PdfAutoViewer/
  Program.cs                   Entry point
  PdfAutoViewer.csproj         Project (.NET 8, Windows Forms)
  Core/                        Logic: settings, monitoring, lifecycle, startup
  UI/                          Interface: tray, status window, viewer
PdfAutoViewer.Tests/           Unit tests (xUnit)
```

## Configuration

The **document language preference** and **interface language** are selected
from the application's main window and saved to
`%LOCALAPPDATA%\PdfAutoViewer\settings.json`. Older settings without an interface
language default to Spanish and preserve their document preference.
Everything else (watched folder,
built-in viewer, auto-deletion, 20-minute limit, startup registration) is fixed
by design.

For an Administrator/Operator VM, right-click the newly published single-file
executable and select **Run as administrator** once. Preparation starts
automatically; no PowerShell command or arguments are required.

This copies the app to native `Program Files\PdfAutoViewer\PdfAutoViewer.exe`,
sets Users read/execute permissions, and registers the quoted path under native
`HKLM\Software\Microsoft\Windows\CurrentVersion\Run\PdfAutoViewer`.
The original EXE is left in its source folder; it is neither moved nor deleted.
Startup uses the shared copy, so Operator does not need access to Administrator's
profile. Fixed and Light both become the same shared `PdfAutoViewer.exe`; preparing
another package updates that copy rather than creating another installation.
Windows launches it when Operator next signs in; Operator need not open an EXE
or approve elevation. Preparation uses Windows APIs, without a script policy bypass.
The daily app only reads machine startup; settings, logs, and WebView2 data
remain in each user's LocalAppData. Both registry views are checked by the x86 app.

See [the deployment guide](../deployment/Inicio_Administrador_Operador.txt) for
verification, migration of old user entries, updates, and write-filter limitations.
Preparation does not launch into an already-open Operator session. Validate by
signing out and back in, then restarting the actual Wyse with the Operator account.

If no machine entry exists, the app continues to register itself under
`HKCU\Software\Microsoft\Windows\CurrentVersion\Run\PdfAutoViewer` for portable
single-user use. A normal non-elevated launch does not provision the machine,
even from an administrator account. Elevated development builds do not deploy.
An Operator can therefore use the portable EXE on an unprepared machine without
administrator permissions, provided the runtime dependencies are available.
That user's startup points to the original EXE, which must remain accessible at
the same path; no Program Files copy is made in this mode.
The prepared shared app does not repeat preparation on every login; daily use
only reads startup registration. An elevated new package can update the shared
copy once the running shared viewers have been closed.

If Administrator accidentally opens the package without elevation first,
right-clicking that same new EXE and selecting **Run as administrator** later
prepares the shared deployment and removes that loaded profile's previous
`PdfAutoViewer` user entry. No manual registry cleanup is needed for that profile.
Preparation runs before the session mutex check, so an existing portable instance
does not block it. Unloaded profiles with old entries still require the migration
checks in the deployment guide. Neither preparation nor normal launch initiates
a process in another user's existing session.

For the intended deployment, Operator only uses the shared Program Files copy:
manual launch and automatic startup use that same executable and HKLM registration.
Merely reading HKLM does not redirect an EXE launched from another folder.
The removed startup label is not a diagnostic signal; use
[StartupTesting.md](../StartupTesting.md) to inspect registration and actual sign-in.

## Validation and documentation

Run `dotnet test PdfAutoViewer.Tests/PdfAutoViewer.Tests.csproj`. Tests cover language
persistence and live STA interface updates, document coordination, activity,
elevated preparation routing, declared ACL permissions, and HKLM/HKCU selection.
Actual elevated copy/registration, effective Operator access, write-filter
persistence and sign-in startup require manual testing on the target machine.
No startup-time, CPU or RAM benchmark is certified by these tests.

The [root README](../README.md), [flow summary](../Resumen.md),
[startup tests](../StartupTesting.md), [deployment guide](../deployment/Inicio_Administrador_Operador.txt)
and both technical manuals describe the current behavior (documentation updated
October 16, 2026). Git ignores local `dist` executables; they are not uploaded by
a source commit or push. The assembly version remains 2.2.0.

## Dependencies

| Dependency | Purpose |
|---|---|
| .NET 8 / Windows Forms | Platform and interface |
| `Microsoft.Web.WebView2` | Built-in viewer (Chromium PDF engine) |

## .NET Version

```bash
& "$env:USERPROFILE\.dotnet\dotnet.exe" --version 
```
