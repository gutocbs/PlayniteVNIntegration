# Importação automática e pastas de logs: plano de implementação

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Importar Visual Novels novas ao abrir o Playnite, sem repetir jogos renomeados ou apagados, e abrir as pastas de logs pela aba Logs.

**Architecture:** `PlayniteInstallation` recebe as regras: identificação do arquivo, lista de importados, busca em várias pastas e decisão por arquivo. `PlaynitePlugin` recebe a aba, os botões e o início automático em `OnApplicationStarted`. A importação manual passa a usar as mesmas regras e a mesma lista.

**Tech Stack:** C#, `netstandard2.0`, .NET Framework 4.6.2 e WPF, PlayniteSDK 6.16.0, xUnit v3.

**Spec:** `docs/superpowers/specs/2026-12-29-automatic-import-design.md`; prévias em `docs/superpowers/specs/2026-12-29-automatic-import/`.

## Global Constraints

- Branch `feature/automatic-import` no Manager, criada de `main`, sem push nem merge. Publicar no Playnite só com autorização do Guto.
- Nenhum projeto ou pacote novo. Installer e Protocol não mudam. Só `PlaynitePlugin` usa o SDK do Playnite.
- Testes usam pastas temporárias e fakes; nunca a biblioteca, as configurações ou os arquivos reais.
- Interface em português, com as frases deste plano. Logs, exceções e commits em inglês. Logs sem caminho completo.
- Antes da tarefa 4, usar a skill `frontend-design`. Cores vêm do tema (`DynamicResource`).
- Importação automática desligada por padrão; subpastas e os três tipos marcados.
- Caminhos relativos a `VNManager/`. Testes: `dotnet run --project <projeto> -- -class "<classe completa>"`.

## Review Focus

1. Arquivo ainda sendo baixado na abertura: quando termina, a identificação muda, mas o jogo não se repete. Tarefa 2.
2. Dois arquivos iguais em pastas diferentes, ou uma pasta dentro de outra: um único jogo. Tarefas 1 e 2.
3. Jogo de outra loja com o mesmo nome do arquivo: o caminho dele nunca muda. Tarefa 2.
4. Confirmar a janela manual não apaga as opções automáticas, e vice-versa. Tarefa 3.
5. Fechar o Playnite durante a busca: nada é adicionado nem gravado depois. Tarefa 5.

---

### Task 1: Identificar arquivos e buscar em várias pastas

**Files:**
- Create: `PlayniteInstallation/Importing/ArchiveFingerprint.cs`, `PlayniteInstallation/Importing/ArchiveSearch.cs`
- Modify: `PlayniteInstallation/Importing/ArchiveDiscovery.cs` (só o record `ArchiveCandidate`)
- Test: `PlayniteInstallation.Tests/ArchiveFingerprintTests.cs`, `PlayniteInstallation.Tests/ArchiveSearchTests.cs`

**Interfaces — Produces:**
- `ArchiveCandidate(string GameName, string InstallPath, string Fingerprint = "")`
- `static string ArchiveFingerprint.Compute(string path)`: SHA-256 em hexadecimal minúsculo de: tamanho (`Int64`, little-endian), primeiros 65.536 bytes, últimos 65.536 bytes. Abre com `FileShare.ReadWrite | FileShare.Delete`. Em arquivos menores, os dois trechos podem se sobrepor.
- `ArchiveSearchResult(ArchiveDiscoveryResult Discovery, IReadOnlyDictionary<string, Exception> FailedFolders, IReadOnlyList<KeyValuePair<ArchiveCandidate, Exception>> UnreadableArchives)`
- `static ArchiveSearchResult ArchiveSearch.Run(IReadOnlyList<string> folders, ArchiveImportOptions options, CancellationToken token)`: usa `options with { Folder = pasta }` para cada pasta.

- [ ] **Step 1: Testes de `ArchiveFingerprint`.**

| Teste | Verificação |
| --- | --- |
| `Renamed_or_moved_archive_keeps_its_fingerprint` | mesmo conteúdo em dois caminhos: iguais |
| `Size_start_and_end_change_the_fingerprint` | arquivo de 200.000 bytes; mudar o primeiro byte, o último byte ou o tamanho: diferentes |
| `Small_and_empty_files_have_a_fingerprint` | 0 e 10 bytes: 64 caracteres |
| `Archive_open_for_writing_can_be_read` | outro handle com `FileAccess.Write, FileShare.ReadWrite`: não lança |

- [ ] **Step 2: Testes de `ArchiveSearch`.**

| Teste | Verificação |
| --- | --- |
| `Finds_archives_in_every_folder` | duas pastas, um arquivo em cada: 2 candidatos com `Fingerprint` preenchido |
| `Nested_folders_find_an_archive_once` | raiz e subpasta configuradas: 1 candidato, `FileCount` 1 |
| `Missing_folder_does_not_stop_the_others` | pasta inexistente em `FailedFolders`; a outra é importada |
| `Unreadable_archive_is_reported_and_left_out` | arquivo aberto com `FileShare.None`: em `UnreadableArchives`, fora dos candidatos |
| `Search_can_be_cancelled` | token cancelado: `OperationCanceledException` |

- [ ] **Step 3:** Rodar as duas classes em `PlayniteInstallation.Tests`. Esperado: falha de compilação.
- [ ] **Step 4:** Implementar. Para não contar duas vezes, ignorar uma pasta igual a outra ou, com subpastas ligadas, contida em outra pasta da lista **que foi lida com sucesso**. Comparar caminhos completos, com separador no fim, sem diferenciar maiúsculas. O cancelamento é verificado entre arquivos.
- [ ] **Step 5:** Rodar de novo, mais `ArchiveDiscoveryTests`. Esperado: tudo passa.
- [ ] **Step 6:** Commit `feat: identify archives and search several folders`.

### Task 2: Lista de importados e regras

**Files:**
- Create: `PlayniteInstallation/Importing/ImportedArchiveStore.cs`, `PlayniteInstallation/Importing/ArchiveImportRun.cs`, `PlayniteInstallation/Configuration/AtomicFile.cs`
- Modify: `PlayniteInstallation/Importing/ArchiveImportService.cs`, `PlayniteInstallation/Importing/ArchiveImportSummary.cs`, `PlayniteInstallation/Configuration/PluginConfigurationStore.cs` (move `WriteAtomically` para `AtomicFile`, sem mudar o comportamento), `PlaynitePlugin/Importing/PlayniteArchiveGameLibrary.cs`, `PlaynitePlugin/Importing/ArchiveImportCommand.cs`, `PlaynitePlugin/VnManagerPlugin.cs`
- Test: `PlayniteInstallation.Tests/ArchiveImportServiceTests.cs`, `PlayniteInstallation.Tests/ImportedArchiveStoreTests.cs`, `PlayniteInstallation.Tests/ArchiveImportRunTests.cs`

**Interfaces:**
- Consumes: `ArchiveCandidate.Fingerprint`, `ArchiveSearch.Run`.
- Produces:
  - `LibraryGame(Guid Id, bool IsInstalled, string? InstallDirectory)`
  - `IArchiveGameLibrary`: mantém `FindByName` e `UpdateInstallDirectory`; ganha `LibraryGame? Find(Guid gameId)` e `LibraryGame? FindUninstalledByPath(string archivePath)`; `AddUninstalled` passa a devolver `Guid`
  - `ArchiveImportService(IArchiveGameLibrary library, Action<ArchiveCandidate, Exception> reportFailure, Func<string, bool> fileExists)`
  - `ImportSummary Import(ArchiveDiscoveryResult discovery, IDictionary<string, Guid> importedArchives, bool restoresDeletedGames)`
  - `ImportSummary(int Found, int Imported, int Moved, int Skipped, int Failed)`
  - `ImportedArchiveStore(string path)` com `Dictionary<string, Guid> Load()`, `void Save(IReadOnlyDictionary<string, Guid> archives)` e `void BackUp()`; conteúdo inválido lança `InvalidDataException`
  - `ArchiveImportRun(ArchiveImportService service, ImportedArchiveStore store)` com `ArchiveImportRunResult Apply(ArchiveDiscoveryResult discovery, bool isManual)`
  - `ArchiveImportRunResult(ImportSummary Summary, Exception? SaveFailure)`

Formato de `imported-archives.json`:

```json
{ "Archives": [ { "Fingerprint": "ab12...", "GameId": "5797fb3c-66ca-4d0e-8a1d-5d7408ccb117" } ] }
```

Decisão por arquivo, nesta ordem:

1. Na lista e o jogo existe: usa esse jogo.
2. Na lista, jogo apagado, automática: ignora.
3. Fora da lista, ou jogo apagado na manual: usa o jogo não instalado com o mesmo caminho; sem ele, o primeiro com o mesmo nome; sem ele, cria. Guarda o Id.
4. Com um jogo encontrado, atualiza o caminho somente se ele não está instalado, `ForwardableArchivePath.IsSupported(InstallDirectory)` é verdadeiro e o arquivo de `InstallDirectory` não existe. Conta em `Moved`; senão, em `Skipped`.

- [ ] **Step 1: Testes das regras** em `ArchiveImportServiceTests`. `InMemoryLibrary` implementa os membros novos; os testes atuais de importação são adaptados à nova assinatura, com os mesmos resultados. Os de "Atualizar caminhos" não mudam.

| Teste | Situação | Resultado |
| --- | --- | --- |
| `Renamed_game_is_not_created_again` | na lista, nome diferente | `Skipped` 1 |
| `Deleted_game_does_not_return_automatically` | na lista, sem jogo, `restoresDeletedGames: false` | nenhum jogo; item mantido |
| `Manual_import_restores_a_deleted_game` | igual, `true` | jogo criado; lista com o novo Id |
| `Moved_archive_updates_an_uninstalled_game` | na lista, arquivo antigo não existe | caminho novo; `Moved` 1 |
| `Copy_of_an_archive_keeps_the_original_path` | na lista, arquivo antigo existe | caminho antigo |
| `Installed_game_keeps_its_folder` | na lista, instalado | `InstallDirectory` intacto |
| `Unknown_archive_is_linked_by_path_before_name` | jogo renomeado com o mesmo caminho e outro jogo com o nome do arquivo | liga ao do caminho; nada criado |
| `Finished_download_does_not_repeat_the_game` | identificação A importada; mesmo caminho com identificação B | 1 jogo; A e B com o mesmo Id |
| `Game_from_another_store_keeps_its_directory` (Theory: vazio, `C:\Steam\Game`) | mesmo nome, não instalado | `InstallDirectory` intacto; ligado |
| `Identical_archives_create_one_game` | mesma identificação em dois caminhos | 1 jogo |
| `Failed_archive_is_not_recorded` | `FailingName` | fora da lista; `Failed` 1 |

`Summaries_list_every_counter...` espera `"Importação concluída.\n\nEncontrados: 5\nImportados: 2\nCaminhos atualizados: 1\nIgnorados: 1\nFalhas: 1"` para `ImportSummary(5, 2, 1, 1, 1)`.

- [ ] **Step 2: Testes da lista e da execução.**

| Teste | Verificação |
| --- | --- |
| `Missing_file_is_an_empty_list` | `Load()` vazio |
| `Saved_archives_are_loaded` | ida e volta; nenhum `.tmp` restante |
| `Invalid_file_is_rejected` (Theory: `{`, `[]`, `{"Archives":null}`, Id inválido, identificação vazia) | `InvalidDataException` |
| `Automatic_run_leaves_an_invalid_list_untouched` | lança `InvalidDataException`; biblioteca e arquivo intactos |
| `Manual_run_backs_up_an_invalid_list` | `.bak` com o conteúdo antigo; lista nova gravada |
| `Save_failure_is_returned_after_the_import` | arquivo da lista somente leitura: jogo criado e `SaveFailure` preenchido |
| `Unchanged_list_is_not_written` | data de modificação igual |

- [ ] **Step 3:** Rodar as três classes. Esperado: falha de compilação.
- [ ] **Step 4:** Implementar as regras, a lista e `ArchiveImportRun`. Em seguida, adaptar o plugin: a importação manual busca com `ArchiveSearch.Run([options.Folder], ...)`, aplica com `isManual: true` dentro do `BufferedUpdate` atual e soma `UnreadableArchives` a `Failed`. Se a pasta falhar, mantém a mensagem atual. "Atualizar caminhos" continua com `ArchiveDiscovery.Find`. A lista fica em `GetPluginUserDataPath()\imported-archives.json`.
- [ ] **Step 5:** Com `SaveFailure`, o resumo manual acrescenta `"\n\nNão foi possível guardar a lista de arquivos importados. Consulte extensions.log."`.
- [ ] **Step 6:** Rodar `PlayniteInstallation.Tests` e `PlaynitePlugin.Tests` inteiros. Esperado: tudo passa.
- [ ] **Step 7:** Commit `feat: track imported archives by fingerprint and game id`.

### Task 3: Guardar e validar as opções automáticas

**Files:**
- Create: `PlaynitePlugin/Settings/AutomaticImportSettings.cs`
- Modify: `PlaynitePlugin/Importing/VnManagerUserSettings.cs`, `PlaynitePlugin/Settings/VnManagerSettings.cs`, `PlaynitePlugin/VnManagerPlugin.cs`, `PlaynitePlugin.Tests/SettingsFixture.cs`, `PlaynitePlugin.Tests/ArchiveImportViewTests.cs`
- Test: `PlaynitePlugin.Tests/AutomaticImportSettingsTests.cs`

**Interfaces — Produces:**
- `VnManagerUserSettings` ganha `bool AutomaticImport` (falso), `List<string> AutomaticImportFolders` (vazia) e `bool AutomaticImportZip`, `AutomaticImportRar`, `AutomaticImportSevenZip`, `AutomaticImportSubfolders` (verdadeiros)
- `ArchiveImportOptions ToAutomaticImportOptions()`, com `Folder` vazio
- `void SetImportOptions(ArchiveImportOptions options)` substitui `From` e só altera as opções manuais
- `AutomaticImportSettings : INotifyPropertyChanged` com `bool IsEnabled, IncludeZip, IncludeRar, IncludeSevenZip, IncludeSubfolders`, `ObservableCollection<string> Folders`, `void Load(VnManagerUserSettings)`, `void AddFolder(string)`, `IEnumerable<string> Validate(Func<string, bool> directoryExists)`, `bool HasChanged`, `void ApplyTo(VnManagerUserSettings)`
- `VnManagerSettings` ganha `AutomaticImportSettings AutomaticImport` e recebe `Func<VnManagerUserSettings> loadUserSettings, Action<VnManagerUserSettings> saveUserSettings` depois de `driveSystem`

- [ ] **Step 1: Escrever os testes.**

| Teste | Verificação |
| --- | --- |
| `Automatic_import_is_off_by_default` | falso, sem pastas, demais opções verdadeiras |
| `Manual_and_automatic_options_do_not_replace_each_other` | nos dois sentidos |
| `Enabled_import_needs_a_folder_and_a_type` | `"Importação > Pastas: adicione ao menos uma pasta."` e `"Importação > Tipos de arquivo: marque ao menos um tipo."` |
| `Disabled_import_is_not_validated` | sem pastas nem tipos: sem erros |
| `Added_folder_must_exist_but_a_saved_one_may_be_missing` | só a nova: `"Importação > Pastas: a pasta K:\Nova não existe."` |
| `Repeated_folder_is_added_once` | `K:\VN` e `k:\vn\`: 1 item |
| `Cancel_restores_the_saved_options` | `CancelEdit` volta ao valor salvo |
| `Saving_another_tab_does_not_write_user_settings` | `saveUserSettings` não é chamado |
| `Save_failure_is_shown` | `saveUserSettings` lança: `FailedFiles` contém `config.json`; os outros arquivos são gravados |

- [ ] **Step 2:** Rodar a classe. Esperado: falha de compilação.
- [ ] **Step 3:** Implementar. `EndEdit` relê as opções com `loadUserSettings` antes de `ApplyTo` e salvar. O comando manual faz o mesmo com `SetImportOptions`.
- [ ] **Step 4:** Rodar `PlaynitePlugin.Tests`. Esperado: tudo passa.
- [ ] **Step 5:** Commit `feat: store automatic import options`.

### Task 4: Aba Importação e botões de logs

**Files:**
- Create: `PlaynitePlugin/Settings/ImportSettingsTab.xaml` e `.xaml.cs`, `PlaynitePlugin/Settings/LogFolder.cs`
- Modify: `VnManagerSettingsView.xaml`, `LogSettingsTab.xaml` e `.xaml.cs`, `VnManagerSettings.cs`, `ISettingsPrompts.cs`, `PlayniteSettingsPrompts.cs` (todos em `PlaynitePlugin/Settings/`), `PlaynitePlugin/VnManagerPlugin.cs`, `PlaynitePlugin.Tests/SettingsFixture.cs`
- Test: `PlaynitePlugin.Tests/VnManagerSettingsViewTests.cs`, `PlaynitePlugin.Tests/LogFolderTests.cs`

**Interfaces:**
- Consumes: `VnManagerSettings.AutomaticImport`.
- Produces:
  - `LogFolder(string directory, string filePrefix)` com `string Directory` e `string FindLatest()`: maior nome `<prefixo>-yyyy-MM-dd.log`, ou `null`
  - `VnManagerSettings` recebe `LogFolder launcherLogs, LogFolder installerLogs` antes de `logger`; ganha `internal void OpenLauncherLogs()` e `OpenInstallerLogs()`
  - `ISettingsPrompts`: `void OpenFolder(string directory, string selectedFile)` e `void ShowMissingLogs()`

- [ ] **Step 1: Escrever os testes.** Ajustar os índices de abas dos testes atuais: Importação passa a ser a primeira.

| Teste | Verificação |
| --- | --- |
| `Each_subject_has_a_scrollable_tab` | `["Importação", "Instalação", "Imagens de disco", "Launchers", "Processos", "Logs"]` |
| `Import_tab_edits_the_automatic_options` | cada caixa, pelo texto, altera só a própria opção |
| `Import_folders_can_be_added_and_removed` | Adicionar usa `Prompts.Selection`; cancelado não adiciona; Remover tira só a selecionada |
| `Each_log_row_opens_its_own_folder` | nomes acessíveis "Abrir pasta de logs da execução dos jogos" e "Abrir pasta de logs da instalação"; pasta e arquivo mais recente corretos |
| `Missing_log_folder_shows_a_message` | `ShowMissingLogs` chamado; nada aberto |
| `Latest_log_ignores_other_files` | `launcher.log`, `vnmanager-x.log` e `.dll` ignorados; escolhe a maior data |

- [ ] **Step 2:** Rodar as duas classes. Esperado: falha.
- [ ] **Step 3:** Implementar conforme as prévias, com os textos exatos delas e os estilos de `SettingsStyles.xaml`. Pastas em um `ListBox` com nome acessível "Pastas"; margens de 12.
- [ ] **Step 4:** `OpenFolder` inicia `explorer.exe` com `/select,"<arquivo>"`, ou com a pasta quando não há arquivo. `ShowMissingLogs` mostra `"Ainda não há logs nessa pasta."`. Prefixos: `vnmanager` em `GetPluginUserDataPath()` e `orchestrator` em `%LocalAppData%\VNOrchestrator\Logs`.
- [ ] **Step 5:** Rodar `PlaynitePlugin.Tests`. Esperado: tudo passa. Renderizar as duas abas em imagem e comparar com as prévias.
- [ ] **Step 6:** Commit `feat: add import tab and log folder buttons`.

### Task 5: Importar ao abrir o Playnite

**Files:**
- Create: `PlaynitePlugin/Importing/AutomaticArchiveImport.cs`
- Modify: `PlaynitePlugin/VnManagerPlugin.cs`
- Test: `PlaynitePlugin.Tests/AutomaticArchiveImportTests.cs`

**Interfaces:**
- Consumes: `ArchiveSearch.Run`, `ArchiveImportRun.Apply`, `ToAutomaticImportOptions()`, `IUiDispatcher`.
- Produces: `AutomaticArchiveImport(IUiDispatcher dispatcher, ArchiveImportRun run, Action<string, bool> notify, ILogger logger) : IDisposable`, com `Task Start(VnManagerUserSettings settings)`. O segundo argumento de `notify` indica problema.

- [ ] **Step 1: Escrever os testes**, com um dispatcher controlado como o de `PluginInstallWorkflowCoordinatorTests`.

| Teste | Verificação |
| --- | --- |
| `Disabled_import_reads_nothing` | pasta inexistente configurada: sem notificação, dispatcher ou log |
| `New_games_are_added_and_announced` | `"VN Manager: 2 jogos importados."`; com um: `"VN Manager: 1 jogo importado."` |
| `Nothing_new_shows_nothing` | sem notificação |
| `Missing_folder_is_announced_and_others_are_imported` | `"VN Manager: não foi possível ler a pasta K:\Fora."` |
| `Invalid_list_stops_the_import` | nenhum jogo; `"VN Manager: a lista de arquivos importados está ilegível. Use Importar arquivos no menu para recriá-la."` |
| `Save_failure_is_announced` | `"VN Manager: não foi possível guardar a lista de arquivos importados. Consulte extensions.log."` |
| `Library_changes_only_on_the_dispatcher` | antes de executar a ação pendente, nenhum jogo |
| `Disposed_import_changes_nothing` | `Dispose` antes da ação pendente: biblioteca e lista intactas |
| `Logs_have_no_folder_paths` | nenhuma mensagem contém a pasta temporária |

- [ ] **Step 2:** Rodar a classe. Esperado: falha de compilação.
- [ ] **Step 3:** Implementar: busca em `Task.Run`; aplicação por `BeginInvoke`, verificando o cancelamento antes. Nenhuma exceção sai de `Start`. Arquivo ilegível só vai para o log. O log final é `Automatic import finished. Found=, Imported=, Moved=, Skipped=, Failed=, FailedFolders=, DurationMs=`.
- [ ] **Step 4:** No plugin, iniciar em `OnApplicationStarted`, depois de `StartResultSynchronization`, e descartar em `OnApplicationStopped`. Sem `BufferedUpdate`. Notificações usam os Ids `VNManagerImport` e `VNManagerImportProblem`, tipos `Info` e `Error`.
- [ ] **Step 5:** Rodar os três projetos de teste. Esperado: tudo passa.
- [ ] **Step 6:** Commit `feat: import archives when Playnite starts`.

### Task 6: Documentação, revisão e validação

**Files:**
- Modify: `README.md`, `docs/ARCHITECTURE.md`, `docs/DECISIONS.md` (ADR-009: identificação e lista de importados), `docs/logging.md` (botões da aba Logs)

- [ ] **Step 1:** Atualizar os documentos. A ADR-009 registra por que não usar hash completo, só nome ou plugin de biblioteca.
- [ ] **Step 2:** Rodar os três projetos de teste e `dotnet build VNManager/Launcher.sln -c Release`. Esperado: sem falhas nem avisos novos. Commit `docs: describe automatic import`.
- [ ] **Step 3:** Revisão independente do branch e correção do que for confirmado.
- [ ] **Step 4:** Pedir autorização ao Guto para publicar. Playnite fechado e cópia de rollback conferida.
- [ ] **Step 5: Validação do Guto no Playnite**, primeiro com uma pasta de fixtures:
  1. Ligar a opção, reabrir e ver o jogo e a notificação.
  2. Renomear o jogo e reabrir: não repete.
  3. Mover o arquivo entre as pastas e reabrir: o caminho muda.
  4. Apagar o jogo e reabrir: não volta. Importar pelo menu: volta.
  5. Reabrir sem internet: importa.
  6. Usar as pastas reais e conferir a quantidade de jogos novos (estimativa: cerca de 5) e se a tela abre sem travar durante a atualização de Steam e JAST.
  7. Abrir as duas pastas de logs.
- [ ] **Step 6:** Merge e push somente se o Guto pedir.
