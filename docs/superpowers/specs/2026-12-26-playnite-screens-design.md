# Importação e configurações em telas do Playnite: design

Data: 26/12/2026
Status: aprovado por Guto em 26/12/2026, com o texto da aba Logs ajustado
Decidido por Guto: a importação passa a fazer parte do VN Manager.

## Objetivo

O usuário importa Visual Novels e configura o plugin por telas do Playnite, sem script PowerShell e sem editar JSON.

## Telas

As prévias estão em `2026-12-26-playnite-screens/`. Os controles usam os estilos e as cores do tema ativo (`DynamicResource`), sem cor fixa, como as janelas de instalação atuais. A moldura da página de configurações pertence ao Playnite; a prévia dela é aproximada.

### Menu principal, seção "VN Manager"

- **Importar arquivos...**
- **Atualizar caminhos...** (hoje "Update Archive Paths")
- **Configurações...** (abre a página do plugin)

### Janela de importação

Campos: pasta, extensões (`.zip`, `.rar`, `.7z`) e "Incluir subpastas". "Atualizar caminhos" usa a mesma janela, com título, texto e botão próprios.

- Na primeira vez, as três extensões e as subpastas vêm marcadas, como o script funciona hoje.
- Ao confirmar, a pasta e as opções são guardadas e valem para as duas ações.
- Sem extensão marcada, ou com pasta vazia ou inexistente, a janela mostra o erro e continua aberta.
- A busca mostra o progresso do Playnite e pode ser cancelada antes de qualquer mudança na biblioteca.
- O resumo final mantém os contadores e as listas atuais.

### Página de configurações

Uma aba por assunto:

| Aba | Campos | Arquivo |
| --- | --- | --- |
| Instalação | Extração temporária, Jogos portáteis | `settings.json` |
| Imagens de disco | VirtualCloneDrive, tempo de montagem, espera pela reprodução automática | `disk-image.json` |
| Launchers | Locale Emulator, Perfil | `locale-emulator.json` |
| Launchers | NoRegionLoader | `no-region-loader.json` |
| Processos | Processos monitorados, tempos, limpeza ao fechar, regras por executável | `process-management.json` |
| Logs | Execução dos jogos | `logging.json` |
| Logs | Instalação | `settings.json` |

Cada aba é uma tela própria no código e tem rolagem vertical quando o conteúdo não cabe na janela. Uma configuração nova entra na aba do seu assunto; um assunto novo ganha outra aba. As abas pertencem a uma única página: Salvar e Cancelar valem para todas. Um erro de validação informa a aba e o campo.

O perfil do Locale Emulator é escolhido pelo nome, lido do `LEConfig.xml` ao lado do executável. Se a lista não puder ser lida, o campo aceita o identificador. Um perfil salvo que não esteja na lista é mantido e exibido pelo identificador.

Na aba Logs, a seção se chama "Dias de uso mantidos" e explica: "Cada dia de uso gera um arquivo de log. Com 14, ficam os logs dos 14 dias de uso mais recentes; dias sem uso não contam. Aceita de 1 a 365." Esse é o comportamento atual do Manager e do Installer: o limite conta arquivos diários, não dias corridos.

Os intervalos de verificação (`pollingInterval`, `ReadinessPollInterval`) não aparecem na tela e são preservados.

## Onde os valores ficam

**Escolhido: a tela lê e grava os arquivos JSON atuais.** O `LauncherSupervisor` e o Installer são processos separados e já leem esses arquivos. Eles não mudam, os valores atuais aparecem na tela e as publicações continuam preservando a configuração.

Descartados:

- **Guardar no Playnite e gerar os JSON:** cria duas cópias que podem divergir.
- **Enviar pelo VN Protocol:** exige nova versão do pacote e mudança nos dois consumidores, sem ganho para o usuário.

Somente as opções da janela de importação usam o armazenamento de configurações do plugin no Playnite, pois nenhum outro processo as lê.

## Leitura e gravação

1. Os valores são lidos ao abrir a página. Cancelar não grava nada.
2. Salvar altera só os campos da tela. Campos desconhecidos ou antigos, como `LibraryRoot`, permanecem no arquivo.
3. Só arquivos com mudança são gravados, cada um por arquivo temporário e substituição. A gravação dos seis arquivos não é uma transação única: se uma falhar, a tela informa qual arquivo falhou e o log registra o erro.
4. Se `settings.json` só tiver `LibraryRoot`, a tela mostra as pastas que o Installer calcula hoje: `<LibraryRoot>\.vn-orchestrator-staging` e `LibraryRoot`.
5. Arquivo ausente mostra os valores padrão. Arquivo inválido mostra um aviso e não é sobrescrito sem confirmação; antes disso, uma cópia `.bak` é criada.
6. Execução: a mudança vale no próximo jogo iniciado. Instalação: vale na próxima vez que o Installer iniciar.

## Validação ao salvar

- As duas pastas devem ser caminhos absolutos e ser preenchidas juntas. Podem ficar vazias apenas enquanto `settings.json` não existir; nesse caso o arquivo não é criado e a instalação continua indisponível, como hoje.
- Executável alterado na tela deve existir. Um caminho já salvo e não alterado não bloqueia as outras mudanças, mesmo que o programa não esteja instalado.
- Executável pode continuar vazio, mas não pode ser apagado depois de configurado. Com ele vazio, os outros campos do mesmo arquivo não podem ser alterados, porque o Installer recusa um arquivo sem o executável.
- Ao alterar o Locale Emulator ou o perfil, os dois devem estar preenchidos.
- Tempos devem ser maiores que zero. A espera pelos processos monitorados aceita zero.
- Os dias de uso mantidos nos logs vão de 1 a 365.
- Cada regra precisa do nome do executável; o tempo é opcional.
- As pastas não podem mudar enquanto o `VNInstallOrchestrator` estiver em execução. A tela pede para concluir a instalação antes.

## Regras da importação

O comportamento do script é mantido:

- agrupamento de RAR, ZIP e 7z em partes, com a mesma escolha do arquivo principal;
- comparação pelo nome, sem diferenciar maiúsculas e minúsculas;
- jogo existente é ignorado na importação;
- jogo novo entra como não instalado, com gênero "Visual Novel" e o arquivo como `InstallDirectory`;
- "Atualizar caminhos" ignora jogos instalados, não encontrados e duplicados;
- arquivos e pastas ocultos continuam fora da busca;
- falha em um arquivo não interrompe os demais, e o log não expõe o caminho completo.

O filtro vale para o formato: `.zip` inclui `.z01` e `.zip.001`; `.7z` inclui `.7z.001`; `.rar` inclui `.part1.rar`.

## Componentes

Tudo fica no repositório do VN Manager, sem projeto ou dependência nova.

| Projeto | Responsabilidade |
| --- | --- |
| `PlayniteInstallation` | Regras sem Playnite: busca e agrupamento de arquivos, decisão de importar ou atualizar, leitura, validação e gravação das configurações, leitura dos perfis. |
| `PlaynitePlugin` | Menu, janela, página de configurações (`ISettings`), acesso à biblioteca e diálogos. |

O Installer e o Protocol não mudam. Um novo registro em `docs/DECISIONS.md` descreve a entrada da importação no Manager e a edição dos arquivos pela tela.

## Troca do Importer antigo

1. O código novo é publicado com o Manager, depois dos testes manuais da alpha.12.
2. Guto valida a importação e as configurações no Playnite.
3. Com autorização dele, o atalho `Extensions\VNArchiveImporter` é removido. Até lá, os dois menus coexistem e, como jogos existentes são ignorados, usar ambos não duplica jogos.
4. A pasta `Playnite VN Importer` permanece como referência, com aviso de descontinuação no `AGENTS.md`. O `AGENTS.md` da raiz também é atualizado.

O rollback do Manager restaura também os arquivos de `Configuration` da cópia de segurança. O `settings.json` fica fora dela e permanece compatível com a versão anterior.

## Critérios de aceitação

- **Dado que** só `.rar` está marcado, **quando** a pasta contém `.zip`, `.rar` e `.7z`, **então** só os jogos em RAR são importados.
- **Dado que** "Incluir subpastas" está desmarcado, **quando** a importação roda, **então** só arquivos da pasta escolhida são considerados.
- **Dado que** a importação foi confirmada antes, **quando** a janela é reaberta, **então** ela mostra a última pasta e as últimas opções.
- **Dado que** um jogo está instalado, **quando** os caminhos são atualizados, **então** `InstallDirectory` não muda.
- **Dado que** existem configurações em JSON, **quando** a página é aberta, **então** ela mostra os valores em uso.
- **Dado que** só o NoRegionLoader mudou, **quando** o usuário salva, **então** só `no-region-loader.json` é gravado e seus demais campos permanecem.
- **Dado que** um valor é inválido, **quando** o usuário salva, **então** nada é gravado e a tela explica o que corrigir.
- **Dado que** o tema do Playnite muda, **quando** as telas são abertas, **então** elas acompanham o tema.

## Testes

- Os casos de `VNArchiveImporter.Tests.ps1` são refeitos em C#, mais filtros de extensão e subpastas.
- Configurações: leitura, preservação de campos, formato antigo, arquivo ausente e inválido, validações e falha de gravação.
- Os arquivos gravados são lidos pelos carregadores do supervisor nos testes do Manager. Para o Installer, os testes verificam nomes e formatos dos campos de `settings.json` e `disk-image.json`.
- Testes das telas, como os de `InstallationConfigurationViewTests`.
- Validação manual no Playnite: tema atual e padrão, importação, atualização, todas as abas, instalação e início de um jogo após mudar as configurações.

## Fora do escopo

Escolha das letras de unidade para montar discos. Guto pretende adicioná-la depois; ela entra na aba "Imagens de disco" e exigirá mudança no Installer, que faz a montagem e hoje não tem essa opção.

Também ficam fora: importação automática, prévia dos jogos antes de importar, tradução das telas para outros idiomas e telas para o modo Fullscreen.
