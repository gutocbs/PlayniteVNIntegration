# Dispatcher de UI e pasta portátil fixa: design

Data: 26/12/2026
Status: desenho aprovado por Guto; especificação aguardando revisão
Base: `09f846c`
Achados: UI-01, C-03 e a parte do Manager em C-01 e C-06 de `docs/FINAL-REVIEW-2026-12-26.md`

## Objetivo

Ter um único caminho para a thread de UI do Playnite e não oferecer uma troca de pasta que o Installer recusa.

## Dispatcher

- `IResultReadyUiDispatcher` passa a se chamar `IUiDispatcher`, em `PlayniteInstallation/Transport/IUiDispatcher.cs`, com dois métodos:
  - `void BeginInvoke(Action action)`: agenda e retorna;
  - `T Invoke<T>(Func<T> action)`: executa e devolve o resultado.
- `PlayniteUiDispatcher` sai de `PluginInstallWorkflowCoordinator` para `PlaynitePlugin/Installation/PlayniteUiDispatcher.cs`, como classe interna. É o único ponto que acessa `api.MainView.UIDispatcher`, e o acesso continua ocorrendo só na chamada.
- O coordenador cria uma instância e a entrega também a `PlayniteInteractionDialog`, que passa a usar `Invoke`.
- Em `StartResultSynchronization`, a chamada inicial de `ApplyTerminalOutcomes` passa a ser agendada pelo dispatcher, como as outras duas etapas. Se o Playnite estiver encerrando, a falha ao agendar é registrada em log, como nelas.
- As quatro implementações de teste da interface são ajustadas. Não se criam aliases para o nome antigo.

`ResultReadyListener` e `UiSignalSubscription` mantêm seus nomes.

## Pasta do jogo portátil

- Quando `Configuration.FlowKind` for `Portable`, "Pasta do jogo" aparece somente para leitura e seu botão "Procurar..." não é exibido.
- Executável e arquivos extras continuam editáveis.
- Em `InstallerBacked`, a tela não muda.
- A tela de destino portátil, exibida quando a pasta sugerida já tem conteúdo, continua permitindo a escolha.

A mudança visual segue a skill `frontend-design` e usa os recursos do tema do Playnite já presentes na tela.

## Protocol

- Atualiza para `1.0.0-alpha.12`, inclusive o literal em `ProtocolConsumerTests.cs`.
- `OrchestratorWakeEvent` é removido; o Manager usa `TransportEventNames.OrchestratorWakeNameForCurrentUser()`.

## Critérios de aceitação

- **Dado que** o Installer pede uma interação, **quando** o diálogo abre, **então** ele passa por `IUiDispatcher` e a resposta só é gravada após a escolha.
- **Dado que** há resultados terminais ao iniciar, **quando** a sincronização começa, **então** eles são aplicados pelo dispatcher.
- **Dado que** o fluxo é portátil, **quando** a configuração abre, **então** a pasta não pode ser editada e a confirmação devolve a pasta autorizada.
- **Dado que** o fluxo usa instalador, **quando** a configuração abre, **então** a pasta pode ser editada.

## Testes

- `PlaynitePlugin.Tests`: diálogo pelo dispatcher, aplicação inicial de resultados e modo somente leitura.
- Suítes `PlayniteInstallation.Tests` e `Tests` completas.
- Validação manual no Playnite: abrir a configuração nos dois fluxos.

## Fora do escopo

Normalização de `SourcePath` (C-11), verificações de `PlayniteResultApplier` (C-12) e textos em inglês vindos do Installer (C-13).
