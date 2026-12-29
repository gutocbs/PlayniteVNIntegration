# Importação automática e pastas de logs: design

Data: 29/12/2026
Status: aprovada por Guto em 29/12/2026. Ao escrever o plano, a importação automática passou a adicionar os jogos sem agrupar os avisos da biblioteca (veja "Processo ao abrir")

## Objetivo

1. Importar Visual Novels novas sempre que o Playnite abrir, a partir das pastas e dos tipos de arquivo escolhidos em uma aba de configurações.
2. Abrir as pastas de logs pela aba Logs.

## O que foi verificado

| Verificação | Resultado |
| --- | --- |
| Abertura do Playnite 10.68 (código-fonte e `playnite.log`) | `OnApplicationStarted` é chamado na thread da tela, com a biblioteca aberta e antes da atualização de Steam e JAST |
| `OnLibraryUpdated` | Não serve de gatilho: a atualização inicial não roda sem internet ou fora do prazo, e o evento também ocorre em atualizações manuais |
| Metadados | O Playnite não os baixa para jogos criados por plugin genérico, como já acontece na importação manual |
| Hash completo | 132 MB/s em `M:`; os 206 arquivos (771 GB) levariam cerca de 1h37 |
| Hash parcial (tamanho, primeiros 64 KB e últimos 64 KB) | 206 arquivos em 0,92 s, sem repetição entre eles |
| Id do jogo | Gerado na criação; a instalação altera o mesmo jogo e o Id não depende do nome |
| Arquivos atuais na biblioteca | Dos 206, 5 têm nomes que não aparecem no arquivo da biblioteca. É uma busca de texto, portanto uma estimativa |

## Telas

Prévias em `2026-12-29-automatic-import/`. Os controles usam os estilos e as cores do tema, como as outras abas.

### Aba Importação (nova, a primeira)

- **Importar jogos automaticamente:** desligado por padrão.
- **Pastas:** lista com Adicionar e Remover.
- **Incluir subpastas** e **Tipos de arquivo** (`.zip`, `.rar`, `.7z`): marcados por padrão.

A mudança vale na próxima abertura do Playnite. A janela de importação manual mantém as próprias opções, para que uma busca avulsa não altere a rotina automática.

Ao salvar com a opção ligada, é preciso ter ao menos uma pasta e um tipo. Uma pasta adicionada precisa existir; uma pasta já salva pode estar indisponível, como em um disco externo desconectado.

### Aba Logs

Os logs ficam em dois lugares, então cada linha ganha **Abrir pasta**:

- Execução dos jogos: a pasta de dados do plugin.
- Instalação: `%LocalAppData%\VNOrchestrator\Logs`.

A pasta abre com o log mais recente selecionado, porque a primeira também contém os programas do plugin. Sem log, abre só a pasta. Se ela não existir, uma mensagem informa que ainda não há logs.

## Lista de arquivos importados

Arquivo `imported-archives.json`, na pasta de dados do plugin. Cada item guarda a **identificação do arquivo** (SHA-256 do tamanho, dos primeiros 64 KB e dos últimos 64 KB) e o **Id do jogo**. Em arquivos divididos, vale a parte que inicia a extração.

O nome não identifica itens da lista. Ele só ajuda a ligar um arquivo desconhecido a um jogo já existente, para não duplicar a biblioteca atual.

| Situação | Importação automática | Importação manual |
| --- | --- | --- |
| Na lista, jogo existe, mesmo renomeado | Não cria | Não cria |
| Na lista, jogo não instalado, arquivo mudou de lugar | Atualiza o caminho | Atualiza o caminho |
| Na lista, jogo apagado | Não cria | Cria de novo e guarda o novo Id |
| Fora da lista, há jogo com o mesmo caminho ou nome | Liga ao jogo e guarda | Liga ao jogo e guarda |
| Fora da lista, sem jogo correspondente | Cria e guarda | Cria e guarda |

O caminho só é atualizado se o jogo não está instalado, aponta para um arquivo compactado e esse arquivo não existe mais. Se o disco do arquivo está desconectado, o caminho é mantido. Assim, cópias e jogos de outras lojas não são alterados. "Atualizar caminhos" continua como hoje.

### Limites conhecidos

- Um arquivo recompactado tem outra identificação. Se o jogo foi apagado, ele volta como arquivo novo.
- Um jogo instalado e renomeado antes desta versão não tem ligação com o arquivo e pode ser criado de novo uma vez. Ao apagar o repetido, ele não volta.
- O rollback do plugin restaura a lista da cópia de segurança.

## Processo ao abrir

1. `OnApplicationStarted` inicia a busca em segundo plano, sem janela de progresso.
2. A busca e o cálculo das identificações ocorrem fora da thread da tela. Fechar o Playnite cancela.
3. A lista é lida, comparada e aplicada na thread da tela, em um só passo. A importação manual usa o mesmo passo, então as duas não se misturam. A automática não usa `BufferedUpdate`: o Playnite pode estar atualizando Steam e JAST ao mesmo tempo, e o agrupamento de avisos vale para toda a biblioteca.
4. A lista é gravada por arquivo temporário e substituição. Se a gravação falhar, a próxima busca religa os jogos pelo caminho ou nome.

Uma notificação do Playnite aparece somente quando há jogos novos ou problema. Sem novidades, nada aparece.

| Problema | Comportamento |
| --- | --- |
| Pasta indisponível | As outras continuam; a notificação informa a pasta |
| Arquivo em uso ou ilegível | É ignorado, registrado no log e tentado na próxima abertura |
| `config.json` corrompido | A importação automática não roda e avisa. As configurações abrem com um aviso e os valores padrão; ao salvar, perguntam antes de recriar o arquivo e guardam uma cópia `.bak`. A importação manual avisa e não continua |
| Lista ilegível | A importação automática não roda e avisa. A manual guarda uma cópia `.bak` e recomeça a lista |

O log registra quantidades, duração e falhas, sem caminhos completos.

## Alternativas descartadas

- **Hash do arquivo inteiro:** exigiria ler centenas de GB.
- **Só nome ou caminho:** falha quando o jogo é renomeado ou o arquivo muda de lugar.
- **Transformar o plugin em biblioteca do Playnite:** daria metadados automáticos, mas mudaria o tipo do plugin e o dono dos jogos.

## Componentes

| Projeto | Mudança |
| --- | --- |
| `PlayniteInstallation` | Busca em várias pastas, identificação, lista e regras da tabela |
| `PlaynitePlugin` | Aba Importação, botões de logs, início automático e notificações |

As opções ficam no armazenamento do plugin no Playnite, junto das opções manuais; salvar uma não pode apagar a outra. Installer e Protocol não mudam. Nenhuma dependência nova.

## Critérios de aceitação

- **Dado que** a opção está ligada e há um arquivo novo, **quando** o Playnite abre, **então** o jogo aparece como não instalado e uma notificação informa a quantidade.
- **Dado que** a opção está desligada, **quando** o Playnite abre, **então** nenhuma pasta é lida.
- **Dado que** um jogo importado foi renomeado, **quando** o Playnite abre, **então** nenhum jogo repetido é criado.
- **Dado que** um jogo importado foi apagado, **quando** o Playnite abre, **então** ele não volta; **quando** a importação manual roda, **então** ele volta.
- **Dado que** o arquivo de um jogo não instalado foi movido entre as pastas, **quando** o Playnite abre, **então** o caminho do jogo é atualizado.
- **Dado que** uma pasta está indisponível, **quando** o Playnite abre, **então** as outras são importadas e a notificação informa a que faltou.
- **Dado que** a aba Logs está aberta, **quando** Abrir pasta é acionado, **então** a pasta daquela linha abre no Explorer.

## Testes

- Regras da tabela, identificação, arquivos divididos, arquivo em uso, lista ausente e ilegível.
- Opções manuais e automáticas preservadas entre si; validação ao salvar.
- Aba nova, botões e notificações com substitutos do Playnite.
- Validação manual no Playnite, incluindo uma abertura sem internet.
