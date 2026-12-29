# Playnite-Integration

Playnite-Integration is a Windows launcher compatibility layer for visual novels in [Playnite](https://playnite.link/). It keeps Playnite-specific integration at the edge and runs launch, process supervision, cleanup, and error handling in a standalone .NET runtime.

It is intended for games that need a launcher such as **Locale Emulator** or **NoRegionLoader**, especially when the original game executable is only a short-lived bootstrapper.

## Features

- Selects a launcher from a Playnite feature such as `[Launcher] Locale Emulator`.
- Provides the built-in `Locale Emulator` and `NoRegionLoader` launch strategies.
- Keeps the Playnite action alive while the game session is supervised, preserving playtime tracking.
- Prefers configured engine processes during a short detection window, so a bootstrapper exiting early does not end the session.
- Imports `.zip`, `.rar` and `.7z` archives as uninstalled games, from a Playnite window or automatically when Playnite opens.
- Offers a Playnite settings page over the JSON configuration for tool paths, profiles, process detection, timeouts, and cleanup.
- Supports graceful cancellation without terminating the game; only explicitly configured cleanup processes or services can be stopped.
- Chooses how many VirtualCloneDrive drives exist and which letters they use for games that come as disk images.
- Lists compressed patches bundled with a game in the final install dialog, to apply them or keep them in the game's `Patches` folder.
- Writes structured logs and returns structured launch results.

## Architecture

```text
Playnite
  -> Playnite plugin (dynamic Play Action)
  -> LauncherSupervisor.exe (.NET)
  -> registered launcher (Launcher.Supervision + ProcessManagement)
  -> Locale Emulator or NoRegionLoader
  -> game process
```

The plugin reads the game's `[Launcher]` Feature and File action and starts `LauncherSupervisor.exe --executable <game> --launcher <name> [-- <arguments>]`. The supervisor resolves an explicitly registered launcher, supervises the game until it exits and returns exit code `0` or `1`. Playnite tracks playtime for the supervisor's lifetime.

Playnite APIs are isolated to the plugin. The supervisor and launcher projects do not depend on Playnite.

## Requirements

- Windows
- [.NET SDK 10](https://dotnet.microsoft.com/download) for the supervisor, launchers, and tests
- Playnite 6.x to use the plugin (`PlayniteSDK` 6.16.0)
- Locale Emulator and/or NoRegionLoader when using those launch strategies

## Quick start

Clone the repository and build the solution:

```powershell
git clone <repository-url> "Playnite VN Manager"
cd "Playnite VN Manager"
dotnet build .\VNManager\Launcher.sln
```

After installing the plugin, open **Extensions > VN Manager > Configurações...** in Playnite and set the tools before launching a game. The page has one tab per subject: automatic import, installation folders, disk images, launchers, processes and logs.

The page edits these JSON files, installed beside `LauncherSupervisor.exe`; the repository copies hold the initial values:

- `VNManager/LauncherSupervisor/Configuration/locale-emulator.json` — Locale Emulator executable and profile.
- `VNManager/LauncherSupervisor/Configuration/no-region-loader.json` — absolute path to `NoRegion Loader.exe`.
- `VNManager/LauncherSupervisor/Configuration/process-management.json` — monitored executables, start timeouts, and cleanup rules.
- `VNManager/LauncherSupervisor/Configuration/logging.json` — maximum number of daily shared log files (`MaxLogFiles`, default `14`).

The checked-in tool paths are examples. Do not commit local installation paths or game-specific configuration.

### Shared installation protocol verification

`PlayniteInstallation` and `PlaynitePlugin` consume `VNInstallation.Protocol`
through the `VNInstallationProtocolVersion` property and the local feed resolved by
`Directory.Build.props` (the repositories must sit side by side). Package
versioning, compatibility, and cross-repository gate ownership belong to the
Protocol repository. Run its non-deploying gate from the protocol checkout:

```powershell
pwsh -File "F:\Playnite Integration\Playnite VN Protocol\scripts\verify-consumers.ps1" `
  -ProtocolRoot "F:\Playnite Integration\Playnite VN Protocol" `
  -OrchestratorRoot "F:\Playnite Integration\Playnite VN Installer" `
  -PlayniteIntegrationRoot "F:\Playnite Integration\Playnite VN Manager"
```

The plugin validation artifact is written to `artifacts\plugin-release` in this
repository, and the Orchestrator publish is written to its own repository-local
`artifacts\orchestrator-publish` folder. No installed Playnite files are
modified. This repository owns Playnite integration, launcher supervision, and
the install dialogs; the protocol repository owns the shared wire contracts and
transport; the Orchestrator owns the headless installation workflow. The gate can
use `-SkipIntegrationFixtures` when the process-fixture runner is intentionally
excluded from a local check.

### Portable destination preflight lifecycle

For portable archives, the Orchestrator inspects the default destination before
it extracts to staging. A new or empty default proceeds without the new dialog;
an existing non-empty destination needs explicit merge confirmation. Staging
and the source archive are excluded from that check. The plugin keeps only one active install per `PlayniteGameId` while
allowing different games to proceed independently. A cancellation immediately
sends its correlated transport signal and the game remains active until local
cancellation completes. A success, cancellation, or terminal failure releases
the game so it can be installed again.

This portable-only rule does not change directory ownership for ISO or
external-installer flows. Automated gates validate consumer compatibility; the
Playnite dialog and real-library checkpoint remain a separate manual test.

### Import archives

**Extensions > VN Manager** has two commands. Both ask for the folder, the extensions and whether to include subfolders:

- **Importar arquivos...** creates an uninstalled game for each archive that is not in the library yet. It also brings back games that were deleted.
- **Atualizar caminhos...** updates the archive path of uninstalled games that have the same name.

A multipart archive counts as one game.

The **Importação** tab of the settings page turns on the automatic import, which looks for new archives in the listed folders every time Playnite opens. It has its own folders and file types, apart from the ones of the window. A notification appears only when there are new games or a problem.

Imported archives are listed in `imported-archives.json`, in the plugin data folder. Each one is identified by its size, first 64 KB and last 64 KB, and linked to the id of its game:

- a renamed game is not imported again;
- two copies of the same archive count as one game;
- an archive that moved updates the path of its uninstalled game;
- a deleted game only returns through **Importar arquivos...**.

### Configure a Playnite game

Add exactly one feature to the game in Playnite:

```text
[Launcher] Locale Emulator
```

or:

```text
[Launcher] NoRegionLoader
```

The name after `[Launcher]` is a logical launcher identifier, not a file path. Available identifiers are registered in `HostComposition` and are matched case-insensitively.

Games installed through the VN Install Orchestrator get `[Launcher] Locale Emulator` automatically when the source archive file name contains Japanese characters (Hiragana, Katakana or Kanji) and the game has no `[Launcher]` feature yet. An existing `[Launcher]` feature is never replaced.

### Build the Playnite plugin

The plugin package includes the published supervisor output. Publish the supervisor first, then build the plugin in Release mode:

```powershell
dotnet publish .\VNManager\LauncherSupervisor\LauncherSupervisor.csproj -c Release
dotnet build .\VNManager\PlaynitePlugin\PlaynitePlugin.csproj -c Release
```

Copy the resulting plugin build output, including its dependency files and `extension.yaml`, to the Playnite extensions directory. Deploy the complete output set together; copying a single DLL is not supported.

To build and deploy over an installed copy in one step, close Playnite and
`VNInstallOrchestrator` first:

```powershell
.\scripts\Publish-Extension.ps1          # add -WhatIf to preview
```

The publisher validates the plugin and supervisor outputs before it changes the
installation. It then creates and SHA-256-verifies a fixed backup at
`%APPDATA%\Playnite\VNManager-backups\8f9dc537-f997-47f1-b4de-7f8232a448b1`,
including a `snapshot.sha256.json` manifest. A previous fixed backup is archived
before it is replaced. The publish overlay never deletes files and preserves an
existing `Configuration\*.json`.

To restore that verified backup, again with Playnite and the Orchestrator closed:

```powershell
.\scripts\Rollback-Extension.ps1         # add -WhatIf to preview
```

Rollback revalidates the manifest, saves the current deployment under the same
backup root as a timestamped safety copy, and then restores the extension and
plugin data directories exactly.

## Process monitoring and cleanup

`process-management.json` determines which processes may be observed and which resources may be cleaned up. `monitorProcesses` are checked during the configured `preferredProcessDetectionWindowSeconds` before accepting the requested executable. This lets Playnite-Integration track a real engine started by a short-lived launcher.

Cleanup is deliberately opt-in:

- `globalCleanupProcesses` and `globalCleanupServices` apply to all monitored executions.
- An item in `executables` may define its own cleanup processes and services.
- Cancellation only stops supervision. It does **not** close the game.

Services may require elevation to stop. Configure only resources the launcher owns.

## Development

The solution is at `VNManager/Launcher.sln`.

```powershell
# Build every project
dotnet build .\VNManager\Launcher.sln

# Run the test suites
dotnet run --project .\VNManager\Tests\Tests.csproj
dotnet run --project .\VNManager\PlaynitePlugin.Tests\PlaynitePlugin.Tests.csproj
dotnet run --project .\VNManager\PlayniteInstallation.Tests\PlayniteInstallation.Tests.csproj
```

The `Tests` suite includes Windows process-integration fixtures. It cleans up its `VnTest*` helper processes, but do not interrupt it midway unless necessary.

## Repository layout

```text
VNManager/
  Abstractions/                Shared request, result, error codes, and launcher contracts
  Host/                        Composition library: configuration loading and launcher registry
  LauncherSupervisor/          Executable started by the plugin, with Configuration/*.json
  Supervision/                 Launcher.Supervision: lifecycle shared by tool-based launchers
  LocaleEmulator/              Locale Emulator launcher
  NoRegionLoader/              NoRegionLoader launcher
  ProcessManagement/           Monitoring and explicit cleanup
  Logging/                     Structured text logging
  PlaynitePlugin/              Playnite 6 generic plugin (launch, install, import and settings)
  PlayniteInstallation/        Install workflow, archive import and configuration rules
  Tests/                       xUnit tests and process integration coverage
  TestAssets/                  VnTest* process fixtures
  PlaynitePlugin.Tests/        Plugin and screen tests
  PlayniteInstallation.Tests/  Install, import and configuration tests
docs/                          Architecture, contracts, design decisions, and launcher scope
```

## Further documentation

- [Architecture](docs/ARCHITECTURE.md)
- [Launcher resolution](docs/LAUNCHER_RESOLUTION.md)
- [Launcher scope](docs/LAUNCHER_SCOPE.md)
- [Launcher contract](docs/Launcher%20Contract.md)
- [Design decisions](docs/DECISIONS.md)
- [Logging](docs/logging.md)

## License

This project is licensed under the [GNU GPL v3.0](LICENSE).
