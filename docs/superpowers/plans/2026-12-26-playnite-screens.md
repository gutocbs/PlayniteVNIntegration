# Telas de importação e configurações: plano de implementação

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Importar Visual Novels e configurar o plugin por telas do Playnite, sem o script PowerShell e sem editar JSON.

**Architecture:** As regras ficam em `PlayniteInstallation`, sem Playnite: busca de arquivos, importação, leitura, validação e gravação das configurações. `PlaynitePlugin` tem o menu, a janela, a página `ISettings` e o acesso à biblioteca. A página edita os JSON que o `LauncherSupervisor` e o Installer já leem.

**Tech Stack:** C#, `netstandard2.0` (`PlayniteInstallation`), .NET Framework 4.6.2 e WPF (`PlaynitePlugin`), PlayniteSDK 6.16.0, System.Text.Json 8.0.5 (já trazido pelo Protocol), xUnit v3.

**Spec:** `docs/superpowers/specs/2026-12-26-playnite-screens-design.md`; prévias em `docs/superpowers/specs/2026-12-26-playnite-screens/`.

## Global Constraints

- Trabalhar na branch `feature/playnite-screens`, criada de `feature/alpha12-alignment`, sem push nem merge. Não publicar no Playnite nem alterar a pasta `Playnite VN Importer`: ela está ativa no Playnite de Guto.
- Nenhum projeto ou pacote novo. `PlayniteInstallation` não referencia o Playnite SDK. Installer e Protocol não mudam.
- Textos da interface em português. Usar as frases da especificação e das prévias literalmente.
- Antes das tarefas 5 e 6, usar a skill `frontend-design`. Cores e estilos vêm do tema (`DynamicResource`), sem cor fixa nem estilo próprio para controles padrão.
- Log do plugin sem caminho completo: registrar só o nome do arquivo.
- Caminhos abaixo são relativos a `VNManager/`. Testes: `dotnet run --project <projeto de teste> -- -class "<classe>"`; sem `-class`, roda a suíte. A suíte `Tests` não pode ser interrompida.

## Review Focus

1. Programa configurado, mas não instalado (ex.: VirtualCloneDrive): salvar outra aba funciona. Tarefa 4.
2. Pasta com acentos ou japonês: o caminho volta igual depois de gravar e ler. Tarefa 3.
3. Mesmo nome de jogo em duas subpastas: só um jogo é criado. Tarefa 2.
4. Texto em campo numérico ("abc", "2,5", vazio): a tela mostra erro e não mantém em silêncio o valor antigo. Tarefa 4.
5. JSON alterado por fora com a página aberta: salvar mantém os campos que o usuário não mudou na tela. Tarefa 3.

---

### Task 1: Busca e agrupamento de arquivos

**Files:**
- Create: `PlayniteInstallation/Importing/ArchiveImportOptions.cs`, `PlayniteInstallation/Importing/ArchiveDiscovery.cs`
- Test: `PlayniteInstallation.Tests/ArchiveDiscoveryTests.cs`

**Interfaces:**
- Produces (`VnManager.PlayniteInstallation.Importing`):
  - `sealed record ArchiveImportOptions(string Folder, bool IncludeZip, bool IncludeRar, bool IncludeSevenZip, bool IncludeSubfolders)`
  - `string? ArchiveImportOptions.Validate(Func<string, bool> directoryExists)`: mensagem de erro ou `null`
  - `sealed record ArchiveCandidate(string GameName, string InstallPath)`
  - `sealed record ArchiveDiscoveryResult(int FileCount, IReadOnlyList<ArchiveCandidate> Candidates)`
  - `static ArchiveDiscoveryResult ArchiveDiscovery.Find(ArchiveImportOptions options, CancellationToken cancellationToken)`

- [ ] **Step 1: Escrever os testes**, com arquivos vazios em pasta temporária. Portar de `VNArchiveImporter.Tests.ps1` (linhas 130 a 224) e acrescentar os filtros:

| Teste | Arquivos | Resultado (`GameName` → arquivo) |
| --- | --- | --- |
| `Rar_parts_use_the_lowest_part` | `Game.part02.rar`, `Game.part01.rar` | `Game` → `Game.part01.rar` |
| `Equal_part_numbers_use_path_order` | `Game.part1.rar`, `Game.part01.rar` | `Game` → `Game.part01.rar` |
| `Classic_zip_prefers_the_zip_file` | `Game.z01`, `Game.z02`, `Game.zip` | `Game` → `Game.zip` |
| `Gapped_parts_use_the_lowest_available` | `Classic.z01`, `Classic.z03`, `Numbered.zip.001`, `Numbered.zip.003`, `Seven.7z.002`, `Seven.7z.004` | `Classic.z01`, `Numbered.zip.001`, `Seven.7z.002` |
| `Grouping_ignores_case` | `CaseGame.part02.rar`, `casegame.PART01.RAR` | um candidato → `casegame.PART01.RAR` |
| `Folder_and_format_keep_groups_separate` | mesmo prefixo em duas pastas e dois formatos | quatro candidatos |
| `Out_of_range_rar_part_is_a_simple_archive` | `Huge.part9223372036854775808.rar`, `Huge.z9223372036854775808` | só `Huge.part9223372036854775808` |
| `Format_filter_includes_its_parts` (Theory) | `A.zip`, `B.z01`, `C.zip.001`, `D.rar`, `E.part1.rar`, `F.7z`, `G.7z.001` | zip: A, B, C; rar: D, E; 7z: F, G |
| `Subfolders_are_optional` | `Root.zip`, `sub\Child.zip` | desmarcado: `Root`; marcado: ambos |
| `Hidden_entries_are_ignored` | arquivo oculto e pasta oculta com `.zip` | nenhum |
| `Cancellation_stops_the_search` | token já cancelado | `OperationCanceledException` |
| `Missing_folder_throws` | pasta inexistente | `DirectoryNotFoundException` |

`FileCount` conta todos os arquivos dos formatos marcados, inclusive partes. Candidatos saem em ordem ordinal de `InstallPath`, sem diferenciar maiúsculas.

Testes de `Validate`:

```csharp
Assert.Equal("Selecione uma pasta.", Options(folder: "").Validate(_ => true));
Assert.Equal("A pasta selecionada não existe.", Options().Validate(_ => false));
Assert.Equal("Marque ao menos uma extensão.", Options(zip: false, rar: false, sevenZip: false).Validate(_ => true));
Assert.Null(Options().Validate(_ => true));
```

- [ ] **Step 2: Rodar** `dotnet run --project VNManager/PlayniteInstallation.Tests/PlayniteInstallation.Tests.csproj -- -class "VnManager.PlayniteInstallation.Tests.ArchiveDiscoveryTests"`. Esperado: não compila, tipos inexistentes. Usar o namespace dos testes vizinhos, se for outro.
- [ ] **Step 3: Implementar.** Reproduzir `Get-VNArchiveCandidates`, com os mesmos quatro padrões e `[0-9]` no lugar de `\d`. Percorrer as pastas manualmente: ignorar entradas `Hidden` ou `System`, não entrar em `ReparsePoint` e checar o token por entrada. Pasta sem acesso interrompe a busca, como hoje.
- [ ] **Step 4: Rodar os testes.** Esperado: todos passam.
- [ ] **Step 5: Commit** `feat: discover visual novel archives in the plugin`

### Task 2: Regras de importação e atualização

**Files:**
- Create: `PlayniteInstallation/Importing/ArchiveImportService.cs`, `PlayniteInstallation/Importing/ArchiveImportSummary.cs`
- Test: `PlayniteInstallation.Tests/ArchiveImportServiceTests.cs`

**Interfaces:**
- Consumes: `ArchiveDiscoveryResult`, `ArchiveCandidate` (tarefa 1)
- Produces:
  - `sealed record LibraryGame(Guid Id, bool IsInstalled)`
  - `interface IArchiveGameLibrary { IReadOnlyList<LibraryGame> FindByName(string name); void AddUninstalled(string name, string archivePath); void UpdateInstallDirectory(Guid gameId, string archivePath); }`; `FindByName` não diferencia maiúsculas
  - `sealed class ArchiveImportService(IArchiveGameLibrary library, Action<ArchiveCandidate, Exception> reportFailure)`, com `ImportSummary Import(ArchiveDiscoveryResult discovery)` e `UpdateSummary UpdatePaths(ArchiveDiscoveryResult discovery)`
  - `sealed record ImportSummary(int Found, int Imported, int Skipped, int Failed)` e `sealed record UpdateSummary(int Found, int Updated, IReadOnlyList<string> NotFound, IReadOnlyList<string> Duplicates, IReadOnlyList<string> AlreadyInstalled, int Failed)`, ambos com `string ToMessage()`

- [ ] **Step 1: Escrever os testes** com uma biblioteca em memória:
  - `Import_adds_new_games_and_skips_existing_names`: existente `game`, candidatos `Game` e `New`; `Imported == 1`, `Skipped == 1`.
  - `Import_creates_one_game_for_a_name_found_in_two_folders`: `Imported == 1`, `Skipped == 1`.
  - `Import_continues_after_a_failure`: o primeiro `AddUninstalled` lança; `Failed == 1`, `Imported == 1`, `reportFailure` chamado uma vez.
  - `Update_changes_only_a_single_uninstalled_match`: um pendente, um instalado, um nome duplicado (com um deles instalado) e um ausente; só o pendente é atualizado e cada lista tem um nome.
  - `Update_continues_after_a_failure`: mesmo critério da importação.
  - Mensagens completas:

```csharp
Assert.Equal("Importação concluída.\n\nEncontrados: 4\nImportados: 2\nIgnorados: 1\nFalhas: 1",
    new ImportSummary(4, 2, 1, 1).ToMessage());
Assert.Equal("Atualização concluída.\n\nArquivos encontrados: 4\nAtualizados: 1\nNão encontrados: 1\nNomes duplicados: 1\nIgnorados (já instalados): 1\nFalhas: 0\n\nNão encontrados:\nA\n\nDuplicados:\nB\n\nJá instalados:\nC",
    new UpdateSummary(4, 1, ["A"], ["B"], ["C"], 0).ToMessage());
```

- [ ] **Step 2: Rodar a classe.** Esperado: não compila.
- [ ] **Step 3: Implementar.** Consultar `FindByName` a cada candidato, sem cache.
- [ ] **Step 4: Rodar a classe.** Esperado: passa.
- [ ] **Step 5: Commit** `feat: add archive import and path update rules`

### Task 3: Leitura e gravação das configurações

**Files:**
- Create: `PlayniteInstallation/Configuration/PluginConfigurationValues.cs`, `PlayniteInstallation/Configuration/PluginConfigurationStore.cs`, `PlayniteInstallation/Configuration/LocaleEmulatorProfiles.cs`
- Modify: `Tests/Tests.csproj` (referência a `PlayniteInstallation`)
- Test: `PlayniteInstallation.Tests/PluginConfigurationStoreTests.cs`, `PlayniteInstallation.Tests/LocaleEmulatorProfilesTests.cs`, `Tests/PluginConfigurationCompatibilityTests.cs`

**Interfaces:**
- Produces (`VnManager.PlayniteInstallation.Configuration`):
  - `sealed class PluginConfigurationValues : INotifyPropertyChanged`, com `Clone()`. Propriedades `string`, para que a tela valide o texto digitado: `StagingRoot`, `PortableLibraryRoot`, `InstallerLogDays`, `VirtualCloneDriveExecutable`, `MountTimeoutSeconds`, `AutoPlayWindowSeconds`, `LocaleEmulatorExecutable`, `LocaleEmulatorProfileId`, `NoRegionLoaderExecutable`, `MonitorProcesses`, `GameStartTimeoutSeconds`, `MonitorWindowSeconds`, `CleanupProcesses`, `CleanupServices`, `LauncherLogDays`. As três listas têm um item por linha. Também `ObservableCollection<ExecutableRuleValues> ExecutableRules`
  - `sealed class ExecutableRuleValues : INotifyPropertyChanged`, com `Name`, `TimeoutSeconds`, `CleanupProcesses`, `CleanupServices` (`string`; listas separadas por vírgula)
  - `sealed record ConfigurationSnapshot(PluginConfigurationValues Values, IReadOnlyCollection<string> MissingFiles, IReadOnlyCollection<string> InvalidFiles)`, com nomes de arquivo como `disk-image.json`
  - `sealed record ConfigurationSaveResult(IReadOnlyList<string> Saved, IReadOnlyList<string> Skipped, IReadOnlyDictionary<string, Exception> Failures)`
  - `sealed class PluginConfigurationStore(string settingsPath, string configurationDirectory)`, com `ConfigurationSnapshot Load()` e `ConfigurationSaveResult Save(ConfigurationSnapshot original, PluginConfigurationValues edited, Func<string, bool> confirmReplacingInvalidFile)`
  - `sealed record LocaleEmulatorProfile(string Id, string Name)` e `static IReadOnlyList<LocaleEmulatorProfile> LocaleEmulatorProfiles.Read(string executablePath)`

Correspondência com os arquivos:

| Arquivo | Campos | Padrão se ausente |
| --- | --- | --- |
| `settings.json` | `StagingRoot`, `PortableLibraryRoot`, `MaxLogFiles` | vazio, vazio, 14 |
| `disk-image.json` | `VirtualCloneDriveExecutable`, `MountReadinessTimeout`, `AutoPlayObservationWindow` (`TimeSpan`) | vazio, 30, 3; ao criar, `ReadinessPollInterval` = `00:00:00.250` |
| `locale-emulator.json` | `localeEmulatorExecutable`, `profileId` | vazio; ao criar, `pollingInterval` = `00:00:01` |
| `no-region-loader.json` | `noRegionLoaderExecutable` | vazio; ao criar, `pollingInterval` = `00:00:01` |
| `process-management.json` | `monitorProcesses`, `globalTimeout`, `preferredProcessDetectionWindowSeconds`, `globalCleanupProcesses`, `globalCleanupServices`, `executables[]` (`name`, `timeout`, `cleanupProcesses`, `cleanupServices`) | listas vazias, 120, 5 |
| `logging.json` | `MaxLogFiles` | 14 |

- [ ] **Step 1: Escrever os testes do store:**
  - `Load_reads_every_field`: arquivos iguais aos do supervisor e do Installer; conferir todos os valores.
  - `Legacy_library_root_fills_missing_folders`: `{"LibraryRoot":"K:\\Temp"}` → `K:\Temp\.vn-orchestrator-staging` e `K:\Temp`.
  - `Save_without_changes_writes_nothing`: bytes e data dos arquivos iguais, `Saved` vazio.
  - `Save_writes_only_the_changed_file_and_keeps_other_fields`: mudar NoRegionLoader; `Saved == ["no-region-loader.json"]`, `pollingInterval` e um campo desconhecido permanecem.
  - `Save_keeps_legacy_fields_in_settings`: `LibraryRoot` e `IsConfigured` permanecem.
  - `Save_updates_a_field_regardless_of_its_case_without_duplicating_it`: arquivo com `LocaleEmulatorExecutable`; depois de salvar há uma só propriedade. Em `settings.json` os nomes são exatos, porque o Installer diferencia maiúsculas nesse arquivo.
  - `Save_keeps_external_changes_to_untouched_fields`: mudar `globalTimeout` no disco entre `Load` e `Save`, editar só `MonitorProcesses`; o tempo externo permanece.
  - `Save_keeps_unknown_fields_of_an_edited_rule`: mudar o tempo de `rugp.exe`; o campo desconhecido da mesma regra permanece.
  - `Japanese_paths_round_trip`: `K:\ゲーム\ação`.
  - `Fractional_time_is_kept_when_untouched`: `00:00:02.500` aparece como `3` e não muda ao salvar outro campo.
  - `Missing_files_show_defaults_and_are_created_only_when_changed`.
  - `Invalid_file_is_reported_and_untouched_when_refused`: confirmação `false`; conteúdo igual e nome em `Skipped`.
  - `Invalid_file_is_backed_up_when_replaced`: confirmação `true`; `<arquivo>.bak` tem o conteúdo antigo.
  - `One_failed_file_does_not_stop_the_others`: arquivo somente leitura; ele aparece em `Failures`, outro alterado em `Saved`, e nenhum temporário fica na pasta.
- [ ] **Step 2: Escrever os testes de perfis:** `LEConfig.xml` com dois `Profile` (atributos `Name` e `Guid`) devolve os dois; arquivo ausente, XML inválido e caminho vazio devolvem lista vazia.
- [ ] **Step 3: Escrever o teste de compatibilidade:** gravar com o store todos os campos do Manager e ler com `LocaleEmulatorOptionsLoader`, `NoRegionLoaderOptionsLoader`, `ProcessManagementOptionsLoader` e `LoggingOptionsLoader`; os valores são iguais. Para o Installer, conferir no JSON os nomes exatos da tabela e `TimeSpan.Parse("00:00:45")` depois de gravar 45 segundos.
- [ ] **Step 4: Rodar as três classes.** Esperado: não compila.
- [ ] **Step 5: Implementar.** `Save` compara `edited` com `original.Values` campo a campo, relê o arquivo com `JsonNode` e altera só as propriedades mudadas. Regras existentes são casadas pelo nome, sem diferenciar maiúsculas. Gravar em `<arquivo>.<guid>.tmp` na mesma pasta e usar `File.Replace`, ou `File.Move` se o destino não existir. A pasta é criada quando faltar.
- [ ] **Step 6: Rodar as três classes.** Esperado: passam.
- [ ] **Step 7: Commit** `feat: read and write plugin configuration files`

### Task 4: Validação

**Files:**
- Create: `PlayniteInstallation/Configuration/PluginConfigurationValidator.cs`
- Test: `PlayniteInstallation.Tests/PluginConfigurationValidatorTests.cs`

**Interfaces:**
- Consumes: `ConfigurationSnapshot`, `PluginConfigurationValues` (tarefa 3)
- Produces: `static IReadOnlyList<string> PluginConfigurationValidator.Validate(ConfigurationSnapshot original, PluginConfigurationValues edited, Func<string, bool> fileExists, Func<bool> isInstallerRunning)`

- [ ] **Step 1: Escrever os testes.** Cada linha é um caso; a mensagem é exata:

| Condição | Mensagem |
| --- | --- |
| Pasta relativa | `Instalação > Extração temporária: informe um caminho completo.` (idem `Jogos portáteis`) |
| Só uma pasta preenchida, ou pasta vazia com `settings.json` existente | `Instalação > Jogos portáteis: informe uma pasta.` (idem `Extração temporária`) |
| Pasta alterada com o Installer aberto | `Instalação > Pastas: conclua a instalação em andamento antes de trocar as pastas.` |
| Retenção da instalação alterada, sem pastas | `Logs > Instalação: configure as pastas da instalação primeiro.` |
| Executável alterado inexistente | `Imagens de disco > VirtualCloneDrive: o arquivo não existe.` (idem `Launchers > Locale Emulator` e `Launchers > NoRegionLoader`) |
| Executável configurado e depois apagado | `Imagens de disco > VirtualCloneDrive: informe o executável.` (idem os outros dois) |
| Tempo de disco alterado com executável vazio | `Imagens de disco > VirtualCloneDrive: informe o executável.` |
| Locale Emulator ou perfil alterado, com perfil vazio | `Launchers > Perfil: escolha um perfil.` |
| Perfil alterado com executável vazio | `Launchers > Locale Emulator: informe o executável.` |
| Tempo `0`, `abc`, `2,5` ou vazio | `Processos > Tempo máximo para o jogo abrir: informe um número inteiro maior que zero.` (idem os dois tempos de disco) |
| Espera negativa ou texto | `Processos > Espera pelos processos monitorados: informe zero ou um número inteiro maior.` |
| Logs `0`, `366` ou texto | `Logs > Execução dos jogos: informe um número de 1 a 365.` (idem `Instalação`) |
| Regra sem nome | `Processos > Regras por executável: informe o nome do executável.` |
| Regra com tempo inválido | `Processos > Regras por executável: o tempo de rugp.exe deve ser um número inteiro maior que zero.` |

Casos sem erro: `Unchanged_missing_program_does_not_block_other_changes`, `Both_folders_can_stay_empty_before_first_setup`, `Installer_running_allows_other_changes`, `Rule_timeout_is_optional`, `Zero_monitor_window_is_valid`.

- [ ] **Step 2: Rodar a classe.** Esperado: não compila.
- [ ] **Step 3: Implementar.** Números com `int.TryParse(..., NumberStyles.None, CultureInfo.InvariantCulture)`. Caminho completo é `X:\...` ou `\\servidor\...`, porque `Path.IsPathFullyQualified` não existe em `netstandard2.0`. `isInstallerRunning` só é chamado se uma pasta mudou.
- [ ] **Step 4: Rodar a classe.** Esperado: passa.
- [ ] **Step 5: Commit** `feat: validate plugin configuration`

### Task 5: Menu e janela de importação

**Files:**
- Create: `PlaynitePlugin/Importing/ArchiveImportView.xaml` e `.xaml.cs`, `PlaynitePlugin/Importing/ArchiveImportDialog.cs`, `PlaynitePlugin/Importing/PlayniteArchiveGameLibrary.cs`, `PlaynitePlugin/Importing/ArchiveImportCommand.cs`
- Modify: `PlaynitePlugin/VnManagerPlugin.cs`
- Test: `PlaynitePlugin.Tests/ArchiveImportViewTests.cs`

**Interfaces:**
- Consumes: tarefas 1 e 2
- Produces:
  - `internal enum ArchiveImportMode { Import, UpdatePaths }`
  - `ArchiveImportView`, com `ArchiveImportOptions Options { get; set; }`, `string ValidationError`, `SetMode(ArchiveImportMode mode)` e os eventos `BrowseRequested`, `ConfirmRequested`, `CancelRequested`
  - `ArchiveImportDialog(IPlayniteAPI api).Show(ArchiveImportMode mode, ArchiveImportOptions initial)`: `ArchiveImportOptions` ou `null` se cancelado
  - `ArchiveImportCommand(IPlayniteAPI api, ILogger logger, Func<ArchiveImportOptions> loadOptions, Action<ArchiveImportOptions> saveOptions).Run(ArchiveImportMode mode)`

- [ ] **Step 1: Escrever os testes da view**, na thread STA, como em `InstallationConfigurationViewTests`:
  - `Options_round_trip_through_the_controls`: pasta, só RAR e sem subpastas.
  - `Each_mode_has_its_own_texts`: Import tem botão `Importar` e texto `Cria um jogo não instalado para cada arquivo encontrado.`; UpdatePaths tem botão `Atualizar` e texto `Atualiza o caminho dos jogos não instalados que têm o mesmo nome do arquivo.`
- [ ] **Step 2: Rodar a classe em `PlaynitePlugin.Tests`.** Esperado: não compila.
- [ ] **Step 3: Implementar a view e o diálogo** conforme `importar-tema-atual.png`. Janela criada como em `InstallationConfigurationDialog`; títulos `Importar arquivos` e `Atualizar caminhos`. Ao confirmar, chamar `Validate(Directory.Exists)` e manter a janela aberta com o erro.
- [ ] **Step 4: Implementar a biblioteca e o comando.** `PlayniteArchiveGameLibrary` reutiliza ou cria o gênero `Visual Novel` só ao adicionar um jogo. `Run` segue esta ordem:
  1. mostrar o diálogo; se confirmado, salvar as opções;
  2. buscar com `ActivateGlobalProgress`, indeterminado e cancelável, texto `Procurando arquivos...`;
  3. se cancelado, terminar sem mensagem; se falhar, registrar o erro sem o caminho e mostrar `Não foi possível ler a pasta. Consulte extensions.log.`;
  4. sem arquivos, mostrar `Nenhum arquivo encontrado com as opções escolhidas.`;
  5. aplicar dentro de `Database.BufferedUpdate()` e mostrar `ToMessage()`.
- [ ] **Step 5: Ligar o menu.** `GetMainMenuItems` devolve `Importar arquivos...` e `Atualizar caminhos...`, seção `@VN Manager`. As opções ficam em `LoadPluginSettings`/`SavePluginSettings`, em uma classe mutável `VnManagerUserSettings { string ImportFolder; bool ImportZip = true; bool ImportRar = true; bool ImportSevenZip = true; bool ImportSubfolders = true; }`, com propriedades. `LoadPluginSettings` nulo usa os padrões.
- [ ] **Step 6: Rodar a suíte `PlaynitePlugin.Tests`.** Esperado: passa.
- [ ] **Step 7: Commit** `feat: import archives from a Playnite window`

### Task 6: Página de configurações

**Files:**
- Create em `PlaynitePlugin/Settings/`: `VnManagerSettings.cs`, `VnManagerSettingsView.xaml` e `.xaml.cs`, e um par `.xaml`/`.xaml.cs` para `InstallationSettingsTab`, `DiskImageSettingsTab`, `LauncherSettingsTab`, `ProcessSettingsTab`, `LogSettingsTab`
- Modify: `PlaynitePlugin/VnManagerPlugin.cs`
- Test: `PlaynitePlugin.Tests/VnManagerSettingsTests.cs`, `PlaynitePlugin.Tests/VnManagerSettingsViewTests.cs`

**Interfaces:**
- Consumes: tarefas 3 e 4
- Produces: `VnManagerSettings : ISettings, INotifyPropertyChanged`, criado com `(PluginConfigurationStore store, Func<bool> isInstallerRunning, ISettingsPrompts prompts, ILogger logger)`. Expõe `Values`, `Profiles` e `LoadWarning`. `internal interface ISettingsPrompts { string SelectFolder(string initial); string SelectExecutable(string initial); bool ConfirmReplacingInvalidFile(string fileName); void ShowSaveFailure(IReadOnlyCollection<string> fileNames); }`

- [ ] **Step 1: Escrever os testes de `VnManagerSettings`** com arquivos temporários e `ISettingsPrompts` falso:
  - `BeginEdit_loads_current_values`; `CancelEdit_writes_nothing`.
  - `VerifySettings_returns_validation_errors_and_writes_nothing`.
  - `EndEdit_saves_changes`.
  - `EndEdit_reports_files_that_failed`: `ShowSaveFailure` recebe o nome do arquivo e `EndEdit` não lança.
  - `Invalid_file_sets_the_warning`: `LoadWarning == "Não foi possível ler disk-image.json. Os campos mostram os valores padrão."`
  - `Changing_the_executable_reloads_profiles`; `Saved_profile_missing_from_the_list_is_kept`: o item exibe o identificador.
- [ ] **Step 2: Escrever o teste da view:** as abas são, em ordem, `Instalação`, `Imagens de disco`, `Launchers`, `Processos`, `Logs`; cada uma contém um `ScrollViewer`; a de logs contém `Cada dia de uso gera um arquivo de log. Com 14, ficam os logs dos 14 dias de uso mais recentes; dias sem uso não contam.` e `Aceita de 1 a 365.`
- [ ] **Step 3: Rodar as duas classes.** Esperado: não compila.
- [ ] **Step 4: Implementar.** Cada aba é um `UserControl` que recebe `VnManagerSettings` pelo `DataContext`, conforme as cinco prévias `configuracoes-*.png`. Salvar e Cancelar pertencem ao Playnite. O campo de perfil é um `ComboBox` com os nomes; sem perfis lidos, vira um `TextBox` com o identificador. As regras usam `DataGrid`, com `Adicionar` e `Remover`; confirmar a célula em edição ao perder o foco, para que Salvar inclua o último texto digitado. Todos os campos têm `AutomationProperties.Name` igual ao rótulo.
- [ ] **Step 5: Ligar ao plugin.** `Properties = new GenericPluginProperties { HasSettings = true }`, `GetSettings`, `GetSettingsView` e o item de menu `Configurações...`, que chama `PlayniteApi.MainView.OpenPluginSettings(Id)`. Arquivos: `%LocalAppData%\VNOrchestrator\Settings\settings.json` e `GetPluginUserDataPath()\Configuration`. `isInstallerRunning` procura o processo `VNInstallOrchestrator` e descarta os objetos `Process`.
- [ ] **Step 6: Rodar a suíte `PlaynitePlugin.Tests`.** Esperado: passa.
- [ ] **Step 7: Commit** `feat: add Playnite settings page`

### Task 7: Documentação e verificação final

**Files:**
- Modify: `AGENTS.md`, `README.md`, `docs/ARCHITECTURE.md`, `docs/DECISIONS.md`
- Include: especificação, prévias e este plano

- [ ] **Step 1: Documentar.** `ADR-007 - Archive import and configuration screens`, Status Accepted: importação dentro do plugin; JSON como fonte única porque o supervisor e o Installer são outros processos; alternativas descartadas na especificação. Nos demais, descrever o menu, a página e as pastas novas, trocando a orientação de editar JSON pela página.
- [ ] **Step 2: Rodar as três suítes do Manager e** `dotnet build VNManager/PlaynitePlugin/PlaynitePlugin.csproj -c Release`. Esperado: zero falhas e nenhum aviso novo.
- [ ] **Step 3: Commit** `docs: describe import and settings screens`
- [ ] **Step 4: Revisar a branch inteira** contra a especificação e corrigir o que for confirmado.
- [ ] **Step 5: Entregar a Guto** o resultado e o roteiro manual abaixo. Parar aqui.

## Depois da implementação, com autorização de Guto

1. Concluir os testes manuais da alpha.12.
2. Publicar o Manager pelo script atual, com backup.
3. Validar no Playnite: temas atual e padrão; importar com e sem subpastas e com um só formato; atualizar caminhos; abrir, cancelar e salvar cada aba; instalar um jogo; iniciar um jogo pelos dois launchers.
4. Remover o atalho `Extensions\VNArchiveImporter`, sem apagar a pasta do projeto.
5. Marcar `Playnite VN Importer/AGENTS.md` como descontinuado e atualizar o `AGENTS.md` da raiz.
