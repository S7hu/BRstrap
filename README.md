# BRStrap 3.0

Gerenciador de FastFlags para Roblox no Windows, feito por S7HU.

O BRStrap grava flags no `ClientAppSettings.json` e, com o Roblox aberto, aplica as flags na memoria do processo para refletir mudancas mais rapido. O app tambem gerencia versao do Roblox, compatibilidade de offsets, presets, backups e diagnostico local.

- **18.073 flags** no catalogo embutido (`offsets.json`), com merge automatico das flags encontradas no build instalado do Roblox.
- Entrada flexivel: `Nome=Valor`, JSON, lista de flags e formatos comuns de preset/importacao.
- Merge seguro: preserva chaves existentes no arquivo e sobrescreve apenas o que voce escolheu.
- Backup automatico antes de gravar, com restauracao.
- Sem trocar `RobloxPlayerLauncher`, sem protocolo sequestrado. O app apenas abre o Roblox.
- Interface escura (marca BRStrap/S7HU), com opcoes de personalizacao.

## Recursos

| Area | O que faz |
| --- | --- |
| **Inicio (Dashboard)** | Mostra status do Roblox, flags carregadas, offsets, aplicacoes na memoria, console ao vivo e acoes rapidas (abrir Roblox, aplicar flags, restaurar backup, definir FPS). Tambem exibe avisos quando ha atualizacao do BRStrap ou do Roblox. |
| **FastFlags** | Editor de flags com busca/filtros, adicionar/remover, importar/exportar, selecao em massa, indicador de mudancas pendentes e acao de reverter para o estado da sessao. |
| **Presets** | Salva e carrega conjuntos nomeados de flags para aplicar cenarios diferentes sem refazer a lista manualmente. |
| **Customizacao** | Ajusta visual do app (cores, fundo/imagem, vidro e layout) para personalizar a experiencia. |
| **Logs** | Exibe eventos da sessao e historico local, com busca/filtro e limpeza. Ajuda a confirmar o que foi aplicado, avisos e erros. |
| **Configuracoes** | Controle de versao do Roblox (lista/instalacao/selecao), compatibilidade de offsets, auto-reapply, modo somente presets, atividade no Discord, caminhos, backup/restauracao, exportar/importar perfil e copiar diagnostico. |
| **Atualizacoes** | Verifica release do BRStrap no GitHub (manual e, se habilitado, automatica), mostra notas e permite baixar/instalar o instalador. |
| **Suporte** | Links/comunidade e orientacoes para pedir ajuda com informacoes uteis. |
| **IA local** | Assistente local para explicar flags, estado do app e passos de diagnostico (sem enviar dados para fora). |

## Arquitetura

O projeto e um app WPF em .NET Framework (C#) organizado em camadas simples:

```text
Program.cs (entrada/CLI/selftest)
    -> MainWindow (shell, navegacao, tray, timers)
        -> Views (Dashboard/Flags/Presets/Customization/Logs/Settings/Support/Update/Assistant)
            -> AppState (estado central)

AppState
  |- Catalog + Library/Settings      (flags, presets, configuracoes, perfil)
  |- ClientSettings                  (descoberta de alvos + merge/backup/restore/reapply de ClientAppSettings)
  |- RobloxClient + VersionCatalog   (instalacoes locais, versao ativa, versoes CDN, instalacao de versao)
  |- MemoryApply (MemoryEngine/RvaCache) (resolve RVAs por build e aplica flags no processo Roblox)
  |- GlobalSettings / Optimizer      (FPS/cap e ajustes globais)
  |- AppUpdater / DiscordPresence    (update do BRStrap e presence opcional)
```

### Fluxo principal

1. **Inicializacao**: `Program.cs` abre a UI (ou executa comandos CLI/selftest). `MainWindow` cria `AppState`, carrega catalogo/configuracao/preset salvo e inicia timers.
2. **Aplicacao de flags**: `AppState.Apply()` monta o payload, grava em alvos `ClientAppSettings` via `ClientSettings` (com backup) e tenta aplicar na memoria de clientes Roblox em execucao via `MemoryApply`.
3. **Auto-reapply / watchdog leve**: o timer periodico reaplica quando arquivos sao revertidos pelo cliente e mantem a sincronizacao de FPS/configuracoes globais quando apropriado.
4. **Offsets por build**: `MemoryApply` usa cache local por versao (`%LOCALAPPDATA%\BRStrap\offsets.json`) com RVAs da build. Quando a build muda, o cache e recriado/atualizado para a versao instalada.
5. **Atualizacao do Roblox (aviso)**: o Dashboard consulta periodicamente a versao mais recente (CDN/cache local) e compara com a versao instalada. Se estiver desatualizada, mostra aviso com acao para abrir Configuracoes e instalar/selecionar a versao compativel.
6. **Fechamento**: ao minimizar/fechar janela, o app vai para a bandeja; o fechamento real pelo menu da bandeja executa limpeza/restauracao de estado gerenciado (flags/cap/qualidade) conforme o fluxo do app.

## Como usar

1. Abra o **BRStrap** e va em **FastFlags**.
2. Adicione flags por formulario (nome, valor, tipo) ou por **Importar** (JSON/texto).
3. Marque as flags que devem entrar no apply.
4. Clique em **Aplicar flags**.
5. Abra/reinicie o Roblox se necessario (mudancas por arquivo valem na proxima inicializacao; memoria aplica no cliente aberto).

Com o app aberto, o BRStrap pode reaplicar configuracoes automaticamente (auto-reapply) e sincronizar FPS/flags conforme a configuracao.

## Versao do Roblox e compatibilidade de offsets

Na pagina **Configuracoes**:

- O BRStrap detecta a versao instalada/ativa do Roblox.
- Mostra a versao do cache de offsets e se e compativel com o build instalado.
- Permite escolher/instalar versoes do Roblox (lista da CDN + instaladas localmente).
- O botao **Corrigir offsets** apaga o cache local de offsets para recriar na proxima aplicacao.

Quando o Roblox esta desatualizado e o BRStrap esta aberto, a Home mostra um aviso de **Atualizacao do Roblox disponivel** com atalho para atualizar na tela de Configuracoes. A atualizacao usa o fluxo de instalacao de versao do Roblox e mantem a compatibilidade de offsets pelo cache por build (o cache e recriado/sincronizado para o build instalado).

## Paginas

| Pagina | O que faz |
| --- | --- |
| Inicio | Status, cards, console, FPS rapido e avisos de atualizacao (BRStrap/Roblox) |
| FastFlags | Editor completo, filtros, importar/exportar, aplicar, pendencias e reversao de sessao |
| Presets | Criar/carregar/apagar presets salvos |
| Customizacao | Cores, fundo, vidro e layout |
| Logs | Visualizacao/limpeza de logs da sessao e historico |
| Configuracoes | Versao do Roblox, offsets, aplicacao, Discord, caminhos, backup, perfil/diagnostico, catalogo |
| Atualizacoes | Verificacao/download/instalacao de novas versoes do BRStrap |
| Suporte | Links e instrucoes de suporte |
| IA | Assistente local para duvidas e diagnostico |

## Atualizacoes do BRStrap

A pagina **Atualizacoes** consulta a ultima release publica do repositorio configurado no app, compara com a versao instalada e pode baixar/instalar o update.

Observacao: a checagem automatica pode estar desativada por padrao no codigo (`AppUpdater.AutoSyncEnabled = false`); a verificacao manual continua disponivel.

## Framerate cap

O campo de FPS permite definir limite (ou desligar com `0`). O BRStrap aplica o valor nas configuracoes globais/flags necessarias para o comportamento esperado. Se o Roblox estiver aberto, pode ser necessario reiniciar para o teto novo valer.

## Modo Desempenho

O modo de desempenho permanece reservado/inacessivel na UI nesta versao (o valor salvo e ignorado ao carregar). As flags manuais e presets continuam funcionando normalmente.

## Dados locais

```text
%LOCALAPPDATA%\BRStrap\
  flags.json         conjunto salvo
  applied.json       estado aplicado da sessao
  settings.json      configuracoes do app
  memory-flags.json  historico de flags aplicadas na memoria
  global-settings.json backup de configuracoes globais (FPS/qualidade)
  offsets.json       cache de offsets por build (version + RVAs)
  versions.json      cache de versoes do Roblox (CDN)
  presets\*.json     presets nomeados
  backups\...        backups de ClientAppSettings
  logs\...           logs
```

## Build

Requer .NET Framework 4.x (o `csc.exe` do Windows funciona).

```bat
build.cmd
```

Saidas:
- `dist\BRStrap.exe`
- `dist\BRstrap-Setup-3.0.exe`

## Instalar

Execute o instalador gerado (`BRstrap-Setup-3.0.exe`) ou use o fluxo de instalacao do proprio projeto. O instalador copia para `%LOCALAPPDATA%\Programs\BRStrap` e pode criar atalhos.

## CLI

```text
BRStrap.exe --apply <arquivo>      aplica flags de um .json/.txt
BRStrap.exe --apply-memory         aplica flags salvas na memoria do Roblox em execucao
BRStrap.exe --restore              restaura o ultimo backup
BRStrap.exe --checkupdate          verifica update do BRStrap (0 atual, 1 nova, 2 erro)
BRStrap.exe --scan                 escaneia offsets/flags no cliente
BRStrap.exe --get <nome>           le valor de uma flag
BRStrap.exe --list <termo>         busca flags no catalogo
BRStrap.exe --fps <valor>          define FPS/cap
BRStrap.exe --selftest             executa testes internos
BRStrap.exe --offsets <path>       usa catalogo externo
```

## Autor

BRStrap e escrito e mantido por S7HU.

## Notas

- Os offsets sao especificos por build; o BRStrap usa cache por versao e recria quando necessario.
- O app nao modifica o executavel do Roblox; a aplicacao em memoria escreve valores na tabela de flags do processo em execucao.
- Nao e ferramenta para burlar Byfron/Hyperion, anti-cheat ou protecoes do cliente.
- Fechar/minimizar a janela pode manter o app na bandeja; use "Fechar BRStrap" no menu da bandeja para encerramento real.
