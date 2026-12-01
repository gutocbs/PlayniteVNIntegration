# Fontes compactadas encaminháveis — Design

**Data:** 2026-12-01
**Status:** Design aprovado
**Escopo:** Permitir que o VNManager encaminhe RAR, ZIP, 7z e partes de volume ao Orchestrator, sem duplicar sua política de extração.

## Objetivo

Remover o bloqueio local que impede a instalação de fontes ZIP e 7z com a mensagem `Installation implementation is not available.`. O plugin deve reconhecer arquivos compactados encaminháveis e publicar o pedido existente ao Orchestrator, que continua sendo a autoridade para decidir se o arquivo pode ser inspecionado, agrupado ou extraído.

## Decisões

- O plugin aceita, sem diferenciar maiúsculas/minúsculas, `.rar`, `.zip`, `.7z`, `.zNN`, `.zip.NNN` e `.7z.NNN` como fontes encaminháveis.
- Isso inclui fontes multipartes ZIP e 7z, mas não declara suporte de extração para elas.
- O plugin não agrupa partes, não verifica sequência/completude, não solicita senha e não tenta extrair.
- O Orchestrator continua decidindo o processamento técnico. Nesta versão, ele aceita arquivos simples e rejeita multipartes ZIP/7z de forma funcional.
- O diálogo de arquivo aninhado usa `Todos os arquivos|*.*` e deixa de validar extensão.
- O diálogo preserva validações de segurança: arquivo existente, contido em `InitialDirectory`, sem reparse point e presente entre os membros ofertados.
- O protocolo, schema e contratos de interação não mudam.

## Arquitetura

Criar uma política local pequena e reutilizável para reconhecer extensões encaminháveis. `InstallEligibility` a usa para a fonte inicial. A seleção aninhada não consulta essa política, pois seu contrato é aceitar somente um membro ofertado seguro; o formato será avaliado pelo Orchestrator após a resposta.

Essa divisão evita duas implementações da mesma política de extração. O VNManager protege a UI e os caminhos; o Orchestrator protege formatos, conteúdo, staging e extração.

## Fluxo

1. O usuário inicia a instalação de um jogo cujo `InstallDirectory` aponta para arquivo compactado.
2. `InstallEligibility` aceita uma extensão encaminhável e o plugin publica o pedido existente.
3. O Orchestrator inspeciona a origem e continua seu fluxo atual ou publica resultado de formato não suportado.
4. Se houver seleção aninhada, o plugin apresenta todos os arquivos no diretório inicial.
5. O plugin aceita apenas o membro ofertado, existente e seguro; envia o caminho escolhido sem julgar extensão.
6. O Orchestrator resolve, inspeciona e decide o processamento da seleção.

## Erros

- Arquivos não compactados continuam inelegíveis no plugin.
- Fontes ZIP/7z e volumes não devem falhar localmente como implementação indisponível.
- Multipartes ZIP/7z enviados nesta etapa podem falhar no Orchestrator como não suportados; essa é a resposta correta até a próxima feature.
- Caminhos fora do diretório inicial, inexistentes, em reparse point ou não ofertados continuam rejeitados pelo plugin.

## Testes

- Cobrir extensões principais e convenções de volume, inclusive caixa mista, em `InstallEligibility`.
- Cobrir rejeição de extensões comuns não compactadas.
- Cobrir seleção aninhada ZIP/7z/partes ofertadas com o filtro `Todos os arquivos|*.*`.
- Manter cobertura de caminhos externos, reparse points, ausentes e membros não ofertados.
- Cobrir o dispatch inicial de ZIP/7z para assegurar que o erro de implementação indisponível não ocorre.
- Executar a suíte do VNManager e o gate cruzado de consumidores aplicável.

## Fora de escopo

- Extração, agrupamento ou validação de multipartes ZIP/7z.
- Senhas e arquivos criptografados.
- Alteração do Orchestrator, protocolo ou schema.
- Alterações de UI além do filtro de seleção aninhada.
