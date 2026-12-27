/* ==========================================================================
   BRStrap 3.0 - textos dinâmicos do site em português, inglês e espanhol.
   O HTML de cada idioma já sai traduzido (gerado por scripts/gerar-idiomas.ps1);
   aqui ficam só os textos que o app.js e o ano-novo.js trocam na tela.
   ========================================================================== */
window.BRSTRAP_I18N = {
  pt: {
    numberLocale: "pt-BR",
    nav: { open: "Abrir menu", close: "Fechar menu" },
    theme: { toNormal: "Voltar ao tema normal", toAnoNovo: "Ativar tema de Ano Novo" },
    downloads: { one: "download no GitHub", many: "downloads no GitHub", installer: "Instalador", portable: "Portátil" },
    gallery: {
      prev: "Captura anterior",
      next: "Próxima captura",
      zoom: "Ampliar captura de tela",
      zoomAria: "Ampliar captura em tamanho real",
      reduceAria: "Reduzir captura",
      zoomLabel: "Ampliar",
      reduceLabel: "Reduzir",
      captionSuffix: " · captura real do BRStrap 3.0",
      slides: {
        home: {
          title: "Início",
          desc: "Status do Roblox, flags carregadas, offsets, perfil público, acesso rápido, Auto-reapply, framecap, console ao vivo e avisos de atualização.",
          alt: "Tela inicial do BRStrap 3.0 com status do Roblox, flags carregadas, offsets, perfil público e console ao vivo"
        },
        flags: {
          title: "FastFlags",
          desc: "Formulário de nova flag, busca no catálogo, filtros, tabela com origem e os botões para aplicar, importar, exportar, escanear offsets ou reverter a sessão.",
          alt: "Tela FastFlags do BRStrap 3.0 com formulário de nova flag, busca, filtros e tabela de flags salvas"
        },
        presets: {
          title: "Presets",
          desc: "Seus presets salvos e os cinco Presets da BR prontos, com resumo por categoria, prévia das flags, Selecionar, Recarregar e Salvar como preset da BR.",
          alt: "Tela de Presets do BRStrap 3.0 com presets salvos, Presets da BR e botões para ver flags, selecionar ou recarregar"
        },
        custom: {
          title: "Customização",
          desc: "Cor de destaque e dos botões, efeito vidro em três intensidades, formato horizontal ou vertical, efeitos do Strap e fundo com imagem ou GIF animado.",
          alt: "Tela de Customização do BRStrap 3.0 com paleta de cores, efeito vidro, formato da janela, efeitos e fundo do Strap"
        },
        logs: {
          title: "Logs",
          desc: "Injeção, memória e arquivos sincronizados ao vivo, com busca, filtros por nível e por fonte, Executores, Flags na memória e exportação do histórico.",
          alt: "Tela de Logs do BRStrap 3.0 com busca, filtros, monitor de executores e histórico de flags aplicadas na memória"
        },
        assistant: {
          title: "IA local",
          desc: "Assistente offline que explica flags, diagnostica o BRStrap, sugere correções e lê o estado do app no painel Estado agora, sem mandar nada para a internet.",
          alt: "Tela de IA local do BRStrap 3.0 com conversa, perguntas rápidas e painel Estado agora"
        },
        update: {
          title: "Atualizar",
          desc: "Compara a versão instalada com a última release do GitHub, mostra as novidades e confere tamanho, SHA-256 e assinatura antes de instalar.",
          alt: "Tela Atualizar do BRStrap 3.0 com a versão instalada, a última release do GitHub e o botão de baixar e instalar"
        },
        support: {
          title: "Suporte",
          desc: "O Discord do S7HU e os servidores da comunidade, com links diretos, botão de copiar e orientações para pedir ajuda com segurança.",
          alt: "Tela de Suporte do BRStrap 3.0 com perfil do S7hu no Discord e servidores da comunidade"
        },
        settings: {
          title: "Configurações",
          desc: "Versão do Roblox e offsets, perfil público, Modo Desempenho, resolução interna, backups, catálogo e diagnóstico, tudo salvo automaticamente.",
          alt: "Tela de Configurações do BRStrap 3.0 com versão do Roblox, offsets e opções de desempenho"
        }
      }
    },
    copy: {
      copied: "Copiado!",
      ok: "Copiado para a área de transferência",
      fail: "Não foi possível copiar. Selecione o texto manualmente."
    },
    colors: {
      "#2f72e8": "Azul (padrão do app)",
      "#14b8a6": "Ciano",
      "#22c55e": "Verde",
      "#a855f7": "Violeta",
      "#ec4899": "Rosa",
      "#f97316": "Laranja",
      "#eab308": "Âmbar"
    }
  },

  en: {
    numberLocale: "en-US",
    nav: { open: "Open menu", close: "Close menu" },
    theme: { toNormal: "Back to the normal theme", toAnoNovo: "Turn on the New Year theme" },
    downloads: { one: "download on GitHub", many: "downloads on GitHub", installer: "Installer", portable: "Portable" },
    gallery: {
      prev: "Previous screenshot",
      next: "Next screenshot",
      zoom: "Zoom in on screenshot",
      zoomAria: "Zoom screenshot to actual size",
      reduceAria: "Zoom out screenshot",
      zoomLabel: "Zoom in",
      reduceLabel: "Zoom out",
      captionSuffix: " · real screenshot from BRStrap 3.0",
      slides: {
        home: {
          title: "Home",
          desc: "Roblox status, loaded flags, offsets, public profile, quick access, Auto-reapply, frame cap, live console and update notices.",
          alt: "BRStrap 3.0 Home screen with Roblox status, loaded flags, offsets, public profile and live console"
        },
        flags: {
          title: "FastFlags",
          desc: "New flag form, catalog search, filters, a table with origin and buttons to apply, import, export, scan offsets or roll back the session.",
          alt: "BRStrap 3.0 FastFlags screen with a new flag form, search, filters and a table of saved flags"
        },
        presets: {
          title: "Presets",
          desc: "Your saved presets and the five built-in BR Presets, with category summary, flag preview, Select, Reload and Save as BR preset.",
          alt: "BRStrap 3.0 Presets screen with saved presets, BR Presets and buttons to view flags, select or reload"
        },
        custom: {
          title: "Customization",
          desc: "Accent and button color, glass effect in three strengths, horizontal or vertical layout, Strap effects and a background image or animated GIF.",
          alt: "BRStrap 3.0 Customization screen with color palette, glass effect, window layout, effects and Strap background"
        },
        logs: {
          title: "Logs",
          desc: "Injection, memory and file events synced live, with search, filters by level and source, Executors, Flags in memory and history export.",
          alt: "BRStrap 3.0 Logs screen with search, filters, executor monitor and history of flags applied to memory"
        },
        assistant: {
          title: "Local AI",
          desc: "Offline assistant that explains flags, diagnoses BRStrap, suggests fixes and reads the app state in the Now panel, without sending anything to the internet.",
          alt: "BRStrap 3.0 Local AI screen with chat, quick questions and a Now panel"
        },
        update: {
          title: "Update",
          desc: "Compares the installed version with the latest GitHub release, shows what's new and checks size, SHA-256 and signature before installing.",
          alt: "BRStrap 3.0 Update screen with the installed version, the latest GitHub release and the download and install button"
        },
        support: {
          title: "Support",
          desc: "S7HU's Discord and the community servers, with direct links, a copy button and tips to ask for help safely.",
          alt: "BRStrap 3.0 Support screen with S7hu's Discord profile and community servers"
        },
        settings: {
          title: "Settings",
          desc: "Roblox version and offsets, public profile, Performance Mode, internal resolution, backups, catalog and diagnostics, all saved automatically.",
          alt: "BRStrap 3.0 Settings screen with Roblox version, offsets and performance options"
        }
      }
    },
    copy: {
      copied: "Copied!",
      ok: "Copied to clipboard",
      fail: "Could not copy. Select the text manually."
    },
    colors: {
      "#2f72e8": "Blue (app default)",
      "#14b8a6": "Cyan",
      "#22c55e": "Green",
      "#a855f7": "Violet",
      "#ec4899": "Pink",
      "#f97316": "Orange",
      "#eab308": "Amber"
    }
  },

  es: {
    numberLocale: "es-ES",
    nav: { open: "Abrir menú", close: "Cerrar menú" },
    theme: { toNormal: "Volver al tema normal", toAnoNovo: "Activar el tema de Año Nuevo" },
    downloads: { one: "descarga en GitHub", many: "descargas en GitHub", installer: "Instalador", portable: "Portátil" },
    gallery: {
      prev: "Captura anterior",
      next: "Captura siguiente",
      zoom: "Ampliar captura de pantalla",
      zoomAria: "Ampliar captura a tamaño real",
      reduceAria: "Reducir captura",
      zoomLabel: "Ampliar",
      reduceLabel: "Reducir",
      captionSuffix: " · captura real de BRStrap 3.0",
      slides: {
        home: {
          title: "Inicio",
          desc: "Estado de Roblox, flags cargadas, offsets, perfil público, acceso rápido, Auto-reapply, límite de FPS, consola en vivo y avisos de actualización.",
          alt: "Pantalla de inicio de BRStrap 3.0 con estado de Roblox, flags cargadas, offsets, perfil público y consola en vivo"
        },
        flags: {
          title: "FastFlags",
          desc: "Formulario de nueva flag, búsqueda en el catálogo, filtros, tabla con origen y botones para aplicar, importar, exportar, escanear offsets o revertir la sesión.",
          alt: "Pantalla FastFlags de BRStrap 3.0 con formulario de nueva flag, búsqueda, filtros y tabla de flags guardadas"
        },
        presets: {
          title: "Presets",
          desc: "Tus presets guardados y los cinco Presets de BR incluidos, con resumen por categoría, vista previa de las flags, Seleccionar, Recargar y Guardar como preset de BR.",
          alt: "Pantalla de Presets de BRStrap 3.0 con presets guardados, Presets de BR y botones para ver flags, seleccionar o recargar"
        },
        custom: {
          title: "Personalización",
          desc: "Color de acento y de los botones, efecto cristal en tres intensidades, formato horizontal o vertical, efectos del Strap y fondo con imagen o GIF animado.",
          alt: "Pantalla de Personalización de BRStrap 3.0 con paleta de colores, efecto cristal, formato de ventana, efectos y fondo del Strap"
        },
        logs: {
          title: "Logs",
          desc: "Inyección, memoria y archivos sincronizados en vivo, con búsqueda, filtros por nivel y por fuente, Ejecutores, Flags en memoria y exportación del historial.",
          alt: "Pantalla de Logs de BRStrap 3.0 con búsqueda, filtros, monitor de ejecutores e historial de flags aplicadas en la memoria"
        },
        assistant: {
          title: "IA local",
          desc: "Asistente offline que explica flags, diagnostica BRStrap, sugiere soluciones y lee el estado de la app en el panel Estado ahora, sin enviar nada a internet.",
          alt: "Pantalla de IA local de BRStrap 3.0 con conversación, preguntas rápidas y panel Estado ahora"
        },
        update: {
          title: "Actualizar",
          desc: "Compara la versión instalada con la última release de GitHub, muestra las novedades y comprueba tamaño, SHA-256 y firma antes de instalar.",
          alt: "Pantalla Actualizar de BRStrap 3.0 con la versión instalada, la última release de GitHub y el botón de descargar e instalar"
        },
        support: {
          title: "Soporte",
          desc: "El Discord de S7HU y los servidores de la comunidad, con enlaces directos, botón para copiar y consejos para pedir ayuda con seguridad.",
          alt: "Pantalla de Soporte de BRStrap 3.0 con el perfil de S7hu en Discord y servidores de la comunidad"
        },
        settings: {
          title: "Configuración",
          desc: "Versión de Roblox y offsets, perfil público, Modo Rendimiento, resolución interna, copias de seguridad, catálogo y diagnóstico, todo guardado automáticamente.",
          alt: "Pantalla de Configuración de BRStrap 3.0 con versión de Roblox, offsets y opciones de rendimiento"
        }
      }
    },
    copy: {
      copied: "¡Copiado!",
      ok: "Copiado al portapapeles",
      fail: "No se pudo copiar. Selecciona el texto manualmente."
    },
    colors: {
      "#2f72e8": "Azul (predeterminado de la app)",
      "#14b8a6": "Cian",
      "#22c55e": "Verde",
      "#a855f7": "Violeta",
      "#ec4899": "Rosa",
      "#f97316": "Naranja",
      "#eab308": "Ámbar"
    }
  }
};
