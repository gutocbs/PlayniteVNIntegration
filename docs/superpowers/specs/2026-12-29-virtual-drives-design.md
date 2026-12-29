# Discos virtuais na aba "Imagens de disco": design

Data: 29/12/2026
Status: aprovada por Guto em 29/12/2026. Ao escrever o plano, o campo do arquivo mudou de `DriveLetters` para `VirtualDriveLetters` e a falha ao mudar a quantidade passou a ser uma mensagem.

## Objetivo

Escolher, na página de configurações do VN Manager, quantos discos virtuais o VirtualCloneDrive oferece e qual letra cada um usa. O Installer monta as imagens somente nesses discos.

## O que foi verificado

Teste feito em 29/12/2026 no computador do Guto, com VirtualCloneDrive 5.5.3.0. Ao final, a quantidade voltou a 0.

| Ação | Resultado |
| --- | --- |
| Mudar a quantidade (0, 2, 0) pela `ElbyVCD.dll` | Funciona sem administrador, em menos de um segundo |
| Trocar a letra sem administrador | Acesso negado |
| Trocar a letra com administrador (L: para V:) | Funciona |
| Remover e recriar os discos | O Windows manteve K: e V: |

A `ElbyVCD.dll` é de 32 bits e a função `VCCDSetDrives` não é documentada pelo fabricante. O Playnite instalado também é de 32 bits, mas a chamada de dentro dele ainda não foi testada. **Essa verificação é a primeira etapa da implementação.** Se falhar, a aba fica só com a escolha das letras entre os discos existentes e o aviso.

## Tela

Prévias em `2026-12-29-virtual-drives/`. Os controles usam os estilos e as cores do tema, como as outras abas. A moldura pertence ao Playnite; a prévia dela é aproximada.

Nova seção "Discos virtuais", entre "Programa" e "Tempos":

- **Quantidade:** de 0 a 15, o limite do VirtualCloneDrive.
- **Disco 1, Disco 2...:** uma lista de letras para cada disco. Ela mostra as letras livres e as já usadas por esses discos. `A:` e `B:` ficam fora.
- **Automática:** opção inicial de um disco novo, sempre disponível e mantida depois de salvar. O Windows escolhe a letra e não há pedido de administrador. Em um disco que já existe, a opção mostra a letra atual, como em "Automática (N:)", e escolhê-la não muda a letra.
- **Texto de ajuda:** explica a ordem, que a quantidade vale para todo o VirtualCloneDrive e que trocar letras pede administrador.

A tela mostra os discos que existem no Windows ao abrir, não apenas o que está salvo. Se alguém mudou os discos fora do Playnite, um aviso pede para conferir e salvar.

### Aviso

Aparece no início da seção, com o botão **Abrir VirtualCloneDrive** (`VCDPrefs.exe`, na pasta do executável configurado), quando:

- o VirtualCloneDrive ou a `ElbyVCD.dll` não for encontrado;
- os discos não puderem ser lidos.

Se a mudança da quantidade falhar ao salvar, a página já terá sido fechada pelo Playnite. Nesse caso, uma mensagem informa a falha e oferece abrir o VirtualCloneDrive.

Sem a `ElbyVCD.dll`, só a quantidade fica desabilitada; as letras dos discos existentes ainda podem ser escolhidas. Sem o VirtualCloneDrive ou sem conseguir ler os discos, toda a seção fica desabilitada. Se o próprio `VCDPrefs.exe` não existir, o botão não aparece. As outras configurações continuam disponíveis.

## Ao salvar

1. Valida todos os campos. Com erro, nada muda.
2. Ajusta a quantidade, se mudou, e espera até 10 segundos pelos discos no Windows.
3. Troca as letras que forem diferentes das escolhidas, com um único pedido de administrador. Duas letras podem ser trocadas entre si: os discos envolvidos perdem a letra e depois recebem a nova.
4. Lê os discos de novo e grava em `disk-image.json` as letras que realmente ficaram. Um disco sem letra não entra na lista, e a mensagem avisa.

Se o pedido de administrador for recusado ou a troca falhar, a quantidade nova permanece, o arquivo recebe as letras atuais e uma mensagem informa quais letras não mudaram. Se a quantidade falhar, `VirtualDriveLetters` não é alterado. Os outros campos são gravados normalmente nos dois casos.

Cancelar não muda nada no sistema.

### Validação

- Cada letra só pode ser usada por um disco e deve estar livre no momento de salvar.
- Quantidade e letras não podem mudar com o `VNInstallOrchestrator` em execução nem com imagem montada em um disco virtual. A mensagem indica a letra ocupada.
- Essas regras só valem quando a seção mudou; não bloqueiam as outras abas.

## Arquivo

`disk-image.json` ganha um campo opcional:

```json
"VirtualDriveLetters": ["K", "V"]
```

Os discos em Automática ficam em `AutomaticVirtualDrives`, pelo número a partir de 0 (`[0]` é o Disco 1). O Installer ignora esse campo e continua usando `VirtualDriveLetters`, que sempre tem a letra real.

A ordem é a do VirtualCloneDrive: a primeira letra é a do disco 0. Não há campo separado para a quantidade, que é o tamanho da lista. O nome `DriveLetters` não é usado porque já existiu em versões antigas do arquivo e o Installer deve continuar a ignorá-lo.

| Valor | Comportamento do Installer |
| --- | --- |
| Ausente | Usa todos os discos, em ordem, como hoje |
| Lista vazia | Nenhum disco permitido; o jogo em ISO não começa |
| Lista preenchida | Usa só esses discos, na ordem da lista |

O campo é gravado quando o usuário muda a seção ou quando ele já existe e difere dos discos atuais. Salvar outra aba não o cria.

## Instalação

A verificação anterior à montagem passa a considerar só as letras configuradas:

- **Discos insuficientes:** a instalação não começa. A mensagem diz quantos discos o jogo precisa, quantos estão configurados e indica a aba "Imagens de disco".
- **Letra configurada que não existe mais:** a instalação não começa e a mensagem informa a letra. O Installer não troca por outra.
- **Disco ocupado:** continua como hoje.

O Installer nunca cria discos nem muda letras. Desmontar e recuperar instalações continuam usando a letra gravada no workflow, mesmo que a configuração mude.

## Componentes

| Projeto | Mudança |
| --- | --- |
| Manager, `PlayniteInstallation` | Campo `VirtualDriveLetters`, validação e regras que comparam os discos atuais com os escolhidos |
| Manager, `PlaynitePlugin` | Seção na aba, leitura dos discos, chamada da `ElbyVCD.dll` e troca de letras |
| Installer, `Infrastructure` | `DiskImageOptions` lê e valida `VirtualDriveLetters` |
| Installer, `Core` | `DiskImagePreflight` seleciona os discos pelas letras |
| Protocol | Nenhuma |

A troca de letras executa o Windows PowerShell como administrador, com um comando fixo. Ele recebe apenas números de disco e letras de `A` a `Z` já validados, e só altera discos do VirtualCloneDrive. Assim não é preciso criar outro executável.

O log registra a quantidade anterior e a nova, as letras, a duração, a recusa do administrador e o tipo da falha.

## Alternativas descartadas

- **O Installer ajustar os discos durante a instalação:** ele roda em segundo plano e poderia abrir um pedido de administrador sem contexto. Também mudaria o sistema sem o usuário pedir.
- **Gravar diretamente no Registro:** muda o valor salvo, mas não avisa o driver.
- **Executar o Playnite como administrador:** dá permissão demais para uma ação rara.

## Compatibilidade e publicação

- Um arquivo sem `VirtualDriveLetters` mantém o comportamento atual. Um Installer antigo ignora o campo.
- A ordem é a de sempre: Manager e depois Installer. No rollback, Installer e depois Manager. O rollback não desfaz a quantidade nem as letras do Windows.
- A mensagem de discos insuficientes muda. O teste existente em `DiskImagePreflightTests` que confere esse texto precisa ser atualizado; a aprovação desta especificação autoriza essa alteração.
- `README.md` e `SERVICE.md` do Installer e `docs/DECISIONS.md` do Manager são atualizados. Esta decisão substitui, para o Manager, o limite da especificação de 18/10/2026, que deixava a criação de discos e as letras por conta do usuário.

## Critérios de aceitação

- **Dado que** há 0 discos, **quando** o usuário escolhe 2 com letra automática e salva, **então** os 2 discos aparecem no Windows sem pedido de administrador.
- **Dado que** o disco 2 usa L:, **quando** o usuário escolhe V: e aceita o pedido, **então** o disco passa a usar V: e o arquivo grava essa letra.
- **Dado que** o usuário recusa o pedido de administrador, **quando** a página termina de salvar, **então** o arquivo contém as letras atuais e a mensagem informa o que não mudou.
- **Dado que** há uma imagem montada, **quando** o usuário muda a quantidade, **então** nada é alterado e a tela informa a letra ocupada.
- **Dado que** K: e V: estão configuradas, **quando** um jogo com 2 ISOs é instalado, **então** o disco 1 usa K: e o disco 2 usa V:.
- **Dado que** há 1 disco configurado, **quando** um jogo com 2 ISOs é instalado, **então** a instalação não começa e a mensagem indica a aba.
- **Dado que** `VirtualDriveLetters` não existe, **quando** um jogo em ISO é instalado, **então** o comportamento é o atual.
- **Dado que** a `ElbyVCD.dll` não existe, **quando** a aba é aberta, **então** o aviso aparece, a quantidade fica desabilitada e as letras e as outras configurações podem ser salvas.

## Testes

- **Automáticos no Manager:** leitura e gravação do campo, validações, comparação dos discos, troca entre duas letras, recusa e falha, com o acesso ao Windows substituído por fakes. Também os estados da aba.
- **Automáticos no Installer:** campo ausente, vazio, preenchido e inválido; ordem; letra inexistente; discos insuficientes.
- **Manuais no Playnite:** mudar a quantidade, trocar letra, recusar o administrador, tema atual e instalação de um jogo com 2 ISOs. Esses testes mudam os discos do computador e dependem do Guto.

## Fora do escopo

- Instalar o VirtualCloneDrive ou usar outro programa de montagem.
- Criar discos automaticamente quando um jogo precisar de mais.
- Remover os discos depois da instalação.
- Restaurar as preferências de letra que o Windows guarda.

## Validação no Playnite

Em 2026-12-29, o Guto validou no Playnite dele a mudança da quantidade e das letras, a instalação e a execução de jogos com ISO nas letras configuradas e a opção Automática mantida depois de salvar. A recusa do pedido de administrador e a volta das letras depois de uma falha só foram verificadas nos testes automáticos.
