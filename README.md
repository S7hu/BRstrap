# BRStrap 3.0

FastFlags para Roblox no Windows. Feito por S7HU.

O BRStrap grava as flags no `ClientAppSettings.json` e, com o Roblox já aberto, aplica na memória do processo para valer na hora. Também cuida do resto: versões do Roblox, offsets por build, presets, backups e logs.

## Download

- Site: https://s7hu.github.io/BRstrap/
- Última versão: https://github.com/S7hu/BRstrap/releases/latest (`v3.0.2`: instalador `BRstrap-Setup-3.0.exe` e portátil `BRStrap.exe`)
- Código-fonte: branch `main` deste repositório (https://github.com/S7hu/BRstrap)

## Repositórios e endpoints

- `S7hu/BRstrap` (público): código-fonte no branch `main`, `assets/brstrap-badge.png`, site publicado no branch `gh-pages` (https://s7hu.github.io/BRstrap/) e releases com os executáveis.
- O app instalado consulta `https://api.github.com/repos/S7hu/BRstrap/releases/latest` para atualizações e usa `https://cdn.jsdelivr.net/gh/S7hu/BRstrap@main/assets/brstrap-badge.png` como ícone do Discord Rich Presence. Mantenha `assets/brstrap-badge.png` no `main`.

## O que tem

- Catálogo com ~18 mil flags no `offsets.json`, completado com as flags encontradas no build instalado do Roblox (inclusive as que não existiam no snapshot, como `CLI*`, `HTTP2CLI*`, `RBXASSERT_CLI*`, `mi_option_*` e `k*`).
- Importa `Nome=Valor`, JSON, lista de flags e formato de preset.
- Merge que preserva o resto do `ClientAppSettings.json`, com backup automático antes de gravar.
- Interface em português, inglês e espanhol (Configurações > Idioma).
- Perfil público do Roblox em Configurações: avatar, nome e atalho na página inicial.
- Não troca o `RobloxPlayerLauncher` nem protocolo nenhum: só abre o Roblox.
- Segura a atualização automática do Roblox: o `RobloxPlayerInstaller.exe` que vem dentro de cada versão é guardado como `RobloxPlayerInstaller.exe.brstrap-disabled`, então abrir o Roblox não baixa outra versão sozinho. Nada é apagado; renomear de volta desfaz.

## Como usar

1. Abra o `BRStrap.exe` e vá em **FastFlags**.
2. Adicione as flags na mão ou clique em **Importar**.
3. Marque as que devem entrar no apply e clique em **Aplicar flags**.
4. Se precisar, abra ou reinicie o Roblox (o arquivo vale na próxima abertura; a memória pega no cliente aberto).

O auto-reapply (em Configurações) reaplica se o cliente reverter o arquivo. Fechar a janela manda o app para a bandeja; para sair de verdade use "Fechar BRStrap" no menu da bandeja. Se você abrir o atalho de novo com ele já rodando, a janela volta.

## Perfil do Roblox

Em **Configurações > Meu perfil Roblox** dá para digitar seu nome de usuário, ID ou colar o link do seu perfil (`roblox.com/users/...`). O BRstrap consulta a API pública do Roblox (`users.roblox.com` e `thumbnails.roblox.com`), mostra avatar, nome de exibição, `@usuário`, ID e data de criação, e guarda a última consulta em `roblox-profile.json` para continuar exibindo quando o Roblox estiver fora do ar. O botão **Abrir perfil** abre `roblox.com/users/<id>/profile` no navegador padrão. A página inicial tem um atalho ao lado do status do Roblox: sem perfil salvo ele leva ao cartão em Configurações; com um perfil salvo mostra avatar e `@usuário` e, ao clicar, abre o perfil no navegador. O BRstrap não lê cookies nem faz login no Roblox, e a conta não é detectada sozinha: é só o perfil público que você digitar. O usuário fica salvo em `settings.json` como `robloxProfile` e também entra no exportar/importar perfil.

## Roblox: versão e offsets

Em **Configurações** o app mostra a versão instalada/ativa, se o cache de offsets bate com o build e a lista de versões da CDN do Roblox para instalar ou trocar. O botão **Corrigir offsets** apaga o cache local; ele é recriado na próxima aplicação a partir do build ativo.

O cache de offsets é por build e se atualiza sozinho quando o Roblox troca de versão: o app escaneia a tabela de flags do build instalado (ou do processo aberto) e mescla os nomes novos no catálogo da sessão, sem alterar o `offsets.json` embutido. O scanner lê só a parte inicializada de `.data`, exige string terminada em NUL e aceita os nomes reais do catálogo e os padrões de build (`CLI*`, `HTTP2CLI*`, `RBXASSERT_CLI*`, `mi_option_*`...), então nomes truncados ou strings soltas do runtime não entram no cache. Um cache completo gerado para qualquer build instalado — por exemplo um build novo instalado pelo próprio BRstrap enquanto outra versão está fixada em Configurações — também é aceito e mesclado no catálogo. O cache tem um número de formato (`schema`); um cache gerado por versão anterior do scanner é descartado e refeito uma vez com as regras atuais.

A versão mais recente vem de `clientsettingscdn.roblox.com/v2/client-version/WindowsPlayer`. O histórico JSON só entra como fallback e para builds anteriores. O instalador do Roblox roda direto com `version-<hash>` (sem `-channel LIVE`, que dava 403 e ficava ~70 s tentando de novo).

O download do instalador usa `setup.rbxcdn.com`, `setup-ak.rbxcdn.com` e `setup-aws.rbxcdn.com` nessa ordem, com timeout de conexão/leitura (antes um host morto travava o download por ~100 s ou mais). O arquivo baixado é validado como executável PE antes de rodar, downloads parciais/inválidos são apagados, e a instalação espera até 3 minutos depois que o instalador principal sai (ele pode terminar antes do helper que copia os arquivos). Builds instalados para todos os usuários em `C:\Program Files\Roblox\Versions` também são encontrados; com o BRstrap elevado as flags em arquivo vão para eles, sem elevação os valores entram só na memória e o log avisa.

Com o Roblox desatualizado, a Home mostra "Atualização do Roblox disponível" e o botão **Atualizar** abre Configurações com a versão mais recente selecionada e já baixa e instala (ou só troca para ela, se já estiver instalada; com o Roblox aberto, pede para fechar antes). O BRstrap não instala o Roblox sozinho em segundo plano, e o Roblox não se auto-atualiza ao abrir. A checagem roda a cada 10 min; para testar pela linha de comando use `BRStrap.exe --check-roblox` (0 = atualizado, 1 = desatualizado, 2 = falha ou sem Roblox).

## Modo presets

O toggle **Modo preset BR**, em **Configurações**, deixa a página **FastFlags** somente leitura (sem adicionar, colar, importar ou editar valores; remover, desmarcar e salvar continuam) e faz o BRstrap aplicar só as flags dos presets salvos; o **framerate cap** da página Início continua livre e é aplicado normalmente mesmo com o modo ligado. Com o modo ligado, a página **Presets** passa a mostrar só os **Presets da BR** (a lista de presets salvos comuns e a barra "Salvar conjunto atual" voltam quando o modo é desligado): são quatro presets prontos embutidos no executável (os JSON originais ficam em `presets\br-*.json` no repositório): **1 - 10 ms** (90 flags), **11 - 49 ms** (108 flags), **50 + ms** (170 flags) e **preset gk** (2 flags). A página mostra resumo de flags por tipo e categoria, destaca o preset ativo e o botão **Ver flags** abre uma prévia de nome e valor (o preset completo entra ao selecionar). O botão **Selecionar** grava o JSON original na pasta de presets do BRstrap (`<dados>\presets\<nome>.json`), carrega o preset como ativo e já chama a aplicação (arquivo e memória do Roblox); a partir daí ele segue o mesmo fluxo de qualquer preset salvo. Nessa mesma página, **Salvar como preset da BR** cria um preset novo com o conjunto atual (flags marcadas), já ativo e aplicado; ele entra na lista da BR com o selo **MEU** e pode ser recarregado ou apagado sem apagar as flags do conjunto atual. Os presets novos ficam em `<dados>\presets\<nome>.json` e são listados em `br-presets.json`; os quatro prontos não podem ser sobrescritos nem apagados.

### BR adicionais

Com o modo presets ligado, a página **Presets** ganha a aba **BR adicionais**, ao lado de **Presets da BR**. Ela traz 16 blocos opcionais com 92 flags no total (DPI/texto do Shift+F5, API gráfica D3D11/D3D10/Vulkan, texturas/SkipMips/resolução, luz/sombra/efeitos, iluminação Voxel, grama/LOD, culling/cache/CPU, texto e estatísticas do Shift+F5, céu cinza, zero textura, SkipMips para linha e GK, mostrar FPS e KiloPixels). Cada bloco tem um toggle próprio; os três blocos de API são exclusivos (ligar um desliga os outros dois). O bloco **SkipMips para linha e GK** usa `FIntMaxCloudAssetDimension=8` por padrão (acima de 4 para não apagar a crosshair) e **Zero textura** usa `RenderTextureTotalBudgetCount=0` sem prefixo.

As adicionais funcionam como um overlay do preset ativo: entram no `ClientAppSettings.json` e na memória do Roblox junto com as flags do preset, sem alterar o arquivo do preset nem a lista de flags carregadas, e só valem com o modo presets ligado (o framecap continua independente). Em **Ver flags**, o valor de cada adicional pode ser editado (booleano aceita `true`/`false`/`1`/`0`; número precisa ser inteiro de 32 bits) em **Aplicar valores** ou Enter; **Restaurar padrão** ou Esc volta o bloco aos valores originais. Só as adicionais são editáveis: as flags do preset continuam bloqueadas pelo modo presets, e valores de outras flags nunca são gravados. As escolhas ficam em `settings.json` (`brExtras` e `brExtrasValues`); ao trocar de preset ou reiniciar o BRstrap, os blocos ligados e os valores alterados continuam valendo para o novo preset.

## Modo Desempenho

Fica em **Configurações > Desempenho**, no toggle **Modo Desempenho (FPS máximo)**. Ele não usa FastFlags: não adiciona nada ao `ClientAppSettings.json` nem à memória do Roblox. As flags continuam vindo só dos presets/ajustes manuais (e do overlay do framecap, quando configurado).

No arquivo `GlobalBasicSettings_13.xml`, de forma reversível, o modo grava qualidade gráfica manual no nível 1 (mínimo, modo de otimização `Performance`), `Fullscreen` e um tamanho inicial de janela menor como reserva. O `SavedQualityLevel` também vai para 1; o valor 0, usado por builds antigas, quer dizer "Automático". Com o Roblox aberto, o BRstrap coloca a janela do jogo em foco em tela cheia sem bordas (sem mexer na resolução do Windows) e devolve estilo e tamanho originais ao desligar, fechar o jogo ou sair; uma janela já em F11 não é alterada. Com o toggle **Resolução só no Roblox: baixa resolução em tela cheia** ligado (também em Configurações > Desempenho), o Roblox renderiza em baixa resolução e a imagem é ampliada por uma sobreposição em tela cheia sem bordas para cobrir todo o monitor; o Windows continua na resolução normal e nenhuma FastFlag é usada. Ao lado do toggle, o seletor **Resolução interna do Roblox** oferece **Automática** (cerca de metade da tela, limitada a 1280 px de largura, proporcional) e resoluções fixas pares (800×450, 960×540, 1024×576, 1152×648, 1280×720, 1366×768, 1600×900 e 1920×1080), esticadas para preencher a tela inteira desde que caibam no monitor (maiores que ele ficam em tela cheia normal). A escolha fica salva em `settings.json` como `robloxLowResResolution`.

A sensibilidade do mouse é mantida igual à da tela cheia normal em qualquer resolução escolhida: com o mouse livre (menus) a janela de baixa resolução acompanha o cursor para o ponteiro real continuar alinhado ao botão; durante a câmera (cursor preso/shift lock ou botão direito/meio/laterais segurados) a janela fica fixa, sem se mover sob o cursor, para o movimento do mouse não ser reduzido pelo reposicionamento — ela só é recentralizada quando o cursor se aproxima da borda. Os cliques, o mouse-look e o shift lock chegam ao Roblox nativamente, sem entrada sintética. Se outra janela sempre no topo (como o overlay do Discord, Game Bar ou Medal) cobrir pelo menos um quarto da área do jogo, a baixa resolução pausa e a janela do Roblox fica parada em tela cheia sem bordas até essa janela sumir, em vez de continuar sendo encolhida e arrastada atrás do cursor por baixo dela.

Ajustes de SO/processo, todos reversíveis: plano de energia Ultimate Performance (ou Alto Desempenho), preferência pela GPU dedicada para o Roblox, Game Mode ligado, Game DVR/Game Bar desligados (inclusive gravação em segundo plano). Com o jogo aberto: processo do jogo em prioridade High sem EcoQoS (o helper que fica só na bandeja permanece em Idle) e timer do Windows em 1 ms. O BRstrap não altera a afinidade de CPU nem a prioridade de E/S do jogo: `ProcessIoPriority=High` exige privilégio administrativo que o app não tem por padrão. Em segundo plano, o BRstrap pausa animações, para de atualizar o painel, fica com prioridade de memória baixa (VeryLow) e libera o working set a cada 10 s.

O Windows nunca muda de resolução. O tamanho de janela salvo cai para cerca de metade da tela, mantendo a proporção. Os valores originais ficam em `global-settings.json` e `system-tweaks.json` e voltam ao desligar o modo, fechar o Roblox ou fechar o BRStrap. Limites: o ganho máximo depende do gargalo (GPU, CPU ou rede); a qualidade gráfica do arquivo vale no próximo login se o Roblox já estiver aberto; a opção de baixa resolução reduz os pixels renderizados e amplia a imagem para preencher a tela (imagem um pouco serrilhada), sem mudar a resolução do desktop, com a resolução interna escolhida em Configurações > Desempenho (Automática ou de 800×450 a 1920×1080) e a sensibilidade do mouse mantida igual à da tela cheia normal.

## Atualizações do BRStrap

A página **Atualizações** consulta a última release no GitHub, compara com a versão instalada e baixa/instala o `BRstrap-Setup-*.exe`. Antes de executar, confere tamanho, SHA-256 do asset (quando publicado) e assinatura Authenticode; se nada confirmar, recusa e apaga o arquivo. A checagem automática está desligada (`AppUpdater.AutoSyncEnabled`); "Verificar agora" funciona sempre.

Os executáveis não são assinados, então SmartScreen e antivírus podem reclamar. O app mexe na memória de outro processo (`OpenProcess`/`ReadProcessMemory`/`WriteProcessMemory`) e o instalador carrega o exe embutido, o que pesa nas heurísticas. Para resolver de vez só com certificado de code signing e, se precisar, pedido de falso positivo. Já tiramos o que dava sem certificado: atalhos via `IShellLinkW`, payload lido da memória (nada extraído para `%TEMP%`), keyhook morto removido e metadados de assembly completos.

## Dados locais

```text
%LOCALAPPDATA%\BRStrap\
  flags.json            conjunto salvo
  settings.json         configuracoes
  applied.json          estado aplicado da sessao
  memory-flags.json     historico de flags aplicadas na memoria
  global-settings.json  backup de FPS/qualidade globais
  system-tweaks.json    backup do Modo Desempenho (so enquanto ativo)
  display-mode.json     backup de resolucao de builds antigos
  offsets.json          cache de offsets por build
  versions.json         cache de versoes do Roblox
  roblox-profile.json   cache do perfil publico do Roblox (avatar e nome)
  br-presets.json       nomes dos presets novos salvos pela pagina Presets da BR
  presets\*.json        presets (prontos da BR instalados e salvos)
  backups\...           backups de ClientAppSettings (salvar automaticamente e pela página; sem restaurar na interface)
  logs\...              logs
```

Da para apontar para outras pastas com `BRSTRAP_DATA_DIR`, `BRSTRAP_ROBLOX_ROOT` e `BRSTRAP_ROBLOX_MACHINE_ROOT` (útil para testar sem tocar nos dados reais).

## Build e instalação

Precisa só do .NET Framework 4.x (o `csc.exe` que já vem no Windows serve).

```bat
build.cmd
```

Gera `dist\BRStrap.exe` e `dist\BRstrap-Setup-3.0.exe` e roda os selftests. O instalador (ou `install.ps1`) copia para `%LOCALAPPDATA%\Programs\BRStrap` e cria o atalho `BRstrap.lnk` no Menu Iniciar.

## CLI

```text
BRStrap.exe --apply <arquivo>      aplica flags de um .json/.txt
BRStrap.exe --apply-memory         aplica flags salvas na memoria do Roblox aberto
BRStrap.exe --checkupdate          verifica update do BRStrap (0 atual, 1 nova, 2 erro)
BRStrap.exe --check-roblox         verifica versao do Roblox (0 atualizado, 1 nova, 2 erro)
BRStrap.exe --scan                 escaneia offsets/flags no cliente
BRStrap.exe --get <nome>           le o valor de uma flag
BRStrap.exe --list <termo>         busca flags no catalogo
BRStrap.exe --fps <valor>          define FPS/cap
BRStrap.exe --selftest             testes internos
BRStrap.exe --offsets <path>       usa catalogo externo
```

Os offsets mudam a cada build do Roblox; o cache é por versão e é recriado quando precisa (nomes novos do build entram no catálogo automaticamente). O app não modifica o executável do Roblox, só a tabela de flags do processo em memória.
