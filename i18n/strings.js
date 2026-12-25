/* ==========================================================================
   BRStrap 3.0 - textos dinâmicos do site em português, inglês e espanhol.
   O HTML de cada idioma já sai traduzido (gerado por scripts/gerar-idiomas.ps1);
   aqui ficam só os textos que o app.js e o natal.js trocam na tela.
   ========================================================================== */
window.BRSTRAP_I18N = {
  pt: {
    numberLocale: "pt-BR",
    nav: { open: "Abrir menu", close: "Fechar menu" },
    theme: { toNormal: "Voltar ao tema normal", toNatal: "Ativar tema de Natal" },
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
          desc: "Resumo da sessão: status do Roblox, flags carregadas, offsets, console ao vivo, FPS e avisos de atualização.",
          alt: "Tela inicial do BRStrap 3.0 com status do Roblox, flags carregadas, offsets e console ao vivo"
        },
        flags: {
          title: "FastFlags",
          desc: "Onde você cadastra, importa, filtra e exporta flags. Também dá para aplicar no Roblox, salvar, reverter a sessão ou escanear offsets pela própria tabela.",
          alt: "Tela FastFlags do BRStrap 3.0 com formulário de nova flag, busca, filtros e tabela de flags salvas"
        },
        presets: {
          title: "Presets",
          desc: "Salva o conjunto atual de flags com um nome e carrega ou apaga quando quiser.",
          alt: "Tela de Presets do BRStrap 3.0 com o preset salvo e botões para carregar ou apagar"
        },
        settings: {
          title: "Configurações",
          desc: "Versão do Roblox, compatibilidade de offsets, Modo Desempenho, backups, catálogo e o resto das opções do app.",
          alt: "Tela de Configurações do BRStrap 3.0 com versão do Roblox, offsets compatíveis e Modo Desempenho"
        },
        custom: {
          title: "Customização",
          desc: "Cor de destaque e dos botões, efeito vidro, imagem de fundo e layout horizontal ou vertical.",
          alt: "Tela de Customização do BRStrap 3.0 com paleta de cores, efeito vidro e formato da janela"
        },
        assistant: {
          title: "IA local",
          desc: "Assistente offline que explica flags, faz diagnóstico do BRStrap e ajuda a achar o problema sem mandar nada para a internet.",
          alt: "Tela de IA local do BRStrap 3.0 com conversa, sugestões de perguntas e painel de estado do app"
        },
        logs: {
          title: "Logs",
          desc: "Histórico de injeção, memória e arquivos, com busca, filtro por nível, exportação e fundo claro para leitura.",
          alt: "Tela de Logs do BRStrap 3.0 com busca, filtros e histórico de flags aplicadas na memória"
        },
        support: {
          title: "Suporte",
          desc: "O Discord do S7HU e os servidores da comunidade, com links diretos e botão de copiar.",
          alt: "Tela de Suporte do BRStrap 3.0 com perfil do S7hu no Discord e servidores da comunidade"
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
    theme: { toNormal: "Back to the normal theme", toNatal: "Turn on the Christmas theme" },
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
          desc: "Session summary: Roblox status, loaded flags, offsets, live console, FPS and update notices.",
          alt: "BRStrap 3.0 Home screen with Roblox status, loaded flags, offsets and live console"
        },
        flags: {
          title: "FastFlags",
          desc: "Where you add, import, filter and export flags. You can also apply them to Roblox, save, roll back the session or scan offsets right from the table.",
          alt: "BRStrap 3.0 FastFlags screen with a new flag form, search, filters and a table of saved flags"
        },
        presets: {
          title: "Presets",
          desc: "Save the current set of flags under a name and load or delete it whenever you want.",
          alt: "BRStrap 3.0 Presets screen with the saved preset and buttons to load or delete it"
        },
        settings: {
          title: "Settings",
          desc: "Roblox version, offset compatibility, Performance Mode, backups, catalog and the rest of the app options.",
          alt: "BRStrap 3.0 Settings screen with Roblox version, compatible offsets and Performance Mode"
        },
        custom: {
          title: "Customization",
          desc: "Accent and button color, glass effect, background image and horizontal or vertical layout.",
          alt: "BRStrap 3.0 Customization screen with color palette, glass effect and window shape"
        },
        assistant: {
          title: "Local AI",
          desc: "Offline assistant that explains flags, diagnoses BRStrap and helps track down the problem without sending anything to the internet.",
          alt: "BRStrap 3.0 Local AI screen with a chat, suggested questions and app status panel"
        },
        logs: {
          title: "Logs",
          desc: "Injection, memory and file history, with search, level filter, export and a light background for reading.",
          alt: "BRStrap 3.0 Logs screen with search, filters and history of flags applied to memory"
        },
        support: {
          title: "Support",
          desc: "S7HU's Discord and the community servers, with direct links and a copy button.",
          alt: "BRStrap 3.0 Support screen with S7hu's Discord profile and community servers"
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
    theme: { toNormal: "Volver al tema normal", toNatal: "Activar el tema de Navidad" },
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
          desc: "Resumen de la sesión: estado de Roblox, flags cargadas, offsets, consola en vivo, FPS y avisos de actualización.",
          alt: "Pantalla de inicio de BRStrap 3.0 con estado de Roblox, flags cargadas, offsets y consola en vivo"
        },
        flags: {
          title: "FastFlags",
          desc: "Donde agregas, importas, filtras y exportas flags. También puedes aplicarlas en Roblox, guardar, revertir la sesión o escanear offsets desde la propia tabla.",
          alt: "Pantalla FastFlags de BRStrap 3.0 con formulario de nueva flag, búsqueda, filtros y tabla de flags guardadas"
        },
        presets: {
          title: "Presets",
          desc: "Guarda el conjunto actual de flags con un nombre y cárgalo o bórralo cuando quieras.",
          alt: "Pantalla de Presets de BRStrap 3.0 con el preset guardado y botones para cargarlo o borrarlo"
        },
        settings: {
          title: "Configuración",
          desc: "Versión de Roblox, compatibilidad de offsets, Modo Rendimiento, copias de seguridad, catálogo y el resto de opciones de la app.",
          alt: "Pantalla de Configuración de BRStrap 3.0 con versión de Roblox, offsets compatibles y Modo Rendimiento"
        },
        custom: {
          title: "Personalización",
          desc: "Color de acento y de los botones, efecto cristal, imagen de fondo y diseño horizontal o vertical.",
          alt: "Pantalla de Personalización de BRStrap 3.0 con paleta de colores, efecto cristal y formato de la ventana"
        },
        assistant: {
          title: "IA local",
          desc: "Asistente offline que explica flags, diagnostica BRStrap y ayuda a encontrar el problema sin enviar nada a internet.",
          alt: "Pantalla de IA local de BRStrap 3.0 con conversación, sugerencias de preguntas y panel de estado de la app"
        },
        logs: {
          title: "Logs",
          desc: "Historial de inyección, memoria y archivos, con búsqueda, filtro por nivel, exportación y fondo claro para leer.",
          alt: "Pantalla de Logs de BRStrap 3.0 con búsqueda, filtros e historial de flags aplicadas en la memoria"
        },
        support: {
          title: "Soporte",
          desc: "El Discord de S7HU y los servidores de la comunidad, con enlaces directos y botón para copiar.",
          alt: "Pantalla de Soporte de BRStrap 3.0 con el perfil de S7hu en Discord y servidores de la comunidad"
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
