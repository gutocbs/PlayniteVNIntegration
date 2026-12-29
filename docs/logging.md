# Logging

## Objetivo

O supervisor, os launchers e o gerenciamento de processos escrevem no mesmo
arquivo diário. O plugin do Playnite continua usando somente o log interno do
Playnite (`LogManager.GetLogger`); os dois fluxos não são misturados.

A implementação fica no projeto `Logging` (`IAppLogger` / `AppLogger`). Os
callers informam o evento; timestamp, formato, arquivo e encoding pertencem ao
logger.

## Arquivo diário e retenção

`--log` recebe um caminho-base. Sem o argumento, o base é
`<supervisor>\vnmanager.log`. Para cada data local, o supervisor resolve esse
base uma vez para `<nome>-yyyy-MM-dd<extensão>` — por exemplo,
`vnmanager-2026-12-08.log` — e compartilha esse arquivo entre todos os
componentes daquela execução.

Cada escrita é em append, UTF-8 sem BOM, com compartilhamento de leitura e
escrita; nenhum handle fica aberto durante o jogo. Não há arquivo alternativo
por PID: uma falha de escrita é descartada e nunca impede o launch.

`<configuration-directory>\logging.json` controla a retenção:

```json
{ "MaxLogFiles": 14 }
```

`MaxLogFiles` é o número máximo de arquivos diários do mesmo base, incluindo o
arquivo ativo. Aceita valores de `1` a `365`; configuração ausente, inválida ou
ilegível usa `14`. A retenção roda antes do launch, só considera arquivos com o
nome diário exato no mesmo diretório e preserva o arquivo ativo. Falhas de
retenção não impedem o launch.

A aba Logs das configurações abre a pasta deste log e a do log de instalação
(`%LocalAppData%\VNOrchestrator\Logs`), com o arquivo mais recente selecionado.

## Formato

```text
[Timestamp] [LEVEL] [ExecutionId] [Component] Message | Chave=Valor; Chave=Valor
```

Exemplo:

```text
[2026-08-06 19:55:01.183 -03:00] [INFO] [3f6c…] [ProcessMonitor] Target process started | ProcessName=Eustia
```

- Timestamp local `yyyy-MM-dd HH:mm:ss.fff zzz`, cultura invariante.
- `Level` é `Debug`, `Info`, `Warning` ou `Error`.
- `ExecutionId` correlaciona uma tentativa de execução.
- Quebras de linha em `ExecutionId`, `Component` e `Message` são neutralizadas.
- Em valores de `Data`, `\` vira `\\`, quebras de linha são neutralizadas e `;`
  vira `\;`; `null` é escrito como `null`.

O formato físico é interno ao logger; consumidores não devem depender dele.

## Dados de diagnóstico

Os diagnósticos podem registrar identificador e nome do jogo, launcher lógico,
nome-base do executável, presença de argumentos, identificadores de processo e
tipo de exceção. Não devem registrar caminhos absolutos, linha de comando,
argumentos brutos, conteúdo de exceções nem stack traces. Isso preserva a
utilidade operacional sem expor dados locais nos logs.
