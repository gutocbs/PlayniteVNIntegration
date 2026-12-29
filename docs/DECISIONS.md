## ADR-001 - Playnite must not own launcher logic

Status: Superseded by ADR-005

The compatibility layer does not depend on Playnite as its core runtime.

Playnite acts only through a thin PowerShell Adapter that translates its game
metadata into the internal launcher model and invokes the standalone .NET Host.

Reason:

The system should remain portable to another frontend in the future.

## ADR-002 - Filesystem-based PowerShell launcher discovery

Status: Legacy

The original PowerShell architecture discovered launcher scripts by convention.

Example:

```text
[Launcher] Locale Emulator
        ↓
Launchers/Locale Emulator.ps1
```

This decision does not apply to the current .NET architecture. In the initial
.NET implementation, each Launcher is a Class Library that implements
`ILauncher` and is explicitly registered in `HostComposition`.

Dynamic assembly or plugin discovery may be reconsidered only when a concrete
requirement appears.

## ADR-003 - PowerShell is the integration boundary and .NET owns application logic

Status: Superseded by ADR-005

PowerShell is retained for the Playnite Adapter. Request validation, launcher
resolution, dispatching, process coordination and launcher implementations live
in the .NET solution.

Existing PowerShell launchers are transitional and may be migrated incrementally.

## ADR-004 - Playnite integration plugin is an optional frontend adapter

Status: Accepted

The solution may contain a `PlaynitePlugin` project that references the Playnite
SDK and implements dynamic Play Actions based on the `[Launcher]` Feature.
Playnite-specific code must remain isolated in that project. The Host,
LauncherSupervisor, Abstractions and launcher projects remain Playnite-free and
continue to be reusable by other frontends.

## ADR-005 - PowerShell adapter removed

Status: Accepted

The PowerShell Adapter, the `Host.exe` file protocol (request/result JSON files,
named cancellation event and Host exit codes) and the legacy
`RunWithLocaleEmulator.ps1` script were removed. The PlaynitePlugin is the
frontend: it injects a dynamic Play Action that runs `LauncherSupervisor.exe`,
which is the single entry point. The Host project is now a composition library
(`HostComposition`, `LauncherRegistry`) used by the supervisor.

The intent of ADR-001 is kept: Playnite-specific code stays in the plugin, and
everything below it remains Playnite-free and reusable by another frontend.

Reason:

The plugin had replaced the script-based integration; keeping an unused second
entry point duplicated protocol, validation and documentation.

## ADR-006 - Shared launcher supervision project

Status: Accepted

`LocaleEmulatorLauncher` and `NoRegionLoaderLauncher` start different tools and
remain separate classes in separate projects. The lifecycle they share — common
validation, starting the tool process, waiting for the game through
ProcessManagement, mapping the outcome to a `LaunchResult` and running cleanup —
lives in the `Launcher.Supervision` project. Shared error codes live in
`LaunchErrorCodes` in Abstractions.

Reason:

Both launchers were about 90% identical. A shared project removes the
duplication without merging launchers that wrap different programs.

## ADR-007 - Archive import and configuration screens

Status: Accepted

The plugin imports archives and edits configuration through Playnite windows. The
import rules of the PowerShell `Playnite VN Importer` extension moved to
`PlayniteInstallation`, and the plugin adds the menu, the import window and a
settings page with one tab per subject.

The settings page edits the existing JSON files, which stay the only source of
configuration. It writes only the values that changed and keeps the fields it does
not show. Only the options of the import window use Playnite's plugin settings.

Reason:

The supervisor and the VN Install Orchestrator are separate processes that already
read these files and cannot call Playnite. Copying the values from Playnite settings
to JSON would create two sources that can diverge. A separate importer extension
would keep two plugins and repeat the rules that decide which games can be installed.

## ADR-008 - Virtual drives are changed by the plugin

Status: Accepted

The settings page changes how many VirtualCloneDrive drives exist and which letters
they use. The plugin applies the change when the settings are saved and writes the
resulting letters to `VirtualDriveLetters` in `disk-image.json`. The VN Install
Orchestrator only uses the listed drives, in that order, and never changes the system.
`AutomaticVirtualDrives` lists the drives whose letter Windows chooses; only the settings
page uses it.

The number of drives is changed through `ElbyVCD.dll`, the 32-bit library installed
with VirtualCloneDrive, inside the Playnite process. Its functions are not documented
by the vendor. When they are missing or fail, the page tells the user to change the
number in VirtualCloneDrive. Letters are changed by a Windows PowerShell script that
runs as administrator; it is the only step that asks for that permission.

Reason:

Drives belong to the whole computer, so they only change when the user asks for it on
a screen that can explain the result and ask for permission. The orchestrator runs in
the background and has no windows. VirtualCloneDrive has no documented command to
change the number of drives.

## ADR-009 - Imported archives are identified by fingerprint

Status: Accepted

The plugin can import archives every time Playnite opens. `OnApplicationStarted` starts
the search in the background and the library changes on the window thread. The manual
and the automatic import share `imported-archives.json`, which links the fingerprint of
each archive to the id of its Playnite game. The fingerprint is the SHA-256 of the size,
the first 64 KB and the last 64 KB. The path and the name only link an unknown archive to
a game that already exists.

An archive whose game was deleted is not imported automatically; the manual import
restores it. The import options stay in Playnite's plugin settings.

Reason:

An import that repeats on every start cannot rely on names: renamed and deleted games
would be created again. Hashing whole archives would read hundreds of gigabytes.
`OnLibraryUpdated` is not used because Playnite skips the startup update without internet
and also raises the event after manual updates. A library plugin would download metadata
by itself, but it would change the type of the extension and the owner of the games.
