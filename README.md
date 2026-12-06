# BRstrap

Injetor de FastFlags para Roblox no Windows. Sem patching de memoria: escreve as flags
em `ClientAppSettings.json`, que o cliente le na inicializacao.

- **15305 flags** no catalogo, vindas de `offsets.json` — nada e inventado.
- Voce cola os codigos que quiser (`Nome=valor`, uma por linha, ou JSON) e manda aplicar.
- Merge: as chaves que ja existem no arquivo ficam, so as suas sao sobrescritas.
- Backup automatico antes de cada gravacao, com manifesto, e restauracao em um clique.
- Sem protocolo sequestrado, sem troca de `RobloxPlayerLauncher`. O app so abre o Roblox.
- Interface escura: fundo `#050506`, texto `#F2F3F5` e fonte Corbel (com Segoe UI de reserva), mais confortavel para leitura. A barra de acoes usa azul no **Aplicar no Roblox** e azul-escuro nas acoes destrutivas.

## Como usar

1. Abre o **BRstrap** e vai em **FastFlags**.
2. Adiciona o que voce quer, de duas maneiras:
   - **Nova FastFlag** — nome, valor e tipo (String / Int / Bool) e **Adicionar**.
     O tipo manda no arquivo: Int vira numero, Bool vira true/false, String fica texto.
   - **Importar** — abre a janela de importacao: carrega um `.json`/`.txt` ou cola um bloco inteiro:
     ```
     TaskSchedulerTargetFps=240
     FFlagDebugDisplayFPS=true
     ```
     ou o JSON dos straps:
     ```json
     {"name":"TextureTotalBudgetCount","value":"0","type":"int","enabled":true}
     ```
     Lista, `{ "flags": [...] }` e array puro tambem entram. **Exportar** grava a lista.
     O catalogo completo (`offsets.json`, 15305 flags) continua embutido no exe.
3. Marca/desmarca **ativo** na linha. Desmarcada nao entra no apply, mas continua salva.
4. **Aplicar no Roblox**. Grava em todos os alvos encontrados:
   - `%LOCALAPPDATA%\Roblox\ClientSettings\ClientAppSettings.json` (+ `.txt`)
   - `%LOCALAPPDATA%\Roblox\Versions\version-*\ClientSettings\ClientAppSettings.json` (+ `.txt`)
   - `%LOCALAPPDATA%\Bloxstrap\ClientSettings\ClientAppSettings.json` (+ `.txt`), se existir
5. Abre o Roblox. A flag vale a partir da proxima inicializacao do cliente.

**Restaurar backup** volta todos os alvos para o estado anterior a ultima aplicacao.

## Paginas

| Pagina | O que faz |
|---|---|
| Hub | cartoes de status, acesso rapido, auto-reapply, framerate cap, console |
| FastFlags | formulario de nova FastFlag, tabela ativa/nome/valor/tipo/origem, barra com aplicar/salvar/importar/exportar/selecionar/remover/excluir |
| Presets | conjuntos nomeados salvos em disco, carregar e apagar; a troca de preset fica registrada no log |
| Customizacao | cor dos botoes com paleta HSV e hexadecimal, cor secundaria, vidro do Windows, imagem de fundo e escurecimento |
| Logs | busca, filtro por nivel, valor alterado de cada flag, fundo branco com texto preto e limpeza total |
| Configuracoes | aplicacao (so flags dos presets), caminhos dos alvos, backups, catalogo, versao |
| Suporte | meu Discord, os dois servidores da comunidade e o passo a passo para pedir ajuda |

## Auto-reapply

Ligado por padrao, verifica a cada 2 s se o `ClientAppSettings.json` voltou ao estado
antigo (o cliente reescreve o arquivo ao sair, em algumas instalacoes). Se voltou,
reaplica o conjunto sem duplicar backup. Desliga no toggle do Hub.
Quando a injecao na memoria termina, um aviso no canto confirma quantas flags entraram
e em quais clientes; ele some sozinho.

## Logs

A pagina **Logs** mostra a sessao atual junto com os arquivos diarios de
`%LOCALAPPDATA%\BRStrap\logs`. O toggle **fundo branco** troca o leitor para
papel branco com texto preto e cores de nivel mais escuras; a escolha fica
salva. **Limpar** apaga as entradas em memoria, o historico carregado e todos
os arquivos de log, inclusive o `brstrap.log` antigo. A rolagem acompanha as
novas entradas automaticamente.

## Vidro do Windows

Em **Customizacao > EFEITO VIDRO**, o toggle **vidro do Windows** deixa o fundo
do Windows visivel atraves da janela usando o acrylic/blur do DWM (Windows 10 e
11). O Strap tambem carrega uma copia desfocada do papel de parede atual e a
mantem atras das superficies, entao o efeito continua aparecendo mesmo quando a
janela esta sobre um navegador, jogo ou outro aplicativo, e nao apenas sobre a
area de trabalho. As superficies ficam translucidas, a barra de titulo fica
escura e a imagem de fundo personalizada e ocultada enquanto o efeito esta
ligado. Ao desligar, as cores voltam a ser opacas e a imagem de fundo reaparece.
O estado fica salvo em `settings.json`. Se o sistema nao oferecer o blur ou o
papel de parede nao for encontrado, a janela continua com as superficies
translucidas em vez de quebrar.

## Suporte

A pagina **Suporte** reune o perfil e os servidores oficiais:

- meu Discord: <https://discord.com/users/1528773284202549380> (ID `1528773284202549380`)
- servidor BLR BR: <https://discord.gg/blrbr>
- servidor DR Rankings: <https://discord.gg/drrankings>

Cada card tem botoes para abrir o link e copiar o ID ou o convite. O texto
explica onde abrir um ticket e o que enviar junto com o problema.

## Modo presets

Em **Configuracoes > APLICACAO**, o toggle **aplicar somente flags dos presets**
faz a injecao e o `ClientAppSettings` receberem apenas flags que existem em pelo
menos um preset salvo. Flags marcadas na lista que nao estao em nenhum preset sao
ignoradas e aparecem no log. Com o modo ligado, a pagina FastFlags bloqueia
adicionar e importar; as flags entram carregando um preset na pagina Presets.
O framerate cap tambem so entra se a flag `TaskSchedulerTargetFps` estiver em
algum preset.

## Framerate cap

Campo numerico + botoes 60 / 144 / 240 / 360 / Max. **Definir** grava
`TaskSchedulerTargetFps` no conjunto e reaplica. `0` desliga: a chave deixa de ser
escrita (as que ja estao no arquivo ficam ate um restore). `Max` grava `999999`
(sem limite pratico); qualquer valor a partir de 15 e aceito.
Se voce adicionar `TaskSchedulerTargetFps` a mao na lista de flags, a sua vence o campo.

## Onde ficam os dados

```
%LOCALAPPDATA%\BRStrap\
  flags.json        conjunto carregado
  settings.json     auto-reapply, framerate cap, tema e fundo
  backdrop.*        imagem de fundo escolhida
  presets\*.json    conjuntos nomeados
  backups\<data>\   copia + manifesto de cada aplicacao
  logs\app-*.log    log diario de eventos
  brstrap.log       log antigo (limpo junto com a pagina Logs)
```

## Build

Requer .NET Framework 4.x (o `csc.exe` que vem no Windows serve).

```bat
build.cmd
```

Sai `dist\BRStrap.exe`. O catalogo (`offsets.json`), o icone e a logo vao embutidos no exe.

Para regerar `app.ico` e as artes a partir da imagem original:

```powershell
powershell -ExecutionPolicy Bypass -File tools\make-icon.ps1
```

Sai `app.ico` (16 a 256, DIB 32 bits), `assets\logo.png` (wordmark inteira, fundo
transparente) e `assets\mark.png` (so o "BR", para a barra superior e o icone).

## Instalar

```powershell
powershell -ExecutionPolicy Bypass -File install.ps1
```

Copia para `%LOCALAPPDATA%\Programs\BRStrap`, cria atalho no menu Iniciar.
`-Desktop` cria tambem o atalho na area de trabalho.

Desinstalar:

```powershell
powershell -ExecutionPolicy Bypass -File uninstall.ps1          # remove o app
powershell -ExecutionPolicy Bypass -File uninstall.ps1 -Purge   # remove app + dados + backups
```

## CLI

```
BRStrap.exe                     abre a interface
BRStrap.exe --apply <arquivo>   aplica um .json/.txt sem abrir a janela
BRStrap.exe --restore           restaura o ultimo backup
BRStrap.exe --list <termo>      busca no catalogo e imprime nome + offset
BRStrap.exe --fps 240           grava o framerate cap e reaplica
BRStrap.exe --selftest          checagens internas (63)
BRStrap.exe --offsets <path>    usa outro catalogo
```

## Notas

- Os offsets do catalogo sao RVA de um build especifico do `RobloxPlayerBeta.dll`.
  O cliente resolve FastFlag **por nome**, entao o nome e o que importa na injecao;
  o numero e informativo e pode nao bater com o build instalado.
- Roblox e protegido por Byfron/Hyperion. Este app nao toca na memoria do processo.
- Se o cliente estiver aberto durante a aplicacao, feche e abra de novo para valer.
