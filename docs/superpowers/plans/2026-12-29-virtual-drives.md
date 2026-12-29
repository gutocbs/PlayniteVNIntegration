# Discos virtuais: plano de implementação

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Escolher na aba "Imagens de disco" quantos discos virtuais existem e quais letras o Installer usa.

**Architecture:** As regras ficam em `PlayniteInstallation`, atrás de `IVirtualDriveSystem`. `PlaynitePlugin` implementa o acesso ao Windows e a tela. O plugin grava `VirtualDriveLetters` em `disk-image.json`; o Installer lê esse campo e só escolhe discos dessa lista.

**Tech Stack:** C#, `netstandard2.0`, .NET Framework 4.6.2 e WPF, `System.Management` do .NET Framework, `ElbyVCD.dll` (32 bits), .NET 10 no Installer, xUnit v3.

**Spec:** `docs/superpowers/specs/2026-12-29-virtual-drives-design.md`; prévias em `docs/superpowers/specs/2026-12-29-virtual-drives/`.

## Global Constraints

- Branch `feature/virtual-drives` no Manager e no Installer, criada de `main`, sem push nem merge. Publicar no Playnite só com autorização do Guto.
- Nenhum projeto ou pacote novo. O Protocol não muda. Só `PlaynitePlugin` usa o SDK do Playnite.
- **Testes automáticos nunca mudam discos ou letras do computador:** usam fakes. Ações reais só nas tarefas 1 e 6, com o Guto.
- Interface em português, com as frases deste plano. Logs, exceções e commits em inglês. Logs sem caminho completo.
- Antes da tarefa 5, usar a skill `frontend-design`. Cores vêm do tema (`DynamicResource`).
- Quantidade de 0 a 15. Letras de `C` a `Z`.
- Caminhos do Manager são relativos a `VNManager/`. Testes do Manager: `dotnet run --project <projeto> -- -class "<classe>"`. Testes do Installer: `dotnet test --project VNOrchestrator.Tests/VNOrchestrator.Tests.csproj --filter-class "*<Classe>"`.

## Review Focus

1. Salvar outra aba com a seção intacta: nada muda no Windows e `VirtualDriveLetters` não é criado. Tarefas 3 e 5.
2. Trocar K: e V: entre dois discos: as duas letras terminam certas. Tarefa 4.
3. Arquivo antigo com o campo obsoleto `DriveLetters`: continua ignorado. Tarefa 2.
4. Windows cria o disco, mas sem letra: não entra na lista e o usuário é avisado. Tarefa 4.
5. Discos mudados fora do Playnite: a tela mostra os atuais e avisa. Tarefa 5.

---

### Task 1: Confirmar a chamada de dentro do Playnite

Teste descartável; nenhum código do produto. **Exige o Guto**, pois instala uma extensão temporária e reinicia o Playnite.

- [ ] **Step 1:** No scratchpad, criar a extensão PowerShell `VNDriveProbe`, com `extension.yaml` do tipo `Script` e um item de menu. O item chama, por `DllImport("ElbyVCD.dll", CallingConvention = Cdecl)`, `VCCDInit(1)`, `VCCDSetDrives(1)`, espera 2 segundos, lê `VCCDGetDrives()` e volta à quantidade inicial. Mostra em uma mensagem: nome do processo, 32 ou 64 bits, os retornos e a duração.
- [ ] **Step 2:** Com o ok do Guto, copiar para `%AppData%\Playnite\Extensions\VNDriveProbe`. Ele reinicia o Playnite e aciona o item.
  Esperado: processo `Playnite.DesktopApp`, 32 bits, `VCCDInit=1`, `VCCDSetDrives=1`, `VCCDGetDrives=1`.
- [ ] **Step 3:** Remover a extensão temporária e conferir que a quantidade voltou ao valor inicial.
- [ ] **Step 4:** Se falhar, parar e falar com o Guto. A especificação prevê manter `CanChangeCount` sempre falso; as outras tarefas continuam válidas.

### Task 2: Installer usa somente as letras configuradas

**Files (`Playnite VN Installer`):**
- Modify: `VNOrchestrator.Infrastructure/Configuration/DiskImageOptions.cs`, `VNOrchestrator.Core/Services/DiskImagePreflight.cs`, `VNOrchestrator.App/CompositionRoot.cs:162`, `README.md`, `SERVICE.md`
- Test: `VNOrchestrator.Tests/Infrastructure/DiskImageOptionsTests.cs`, `VNOrchestrator.Tests/Core/DiskImagePreflightTests.cs`

**Interfaces — Produces:**
- `DiskImageOptions(..., TimeSpan ReadinessPollInterval, IReadOnlyList<string>? VirtualDriveLetters = null)`
- `IReadOnlyList<char>? DiskImageOptions.AllowedDriveLetters`: letras maiúsculas, ou `null` se o campo não existir
- `DiskImagePreflight.Validate(..., IDriveAvailabilityProbe driveAvailabilityProbe, IReadOnlyList<char>? allowedDriveLetters = null)`

- [ ] **Step 1: Escrever os testes de opções.**

| Teste | JSON | Resultado |
| --- | --- | --- |
| `Missing_virtual_drive_letters_allow_every_drive` | sem o campo | `AllowedDriveLetters` é `null` |
| `Loads_virtual_drive_letters_in_order` | `["v","K"]` | `['V','K']` |
| `Empty_virtual_drive_letters_allow_no_drive` | `[]` | lista vazia |
| `Rejects_invalid_virtual_drive_letters` (Theory) | `["KV"]`, `[""]`, `["1"]`, `[null]`, `["K","k"]` | `InvalidDataException` |

`Ignores_the_obsolete_drive_letters_setting` ganha `Assert.Null(options.AllowedDriveLetters)`.

- [ ] **Step 2: Escrever os testes da escolha dos discos.** Unidades: 0 = I, 1 = L, 2 = N.

| Teste | Letras | ISOs | Resultado |
| --- | --- | --- | --- |
| `Uses_only_the_allowed_letters_in_list_order` | `N`, `I` | 2 | disc1 em N, disc2 em I |
| `Rejects_more_images_than_allowed_letters` | `I` | 2 | mensagem A, com 2 e 1 |
| `Rejects_a_game_when_no_drive_is_allowed` | vazia | 1 | mensagem A, com 1 e 0 |
| `Rejects_a_required_letter_that_no_longer_exists` | `V` | 1 | mensagem B |
| `Ignores_a_missing_letter_after_the_required_count` | `I`, `V` | 1 | disc1 em I |

```text
A: This game needs 2 virtual drive(s), but only 1 can be used. Set the number of drives in Playnite: VN Manager settings, "Imagens de disco" tab.
B: Virtual drive V: was not found. Check the drives in Playnite: VN Manager settings, "Imagens de disco" tab.
```

`Rejects_fewer_units_than_images_and_explains_how_to_add_drives` passa a esperar a mensagem A. É a única asserção existente alterada, já autorizada.

- [ ] **Step 3:** Rodar as duas classes. Esperado: falha de compilação pelos membros novos.
- [ ] **Step 4:** Implementar. Sem letras, a ordem continua a das unidades. Passar `options.AllowedDriveLetters` no `CompositionRoot`. Montagem, desmontagem e recuperação não mudam.
- [ ] **Step 5:** Rodar as duas classes e depois `dotnet test VNInstallOrchestrator.sln`. Esperado: tudo passa.
- [ ] **Step 6:** Atualizar a seção "Unidades do VirtualCloneDrive" do `README.md` e a linha de `disk-image.json` no `SERVICE.md`: campo opcional, ordem, lista vazia e onde configurar.
- [ ] **Step 7:** Commit `feat: limit disk images to configured drive letters`.

### Task 3: Campo opcional na configuração do Manager

**Files:**
- Modify: `PlayniteInstallation/Configuration/ConfigurationFields.cs`, `PluginConfigurationStore.cs`, `PluginConfigurationValues.cs`
- Test: `PlayniteInstallation.Tests/PluginConfigurationStoreTests.cs`, `Tests/PluginConfigurationCompatibilityTests.cs`

**Interfaces — Produces:** `IReadOnlyList<char>? PluginConfigurationValues.VirtualDriveLetters { get; set; }`; `null` significa não configurado.

- [ ] **Step 1: Escrever os testes.**
  - `Drive_letters_round_trip_in_order`: gravar `['K','V']` produz `"VirtualDriveLetters":["K","V"]`; `Load` devolve a mesma ordem.
  - `Empty_drive_letters_are_saved`: grava `[]` e lê uma lista vazia, não `null`.
  - `Changing_another_disk_field_does_not_create_drive_letters`: mudar `MountTimeoutSeconds` não cria o campo.
  - `New_disk_file_has_no_drive_letters_unless_configured`: arquivo ausente e outro campo alterado.
  - `Invalid_drive_letters_make_the_file_invalid`: `["KV"]` deixa `disk-image.json` em `InvalidFiles`.
  - Em `Saved_files_are_read_by_their_consumers`, gravar `['K','V']` e conferir nome e formato no JSON.
- [ ] **Step 2:** Rodar `PluginConfigurationStoreTests`. Esperado: não compila.
- [ ] **Step 3:** Implementar com um indicador `IsOptional` em `ConfigurationField`. `PluginConfigurationStore` só grava um campo opcional se ele mudou; os dois pontos que completam arquivos com valores padrão o ignoram.
- [ ] **Step 4:** Rodar as suítes `PlayniteInstallation.Tests` e `Tests`. Esperado: tudo passa, inclusive o JSON exato de `Missing_files_show_defaults_and_are_created_only_when_changed`.
- [ ] **Step 5:** Commit `feat: store virtual drive letters`.

### Task 4: Regras para mudar os discos

**Files:**
- Create em `PlayniteInstallation/VirtualDrives/`: `IVirtualDriveSystem.cs`, `VirtualDriveChanger.cs`, `VirtualDriveValidator.cs`
- Test: `PlayniteInstallation.Tests/VirtualDriveChangerTests.cs`, `VirtualDriveValidatorTests.cs`

**Interfaces — Produces (`VnManager.PlayniteInstallation.VirtualDrives`):**

```csharp
public sealed record VirtualDrive(int Index, char? Letter, bool HasMedia);

public interface IVirtualDriveSystem
{
    bool CanChangeCount { get; }
    IReadOnlyList<VirtualDrive> GetDrives();                 // by Index; throws when unreadable
    IReadOnlyCollection<char> GetUsedLetters();              // every drive in Windows
    void SetCount(int count);                                // throws when refused
    void AssignLetters(IReadOnlyDictionary<int, char> letters); // one elevation; throws OperationCanceledException when declined
}

public sealed record VirtualDriveChangeResult(
    IReadOnlyList<char>? Letters,                            // null: keep what is saved
    bool CountFailed,
    IReadOnlyList<VirtualDrive> UnchangedDrives,             // drives without the requested letter
    Exception? Failure);

public sealed class VirtualDriveChanger(IVirtualDriveSystem system, Action<TimeSpan> wait)
{
    public VirtualDriveChangeResult Apply(IReadOnlyList<char?> desired); // null = automatic
}

public static IReadOnlyList<string> VirtualDriveValidator.Validate(
    IReadOnlyList<VirtualDrive> current, IReadOnlyList<char?> desired,
    IReadOnlyCollection<char> usedLetters, bool isInstallerRunning);
```

- [ ] **Step 1: Escrever os testes de `VirtualDriveChanger`** com um fake que registra as chamadas.

| Teste | Atual → desejado | Esperado |
| --- | --- | --- |
| `Automatic_letters_need_no_elevation` | nenhum → 2 automáticas | `SetCount(2)`; sem `AssignLetters`; `Letters` = as do Windows |
| `Only_different_letters_are_assigned` | K, L → K, V | sem `SetCount`; `AssignLetters({1: V})` |
| `Swapped_letters_use_one_assignment` | K, V → V, K | uma chamada `{0: V, 1: K}` |
| `New_drive_with_a_chosen_letter` | K → K, V; Windows dá L | `SetCount(2)`, depois `{1: V}` |
| `Fewer_drives_keep_the_first_letters` | K, V → K | `SetCount(1)`; `Letters` = K |
| `Waits_for_delayed_drives` | discos aparecem na 3ª leitura | sucesso |
| `Missing_drives_after_ten_seconds_fail` | nunca aparecem | `CountFailed`; `Letters` nulo; sem `AssignLetters` |
| `Refused_count_fails` | `SetCount` lança | `CountFailed`; `Letters` nulo |
| `Declined_elevation_keeps_the_current_letters` | K, L → K, V | `Letters` = K, L; `UnchangedDrives` = índice 1, em L |
| `Drive_without_a_letter_is_left_out` | Windows cria o 2º sem letra | `Letters` = K; índice 1 em `UnchangedDrives` |

Espera: leituras a cada 250 ms, até 10 segundos, sempre por `wait`. Um disco novo sem letra é aguardado no mesmo limite; depois disso não conta como falha da quantidade.

- [ ] **Step 2: Escrever os testes de `VirtualDriveValidator`.** Todas as mensagens começam com `Imagens de disco > Discos virtuais: `.

| Caso | Final da mensagem |
| --- | --- |
| K em dois discos | `a letra K: foi escolhida para mais de um disco.` |
| C, usada por outra unidade | `a letra C: já está em uso.` |
| Installer em execução | `conclua a instalação em andamento antes de mudar os discos.` |
| Imagem montada em K, qualquer mudança | `desmonte a imagem em K: antes de mudar os discos.` |
| K, V → V, K | nenhuma |
| Desejado igual ao atual, com Installer em execução e imagem montada | nenhuma |
| Letra de um disco que será removido | nenhuma |

- [ ] **Step 3:** Rodar as duas classes. Esperado: não compila.
- [ ] **Step 4:** Implementar e rodar de novo. Esperado: tudo passa.
- [ ] **Step 5:** Commit `feat: add rules to change virtual drives`.

### Task 5: Acesso ao Windows e tela

**Files:**
- Create em `PlaynitePlugin/Settings/`: `WindowsVirtualDriveSystem.cs`, `DriveLetterScript.cs`, `VirtualDriveSettings.cs`
- Modify: `PlaynitePlugin.csproj` (`<Reference Include="System.Management" />`), `Settings/VnManagerSettings.cs`, `ISettingsPrompts.cs`, `PlayniteSettingsPrompts.cs`, `DiskImageSettingsTab.xaml(.cs)`, `VnManagerPlugin.cs:78`
- Test em `PlaynitePlugin.Tests/`: `DriveLetterScriptTests.cs`, `VirtualDriveSettingsTests.cs`, `VnManagerSettingsTests.cs`, `VnManagerSettingsViewTests.cs`, `SettingsFixture.cs`

**Interfaces:**
- Consumes: tudo da tarefa 4 e `VirtualDriveLetters` da tarefa 3.
- Produces:
  - `VnManagerSettings(store, isInstallerRunning, prompts, IVirtualDriveSystem drives, logger)` com `VirtualDriveSettings Drives { get; }`
  - `VirtualDriveSettings`: `IReadOnlyList<int> Counts` (0 a 15), `int Count`, `ObservableCollection<VirtualDriveRow> Rows`, `bool CanChangeCount`, `bool CanChangeLetters`, `string Warning`, `bool HasChanged`
  - `VirtualDriveRow`: `string Name` (`Disco 1`), `char? Letter`, `IReadOnlyList<DriveLetterOption> Options`; `DriveLetterOption(string Name, char? Letter)`, com `Automática` primeiro e só em discos novos
  - `ISettingsPrompts`: `void RunWithProgress(string text, Action action)`, `bool ConfirmOpeningDriveProgram(string message)`, `void ShowDriveWarning(string message)`, `void OpenProgram(string path)`
  - `static string DriveLetterScript.Create(IReadOnlyDictionary<int, char> letters)`

- [ ] **Step 1: Escrever os testes de `DriveLetterScript`.** O texto contém só os índices e letras recebidos; índice fora de 0 a 14, letra fora de `C` a `Z` e mapa vazio lançam `ArgumentException`.
- [ ] **Step 2: Escrever os testes do estado da tela**, com um `FakeVirtualDriveSystem` em `SettingsFixture`:
  - `Current_drives_are_shown`: K e V no Windows, sem campo salvo: `Count` 2, sem aviso, `HasChanged` falso.
  - `Increasing_the_count_adds_automatic_rows` e `Decreasing_the_count_removes_the_last_rows`.
  - `Options_have_free_letters_and_letters_of_these_drives`: exclui A, B e C (em uso); inclui K e V.
  - Avisos:

| Situação | `CanChangeCount` | `CanChangeLetters` | `Warning` |
| --- | --- | --- | --- |
| Sem a DLL | não | sim | `Não é possível mudar a quantidade por aqui. Defina a quantidade em "Number of Drives" no VirtualCloneDrive e abra esta página de novo.` |
| `GetDrives` lança | não | não | `Não foi possível ler os discos virtuais. Confira a instalação do VirtualCloneDrive e abra esta página de novo.` |
| Salvo K; Windows tem K e V | sim | sim | `Os discos mudaram fora do Playnite. Confira e salve para usar os discos atuais.` |

- [ ] **Step 3: Escrever os testes de salvar**, em `VnManagerSettingsTests`:
  - `Saving_another_tab_does_not_touch_the_drives`: nenhuma chamada de mudança; o JSON não ganha o campo.
  - `Saving_drives_writes_the_resulting_letters`: o arquivo recebe as letras do resultado, não as pedidas.
  - `Saving_adopts_drives_changed_outside_playnite`: grava K e V sem chamar o Windows, mesmo com o Installer em execução.
  - `Cancelling_changes_no_drive` e `Drive_errors_block_every_change`.
  - `Changing_drives_needs_the_program`: executável vazio mostra `Imagens de disco > VirtualCloneDrive: informe o executável.`
  - `Failed_count_keeps_saved_letters_and_offers_the_program`: mensagem `Não foi possível mudar a quantidade de discos. Abrir o VirtualCloneDrive para mudar por lá?`; as outras mudanças são gravadas.
  - `Unchanged_letters_are_reported`: `Algumas letras não mudaram:` seguido de `Disco 2 continua em L:.` ou `Disco 2 está sem letra e não será usado.`, uma por linha.
- [ ] **Step 4: Escrever os testes da aba**, em `VnManagerSettingsViewTests`, com a janela aberta como em `Added_rule_is_ready_for_typing_and_keeps_the_typed_text`: escolher `Quantidade` 3 mostra três listas de letras; escolher V no disco 2 muda `Rows[1].Letter`; sem a DLL, só `Quantidade` fica desabilitada; sem `VCDPrefs.exe`, o botão não aparece.
- [ ] **Step 5:** Rodar `PlaynitePlugin.Tests`. Esperado: não compila.
- [ ] **Step 6: Implementar `WindowsVirtualDriveSystem`.**
  - Discos: WMI `Win32_CDROMDrive`, `PNPDeviceID` contendo `VEN_ELBY&PROD_CLONEDRIVE`, índice em `SCSITargetId`, letra em `Drive`. Imagem montada: `Directory.Exists("K:\\")`.
  - Letras usadas: `DriveInfo.GetDrives()`.
  - Quantidade: `ElbyVCD.dll` da pasta de sistema, `Cdecl`: `int VCCDInit(int version)` com 1, uma vez, e `int VCCDSetDrives(int count)`. Retorno diferente de 1 é falha. `CanChangeCount` exige processo de 32 bits, DLL presente e `VCCDInit(1) == 1`, sem lançar exceção.
  - Letras: `%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe -NoProfile -NonInteractive -EncodedCommand`, com `Verb = "runas"` e janela oculta. `Win32Exception` 1223 vira `OperationCanceledException`; saída diferente de 0 é falha.
  - Script: conferir que cada índice é um disco do VirtualCloneDrive; guardar o volume (`mountvol X: /L`) e a letra atual; remover as letras envolvidas (`mountvol X: /D`); atribuir as novas (`mountvol Y: <volume>`). Se algo falhar, devolver as letras originais e sair com 1.
- [ ] **Step 7: Implementar a tela** conforme as prévias, entre "Programa" e "Tempos". `EndEdit` aplica os discos com `RunWithProgress("Ajustando os discos virtuais...")` e depois grava os arquivos. Registrar quantidade anterior e nova, letras, duração, recusa e tipo da falha. O botão `Abrir VirtualCloneDrive` abre o `VCDPrefs.exe` da pasta do executável configurado.

Texto de ajuda: `O disco 1 do jogo usa a primeira letra, o disco 2 usa a segunda, e assim por diante. A quantidade vale para todo o VirtualCloneDrive. Trocar uma letra pede permissão de administrador; em Automática, o Windows escolhe.`

- [ ] **Step 8:** Rodar as três suítes do Manager. Esperado: tudo passa. Capturar a aba e comparar com as prévias.
- [ ] **Step 9:** Acrescentar o ADR-008 em `docs/DECISIONS.md`: o plugin muda os discos, a função não é documentada, só a troca de letras pede administrador e o Installer nunca muda o sistema.
- [ ] **Step 10:** Commit `feat: configure virtual drives in settings`.

### Task 6: Verificação final e validação com o Guto

- [ ] **Step 1:** Rodar todas as suítes dos dois repositórios, `Playnite VN Protocol/scripts/verify-consumers.ps1` e `git diff --check`. Revisar os dois diffs contra a especificação.
- [ ] **Step 2:** Pedir autorização e publicar: Manager e depois Installer, primeiro com `-WhatIf`.
- [ ] **Step 3:** Validar no Playnite, com o Guto:
  1. 0 → 2 discos com letra automática, sem pedido de administrador;
  2. trocar uma letra e aceitar; trocar duas letras entre si;
  3. trocar uma letra e recusar: a mensagem informa a letra mantida;
  4. mudar a quantidade com uma imagem montada: a tela recusa;
  5. instalar um jogo de teste com 2 ISOs: o disco 1 usa a primeira letra;
  6. deixar 1 disco e tentar o mesmo jogo: a instalação não começa e a mensagem indica a aba.
- [ ] **Step 4:** Registrar os resultados na especificação. Merge e push só com pedido do Guto.
