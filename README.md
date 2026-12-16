# BRstrap 2.0

Injetor de FastFlags para Roblox no Windows. Grava as flags em
`ClientAppSettings.json` e, com o cliente aberto, aplica direto na tabela de
flags do processo. Projeto e interface: S7HU.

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

Com o BRstrap aberto, as flags ficam no `ClientAppSettings` e o framerate cap fica
no `GlobalBasicSettings_13.xml`. Ao fechar o aplicativo, ele limpa todas as flags
dos alvos e devolve o cap/qualidade originais, entao um Roblox aberto sem o
BRstrap nao herda a ultima sessao. O mesmo acontece ao desligar o Windows ou se a
interface falhar. Apenas encerrar o processo a forca (Gerenciador de Tarefas)
deixa as flags para tras; abrir e fechar o BRstrap de novo limpa. O conjunto
salvo continua em `flags.json` e volta a ser gravado na proxima abertura.

## Paginas

| Pagina | O que faz |
|---|---|
| Hub | cartoes de status, acesso rapido, auto-reapply, framerate cap, console |
| FastFlags | formulario de nova FastFlag, tabela ativa/nome/valor/tipo/origem, barra com aplicar/salvar/importar/exportar/selecionar/remover/excluir |
| Presets | conjuntos nomeados salvos em disco, carregar e apagar; a troca de preset fica registrada no log |
| Customizacao | cor dos botoes com paleta HSV e hexadecimal, cor secundaria, efeito vidro, imagem ou GIF de fundo, escurecimento e formato da janela |
| Logs | busca, filtro por nivel, flags injetadas na memoria com data e hora, valor alterado de cada flag, fundo branco com texto preto e limpeza total |
| Texturas | qualidade das texturas (0-3 ou padrao), sem grama e ceu cinza usando so flags da allowlist, com prioridade do Modo Desempenho |
| Configuracoes | aplicacao (so flags preset), caminhos dos alvos, backups, catalogo, versao |
| Atualizar | verifica no GitHub a ultima release, baixa e instala a atualizacao do BRstrap |
| Suporte | meu Discord, os dois servidores da comunidade e o passo a passo para pedir ajuda |
| IA | assistente local que explica flags, busca no catalogo, le o estado do BRstrap e ajuda a resolver problemas |

## Auto-reapply

Ligado por padrao, verifica a cada 2 s se o `ClientAppSettings.json` voltou ao estado
antigo (o cliente reescreve o arquivo ao sair, em algumas instalacoes). Se voltou,
reaplica o conjunto sem duplicar backup. Desliga no toggle do Hub. O mesmo timer
vigia o `GlobalBasicSettings_13.xml`: se o Roblox regravar o `FramerateCap` antigo
ao fechar, o BRstrap regrava o valor do cap assim que o cliente termina (so
escreve com o cliente fechado).
Quando a injecao na memoria termina, um aviso no canto confirma quantas flags entraram
e em quais clientes; ele some sozinho.

## Logs

A pagina **Logs** mostra a sessao atual junto com os arquivos diarios de
`%LOCALAPPDATA%\BRStrap\logs`. O toggle **fundo branco** troca o leitor para
papel branco com texto preto e cores de nivel mais escuras; a escolha fica
salva. **Flags na memória** abre a tabela com todas as flags injetadas na
memoria do Roblox, o valor aplicado e a data/hora da ultima injeção de cada uma
(historico salvo em `memory-flags.json`). A tabela tem busca por flag, valor ou
data e o botao Atualizar recarrega o historico. **Exportar historico** (no rodape
da pagina ou dentro da janela de flags na memoria) salva a lista em arquivo de
texto legivel ou JSON (`{ "flags": [...] }` com nome, valor, data/hora e PID);
no dialogo, a exportacao respeita a busca atual. **Limpar** apaga as entradas em
memoria, o historico carregado e todos os arquivos de log, inclusive o
`brstrap.log` antigo; o historico de flags na memoria nao e apagado por ele.
A rolagem acompanha as novas entradas automaticamente.

## Texturas

A pagina **Texturas** fica logo depois de **Logs** e reune os controles de
textura, grama e ceu com flags da allowlist oficial:

- **Qualidade das texturas**: Padrao, Minima (0), Baixa (1), Media (2) ou Alta
  (3); usa `DFFlagTextureQualityOverrideEnabled = true` e
  `DFIntTextureQualityOverride`.
- **Sem grama**: `FIntFRMMinGrassDistance = 0`, `FIntFRMMaxGrassDistance = 0` e
  `FIntGrassMovementReducedMotionFactor = 0`.
- **Ceu cinza**: `FFlagDebugSkyGray = true`.

As escolhas ficam em `settings.json` (`textureQuality`, `textureNoGrass`,
`textureGraySky`) e entram na memoria e no `ClientAppSettings`. Enquanto uma
opcao esta ativa, ela vence uma flag manual com o mesmo nome (inclusive outro
prefixo/caixa); o **Modo Desempenho**, quando ligado, vence a pagina e fixa
textura minima (0), sem grama e ceu cinza. Desligar a ultima opcao remove as
flags do `ClientAppSettings` (na memoria valem ate reiniciar o Roblox). O card
**Allowlist do Roblox** lista as flags de terreno/textura que o cliente atual
ignora, sem injecao para contorna-las, e explica que tambem nao existe flag
permitida para mudar a cor do terreno: para deixar o chao mais verde, use
`Terrain.MaterialColors`, `MaterialVariant` ou `ColorCorrection` no seu jogo
(Studio), ou aumente a saturacao no driver de video (afeta a tela toda).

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

## IA

A pagina **IA** funciona offline, direto no seu PC. A base local explica o que uma
flag faz (prefixos e tipo, flags conhecidas do BRstrap e heuristica pelo nome,
avisando quando o `offsets.json` so tem nome e RVA), procura flags no catalogo por
assunto, le o estado ao vivo do app (Roblox, offsets, flags, modos, memoria,
backups, log) e responde fluxos de problema: injecao, framecap, versao/offsets,
modo presets, modo desempenho, texturas, backup, Discord, logs, atualizacao, limpeza ao
sair, monitor, customizacao e caminhos. O painel **Estado agora** mostra as
checagens ao vivo. Nada e enviado pela internet. O assistente nao ajuda a burlar
Byfron/Hyperion, anti-cheat ou sistemas de banimento.

## Atualizacoes

A pagina **Atualizar** consulta a ultima release publica em
`github.com/S7hu/BRstrap`, compara com a versao instalada e, se houver uma
mais nova, baixa o instalador e executa a atualizacao automaticamente (o app
fecha, instala e reabre). O toggle **verificar ao abrir** fica salvo em
`settings.json`; a consulta tambem acontece quando a pagina e aberta.

A verificacao automatica esta desligada por enquanto: `AppUpdater.AutoSyncEnabled`
esta em `false`, entao nada e consultado ao abrir o app nem ao abrir a pagina. O
botao *Verificar agora* continua funcionando, e o toggle religa a checagem
automatica na sessao. Para voltar ao comportamento antigo, troca uma linha em
`Core/AppUpdater.cs`:

```csharp
public const bool AutoSyncEnabled = true;
```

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

Campo numerico + botoes 60 / 144 / 240 / 360 / Max. **Definir** aceita qualquer
valor a partir de 15 (`Max` = `999999`, sem limite pratico) e reaplica na hora.
O motor do Roblox limita `TaskSchedulerTargetFps` a 240, entao acima de 240 o
BRstrap nao usa esse caminho: grava `FramerateCap` em
`%LOCALAPPDATA%\Roblox\GlobalBasicSettings_13.xml` (guardando o valor original em
`%LOCALAPPDATA%\BRStrap\global-settings.json`) e forca no `ClientAppSettings` e na
memoria:

- `DFIntTaskSchedulerTargetFps = 0`
- `FFlagApplicationFrameRatePolicy = true`
- `FFlagApplicationFrameRateClampToDisplay = false`

As chaves antigas de framerate (`FIntTargetRefreshRate`,
`FFlagTaskSchedulerLimitTargetFpsTo2402`, `FFlagGameBasicSettingsFramerateCap5` e
outras variantes de `TaskSchedulerTargetFps`) saem do arquivo e do payload
enquanto o cap esta ativo. O cliente le o XML so na inicializacao: se o Roblox
estiver aberto, reinicie para valer; ao sair ele pode regravar o XML com o valor
antigo, e o auto-reapply corrige o arquivo assim que o cliente fecha. Ao fechar o
BRstrap, o `FramerateCap` e a qualidade originais sao restaurados. `0` desliga
e restaura o `FramerateCap` original.
Se voce adicionar `TaskSchedulerTargetFps` a mao na lista, com o cap em 0 ela
continua valendo (sujeita ao teto de 240 do motor); com o cap ativo o overlay
acima vence.

## Modo desempenho

Em **Configurações**, o toggle **Modo Desempenho** aplica um conjunto fixo de
flags de render voltado a desempenho (os mesmos nomes entram no
`ClientAppSettings`, na memória e no Modo Rankeada) e baixa a qualidade no
`GlobalBasicSettings_13.xml` para o mínimo e para o modo Performance
(`GraphicsQualityLevel=1`, `SavedQualityLevel=1`, `GraphicsOptimizationMode=0`;
os valores originais ficam no backup e voltam ao desligar ou ao fechar o app):

- `DFIntDebugFRMQualityLevelOverride = 1` (qualidade mínima de render; nos
  clientes atuais também limita a distância de renderização)
- `DFIntCSGLevelOfDetailSwitchingDistance = 100`,
  `DFIntCSGLevelOfDetailSwitchingDistanceL12 = 75`,
  `DFIntCSGLevelOfDetailSwitchingDistanceL23 = 100` e
  `DFIntCSGLevelOfDetailSwitchingDistanceL34 = 150` (malhas trocam para LOD
  menor mais cedo: menos triângulos, visual mais simples)
- `DFFlagTextureQualityOverrideEnabled = true` e `DFIntTextureQualityOverride = 0`
  (textura no mínimo: o chão fica liso, quase sem detalhe)
- `FIntDebugForceMSAASamples = 1` (sem MSAA)
- `FIntFRMMinGrassDistance = 0`, `FIntFRMMaxGrassDistance = 0` e
  `FIntGrassMovementReducedMotionFactor = 0` (sem grama e sem balanço)
- `FFlagDebugSkyGray = true` (céu cinza plano, sem estrelas)
- `DFFlagDebugPauseVoxelizer = true` (pausa a atualização do voxelizer de
  iluminação; alivia o custo de luz em troca de luzes mais simples)

As 13 flags ativas do conjunto estão na allowlist oficial do Roblox Player.
As outras 5 chaves da allowlist não entram no conjunto fixo: as três
preferências de API gráfica (`FFlagDebugGraphicsPreferD3D11`,
`FFlagDebugGraphicsPreferVulkan` e `FFlagDebugGraphicsPreferOpenGL`), o
`DFFlagDisableDPIScale` e o `FFlagHandleAltEnterFullscreenManually` dependem do
PC ou não trazem ganho de FPS. As flags antigas
(`DFIntDebugDynamicRenderKiloPixels`, `DFIntRenderPostFxBasePixelCount`,
`FIntRenderShadowIntensity` e `FFlagDisablePostFx`) saíram da allowlist e são
ignoradas pelo cliente atual; mesmo assim, desligar o modo continua removendo-as
do arquivo.

**Upscale e resolução interna:** não existe flag de upscale ou de resolução
interna na allowlist oficial do Roblox Player (FSR/DLSS/NIS e
`DFIntDebugDynamicRenderKiloPixels` ficaram de fora e são ignorados pelo
cliente). O BRstrap não injeta flags bloqueadas para simular upscale; para
upscale real é preciso usar uma ferramenta externa (como Lossless Scaling ou
Magpie) ou o upscaler do driver/monitor. O Modo Desempenho ganha FPS apenas com
o que a allowlist permite: qualidade mínima, textura mínima, LOD agressivo, sem
grama, sem MSAA, céu cinza e voxelizer pausado.

**Chão 100% sem textura:** as flags que zeravam a textura do terreno/peças
(`FIntTerrainArraySliceSize`, `FStringTerrainMaterialTable2022`,
`FStringTerrainMaterialTablePre2022`, `FStringPartTexturePackTable2022` e
`FStringPartTexturePackTablePre2022`) não estão na allowlist oficial desde
setembro de 2025, então o cliente atual as ignora. O BRstrap não usa injeção
para contornar a allowlist; o Modo Desempenho chega ao mais perto permitido:
textura no mínimo, qualidade mínima e sem grama. A explicação também aparece
no card do modo e na IA local.

Enquanto o modo está ligado, ele tem prioridade sobre flags suas com o mesmo
nome (inclusive com outro prefixo/caixa). Desligar remove essas flags do
`ClientAppSettings` e devolve os seus valores manuais (os valores em memória
saem no próximo reinício do Roblox).


## Monitor de executores

O monitor de processos e sempre ligado enquanto o BRstrap estiver aberto. Ele
acompanha uma lista de executores conhecidos (Xeno, Krnl, Fluxus, Solara,
Synapse, ScriptWare, entre outros) e processos com `external`, `executor`,
`injector`, `exploit`, `cheat` ou `aimbot` no nome. Quando o Roblox esta aberto
e um desses processos inicia, o evento entra no log como **WARN**, com data,
hora, PID e caminho. Se o executor ja estiver aberto quando o Roblox abrir, o
aviso tambem aparece.

O monitor e local, visivel e so funciona neste PC enquanto o BRstrap estiver
aberto; nada e enviado para fora. Ele olha nomes de processos, nao DLLs
injetadas dentro do Roblox: executores que apenas injetam e fecham podem passar
despercebidos depois que o processo pai termina.



## Onde ficam os dados

```
%LOCALAPPDATA%\BRStrap\
  flags.json        conjunto carregado
  applied.json      estado do conjunto durante a sessao
  settings.json     auto-reapply, framerate cap, tema, formato, fundo e texturas
  memory-flags.json flags injetadas na memoria com valor e data/hora
  global-settings.json  backup do FramerateCap e da qualidade gráfica originais
                        (restaurados e apagados ao fechar)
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
BRStrap.exe --selftest          checagens internas (99)
BRStrap.exe --offsets <path>    usa outro catalogo
```

Com o modo presets ativo, `--apply` e `--fps` recusam a alteracao: carregue um
preset no app. `--restore` continua funcionando como recuperacao.

`--apply` e `--fps` gravam para uso imediato. A limpeza total ao fechar vale
para a interface: abrir e fechar o app zera as flags dos alvos e restaura o
cap/qualidade, entao as flags do CLI nao sobrevivem a um ciclo da interface.

## Autor

BRstrap é escrito e mantido por S7HU. A interface, o fluxo de aplicação,
o catálogo embutido e o monitor local fazem parte do mesmo projeto; não é um
wrapper de outro aplicativo.

## Notas

- Os offsets do catalogo sao RVA de um build especifico do `RobloxPlayerBeta.dll`.
  O cliente resolve FastFlag **por nome**, entao o nome e o que importa na injecao;
  o numero e informativo e pode nao bater com o build instalado.
- Roblox e protegido por Byfron/Hyperion. O app nao altera o executavel do
  Roblox; a injecao em memoria escreve apenas valores na tabela de flags do
  processo em execucao.
- Se o cliente estiver aberto durante a aplicacao, feche e abra de novo para valer.
