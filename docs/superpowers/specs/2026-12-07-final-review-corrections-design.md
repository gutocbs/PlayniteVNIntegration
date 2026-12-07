# Correções da revisão final do Playnite VN Manager — Design

Data: 2026-12-07
Status: aprovado em brainstorming; implementação ainda não iniciada
Base revisada: commit `c895f4e` (`main`, alinhado a `origin/main`)

## Contexto

A revisão final do VN Manager consolidou quatro correções e uma limpeza documental:

1. duas continuações assíncronas notificam o Playnite fora do dispatcher de UI;
2. a versão consumida de `VNInstallation.Protocol` está repetida em três projetos e o README repete uma versão obsoleta;
3. logs contêm paths e argumentos completos, usam um arquivo crescente e podem criar fallback por processo;
4. dois testes ignoram o token de cancelamento do runner;
5. a pasta `docs` contém relatórios, specs e planos de trabalhos concluídos que não serão mais utilizados.

As decisões abaixo corrigem esses pontos nas fronteiras existentes. Uma refatoração ampla de `PluginInstallWorkflowCoordinator` será planejada separadamente por outro agente e não faz parte deste trabalho.

## Objetivos

- Garantir que notificações e callbacks visíveis do Playnite passem pelo `PlayniteUiDispatcher`.
- Preservar a execução assíncrona de persistência e ativação do Orchestrator fora da UI.
- Manter uma única versão consumida do Protocol dentro do Manager sem transferir ownership do pacote para o consumidor.
- Preservar nomes úteis para diagnóstico, removendo paths e argumentos sensíveis.
- Produzir um único arquivo diário compartilhado por Supervisor, launchers e `ProcessManagement`.
- Limitar a quantidade de logs diários de forma configurável e best-effort.
- Eliminar os dois avisos `xUnit1051` sem alterar o comportamento testado.
- Remover documentação histórica de desenvolvimento que não possui uso atual.

## Não objetivos

- Refatorar ou decompor `PluginInstallWorkflowCoordinator`.
- Mover UI, persistência ou transporte entre projetos.
- Alterar contratos, tipos ou valores de enum do `VNInstallation.Protocol`.
- Fazer o Manager controlar qual versão o repositório Protocol produz.
- Importar `.props` ou outros arquivos de build diretamente de um repositório irmão.
- Misturar os logs internos do Playnite com o log próprio do Supervisor.
- Criar um arquivo de log por projeto, launcher ou processo.
- Registrar paths completos, diretórios de trabalho ou valores de argumentos.
- Alterar políticas de supervisão, cleanup, cancelamento ou tracking de jogo.
- Executar deploy real ou validação manual no Playnite durante a implementação automatizada.

## Abordagem escolhida

As correções permanecem nos componentes que já possuem cada responsabilidade:

- `PluginInstallWorkflowCoordinator` detecta falha de dispatch, solicita cancelamento e encaminha a notificação ao dispatcher;
- `Directory.Build.props` centraliza somente a versão que os projetos do Manager consomem;
- o repositório Protocol continua dono do pacote, de sua versão produzida e do gate cross-consumer;
- `Logging` concentra configuração, nome diário, retenção e escrita best-effort;
- `HostComposition` carrega a configuração, resolve o arquivo diário, aplica retenção e fornece a mesma infraestrutura de logging aos launchers e ao gerenciamento de processos;
- documentação operacional atual é mantida; artefatos históricos concluídos são removidos.

Não será criado um novo framework de logging, um serviço global de UI nem uma abstração antecipando a futura refatoração do coordinator.

## Afinidade de UI do Playnite

### Escopo da correção

Os caminhos afetados são as continuações de:

- `DispatchPortableConfigurationAsync`;
- `DispatchInstallerLaunchAsync`.

Persistência do command e ativação do Orchestrator continuam fora da thread de UI.

Quando a Task falhar ou retornar `OrchestratorActivated = false`:

1. solicitar cancelamento correlacionado por `PlayniteGameId`;
2. preservar o mecanismo atual de conclusão local do `PendingInstallCompletionRegistry`;
3. enfileirar a notificação por `PlayniteUiDispatcher.BeginInvoke`;
4. não iniciar retry automático nem alterar outros workflows.

O pedido de cancelamento ocorre antes do enqueue da notificação. Não será adicionada sincronização artificial entre a conclusão local e a exibição da mensagem.

### Fronteira testável

Será introduzido somente o menor helper interno necessário para caracterizar o tratamento da falha sem construir todo o plugin Playnite. Ele recebe as ações de cancelamento/notificação e o dispatcher existente; não assume novas responsabilidades e não se torna uma arquitetura paralela.

Os demais acessos à UI não serão reorganizados nesta implementação. A futura refatoração deverá partir do comportamento preservado por esses testes.

## Ownership e versão do Protocol

### Divisão de responsabilidades

O repositório **Playnite VN Protocol** continua responsável por:

- contratos compartilhados;
- versão produzida pelo pacote;
- empacotamento e compatibilidade;
- documentação autoritativa do protocolo;
- gate cross-consumer.

O VN Manager é responsável somente por declarar qual versão consome.

### Centralização local

`Directory.Build.props` recebe:

```xml
<VNInstallationProtocolVersion>1.0.0-alpha.10</VNInstallationProtocolVersion>
```

As referências explícitas permanecem em:

- `PlayniteInstallation`, porque implementa domínio e transporte com tipos do Protocol;
- `PlaynitePlugin`, porque seus diálogos e coordinator usam contratos diretamente;
- `PlayniteInstallation.Tests`, porque os testes constroem e validam esses contratos diretamente.

Cada `PackageReference` passa a usar `$(VNInstallationProtocolVersion)`. Não será usada transitividade implícita como substituição para uma dependência direta real.

### Documentação

O README do Manager não repetirá a versão literal nem instruções autoritativas de versionamento. Ele manterá apenas uma descrição curta de que o pacote é compartilhado e uma referência ao gate oficial no repositório Protocol.

## Política de logging

### Separação de logs

- Eventos de `PlaynitePlugin` continuam em `LogManager.GetLogger`, sob controle do Playnite.
- `LauncherSupervisor`, launchers, `Launcher.Supervision` e `ProcessManagement` continuam usando `IAppLogger`/`AppLogger`.
- Esses componentes escrevem no mesmo arquivo diário; nenhum projeto recebe log próprio.

### Arquivo diário

O nome padrão passa a ser:

```text
vnmanager-yyyy-MM-dd.log
```

Se `--log` fornecer outro nome-base, por exemplo `custom.log`, o arquivo efetivo será `custom-yyyy-MM-dd.log`. O diretório configurado permanece respeitado.

O fallback atual `<base>.<pid>.log` será removido. Uma falha de escrita descarta o evento depois da tentativa e nunca impede o launch.

### Configuração

Adicionar `LauncherSupervisor/Configuration/logging.json`:

```json
{
  "MaxLogFiles": 14
}
```

Regras:

- default `14` quando o arquivo estiver ausente;
- valores válidos entre `1` e `365`, inclusive;
- JSON malformado ou valor fora do intervalo usa o default;
- falha de leitura também usa o default;
- configuração inválida nunca impede o jogo de iniciar.

O arquivo e seu loader pertencem ao projeto `Logging`, não a `ProcessManagement` nem a um launcher concreto.

### Retenção

A retenção ocorre dentro de `HostComposition.CreateRegistry`, antes de devolver o registry usado para resolver o launcher:

- considerar somente arquivos diários que correspondam exatamente ao nome-base configurado;
- ordenar pela data `yyyy-MM-dd` do nome;
- preservar os `MaxLogFiles` mais recentes, incluindo o arquivo do dia no limite;
- ignorar arquivos fora do padrão, subdiretórios e reparse points;
- continuar após falha individual de exclusão;
- não registrar paths ou nomes dos arquivos removidos;
- nunca bloquear o launch por falha de cleanup.

Como múltiplos supervisores podem iniciar no mesmo dia, a operação deve tolerar arquivo já removido e concorrência entre processos sem tratá-las como falha fatal.

## Conteúdo dos logs

### Permitido

- nome do jogo;
- nome-base do executável obtido com `Path.GetFileName`;
- nome lógico do launcher;
- `GameId` e `ExecutionId`;
- IDs de processos;
- contagens, presença de valores, estados, códigos de erro e exit codes.

### Proibido

- path completo do jogo, supervisor ou ferramenta;
- diretório de trabalho;
- linha de comando construída;
- valores individuais dos argumentos do jogo;
- conteúdo de arquivos ou configuração.

O plugin deixa de registrar `Supervisor`, `Executable` e `Arguments` completos. O log do Supervisor deixa de registrar o path completo em `Executable` e usa `ExecutableName`.

Nome do jogo, executável e demais valores textuais controláveis são convertidos para uma única linha, substituindo `\r` e `\n` antes da escrita. Para argumentos, registrar somente `ArgumentCount` ou `ArgumentsPresent`.

Não será criado hash de path: `GameId` e `ExecutionId` já fornecem correlação suficiente.

## Correção dos testes canceláveis

Os dois waits sinalizados em `OrchestratorDispatchServiceTests` passam a usar sobrecargas compatíveis com `TestContext.Current.CancellationToken`.

Devem permanecer inalterados:

- timeouts atuais;
- ordenação entre persistência, ativação e sinalização;
- comportamento de cancelamento;
- código de produção exercitado.

Não serão reestruturados testes não relacionados.

## Limpeza documental

### Remover

- `docs/FINAL-REVIEW.md`;
- `docs/FINAL-REVIEW-2026-12-02.md`;
- todos os planos concluídos atualmente em `docs/superpowers/plans/`;
- todas as specs concluídas anteriores em `docs/superpowers/specs/`.

### Manter

- `docs/ARCHITECTURE.md`;
- `docs/DECISIONS.md`;
- `docs/Launcher Contract.md`;
- `docs/LAUNCHER_RESOLUTION.md`;
- `docs/LAUNCHER_SCOPE.md`;
- `docs/logging.md`;
- `docs/Principios de Design.md`;
- esta spec enquanto as correções ainda estiverem em implementação ou validação.

README e `AGENTS.md` devem continuar apontando somente para documentos atuais. A remoção dos artefatos históricos não deve deixar links quebrados.

## Tratamento de falhas

- falha de dispatch: cancelar o workflow correlacionado e notificar pelo dispatcher;
- falha de configuração de logging: usar `MaxLogFiles = 14`;
- falha de retenção: continuar com os demais arquivos e iniciar o jogo;
- falha de escrita: descartar o evento, sem fallback e sem afetar o launch;
- falha inesperada fora dessas fronteiras: preservar o comportamento atual e os códigos de erro existentes.

## Testes automatizados

### Dispatcher

Cobrir:

- cancelamento solicitado antes do enqueue da notificação;
- notificação não executada na continuação assíncrona;
- notificação executada somente quando o dispatcher processa a ação;
- mesmo comportamento para portátil e instalador.

### Logging

Cobrir:

- default `14` para arquivo ausente;
- limites válidos `1` e `365`;
- JSON malformado, leitura falha e valores `0`, negativos e `366` usando default;
- resolução do nome diário padrão e customizado;
- todos os componentes usando o mesmo path diário;
- retenção abaixo, no limite e acima do limite;
- preservação do arquivo diário atual;
- arquivos fora do padrão e reparse points intocados;
- falha individual de exclusão não interrompendo as demais;
- ausência de fallback por PID;
- nome do jogo e nome-base do executável presentes;
- paths completos e argumentos ausentes;
- normalização de `\r` e `\n`.

### Protocol e warnings

Cobrir/verificar:

- três referências usando `$(VNInstallationProtocolVersion)`;
- gate cross-consumer oficial;
- build sem os dois `xUnit1051`;
- garantias originais dos testes de sinalização preservadas.

### Documentação

Verificar:

- ausência dos relatórios e artefatos históricos aprovados para remoção;
- ausência de links vivos para arquivos removidos;
- ausência de versão literal do Protocol no README do Manager;
- `docs/logging.md` descrevendo apenas a política vigente.

## Validação

Executar, em sequência:

1. testes focados do dispatcher;
2. testes focados de logging/configuração/retenção;
3. `dotnet run --project VNManager/Tests/Tests.csproj`;
4. `dotnet run --project VNManager/PlaynitePlugin.Tests/PlaynitePlugin.Tests.csproj`;
5. `dotnet run --project VNManager/PlayniteInstallation.Tests/PlayniteInstallation.Tests.csproj`;
6. build Debug de `VNManager/Launcher.sln`;
7. publish Release de `LauncherSupervisor`;
8. build Release de `PlaynitePlugin`;
9. `scripts/Publish-Extension.Tests.ps1`;
10. `scripts/Rollback-Extension.Tests.ps1`;
11. gate oficial `Playnite VN Protocol/scripts/verify-consumers.ps1`;
12. `git diff --check`;
13. busca por paths/argumentos completos nos call sites de logging;
14. busca por referências aos documentos removidos.

Os testes de processo não devem ser interrompidos e nenhum processo `VnTest*` pode permanecer após a execução.

## Arquivos e áreas previstos

Produção/configuração:

- `Directory.Build.props`;
- três `.csproj` consumidores do Protocol;
- `VNManager/PlaynitePlugin/Installation/PluginInstallWorkflowCoordinator.cs`;
- pequena fronteira interna de teste no projeto do plugin, se necessária;
- `VNManager/PlaynitePlugin/VnManagerPlugin.cs`;
- `VNManager/Logging/AppLogger.cs`;
- opções/loader de logging no projeto `Logging`;
- `VNManager/Host/HostComposition.cs`;
- `VNManager/LauncherSupervisor/SupervisorArguments.cs`;
- `VNManager/LauncherSupervisor/Configuration/logging.json`;
- call sites que atualmente registram path completo do executável.

Testes:

- `VNManager/PlaynitePlugin.Tests` para dispatcher e valores do log do plugin;
- `VNManager/Tests/AppLoggerTests.cs`;
- novos testes focados de opções/retenção, seguindo a organização atual;
- `VNManager/Tests/SupervisorArgumentsTests.cs`;
- `VNManager/PlayniteInstallation.Tests/OrchestratorDispatchServiceTests.cs`.

Documentação:

- `README.md`;
- `docs/logging.md`;
- remoções listadas na seção de limpeza documental.

Nenhum outro arquivo deve ser alterado sem necessidade diretamente descoberta e justificada durante a implementação.

## Comportamentos a preservar

- somente `PlaynitePlugin` depende do SDK do Playnite;
- `PlayniteInstallation` permanece Playnite-free e `netstandard2.0`;
- persistência de command precede ativação do Orchestrator;
- correlação, idempotência e lock por jogo permanecem inalterados;
- cancelamento não encerra o jogo;
- cleanup continua limitado a processos/serviços configurados;
- nomes de launcher permanecem identificadores lógicos case-insensitive;
- configuração operacional continua externa ao código;
- logging nunca impede o launch;
- scripts de publish preservam configuração local e rollback valida o backup;
- validação automatizada não é apresentada como runtime real do Playnite.

## Critérios de aceitação

1. Falhas nas duas ativações assíncronas nunca chamam `api.Notifications.Add` fora do dispatcher.
2. Cancelamento correlacionado continua solicitado antes da notificação.
3. As três referências ao Protocol usam uma única propriedade local de versão.
4. README do Manager não repete a versão literal nem assume ownership da documentação do Protocol.
5. Supervisor, launchers e `ProcessManagement` escrevem no mesmo arquivo diário.
6. O limite configurado preserva os `N` logs diários mais recentes; default `14`.
7. Configuração ou retenção de logging inválida/falha não impede o jogo de iniciar.
8. Nenhum fallback por processo é criado.
9. Logs preservam nome do jogo e nome-base do executável, mas não paths ou argumentos completos.
10. Os dois `xUnit1051` desaparecem sem alterar as garantias dos testes.
11. Relatórios, specs e planos concluídos aprovados para remoção deixam de existir, sem links quebrados.
12. Suítes, builds, scripts operacionais e gate cross-consumer passam.

## Limites de validação manual

Após os gates automatizados, validar separadamente:

- afinidade real das notificações dentro do Playnite;
- jogo portátil e fluxo com instalador após falha de ativação;
- geração e retenção de logs em instalações reais com execuções simultâneas;
- diagnóstico com nome do jogo/executável sem exposição de paths;
- publish e rollback contra uma instalação real, caso desejado.
