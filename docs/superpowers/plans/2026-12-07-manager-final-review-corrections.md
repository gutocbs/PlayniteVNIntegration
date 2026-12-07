# VN Manager Final Review Corrections Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Corrigir afinidade de UI, ownership da versão consumida do Protocol, privacidade/retenção dos logs, warnings dos testes e documentação histórica do VN Manager sem antecipar a refatoração do coordinator.

**Architecture:** As mudanças permanecem nas fronteiras existentes: o coordinator encaminha notificações ao dispatcher, `Directory.Build.props` fixa a versão consumida, `Logging` resolve configuração/arquivo diário/retenção, e `HostComposition` fornece um único path aos componentes. O plugin continua usando o logger do Playnite; Supervisor, launchers e `ProcessManagement` compartilham o log próprio diário.

**Tech Stack:** .NET 10, .NET Framework 4.7.2/4.6.2-compatible plugin, C#, WPF, System.Text.Json, xUnit v3, PowerShell.

**Spec:** `docs/superpowers/specs/2026-12-07-final-review-corrections-design.md`

## Global Constraints

- Não refatorar nem decompor `PluginInstallWorkflowCoordinator`; aplicar somente a fronteira interna mínima aprovada.
- Somente `PlaynitePlugin` pode depender do SDK do Playnite; `PlayniteInstallation` permanece Playnite-free e `netstandard2.0`.
- Não alterar contratos, tipos, valores de enum ou versão produzida de `VNInstallation.Protocol`.
- Não misturar logs do Playnite com o arquivo próprio do Supervisor.
- Supervisor, launchers, `Launcher.Supervision` e `ProcessManagement` devem usar um único arquivo diário.
- Preservar nome do jogo e nome-base do executável; nunca registrar paths completos, diretório de trabalho ou valores de argumentos.
- `MaxLogFiles` usa default `14` e aceita `1..365`; configuração/retention/logging nunca bloqueiam o launch.
- Não criar fallback por projeto, launcher ou PID.
- Não alterar supervisão, cleanup, cancelamento, tracking, publish ou rollback fora do necessário para estes achados.
- Não executar deploy real nem apresentar gates automatizados como validação manual do Playnite.

## Review Focus

- Uma Task de dispatch faulted não pode avaliar `completed.Result` nem tocar `api.Notifications` fora do dispatcher; coberto na Tarefa 1.
- `logging.json` ausente, ilegível, malformado, com `0`, negativo ou `366` deve cair para `14` sem impedir criação do registry; coberto na Tarefa 3.
- Retenção concorrente deve tolerar arquivo excedente já removido, reparse points e uma exclusão que falha sem interromper as demais; coberto na Tarefa 3.
- Logs devem manter nomes diagnósticos, mas canários Unicode usados como diretórios/argumentos não podem aparecer no Playnite nem no arquivo do Supervisor; coberto na Tarefa 4.
- A limpeza documental não pode remover a spec ou este plano ainda ativos nem deixar links vivos para arquivos excluídos; coberto na Tarefa 6.

---

### Task 1: Dispatch Failure Through the Playnite UI Dispatcher

**Files:**
- Modify: `VNManager/PlaynitePlugin/Installation/PluginInstallWorkflowCoordinator.cs`
- Create: `VNManager/PlaynitePlugin/Properties/AssemblyInfo.cs`
- Create: `VNManager/PlaynitePlugin.Tests/PluginInstallWorkflowCoordinatorTests.cs`

**Interfaces:**
- Consumes: existing `IResultReadyUiDispatcher.BeginInvoke(Action action)`.
- Produces: internal static `HandleActivationFailure(IResultReadyUiDispatcher uiDispatcher, Action requestCancellation, Action notifyUser)` on `PluginInstallWorkflowCoordinator`.
- Preserves: `DispatchPortableConfigurationAsync`, `DispatchInstallerLaunchAsync`, correlation, pending-completion registry, and all public plugin contracts.

- [ ] **Step 1: Add failing dispatcher-order tests**

Add tests named:

- `HandleActivationFailure_requests_cancellation_before_queueing_notification`
- `HandleActivationFailure_does_not_notify_until_dispatcher_runs_action`
- `Portable_and_installer_failure_paths_delegate_to_the_same_handler`

Use a controlled dispatcher that stores the action without running it. Assert the synchronous order is `cancel`, `queue`; notification is absent until the stored action runs. Characterize both continuation branches without constructing a real Playnite window.

- [ ] **Step 2: Expose internals only to the plugin test assembly**

Add `[assembly: InternalsVisibleTo("PlaynitePlugin.Tests")]` in the new `AssemblyInfo.cs`. Do not make the helper or dispatcher public.

- [ ] **Step 3: Run the plugin tests to verify RED**

Run: `dotnet run --project VNManager/PlaynitePlugin.Tests/PlaynitePlugin.Tests.csproj --no-restore`

Expected: FAIL because `HandleActivationFailure` does not exist and the two continuations call notifications directly.

- [ ] **Step 4: Implement the minimal handler and use it from both branches**

`HandleActivationFailure` must call `requestCancellation()` and then `uiDispatcher.BeginInvoke(notifyUser)`. Each continuation checks `completed.IsFaulted` before inspecting `completed.Result`, passes `CancelLiveInstall(request, publishCancellation: true)`, and keeps its existing Portuguese notification text.

Do not move persistence/activation onto the UI thread, add retries, or restructure other coordinator methods.

- [ ] **Step 5: Run plugin tests**

Run: `dotnet run --project VNManager/PlaynitePlugin.Tests/PlaynitePlugin.Tests.csproj --no-restore`

Expected: all plugin tests PASS.

- [ ] **Step 6: Commit**

```powershell
git add VNManager/PlaynitePlugin/Installation/PluginInstallWorkflowCoordinator.cs VNManager/PlaynitePlugin/Properties/AssemblyInfo.cs VNManager/PlaynitePlugin.Tests/PluginInstallWorkflowCoordinatorTests.cs
git commit -m "fix: dispatch activation failures through Playnite UI"
```

### Task 2: Centralize the Protocol Consumer Version

**Files:**
- Modify: `Directory.Build.props`
- Modify: `VNManager/PlayniteInstallation/PlayniteInstallation.csproj`
- Modify: `VNManager/PlayniteInstallation.Tests/PlayniteInstallation.Tests.csproj`
- Modify: `VNManager/PlaynitePlugin/PlaynitePlugin.csproj`
- Modify: `VNManager/PlayniteInstallation.Tests/ProtocolConsumerTests.cs`
- Modify: `README.md`

**Interfaces:**
- Produces: MSBuild property `VNInstallationProtocolVersion` with value `1.0.0-alpha.10`.
- Preserves: three explicit direct `PackageReference` entries and local package-source resolution.
- Defers: package version production, compatibility policy, and authoritative Protocol documentation to `Playnite VN Protocol`.

- [ ] **Step 1: Add a failing consumer-source-of-truth test**

Extend `ProtocolConsumerTests` to load the repository props/projects and assert:

- `Directory.Build.props` defines exactly one `VNInstallationProtocolVersion` equal to `1.0.0-alpha.10`;
- each of the three consumer projects has one direct `VNInstallation.Protocol` reference using `$(VNInstallationProtocolVersion)`;
- no project repeats the literal version.

- [ ] **Step 2: Run PlayniteInstallation tests to verify RED**

Run: `dotnet run --project VNManager/PlayniteInstallation.Tests/PlayniteInstallation.Tests.csproj --no-restore`

Expected: FAIL because all three projects currently contain the literal.

- [ ] **Step 3: Centralize the consumed version**

Add the property to the existing unconditional `PropertyGroup` in `Directory.Build.props`; change only the `Version` attribute of the three references. Do not remove any direct reference or import files from the sibling Protocol repository.

- [ ] **Step 4: Reduce Manager README ownership**

Replace the literal-version paragraph with a short statement that consumers use `VNInstallationProtocolVersion` and that packaging/compatibility/gate ownership belongs to the Protocol repository. Keep the official gate command, but do not repeat `1.0.0-alpha.10` in prose.

- [ ] **Step 5: Run the focused suite and inspect literals**

Run:

```powershell
dotnet run --project VNManager/PlayniteInstallation.Tests/PlayniteInstallation.Tests.csproj --no-restore
rg -n "1\.0\.0-alpha\.10|1\.0\.0-alpha\.8" README.md VNManager -g "*.csproj" -g "*.md"
```

Expected: tests PASS; the current literal appears only in `Directory.Build.props` or generated/untracked artifacts excluded from the command, not in README or consumer projects.

- [ ] **Step 6: Commit**

```powershell
git add Directory.Build.props README.md VNManager/PlayniteInstallation/PlayniteInstallation.csproj VNManager/PlayniteInstallation.Tests/PlayniteInstallation.Tests.csproj VNManager/PlayniteInstallation.Tests/ProtocolConsumerTests.cs VNManager/PlaynitePlugin/PlaynitePlugin.csproj
git commit -m "build: centralize protocol consumer version"
```

### Task 3: Daily Shared Log Configuration and Retention

**Files:**
- Create: `VNManager/Logging/LoggingOptions.cs`
- Create: `VNManager/Logging/LoggingOptionsLoader.cs`
- Create: `VNManager/Logging/DailyLogFiles.cs`
- Modify: `VNManager/Logging/AppLogger.cs`
- Modify: `VNManager/Host/HostComposition.cs`
- Modify: `VNManager/LauncherSupervisor/SupervisorArguments.cs`
- Create: `VNManager/LauncherSupervisor/Configuration/logging.json`
- Create: `VNManager/Tests/LoggingOptionsLoaderTests.cs`
- Create: `VNManager/Tests/DailyLogFilesTests.cs`
- Modify: `VNManager/Tests/AppLoggerTests.cs`
- Modify: `VNManager/Tests/SupervisorArgumentsTests.cs`

**Interfaces:**
- Produces: `LoggingOptions` with `const int DefaultMaxLogFiles = 14` and `int MaxLogFiles { get; init; } = 14`.
- Produces: `LoggingOptionsLoader.LoadOrDefault(string path) -> LoggingOptions`; never throws for missing/I/O/access/JSON/semantic failures.
- Produces: `DailyLogFiles.ResolvePath(string baseLogPath, DateOnly date) -> string`.
- Produces: `DailyLogFiles.ApplyRetention(string activeLogPath, int maxLogFiles) -> LogRetentionResult` with counts only.
- Changes default `SupervisorArguments.LogPath` from `<base>/launcher.log` to `<base>/vnmanager.log`; this is a base name, not the final daily path.
- Removes: `AppLogger.TryWriteFallback` and all `<base>.<pid>.log` behavior.

- [ ] **Step 1: Add failing logging-options tests**

Cover:

- missing file returns `14`;
- valid `1` and `365` are preserved;
- malformed JSON, inaccessible file when reproducible, `0`, negative, and `366` return `14`;
- no case throws or prevents caller continuation.

- [ ] **Step 2: Add failing daily-path and retention tests**

Cover:

- `vnmanager.log` plus `2026-12-07` resolves to `vnmanager-2026-12-07.log`;
- `custom.log` resolves to `custom-2026-12-07.log` in the same directory;
- below/exactly the limit removes nothing;
- above the limit preserves the newest dates and reserves one slot for the active daily file even before its first write;
- limit `1` removes all older managed logs and reserves the only slot for the active file;
- invalid dates, unrelated files, subdirectories, and reparse points are untouched;
- one locked/unremovable excess file increments `Failed` while another excess file is removed;
- an excess file already removed by a simulated competing cleanup is tolerated.

Use shuffled last-write timestamps to prove ordering comes from the filename date. Skip only platform-specific denial/reparse assertions that cannot be reproduced deterministically.

- [ ] **Step 3: Replace the fallback test with fail-silent behavior**

In `AppLoggerTests`, replace `Write_FallsBackToBaseDirectory_When_LogPathHasNoDirectory` with `Write_discards_failure_without_creating_pid_fallback`. Assert the logger does not throw and no `<base>.<pid>.log` is created. Preserve the existing escaping test.

- [ ] **Step 4: Update the SupervisorArguments default test**

Change the exact expected base path to `C:\Plugin\vnmanager.log`; keep custom `--log` parsing behavior unchanged.

- [ ] **Step 5: Run the launcher/core suite to verify RED**

Run: `dotnet run --project VNManager/Tests/Tests.csproj --no-restore`

Expected: FAIL on missing logging options/daily retention and old default/fallback behavior.

- [ ] **Step 6: Implement options and exact daily-name policy**

`LoadOrDefault` deserializes with the repository's existing JSON conventions, validates `1..365`, and returns a new default instance for every expected failure. `ResolvePath` uses the supplied base stem/extension and invariant `yyyy-MM-dd`. `ApplyRetention` enumerates only the containing directory without recursion, accepts only exact `<stem>-yyyy-MM-dd<extension>` files, ignores reparse points, reserves the active path as one retained slot even when the file does not exist yet, and catches deletion failures per file.

- [ ] **Step 7: Remove PID fallback from `AppLogger`**

Keep one write attempt and the outer catch. Delete `TryWriteFallback`; do not add retry loops, alternate directories, or secondary files.

- [ ] **Step 8: Wire one daily path in `HostComposition`**

At the start of `CreateRegistry`:

1. load `logging.json` from `configurationDirectory`;
2. resolve the final daily path once from the passed base log path and local current date;
3. apply retention best-effort;
4. capture that same daily path in `CreateSupervision` so every `AppLogger` instance uses it.

Do not give each registration/component its own path. Retention failure must be swallowed by `DailyLogFiles` or the composition boundary so registry creation continues.

- [ ] **Step 9: Add the deployed default config**

Create `logging.json` containing only `{ "MaxLogFiles": 14 }`. The existing `Configuration\*.json` item in `LauncherSupervisor.csproj` must copy it; do not add a redundant project item.

- [ ] **Step 10: Run the launcher/core suite**

Run: `dotnet run --project VNManager/Tests/Tests.csproj --no-restore`

Expected: all tests PASS and no PID fallback file remains.

- [ ] **Step 11: Commit**

```powershell
git add VNManager/Logging VNManager/Host/HostComposition.cs VNManager/LauncherSupervisor/SupervisorArguments.cs VNManager/LauncherSupervisor/Configuration/logging.json VNManager/Tests/AppLoggerTests.cs VNManager/Tests/LoggingOptionsLoaderTests.cs VNManager/Tests/DailyLogFilesTests.cs VNManager/Tests/SupervisorArgumentsTests.cs
git commit -m "feat: add shared daily log retention"
```

### Task 4: Preserve Diagnostic Names Without Logging Paths or Arguments

**Files:**
- Modify: `VNManager/PlaynitePlugin/Launching/SupervisorPlayAction.cs`
- Modify: `VNManager/PlaynitePlugin/VnManagerPlugin.cs`
- Modify: `VNManager/PlaynitePlugin.Tests/SupervisorPlayActionTests.cs`
- Modify: `VNManager/Supervision/SupervisedLaunch.cs`
- Modify: `VNManager/Tests/TestDoubles.cs`
- Modify: `VNManager/Tests/LocaleEmulatorLauncherTests.cs`

**Interfaces:**
- Produces: internal `SupervisorPlayAction.BuildDiagnosticMessage(Guid gameId, string gameName, string launcherName, string executablePath, string? arguments) -> string`.
- Preserves: `BuildArguments`, actual executable path/arguments passed to the supervisor, launcher selection, and process behavior.
- Changes logged supervisor field from `Executable` to `ExecutableName = Path.GetFileName(request.Executable)`.

- [ ] **Step 1: Add failing safe plugin-message tests**

In `SupervisorPlayActionTests`, assert `BuildDiagnosticMessage`:

- includes sanitized game name, `GameId`, logical launcher, and executable basename;
- includes only `ArgumentsPresent=true|false`;
- replaces CR/LF in names with escaped single-line text;
- excludes supervisor path, parent directories, and argument canaries, including Unicode canaries.

- [ ] **Step 2: Add failing supervisor-log characterization**

Add a recording `IAppLogger` test double and one focused launcher test that drives `SupervisedLaunch`. Assert the command-start event contains process ID and `ExecutableName`, but not the absolute executable path or argument values. For exception paths, assert diagnostics keep stable message/exception type while omitting `exception.Message` and stack trace; returned `LaunchResult` behavior remains unchanged.

- [ ] **Step 3: Run plugin and launcher suites to verify RED**

Run:

```powershell
dotnet run --project VNManager/PlaynitePlugin.Tests/PlaynitePlugin.Tests.csproj --no-restore
dotnet run --project VNManager/Tests/Tests.csproj --no-restore
```

Expected: FAIL because plugin logs contain full supervisor/executable/argument strings and supervisor logs contain the absolute executable plus raw exception details.

- [ ] **Step 4: Build the plugin diagnostic message from safe fields**

Use the pure helper in the existing `SupervisorPlayAction` boundary. In `VnManagerPlugin`, retain game name, game ID, launcher and basename; remove full `Supervisor`, `Executable`, and `Arguments` values. The missing-supervisor error must describe the missing deployed component without interpolating its absolute path.

- [ ] **Step 5: Restrict supervisor diagnostics**

In `SupervisedLaunch`, log basename only. Replace raw `Error`/`StackTrace` diagnostic fields with `ExceptionType` and existing stable error context/codes; do not change the user-facing `LaunchResult` message in this task.

Process names already normalized to basenames remain allowed. Do not remove service/process names needed to diagnose explicit cleanup rules.

- [ ] **Step 6: Audit live logging call sites**

Run:

```powershell
rg -n -i "Supervisor='|Executable='|Arguments='|\[\"Executable\"\]|\[\"StackTrace\"\]|exception\.ToString\(\)" VNManager -g "*.cs" -g "!**/Tests/**"
```

Expected: no live logging interpolation of full supervisor/executable/argument paths or stack traces. Matches in process-launch construction are not logging and must not be changed.

- [ ] **Step 7: Run plugin and launcher suites**

Run the two commands from Step 3.

Expected: both suites PASS.

- [ ] **Step 8: Commit**

```powershell
git add VNManager/PlaynitePlugin/Launching/SupervisorPlayAction.cs VNManager/PlaynitePlugin/VnManagerPlugin.cs VNManager/PlaynitePlugin.Tests/SupervisorPlayActionTests.cs VNManager/Supervision/SupervisedLaunch.cs VNManager/Tests/TestDoubles.cs VNManager/Tests/LocaleEmulatorLauncherTests.cs
git commit -m "fix: keep sensitive paths out of launcher logs"
```

### Task 5: Propagate xUnit Cancellation Tokens

**Files:**
- Modify: `VNManager/PlayniteInstallation.Tests/OrchestratorDispatchServiceTests.cs`

**Interfaces:**
- Consumes: `TestContext.Current.CancellationToken`.
- Preserves: existing timeout durations, signaling order, assertions, and all production code.

- [ ] **Step 1: Characterize the current warning**

Run: `dotnet build VNManager/PlayniteInstallation.Tests/PlayniteInstallation.Tests.csproj --no-restore --nologo`

Expected: build succeeds with exactly the two known `xUnit1051` warnings at the blocking waits.

- [ ] **Step 2: Add the runner token to the two waits**

Use the compatible cancellation-aware overload/equivalent for the two existing wait sites. Do not change timeout values or rewrite the surrounding concurrency test.

- [ ] **Step 3: Run the focused suite and build**

Run:

```powershell
dotnet run --project VNManager/PlayniteInstallation.Tests/PlayniteInstallation.Tests.csproj --no-restore
dotnet build VNManager/PlayniteInstallation.Tests/PlayniteInstallation.Tests.csproj --no-restore --nologo
```

Expected: all tests PASS and neither `xUnit1051` warning remains.

- [ ] **Step 4: Commit**

```powershell
git add VNManager/PlayniteInstallation.Tests/OrchestratorDispatchServiceTests.cs
git commit -m "test: propagate xunit cancellation tokens"
```

### Task 6: Remove Completed Development Documents and Update Current Logging Docs

**Files:**
- Delete: `docs/FINAL-REVIEW.md`
- Delete: `docs/FINAL-REVIEW-2026-12-02.md`
- Delete: `docs/superpowers/plans/2026-10-13-vn-orchestrator-portable-rar-implementation.md`
- Delete: `docs/superpowers/plans/2026-10-19-vn-manager-cleanup.md`
- Delete: `docs/superpowers/plans/2026-10-20-vn-manager-installation-cleanup.md`
- Delete: `docs/superpowers/plans/2026-12-01-forwardable-archive-sources.md`
- Delete: `docs/superpowers/specs/2026-10-13-vn-orchestrator-portable-rar-design.md`
- Delete: `docs/superpowers/specs/2026-10-19-vn-manager-cleanup-design.md`
- Delete: `docs/superpowers/specs/2026-12-01-forwardable-archive-sources-design.md`
- Modify: `docs/logging.md`
- Modify: `docs/Launcher Contract.md`
- Modify: `README.md`

**Interfaces:**
- Preserves: current architecture, decisions, launcher resolution/scope, design principles, the approved 2026-12-07 spec, and this active plan.
- Produces: current documentation of the single daily log, `logging.json`, permitted fields, no PID fallback, and count-based retention.

- [ ] **Step 1: Remove exactly the approved historical artifacts**

Delete the listed tracked files and the two untracked final-review reports. Do not delete:

- `docs/superpowers/specs/2026-12-07-final-review-corrections-design.md`;
- `docs/superpowers/plans/2026-12-07-manager-final-review-corrections.md`.

- [ ] **Step 2: Update only current operational documentation**

In `docs/logging.md`, replace `launcher.log`, fallback and “future retention” text with the implemented daily/shared/configured policy and permitted/prohibited fields. In `Launcher Contract.md`, document `--log` as a base path whose default is `<supervisor>/vnmanager.log` and whose effective file is daily. In README, keep the concise Protocol ownership text from Task 2 and update only logging/configuration references needed by the new file.

Do not copy implementation history into current docs.

- [ ] **Step 3: Verify links and removed references**

Run:

```powershell
rg -n "FINAL-REVIEW|2026-10-13-vn-orchestrator|2026-10-19-vn-manager|2026-10-20-vn-manager|2026-12-01-forwardable|launcher\.log|launcher\.<pid>" README.md AGENTS.md docs VNManager -g "*.md" -g "*.cs"
```

Expected: no live reference to removed artifacts or old log behavior. Historical strings inside the active approved spec/plan are allowed only where they explicitly describe a removal or prior behavior.

- [ ] **Step 4: Verify the retained documentation set**

Confirm these files still exist: `ARCHITECTURE.md`, `DECISIONS.md`, `Launcher Contract.md`, `LAUNCHER_RESOLUTION.md`, `LAUNCHER_SCOPE.md`, `logging.md`, `Principios de Design.md`, the current spec, and this plan.

- [ ] **Step 5: Commit**

```powershell
git add -A docs README.md
git commit -m "docs: remove completed development artifacts"
```

### Task 7: Full Automated Validation

**Files:**
- No production changes expected.
- Modify only task-owned tests/docs if a gate exposes a defect within the approved scope.

**Interfaces:**
- Consumes: all Tasks 1-6.
- Produces: fresh validation evidence without claiming real Playnite/runtime coverage.

- [ ] **Step 1: Run all three executable test suites**

Run:

```powershell
dotnet run --project VNManager/Tests/Tests.csproj --no-restore
dotnet run --project VNManager/PlaynitePlugin.Tests/PlaynitePlugin.Tests.csproj --no-restore
dotnet run --project VNManager/PlayniteInstallation.Tests/PlayniteInstallation.Tests.csproj --no-restore
```

Expected: all discovered tests PASS; report exact counts. Do not interrupt the process suite.

- [ ] **Step 2: Confirm no test process remains and build Debug**

Run:

```powershell
Get-Process -Name 'VnTest*' -ErrorAction SilentlyContinue
dotnet build VNManager/Launcher.sln --no-restore --nologo
```

Expected: no `VnTest*` process and build succeeds with zero new warnings, including no `xUnit1051`.

- [ ] **Step 3: Validate Release outputs**

Run:

```powershell
dotnet publish VNManager/LauncherSupervisor/LauncherSupervisor.csproj -c Release --no-restore --nologo
dotnet build VNManager/PlaynitePlugin/PlaynitePlugin.csproj -c Release --no-restore --nologo
```

Expected: both exit 0; the published Supervisor output contains `Configuration/logging.json`.

- [ ] **Step 4: Run publish and rollback fixture tests**

Run:

```powershell
pwsh -NoProfile -File scripts/Publish-Extension.Tests.ps1
pwsh -NoProfile -File scripts/Rollback-Extension.Tests.ps1
```

Expected: both scripts exit 0 and touch only temporary fixtures.

- [ ] **Step 5: Run the official cross-consumer gate**

From the Manager repository, run:

```powershell
pwsh -NoProfile -File '..\Playnite VN Protocol\scripts\verify-consumers.ps1' `
  -ProtocolRoot '..\Playnite VN Protocol' `
  -OrchestratorRoot '..\Playnite VN Installer' `
  -PlayniteIntegrationRoot '.'
```

Expected: exit code 0. If restore/feed access is unavailable, report that limitation separately; do not treat local unit tests as cross-consumer proof.

- [ ] **Step 6: Run final static checks**

Run:

```powershell
git diff --check
git status --short
rg -n -i "Supervisor='|Executable='|Arguments='|\[\"Executable\"\]|\[\"StackTrace\"\]" VNManager -g "*.cs" -g "!**/Tests/**"
rg -n "FINAL-REVIEW|2026-10-13-vn-orchestrator|2026-10-19-vn-manager|2026-10-20-vn-manager|2026-12-01-forwardable" README.md AGENTS.md docs -g "*.md"
```

Expected: diff check passes; status contains only intended implementation state; sensitive logging patterns are absent; removed-document references occur only in this active plan/spec where the cleanup is specified.

- [ ] **Step 7: Record manual validation still outstanding**

The execution summary must explicitly leave these unverified: real Playnite dispatcher affinity, actual game launch after activation failure, concurrent real-install log behavior, and real publish/rollback. Do not create an empty validation commit.
