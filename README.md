# BRstrap 2.0

Injetor de FastFlags para Roblox no Windows. Sem patching de memoria: escreve as flags
em `ClientAppSettings.json`, que o cliente le na inicializacao.

- **15305 flags** no catalogo, vindas de `offsets.json` — nada e inventado.
- Voce cola os codigos que quiser (`Nome=valor`, uma por linha, ou JSON) e manda aplicar.
- Merge: as chaves que ja existem no arquivo ficam, so as suas sao sobrescritas.
- Backup automatico antes de cada gravacao, com manifesto, e restauracao em um clique.
- Sem protocolo sequestrado, sem troca de `RobloxPlayerLauncher`. O app so abre o Roblox.
- Interface escura: fundo `#050506`, texto `#F2F3F5` e fonte Segoe UI, com numerais alinhados e leitura confortavel. A barra de acoes usa azul no **Aplicar no Roblox** e azul-escuro nas acoes destrutivas.

## Instalador

O build tambem gera `dist\BRstrap-Setup-2.0.exe`, um instalador de arquivo unico
que ja contem o aplicativo compilado (nao precisa do codigo-fonte nem de arquivos
extras):

- instala em `%LOCALAPPDATA%\Programs\BRStrap`, sem pedir administrador;
- cria atalhos opcionais no Menu Iniciar e na Area de Trabalho;
- atualiza por cima da versao anterior, mantendo configuracoes, backups e logs;
- permite desinstalar e, se quiser, apagar tambem os dados em `%LOCALAPPDATA%\BRStrap`.

Para gerar o instalador, rode `build.cmd`; o `build-setup.cmd` tambem pode ser
usado separadamente depois do build do aplicativo.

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
| Customizacao | cor dos botoes com paleta HSV e hexadecimal, cor secundaria, efeito vidro, imagem ou GIF de fundo, escurecimento e formato da janela |
| Logs | busca, filtro por nivel, valor alterado de cada flag, fundo branco com texto preto e limpeza total |
| Configuracoes | aplicacao (so flags preset), caminhos dos alvos, backups, catalogo, versao |
| Atualizar | verifica no GitHub a ultima release, baixa e instala a atualizacao do BRstrap |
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

## Efeito vidro

Em **Customizacao > EFEITO VIDRO**, o toggle **janela translucida** deixa o
conteudo que esta atras da janela visivel atraves do acrylic/blur do DWM. O
efeito mostra ao vivo o aplicativo aberto naquele momento, seja o navegador, um
jogo ou a propria area de trabalho; nenhuma copia do papel de parede e carregada.
As superficies ficam translucidas, a barra de titulo fica escura e o fundo
personalizado e ocultado enquanto o efeito esta ligado. Ao desligar, as cores
voltam a ser opacas e o fundo reaparece. O estado fica salvo em `settings.json`.
Se o sistema nao oferecer o blur, a janela continua com as superficies
translucidas em vez de quebrar.

## Fundo e formato

Em **Customizacao > FUNDO DO STRAP** voce escolhe uma imagem (png, jpg, bmp) ou
um GIF animado. GIFs sao reconstruidos na importacao para tocar sem falhas, e o
arquivo final vai para a pasta de dados. O controle de escurecimento ajusta o
quanto ele aparece atras dos cards.

Em **FORMATO DA JANELA** da para alternar entre **Horizontal** (navegacao no
topo) e **Vertical** (navegacao na lateral). A escolha fica salva e o app reabre
no mesmo formato.

## Suporte

A pagina **Suporte** reune o perfil e os servidores oficiais:

- meu Discord: <https://discord.com/users/1528773284202549380> (ID `1528773284202549380`)
- servidor BLR BR: <https://discord.gg/blrbr>
- servidor DR Rankings: <https://discord.gg/drrankings>

Cada card tem botoes para abrir o link e copiar o ID ou o convite. O texto
explica onde abrir um ticket e o que enviar junto com o problema.

## Atualizacoes

A pagina **Atualizar** consulta a ultima release publica em
`github.com/S7hu/BRstrap`, compara com a versao instalada e, se houver uma
mais nova, baixa o instalador e executa a atualizacao automaticamente (o app
fecha, instala e reabre). O toggle **verificar ao abrir** fica salvo em
`settings.json`; a consulta tambem acontece quando a pagina e aberta.

## Modo presets

Em **Configuracoes > APLICACAO**, o toggle **aplicar apenas flags preset**
faz a injecao e o `ClientAppSettings` receberem apenas flags que existem em pelo
menos um preset salvo. Flags marcadas na lista que nao estao em nenhum preset sao
ignoradas e aparecem no log. Com o modo ligado, a pagina FastFlags vira uma
visao somente leitura: editar valores, adicionar e importar ficam bloqueados no
nucleo do app, nao apenas na interface. As flags entram carregando um preset na
pagina Presets; essa e a unica via que grava valores. O framerate cap tambem fica
bloqueado e so entra se a flag `TaskSchedulerTargetFps` estiver em algum preset.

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
  settings.json     auto-reapply, framerate cap, tema, formato e fundo
  backdrop.*        imagem ou GIF de fundo escolhido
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
BRStrap.exe --checkupdate       consulta a ultima release (0 atual, 1 nova, 2 erro)
BRStrap.exe --list <termo>      busca no catalogo e imprime nome + offset
BRStrap.exe --fps 240           grava o framerate cap e reaplica
BRStrap.exe --selftest          checagens internas (77)
BRStrap.exe --offsets <path>    usa outro catalogo
```

Com o modo presets ativo, `--apply` e `--fps` recusam a alteracao: carregue um
preset no app. `--restore` continua funcionando como recuperacao.

## Notas

- Os offsets do catalogo sao RVA de um build especifico do `RobloxPlayerBeta.dll`.
  O cliente resolve FastFlag **por nome**, entao o nome e o que importa na injecao;
  o numero e informativo e pode nao bater com o build instalado.
- Roblox e protegido por Byfron/Hyperion. Este app nao toca na memoria do processo.
- Se o cliente estiver aberto durante a aplicacao, feche e abra de novo para valer.
