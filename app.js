/* ==========================================================================
   BRStrap 3.0 — landing page interactions
   ========================================================================== */
(function () {
  "use strict";

  var reduceMotion = window.matchMedia && window.matchMedia("(prefers-reduced-motion: reduce)").matches;
  var canHover = window.matchMedia && window.matchMedia("(hover: hover) and (pointer: fine)").matches;

  function $(selector, scope) {
    return (scope || document).querySelector(selector);
  }
  function $$(selector, scope) {
    return Array.prototype.slice.call((scope || document).querySelectorAll(selector));
  }

  /* Textos dinâmicos no idioma da página (pt-BR, en ou es). O HTML já vem traduzido;
     aqui ficam só os trechos que o JS troca na tela. */
  var I18N = window.BRSTRAP_I18N || {};
  var LANG = (document.documentElement.getAttribute("lang") || "pt-BR").toLowerCase();
  var STR = (LANG.indexOf("en") === 0 ? I18N.en : LANG.indexOf("es") === 0 ? I18N.es : I18N.pt) || I18N.pt || {};
  function pick(section, key, fallback) {
    var s = STR && STR[section];
    return s && typeof s[key] === "string" ? s[key] : fallback;
  }

  /* Caminho até a raiz do site: as páginas em /en/ e /es/ carregam ../app.js,
     então os arquivos de assets continuam vindo da raiz ("../assets/..."). */
  var BASE = "";
  (function () {
    var current = document.currentScript;
    if (!current) return;
    var src = (current.getAttribute("src") || "").split("?")[0].split("#")[0];
    var idx = src.lastIndexOf("/");
    if (idx >= 0) BASE = src.slice(0, idx + 1);
  })();

  document.documentElement.classList.add("app-ready");

  /* ---------- Toast ---------- */
  var toastEl = $("#toast");
  var toastTimer = null;
  function showToast(message) {
    if (!toastEl) return;
    toastEl.textContent = message;
    toastEl.classList.add("is-visible");
    window.clearTimeout(toastTimer);
    toastTimer = window.setTimeout(function () {
      toastEl.classList.remove("is-visible");
    }, 2400);
  }

  /* ---------- Header: scroll state + progress ---------- */
  var header = $(".site-header");
  var progressEl = $("#scroll-progress");
  var ticking = false;

  function onScrollFrame() {
    ticking = false;
    var y = window.pageYOffset || document.documentElement.scrollTop || 0;
    if (header) header.classList.toggle("is-scrolled", y > 12);
    if (progressEl) {
      var max = document.documentElement.scrollHeight - window.innerHeight;
      var ratio = max > 0 ? Math.min(1, Math.max(0, y / max)) : 0;
      progressEl.style.transform = "scaleX(" + ratio.toFixed(4) + ")";
    }
  }
  function requestScrollFrame() {
    if (!ticking) {
      ticking = true;
      window.requestAnimationFrame(onScrollFrame);
    }
  }
  window.addEventListener("scroll", requestScrollFrame, { passive: true });
  window.addEventListener("resize", requestScrollFrame);
  onScrollFrame();

  /* ---------- Mobile navigation ---------- */
  var navToggle = $("#nav-toggle");
  var nav = $("#primary-nav");

  function setNav(open) {
    if (!header || !navToggle) return;
    header.classList.toggle("nav-open", open);
    navToggle.setAttribute("aria-expanded", open ? "true" : "false");
    navToggle.setAttribute("aria-label", open ? pick("nav", "close", "Fechar menu") : pick("nav", "open", "Abrir menu"));
  }
  if (navToggle && nav) {
    navToggle.addEventListener("click", function (e) {
      e.stopPropagation();
      setNav(!header.classList.contains("nav-open"));
    });
    nav.addEventListener("click", function (e) {
      var link = e.target.closest ? e.target.closest("a") : null;
      if (link) setNav(false);
    });
    document.addEventListener("click", function (e) {
      if (!header.classList.contains("nav-open")) return;
      if (header.contains(e.target)) return;
      setNav(false);
    });
    document.addEventListener("keydown", function (e) {
      if (e.key === "Escape" && header.classList.contains("nav-open")) {
        setNav(false);
        navToggle.focus();
      }
    });
    window.addEventListener("resize", function () {
      if (window.innerWidth > 1020) setNav(false);
    });
  }

  /* ---------- Menu de idioma (details no header) ---------- */
  var langMenu = $("#lang-menu");
  if (langMenu) {
    document.addEventListener("click", function (e) {
      if (langMenu.open && !langMenu.contains(e.target)) langMenu.open = false;
    });
    document.addEventListener("keydown", function (e) {
      if (e.key === "Escape" && langMenu.open) {
        langMenu.open = false;
        var summary = $("summary", langMenu);
        if (summary) summary.focus();
      }
    });
  }
  /* Lembra o idioma escolhido para a 404.html (o site em si já é estático por idioma). */
  $$(".lang-option, .nav-lang-link").forEach(function (link) {
    link.addEventListener("click", function () {
      try {
        var target = (link.getAttribute("hreflang") || "").toLowerCase();
        window.localStorage.setItem("brstrap-idioma", target.indexOf("en") === 0 ? "en" : target.indexOf("es") === 0 ? "es" : "pt");
      } catch (err) {}
    });
  });

  /* ---------- Active nav link ---------- */
  var sectionIds = ["recursos", "telas", "opcoes", "personalize", "desempenho", "faq", "suporte"];
  var navLinks = {};
  sectionIds.forEach(function (id) {
    var link = $('.nav-link[href="#' + id + '"]');
    if (link) navLinks[id] = link;
  });
  function setActiveSection(id) {
    sectionIds.forEach(function (key) {
      var link = navLinks[key];
      if (!link) return;
      var active = key === id;
      link.classList.toggle("is-active", active);
      if (active) link.setAttribute("aria-current", "location");
      else link.removeAttribute("aria-current");
    });
  }
  if ("IntersectionObserver" in window) {
    var navObserver = new IntersectionObserver(
      function (entries) {
        entries.forEach(function (entry) {
          if (entry.isIntersecting) setActiveSection(entry.target.id);
        });
      },
      { rootMargin: "-42% 0px -52% 0px", threshold: 0 }
    );
    sectionIds.forEach(function (id) {
      var section = document.getElementById(id);
      if (section) navObserver.observe(section);
    });
  }

  /* ---------- Reveal on scroll ---------- */
  var revealEls = $$("[data-reveal]");
  revealEls.forEach(function (el) {
    var siblings = $$("[data-reveal]", el.parentElement);
    var index = siblings.indexOf(el);
    if (index > 0) {
      el.style.setProperty("--reveal-delay", Math.min(index % 4, 3) * 70 + "ms");
    }
  });
  if ("IntersectionObserver" in window && !reduceMotion) {
    var revealObserver = new IntersectionObserver(
      function (entries, observer) {
        entries.forEach(function (entry) {
          if (!entry.isIntersecting) return;
          entry.target.classList.add("is-visible");
          observer.unobserve(entry.target);
        });
      },
      { rootMargin: "0px 0px -8% 0px", threshold: 0.08 }
    );
    revealEls.forEach(function (el) {
      revealObserver.observe(el);
    });
  } else {
    revealEls.forEach(function (el) {
      el.classList.add("is-visible");
    });
  }

  /* ---------- Animated stats ---------- */
  var statEls = $$("[data-count]");
  function formatNumber(value) {
    try {
      return Math.round(value).toLocaleString((STR && STR.numberLocale) || "pt-BR");
    } catch (err) {
      return String(Math.round(value));
    }
  }
  function animateStat(el) {
    var target = parseInt(el.getAttribute("data-count"), 10);
    if (isNaN(target)) return;
    var suffix = el.getAttribute("data-suffix") || "";
    if (reduceMotion) {
      el.textContent = formatNumber(target) + suffix;
      return;
    }
    var duration = 1500;
    var start = null;
    function frame(now) {
      if (start === null) start = now;
      var progress = Math.min(1, (now - start) / duration);
      var eased = 1 - Math.pow(1 - progress, 3);
      el.textContent = formatNumber(target * eased) + suffix;
      if (progress < 1) window.requestAnimationFrame(frame);
      else el.textContent = formatNumber(target) + suffix;
    }
    el.textContent = "0" + suffix;
    window.requestAnimationFrame(frame);
  }
  if (statEls.length) {
    if ("IntersectionObserver" in window && !reduceMotion) {
      var statObserver = new IntersectionObserver(
        function (entries, observer) {
          entries.forEach(function (entry) {
            if (!entry.isIntersecting) return;
            animateStat(entry.target);
            observer.unobserve(entry.target);
          });
        },
        { threshold: 0.5 }
      );
      statEls.forEach(function (el) {
        statObserver.observe(el);
      });
    } else {
      statEls.forEach(animateStat);
    }
  }

  /* ---------- Card spotlight ---------- */
  if (canHover) {
    $$("[data-spotlight]").forEach(function (card) {
      card.addEventListener("pointermove", function (e) {
        var rect = card.getBoundingClientRect();
        card.style.setProperty("--mx", e.clientX - rect.left + "px");
        card.style.setProperty("--my", e.clientY - rect.top + "px");
      });
    });
  }

  /* ---------- Tilt 3D do frame do hero ---------- */
  var heroVisual = $(".hero-visual");
  var heroFrame = $(".hero-frame");
  if (heroVisual && heroFrame && canHover && !reduceMotion) {
    var tiltEnabled = window.innerWidth > 1020;
    window.addEventListener("resize", function () {
      tiltEnabled = window.innerWidth > 1020;
      if (!tiltEnabled) {
        heroFrame.classList.remove("is-tilting");
        heroFrame.style.removeProperty("--rx");
        heroFrame.style.removeProperty("--ry");
      }
    });
    heroVisual.addEventListener("pointermove", function (e) {
      if (!tiltEnabled) return;
      var rect = heroVisual.getBoundingClientRect();
      var px = (e.clientX - rect.left) / rect.width - 0.5;
      var py = (e.clientY - rect.top) / rect.height - 0.5;
      heroFrame.classList.add("is-tilting");
      heroFrame.style.setProperty("--ry", (-6 + px * 7).toFixed(2) + "deg");
      heroFrame.style.setProperty("--rx", (1.5 - py * 6).toFixed(2) + "deg");
    });
    heroVisual.addEventListener("pointerleave", function () {
      heroFrame.classList.remove("is-tilting");
      heroFrame.style.removeProperty("--rx");
      heroFrame.style.removeProperty("--ry");
    });
  }

  /* ---------- Gallery ---------- */
  var slides = [
    {
      key: "home",
      title: "Início",
      desc: "Status do Roblox, flags carregadas, offsets, perfil público, acesso rápido, Auto-reapply, framecap, console ao vivo e avisos de atualização.",
      src: BASE + "assets/shots/home.webp",
      alt: "Tela inicial do BRStrap 3.0 com status do Roblox, flags carregadas, offsets, perfil público e console ao vivo"
    },
    {
      key: "flags",
      title: "FastFlags",
      desc: "Formulário de nova flag, busca no catálogo, filtros, tabela com origem e os botões para aplicar, importar, exportar, escanear offsets ou reverter a sessão.",
      src: BASE + "assets/shots/flags.webp",
      alt: "Tela FastFlags do BRStrap 3.0 com formulário de nova flag, busca, filtros e tabela de flags salvas"
    },
    {
      key: "presets",
      title: "Presets",
      desc: "Seus presets salvos e os cinco Presets da BR prontos, com resumo por categoria, prévia das flags, Selecionar, Recarregar e Salvar como preset da BR.",
      src: BASE + "assets/shots/presets.webp",
      alt: "Tela de Presets do BRStrap 3.0 com presets salvos, Presets da BR e botões para ver flags, selecionar ou recarregar"
    },
    {
      key: "custom",
      title: "Customização",
      desc: "Cor de destaque e dos botões, efeito vidro em três intensidades, formato horizontal ou vertical, efeitos do Strap e fundo com imagem ou GIF animado.",
      src: BASE + "assets/shots/custom.webp",
      alt: "Tela de Customização do BRStrap 3.0 com paleta de cores, efeito vidro, formato da janela, efeitos e fundo do Strap"
    },
    {
      key: "logs",
      title: "Logs",
      desc: "Injeção, memória e arquivos sincronizados ao vivo, com busca, filtros por nível e por fonte, Executores, Flags na memória e exportação do histórico.",
      src: BASE + "assets/shots/logs.webp",
      alt: "Tela de Logs do BRStrap 3.0 com busca, filtros, monitor de executores e histórico de flags aplicadas na memória"
    },
    {
      key: "assistant",
      title: "IA local",
      desc: "Assistente offline que explica flags, diagnostica o BRStrap, sugere correções e lê o estado do app no painel Estado agora, sem mandar nada para a internet.",
      src: BASE + "assets/shots/assistant.webp",
      alt: "Tela de IA local do BRStrap 3.0 com conversa, perguntas rápidas e painel Estado agora"
    },
    {
      key: "update",
      title: "Atualizar",
      desc: "Compara a versão instalada com a última release do GitHub, mostra as novidades e confere tamanho, SHA-256 e assinatura antes de instalar.",
      src: BASE + "assets/shots/update.webp",
      alt: "Tela Atualizar do BRStrap 3.0 com a versão instalada, a última release do GitHub e o botão de baixar e instalar"
    },
    {
      key: "support",
      title: "Suporte",
      desc: "O Discord do S7HU e os servidores da comunidade, com links diretos, botão de copiar e orientações para pedir ajuda com segurança.",
      src: BASE + "assets/shots/support.webp",
      alt: "Tela de Suporte do BRStrap 3.0 com perfil do S7hu no Discord e servidores da comunidade"
    },
    {
      key: "settings",
      title: "Configurações",
      desc: "Versão do Roblox e offsets, perfil público, Modo Desempenho, resolução interna, backups, catálogo e diagnóstico, tudo salvo automaticamente.",
      src: BASE + "assets/shots/settings.webp",
      alt: "Tela de Configurações do BRStrap 3.0 com versão do Roblox, offsets e opções de desempenho"
    }
  ];

  /* Legendas da galeria no idioma da página (os textos acima são o padrão em português). */
  (function () {
    var localized = (STR && STR.gallery && STR.gallery.slides) || {};
    slides.forEach(function (slide) {
      var t = localized[slide.key];
      if (!t) return;
      if (t.title) slide.title = t.title;
      if (t.desc) slide.desc = t.desc;
      if (t.alt) slide.alt = t.alt;
    });
  })();

  var tabs = $$(".gallery-tab");
  var galleryImg = $("#gallery-image");
  var galleryZoom = $("#gallery-zoom");
  var galleryTitle = $("#gallery-title");
  var galleryDesc = $("#gallery-desc");
  var galleryCount = $("#gallery-count");
  var galleryPanel = $("#gallery-panel");
  var galleryPrev = $("#gallery-prev");
  var galleryNext = $("#gallery-next");
  var currentSlide = 0;
  var swapToken = 0;

  var lightbox = $("#lightbox");
  var lightboxStage = $("#lightbox-stage");
  var lightboxImg = $("#lightbox-image");
  var lightboxCaption = $("#lightbox-caption");
  var lightboxCount = $("#lightbox-count");
  var lightboxClose = $("#lightbox-close");
  var lightboxPrev = $("#lightbox-prev");
  var lightboxNext = $("#lightbox-next");
  var lightboxZoom = $("#lightbox-zoom");
  var lightboxZoomToggle = $("#lightbox-zoom-toggle");
  var lightboxZoomLabel = $("#lightbox-zoom-label");
  var lightboxReturnFocus = null;
  var lightboxZoomed = false;
  var suppressZoomClick = 0;
  var panState = null;

  function slideSrc(slide) {
    return new URL(slide.src, window.location.href).href;
  }

  function setImage(slide, immediate) {
    swapToken += 1;
    var token = swapToken;
    if (immediate || reduceMotion) {
      galleryImg.src = slide.src;
      galleryImg.alt = slide.alt;
      galleryImg.classList.remove("is-swapping");
      return;
    }
    galleryImg.classList.add("is-swapping");
    var loader = new Image();
    var done = function () {
      if (token !== swapToken) return;
      galleryImg.src = slide.src;
      galleryImg.alt = slide.alt;
      window.requestAnimationFrame(function () {
        window.requestAnimationFrame(function () {
          if (token === swapToken) galleryImg.classList.remove("is-swapping");
        });
      });
    };
    loader.onload = done;
    loader.onerror = done;
    loader.src = slide.src;
    window.setTimeout(done, 500);
  }

  /* Ampliar em tamanho real: a captura passa a ser exibida em 1180 px dentro de um
     quadro com rolagem. Trocar de captura, fechar ou reabrir sempre volta ao tamanho ajustado. */
  function setLightboxZoom(zoomed) {
    if (!lightbox) return;
    lightboxZoomed = !!zoomed;
    lightbox.classList.toggle("is-zoomed", lightboxZoomed);
    lightbox.classList.remove("is-panning");
    panState = null;
    suppressZoomClick = 0;
    if (lightboxZoom) {
      lightboxZoom.setAttribute("aria-pressed", lightboxZoomed ? "true" : "false");
      lightboxZoom.setAttribute("aria-label", lightboxZoomed ? pick("gallery", "reduceAria", "Reduzir captura") : pick("gallery", "zoomAria", "Ampliar captura em tamanho real"));
    }
    if (lightboxZoomToggle) lightboxZoomToggle.setAttribute("aria-pressed", lightboxZoomed ? "true" : "false");
    if (lightboxZoomLabel) lightboxZoomLabel.textContent = lightboxZoomed ? pick("gallery", "reduceLabel", "Reduzir") : pick("gallery", "zoomLabel", "Ampliar");
    if (lightboxStage) {
      lightboxStage.scrollLeft = 0;
      lightboxStage.scrollTop = 0;
    }
  }

  /* Só oferece "Ampliar" quando a captura está sendo exibida menor que o tamanho real
     (telas estreitas ou baixas). Em telas grandes ela já aparece em 1180 px e o botão some. */
  function updateZoomAvailability() {
    if (!lightbox || lightbox.hidden || !lightboxStage || !lightboxImg || !lightboxZoom) return;
    if (!lightboxImg.naturalWidth || !lightboxStage.clientWidth) return;
    var canZoom = lightboxStage.clientWidth < lightboxImg.naturalWidth || lightboxStage.clientHeight < lightboxImg.naturalHeight;
    if (!canZoom && lightboxZoomed) setLightboxZoom(false);
    lightbox.classList.toggle("can-zoom", canZoom);
    if (lightboxZoomToggle) lightboxZoomToggle.hidden = !canZoom;
    lightboxZoom.disabled = !canZoom;
    lightboxZoom.tabIndex = canZoom ? 0 : -1;
  }

  function updateLightbox() {
    var slide = slides[currentSlide];
    lightboxImg.src = slide.src;
    lightboxImg.alt = slide.alt;
    lightboxCaption.textContent = slide.title + pick("gallery", "captionSuffix", " · captura real do BRStrap 3.0");
    if (lightboxCount) lightboxCount.textContent = (currentSlide + 1) + " / " + slides.length;
    setLightboxZoom(false);
    if (lightboxImg.complete) window.requestAnimationFrame(updateZoomAvailability);
  }

  function selectSlide(index, options) {
    options = options || {};
    var count = slides.length;
    index = ((index % count) + count) % count;
    currentSlide = index;
    var slide = slides[index];

    tabs.forEach(function (tab, i) {
      var active = i === index;
      tab.classList.toggle("is-active", active);
      tab.setAttribute("aria-selected", active ? "true" : "false");
      tab.setAttribute("tabindex", active ? "0" : "-1");
      if (active && galleryPanel) galleryPanel.setAttribute("aria-labelledby", tab.id);
    });

    if (galleryTitle) galleryTitle.textContent = slide.title;
    if (galleryDesc) galleryDesc.textContent = slide.desc;
    if (galleryCount) galleryCount.textContent = index + 1 + " / " + count;
    if (galleryImg) setImage(slide, !!options.immediate);
    if (lightbox && !lightbox.hidden) updateLightbox();
  }

  if (tabs.length && galleryImg) {
    tabs.forEach(function (tab, index) {
      tab.addEventListener("click", function () {
        selectSlide(index);
      });
      tab.addEventListener("keydown", function (e) {
        var next = null;
        if (e.key === "ArrowRight") next = (index + 1) % tabs.length;
        else if (e.key === "ArrowLeft") next = (index - 1 + tabs.length) % tabs.length;
        else if (e.key === "Home") next = 0;
        else if (e.key === "End") next = tabs.length - 1;
        if (next === null) return;
        e.preventDefault();
        tabs[next].focus();
        selectSlide(next);
      });
    });

    if (galleryPrev) galleryPrev.addEventListener("click", function () { selectSlide(currentSlide - 1); });
    if (galleryNext) galleryNext.addEventListener("click", function () { selectSlide(currentSlide + 1); });

    /* Deslizar com o dedo troca de captura na galeria e no lightbox (esquerda avança, direita volta).
       Com a captura ampliada, o gesto horizontal rola a imagem em vez de trocar de slide. */
    function addSwipe(el, ignoreWhen) {
      if (!el) return;
      var start = null;
      el.addEventListener("touchstart", function (e) {
        if ((ignoreWhen && ignoreWhen()) || e.touches.length !== 1) { start = null; return; }
        var t = e.touches[0];
        var ctrl = e.target && e.target.closest ? e.target.closest("button") : null;
        start = {
          x: t.clientX,
          y: t.clientY,
          at: Date.now(),
          onControl: !!(ctrl && !ctrl.classList.contains("gallery-stage") && !ctrl.classList.contains("lightbox-zoom"))
        };
      }, { passive: true });
      el.addEventListener("touchend", function (e) {
        if ((ignoreWhen && ignoreWhen()) || !start || !e.changedTouches || e.changedTouches.length !== 1) { start = null; return; }
        var t = e.changedTouches[0];
        var dx = t.clientX - start.x;
        var dy = t.clientY - start.y;
        var dt = Date.now() - start.at;
        var onControl = start.onControl;
        start = null;
        if (onControl || dt > 700 || Math.abs(dx) < 44 || Math.abs(dx) < Math.abs(dy) * 1.4) return;
        selectSlide(currentSlide + (dx < 0 ? 1 : -1));
      }, { passive: true });
      el.addEventListener("touchcancel", function () { start = null; }, { passive: true });
    }
    addSwipe(galleryPanel);
    addSwipe(lightbox, function () { return lightboxZoomed; });

    /* Carrega as outras capturas em segundo plano só quando a galeria se aproxima da tela.
       Assim o primeiro acesso não baixa ~520 KB de imagens que talvez nem sejam vistas. */
    var galleryPreloaded = false;
    function preloadGallery() {
      if (galleryPreloaded) return;
      var conn = navigator.connection || navigator.mozConnection || navigator.webkitConnection;
      if (conn && (conn.saveData || /(^|-)2g$/.test(conn.effectiveType || ""))) return;
      galleryPreloaded = true;
      var queue = slides.filter(function (slide) { return slide.src !== slides[0].src; });
      var schedule = window.requestIdleCallback
        ? function (fn) { window.requestIdleCallback(fn, { timeout: 1200 }); }
        : function (fn) { window.setTimeout(fn, 200); };
      function next() {
        var slide = queue.shift();
        if (!slide) return;
        var img = new Image();
        img.onload = next;
        img.onerror = next;
        img.src = slide.src;
      }
      schedule(next);
    }
    var gallerySection = $("#telas");
    if (gallerySection && "IntersectionObserver" in window) {
      var galleryObserver = new IntersectionObserver(
        function (entries, observer) {
          for (var i = 0; i < entries.length; i++) {
            if (!entries[i].isIntersecting) continue;
            observer.disconnect();
            preloadGallery();
            break;
          }
        },
        { rootMargin: "600px 0px" }
      );
      galleryObserver.observe(gallerySection);
    } else {
      window.addEventListener("load", preloadGallery);
    }

    /* ---------- Lightbox ---------- */
    var lightboxCloseTimer = 0;
    function openLightbox() {
      if (!lightbox) return;
      window.clearTimeout(lightboxCloseTimer);
      lightboxReturnFocus = galleryZoom || document.activeElement;
      updateLightbox();
      lightbox.hidden = false;
      document.body.classList.add("no-scroll");
      /* Força o navegador a registrar o estado inicial (opacidade 0) antes de abrir.
         Assim a transição roda na hora, sem depender do próximo frame em aparelhos lentos. */
      void lightbox.offsetWidth;
      lightbox.classList.add("is-open");
      if (lightboxClose) lightboxClose.focus();
    }
    function closeLightbox() {
      if (!lightbox || lightbox.hidden) return;
      window.clearTimeout(lightboxCloseTimer);
      lightbox.classList.remove("is-open");
      setLightboxZoom(false);
      document.body.classList.remove("no-scroll");
      var finish = function () {
        lightbox.hidden = true;
        if (lightboxReturnFocus && typeof lightboxReturnFocus.focus === "function") {
          lightboxReturnFocus.focus();
        }
      };
      if (reduceMotion) finish();
      else lightboxCloseTimer = window.setTimeout(finish, 200);
    }

    if (galleryZoom) galleryZoom.addEventListener("click", openLightbox);
    if (lightboxClose) lightboxClose.addEventListener("click", closeLightbox);
    if (lightboxPrev) {
      lightboxPrev.addEventListener("click", function () {
        selectSlide(currentSlide - 1);
      });
    }
    if (lightboxNext) {
      lightboxNext.addEventListener("click", function () {
        selectSlide(currentSlide + 1);
      });
    }
    if (lightboxZoom) {
      lightboxZoom.addEventListener("click", function () {
        /* Um arrasto com o mouse termina em clique; esse clique não deve reduzir a captura. */
        if (Date.now() < suppressZoomClick) return;
        setLightboxZoom(!lightboxZoomed);
      });
      lightboxZoom.addEventListener("dragstart", function (e) { e.preventDefault(); });
    }
    if (lightboxZoomToggle) {
      lightboxZoomToggle.addEventListener("click", function () {
        setLightboxZoom(!lightboxZoomed);
      });
    }
    if (lightboxStage) {
      /* Com o mouse, arrastar move a captura ampliada. No toque, a rolagem nativa do quadro cuida disso. */
      lightboxStage.addEventListener("pointerdown", function (e) {
        if (!lightboxZoomed || e.pointerType === "touch" || e.button !== 0) return;
        panState = {
          id: e.pointerId,
          x: e.clientX,
          y: e.clientY,
          left: lightboxStage.scrollLeft,
          top: lightboxStage.scrollTop,
          moved: false
        };
        lightbox.classList.add("is-panning");
        try { lightboxStage.setPointerCapture(e.pointerId); } catch (err) {}
      });
      lightboxStage.addEventListener("pointermove", function (e) {
        if (!panState || e.pointerId !== panState.id) return;
        var dx = e.clientX - panState.x;
        var dy = e.clientY - panState.y;
        if (Math.abs(dx) > 4 || Math.abs(dy) > 4) panState.moved = true;
        if (!panState.moved) return;
        lightboxStage.scrollLeft = panState.left - dx;
        lightboxStage.scrollTop = panState.top - dy;
      });
      var endPan = function (e) {
        if (!panState || (e && e.pointerId !== panState.id)) return;
        if (panState.moved) suppressZoomClick = Date.now() + 350;
        try { lightboxStage.releasePointerCapture(panState.id); } catch (err) {}
        panState = null;
        lightbox.classList.remove("is-panning");
      };
      lightboxStage.addEventListener("pointerup", endPan);
      lightboxStage.addEventListener("pointercancel", endPan);
      lightboxStage.addEventListener("lostpointercapture", endPan);
    }
    if (lightboxImg) {
      lightboxImg.addEventListener("load", function () {
        if (lightbox && !lightbox.hidden) window.requestAnimationFrame(updateZoomAvailability);
      });
    }
    window.addEventListener("resize", function () {
      if (lightbox && !lightbox.hidden) updateZoomAvailability();
    });
    if (lightbox) {
      lightbox.addEventListener("click", function (e) {
        if (e.target === lightbox) closeLightbox();
      });
    }
    document.addEventListener("keydown", function (e) {
      if (!lightbox || lightbox.hidden) return;
      if (e.key === "Escape") {
        e.preventDefault();
        closeLightbox();
      } else if (e.key === "+" || e.key === "=" || e.key === "-") {
        if (lightbox.classList.contains("can-zoom")) {
          e.preventDefault();
          setLightboxZoom(!lightboxZoomed);
        }
      } else if (e.key === "ArrowRight" || e.key === "ArrowLeft" || e.key === "ArrowUp" || e.key === "ArrowDown") {
        e.preventDefault();
        if (lightboxZoomed && lightboxStage) {
          /* Ampliada: as setas percorrem a captura em vez de trocar de slide. */
          var step = 84;
          if (e.key === "ArrowRight") lightboxStage.scrollLeft += step;
          else if (e.key === "ArrowLeft") lightboxStage.scrollLeft -= step;
          else if (e.key === "ArrowDown") lightboxStage.scrollTop += step;
          else lightboxStage.scrollTop -= step;
        } else if (e.key === "ArrowRight") {
          selectSlide(currentSlide + 1);
        } else if (e.key === "ArrowLeft") {
          selectSlide(currentSlide - 1);
        }
      } else if (e.key === "Tab") {
        /* Mantém o foco entre fechar, anterior, ampliar/reduzir e próxima, na ordem visual. */
        var focusables = [lightboxClose, lightboxPrev, lightboxZoom, lightboxZoomToggle, lightboxNext].filter(function (el) {
          return el && !el.disabled && el.offsetWidth > 0;
        });
        if (!focusables.length) return;
        e.preventDefault();
        var at = focusables.indexOf(document.activeElement);
        var shift = e.shiftKey ? -1 : 1;
        var nextFocus = at === -1 ? (e.shiftKey ? focusables.length - 1 : 0) : (at + shift + focusables.length) % focusables.length;
        focusables[nextFocus].focus();
      }
    });

    selectSlide(0, { immediate: true });
  }

  /* ---------- Opções por tela ---------- */
  var optSection = $("#opcoes");
  if (optSection) {
    var optTabs = $$(".opt-tab", optSection);
    var optPanels = $$(".opt-panel", optSection);
    function selectOption(index, focus) {
      if (!optTabs.length) return;
      index = ((index % optTabs.length) + optTabs.length) % optTabs.length;
      optTabs.forEach(function (tab, i) {
        var active = i === index;
        tab.classList.toggle("is-active", active);
        tab.setAttribute("aria-selected", active ? "true" : "false");
        tab.setAttribute("tabindex", active ? "0" : "-1");
        if (focus && active) tab.focus();
      });
      optPanels.forEach(function (panel) {
        var active = panel.getAttribute("data-opt-panel") === optTabs[index].getAttribute("data-opt");
        panel.hidden = !active;
      });
    }
    optTabs.forEach(function (tab, index) {
      tab.addEventListener("click", function () {
        selectOption(index, false);
      });
      tab.addEventListener("keydown", function (e) {
        var next = null;
        if (e.key === "ArrowRight") next = (index + 1) % optTabs.length;
        else if (e.key === "ArrowLeft") next = (index - 1 + optTabs.length) % optTabs.length;
        else if (e.key === "Home") next = 0;
        else if (e.key === "End") next = optTabs.length - 1;
        if (next === null) return;
        e.preventDefault();
        selectOption(next, true);
      });
    });
    selectOption(0, false);
  }

  /* ---------- FAQ accordion ---------- */
  var faqItems = $$(".faq-item");
  faqItems.forEach(function (item) {
    var button = $(".faq-q", item);
    if (!button) return;
    item.classList.toggle("is-open", button.getAttribute("aria-expanded") === "true");

    button.addEventListener("click", function () {
      var isOpen = item.classList.contains("is-open");
      faqItems.forEach(function (other) {
        var otherButton = $(".faq-q", other);
        other.classList.remove("is-open");
        if (otherButton) otherButton.setAttribute("aria-expanded", "false");
      });
      if (!isOpen) {
        item.classList.add("is-open");
        button.setAttribute("aria-expanded", "true");
      }
    });
  });

  /* ---------- Copy to clipboard ---------- */
  function legacyCopy(text) {
    var area = null;
    try {
      area = document.createElement("textarea");
      area.value = text;
      area.setAttribute("readonly", "");
      area.style.position = "fixed";
      area.style.top = "0";
      area.style.left = "-9999px";
      area.style.opacity = "0";
      document.body.appendChild(area);
      area.focus();
      area.select();
      area.setSelectionRange(0, text.length);
      return document.execCommand("copy");
    } catch (err) {
      return false;
    } finally {
      if (area && area.parentNode) area.parentNode.removeChild(area);
    }
  }

  function copyText(text) {
    if (navigator.clipboard && window.isSecureContext) {
      return navigator.clipboard.writeText(text).then(
        function () { return true; },
        function () { return legacyCopy(text); }
      );
    }
    return Promise.resolve(legacyCopy(text));
  }

  $$("[data-copy]").forEach(function (button) {
    var label = $("span", button);
    var original = label ? label.textContent : "";
    var resetTimer = null;

    button.addEventListener("click", function () {
      var text = button.getAttribute("data-copy") || "";
      copyText(text).then(function (ok) {
        if (ok) {
          button.classList.add("is-copied");
          if (label) label.textContent = pick("copy", "copied", "Copiado!");
          window.clearTimeout(resetTimer);
          resetTimer = window.setTimeout(function () {
            button.classList.remove("is-copied");
            if (label) label.textContent = original;
          }, 1800);
          showToast(pick("copy", "ok", "Copiado para a área de transferência"));
        } else {
          showToast(pick("copy", "fail", "Não foi possível copiar. Selecione o texto manualmente."));
        }
      });
    });
  });

  /* ---------- Personalize (prévia do tema) ---------- */
  var customSection = $("#personalize");
  if (customSection) {
    var swatches = $$(".swatch", customSection);
    var nameOut = $("#swatch-name");
    var mock = $("#app-mock");
    var glassSwitch = $('[data-toggle="glass"]', customSection);
    var layoutBtns = $$("[data-layout]", customSection).filter(function (el) { return el.classList.contains("seg-btn"); });
    var COLOR_NAMES = (STR && STR.colors) || {};
    var PT_COLOR_NAMES = (I18N.pt && I18N.pt.colors) || {};
    function colorName(hex) {
      var key = String(hex || "").toLowerCase();
      return COLOR_NAMES[key] || PT_COLOR_NAMES[key] || "";
    }
    var defaultAccent = "#2f72e8";
    var preview = { accent: defaultAccent, name: colorName(defaultAccent) || "Azul (padrão do app)", glass: false, layout: "horizontal" };

    try {
      var saved = JSON.parse(window.localStorage.getItem("brstrap-preview") || "null");
      if (saved && typeof saved.accent === "string" && /^#[0-9a-fA-F]{6}$/.test(saved.accent)) {
        preview = {
          accent: saved.accent.toLowerCase(),
          name: colorName(saved.accent) || (typeof saved.name === "string" ? saved.name : preview.name),
          glass: !!saved.glass,
          layout: saved.layout === "vertical" ? "vertical" : "horizontal"
        };
      }
    } catch (err) {}

    function savePreview() {
      try { window.localStorage.setItem("brstrap-preview", JSON.stringify(preview)); } catch (err) {}
    }
    function renderPreview() {
      customSection.style.setProperty("--preview-accent", preview.accent);
      if (nameOut) nameOut.textContent = preview.name;
      if (mock) {
        mock.classList.toggle("is-glass", preview.glass);
        mock.setAttribute("data-layout", preview.layout);
      }
      if (glassSwitch) glassSwitch.setAttribute("aria-checked", preview.glass ? "true" : "false");
      swatches.forEach(function (sw) {
        var on = (sw.getAttribute("data-accent") || "").toLowerCase() === preview.accent.toLowerCase();
        sw.setAttribute("aria-checked", on ? "true" : "false");
        sw.setAttribute("tabindex", on ? "0" : "-1");
      });
      layoutBtns.forEach(function (btn) {
        var on = btn.getAttribute("data-layout") === preview.layout;
        btn.classList.toggle("is-active", on);
        btn.setAttribute("aria-pressed", on ? "true" : "false");
      });
    }

    swatches.forEach(function (sw, index) {
      sw.addEventListener("click", function () {
        preview.accent = (sw.getAttribute("data-accent") || defaultAccent).toLowerCase();
        preview.name = colorName(preview.accent) || sw.getAttribute("data-name") || preview.name;
        renderPreview();
        savePreview();
      });
      sw.addEventListener("keydown", function (e) {
        var step = e.key === "ArrowRight" || e.key === "ArrowDown" ? 1 : e.key === "ArrowLeft" || e.key === "ArrowUp" ? -1 : 0;
        if (!step) return;
        e.preventDefault();
        var next = swatches[(index + step + swatches.length) % swatches.length];
        next.focus();
        next.click();
      });
    });
    if (glassSwitch) {
      glassSwitch.addEventListener("click", function () {
        preview.glass = !preview.glass;
        renderPreview();
        savePreview();
      });
    }
    layoutBtns.forEach(function (btn) {
      btn.addEventListener("click", function () {
        preview.layout = btn.getAttribute("data-layout");
        renderPreview();
        savePreview();
      });
    });
    renderPreview();
  }

  /* ---------- Voltar ao topo ---------- */
  var toTop = $("#to-top");
  if (toTop) {
    window.addEventListener("scroll", function () {
      toTop.classList.toggle("is-visible", (window.pageYOffset || 0) > 700);
    }, { passive: true });
    toTop.classList.toggle("is-visible", (window.pageYOffset || 0) > 700);
    toTop.addEventListener("click", function () {
      window.scrollTo({ top: 0, behavior: reduceMotion ? "auto" : "smooth" });
      var brand = $(".brand");
      if (brand && reduceMotion) brand.focus({ preventScroll: true });
    });
  }

  /* ---------- Downloads no GitHub (contagem real das releases) ---------- */
  (function () {
    var box = $("[data-downloads]");
    if (!box || typeof window.fetch !== "function") return;

    /* O numero vem da API publica do GitHub. Se falhar (limite de requisicoes,
       sem rede ou bloqueio), o bloco continua oculto. */
    var API = "https://api.github.com/repos/S7hu/BRstrap/releases?per_page=100";
    var CACHE_KEY = "brstrap-downloads-v1";
    var CACHE_TTL = 10 * 60 * 1000;
    var installer = 0;
    var portable = 0;
    var total = 0;

    function applyCounts(data) {
      if (!data || typeof data.installer !== "number" || typeof data.portable !== "number") return;
      installer = data.installer;
      portable = data.portable;
      total = installer + portable;
    }

    function readCache() {
      try {
        var raw = window.localStorage.getItem(CACHE_KEY);
        if (!raw) return null;
        var data = JSON.parse(raw);
        if (!data || !data.savedAt || Date.now() - data.savedAt > CACHE_TTL) return null;
        return data;
      } catch (err) {
        return null;
      }
    }

    function writeCache(data) {
      try {
        window.localStorage.setItem(CACHE_KEY, JSON.stringify(data));
      } catch (err) {}
    }

    function render() {
      var labels = STR.downloads;
      if (!labels) return;
      var locale = (I18N[LANG.indexOf("en") === 0 ? "en" : LANG.indexOf("es") === 0 ? "es" : "pt"] || {}).numberLocale || "pt-BR";
      var fmt = function (n) {
        try { return new Intl.NumberFormat(locale).format(n); } catch (err) { return String(n); }
      };
      var numberEl = $("[data-downloads-total]", box);
      var labelEl = $("[data-downloads-label]", box);
      var splitEl = $("[data-downloads-split]", box);
      if (!numberEl || !labelEl || !splitEl) return;
      numberEl.textContent = fmt(total);
      labelEl.textContent = total === 1 ? labels.one : labels.many;
      splitEl.textContent = labels.installer + ": " + fmt(installer) + " · " + labels.portable + ": " + fmt(portable);
      box.hidden = false;
    }

    var cached = readCache();
    if (cached) {
      applyCounts(cached);
      render();
      return;
    }

    function load(attempt) {
      window.fetch(API, { headers: { Accept: "application/vnd.github+json" }, cache: "no-store" })
        .then(function (response) {
          if (!response.ok) throw new Error("HTTP " + response.status);
          return response.json();
        })
        .then(function (releases) {
          if (!Array.isArray(releases)) throw new Error("resposta inesperada");
          var nextInstaller = 0;
          var nextPortable = 0;
          releases.forEach(function (rel) {
            if (!rel || !Array.isArray(rel.assets)) return;
            rel.assets.forEach(function (asset) {
              if (!asset || typeof asset.download_count !== "number" || !asset.name) return;
              if (/^BRstrap-Setup-.*\.exe$/i.test(asset.name)) nextInstaller += asset.download_count;
              else if (/^BRStrap\.exe$/i.test(asset.name)) nextPortable += asset.download_count;
            });
          });
          var data = { installer: nextInstaller, portable: nextPortable, savedAt: Date.now() };
          applyCounts(data);
          writeCache(data);
          render();
        })
        .catch(function () {
          /* Uma nova tentativa em caso de falha passageira de rede; se falhar
             de novo (limite da API ou bloqueio), o bloco fica oculto. */
          if (attempt < 1) window.setTimeout(function () { load(attempt + 1); }, 1500);
        });
    }

    load(0);
  })();
})();
