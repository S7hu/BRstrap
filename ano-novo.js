/* ==========================================================================
   BRStrap 3.0 - tema de Ano Novo (Réveillon)
   - Botão no header alterna entre o tema de Ano Novo e o normal (Blueprint).
   - Fogos de artifício em canvas no fundo do hero: foguetes com rastro sobem,
     explodem em buquês dourados, azuis e creme e caem devagar; pausa em aba
     oculta, quando o hero sai da tela ou com prefers-reduced-motion.
   - A escolha do visitante fica salva em localStorage ("brstrap-ano-novo-ativo").
   ========================================================================== */
(function () {
  "use strict";

  var root = document.documentElement;
  var toggle = document.getElementById("tema-toggle");
  var themeMeta = document.querySelector('meta[name="theme-color"]');
  var canvas = document.getElementById("ano-fireworks");
  var STORAGE_KEY = "brstrap-ano-novo-ativo";
  var THEME_COLORS = { ano: "#070b1a", normal: "#05070c" };
  var I18N = window.BRSTRAP_I18N || {};
  var LANG = (root.getAttribute("lang") || "pt-BR").toLowerCase();
  var THEME_STR = ((LANG.indexOf("en") === 0 ? I18N.en : LANG.indexOf("es") === 0 ? I18N.es : I18N.pt) || I18N.pt || {}).theme || {};

  var motionQuery = window.matchMedia
    ? window.matchMedia("(prefers-reduced-motion: reduce)")
    : { matches: false, addEventListener: null, addListener: null };

  var isAno = root.getAttribute("data-tema") !== "normal";

  /* ---------- Fogos de artifício ---------- */
  var ctx = canvas && canvas.getContext ? canvas.getContext("2d") : null;
  var width = 0;
  var height = 0;
  var dpr = 1;
  var rafId = 0;
  var lastFrame = 0;
  var elapsed = 0;
  var running = false;
  var inView = true;

  var rockets = [];
  var sparks = [];
  var nextLaunchIn = 320;
  var forcedLaunches = 0;

  /* Paleta do tema: dourado, champanhe, azul estrelado, creme e um toque de rosa. */
  var PALETTE = [
    [246, 200, 95],
    [255, 226, 161],
    [157, 182, 255],
    [255, 243, 220],
    [244, 168, 192],
    [123, 151, 244]
  ];

  function rand(min, max) {
    return min + Math.random() * (max - min);
  }

  function pick(list) {
    return list[Math.floor(Math.random() * list.length)];
  }

  function rgb(color, alpha) {
    return "rgba(" + color[0] + ", " + color[1] + ", " + color[2] + ", " + alpha + ")";
  }

  function resize() {
    if (!canvas || !ctx) return;
    var box = canvas.getBoundingClientRect();
    var w = Math.max(1, Math.round(box.width || canvas.clientWidth || 0));
    var h = Math.max(1, Math.round(box.height || canvas.clientHeight || 0));
    dpr = Math.min(2, window.devicePixelRatio || 1);
    if (w === width && h === height && canvas.width === Math.round(w * dpr)) return;
    width = w;
    height = h;
    canvas.width = Math.round(w * dpr);
    canvas.height = Math.round(h * dpr);
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
  }

  function launch(forced) {
    if (!width || !height) return;
    var scale = Math.min(1.25, Math.max(0.72, width / 1440));
    var targetX = rand(width * 0.08, width * 0.92);
    var targetY = rand(height * 0.1, height * 0.48);
    var startX = targetX + rand(-width * 0.06, width * 0.06);
    var climb = height - targetY;
    /* A velocidade inicial faz o foguete chegar perto de targetY já freando. */
    var vy = -Math.sqrt(2 * 0.055 * scale * climb) * rand(0.98, 1.04);
    var vx = (targetX - startX) / Math.max(24, Math.abs(vy) / (0.055 * scale));
    rockets.push({
      x: startX,
      y: height + rand(4, 22),
      vx: vx,
      vy: vy,
      gravity: 0.055 * scale,
      targetY: targetY,
      color: pick(PALETTE),
      hue: Math.random(),
      trail: 0,
      smoke: 0,
      forced: !!forced
    });
  }

  function spawnExplosion(rocket) {
    var scale = Math.min(1.25, Math.max(0.72, width / 1440));
    var mainColor = rocket.color;
    var second = pick(PALETTE);
    while (second === mainColor) second = pick(PALETTE);
    var kind = Math.random();
    var count = Math.round(rand(44, 68) * scale) + (kind > 0.86 ? 18 : 0);
    var baseSpeed = rand(2.4, 4.4) * scale;
    var ring = kind < 0.3;
    var willow = kind > 0.72;

    for (var i = 0; i < count; i++) {
      var angle = (i / count) * Math.PI * 2 + rand(-0.08, 0.08);
      var speed = ring ? baseSpeed * rand(0.9, 1.06) : baseSpeed * Math.sqrt(rand(0.08, 1));
      if (willow) speed *= rand(0.75, 1.05);
      var color = Math.random() < 0.22 ? second : mainColor;
      var life = rand(58, 104) + (willow ? 24 : 0);
      sparks.push({
        x: rocket.x,
        y: rocket.y,
        vx: Math.cos(angle) * speed,
        vy: Math.sin(angle) * speed,
        gravity: (willow ? 0.032 : 0.045) * scale,
        drag: willow ? 0.978 : ring ? 0.986 : 0.981,
        life: life,
        maxLife: life,
        r: rand(1.05, 2.25) * scale,
        color: color,
        twinkle: Math.random() < 0.34,
        phase: rand(0, Math.PI * 2),
        streak: willow || Math.random() < 0.28
      });
      if (sparks.length > 540) sparks.shift();
    }
    /* Clarão curto no centro da explosão. */
    for (var j = 0; j < 10; j++) {
      var a2 = rand(0, Math.PI * 2);
      var s2 = rand(0.2, 1) * scale;
      sparks.push({
        x: rocket.x,
        y: rocket.y,
        vx: Math.cos(a2) * s2,
        vy: Math.sin(a2) * s2,
        gravity: 0.01 * scale,
        drag: 0.93,
        life: rand(14, 26),
        maxLife: 26,
        r: rand(1.8, 3.1) * scale,
        color: [255, 243, 220],
        twinkle: false,
        phase: 0,
        streak: false
      });
    }
  }

  function step(now) {
    rafId = 0;
    if (!running || !isAno || motionQuery.matches || document.hidden || !inView) return;
    if (!lastFrame) lastFrame = now;
    var delta = Math.min(48, now - lastFrame);
    lastFrame = now;
    var dt = delta / 16.6667;
    elapsed += delta;

    /* Rastro: apaga aos poucos o quadro anterior, deixando um halo suave. */
    ctx.globalCompositeOperation = "destination-out";
    ctx.fillStyle = "rgba(0, 0, 0, 0.2)";
    ctx.fillRect(0, 0, width, height);
    ctx.globalCompositeOperation = "lighter";

    /* Lançamentos espontâneos + rajada inicial (e ao ativar o tema). */
    nextLaunchIn -= delta;
    if (forcedLaunches > 0 && rockets.length < 4 && nextLaunchIn < 240) {
      launch(true);
      forcedLaunches--;
      nextLaunchIn = rand(180, 340);
    } else if (nextLaunchIn <= 0 && rockets.length < 3) {
      launch(false);
      if (Math.random() < 0.24) nextLaunchIn = rand(240, 460);
      else nextLaunchIn = rand(900, 1900);
    }

    /* Foguetes: sobem, deixam rastro e explodem ao chegar no alto. */
    for (var i = rockets.length - 1; i >= 0; i--) {
      var r = rockets[i];
      r.vy += r.gravity * dt;
      r.x += r.vx * dt;
      r.y += r.vy * dt;
      /* Rastro em risco contínuo (cometa) + faíscas soltas caindo devagar. */
      var tailX = r.x - r.vx * 5.2;
      var tailY = r.y - r.vy * 5.2;
      var tail = ctx.createLinearGradient(r.x, r.y, tailX, tailY);
      tail.addColorStop(0, "rgba(255, 246, 220, 0.85)");
      tail.addColorStop(0.35, rgb(r.color, 0.42));
      tail.addColorStop(1, rgb(r.color, 0));
      ctx.strokeStyle = tail;
      ctx.lineWidth = 2.4;
      ctx.lineCap = "round";
      ctx.beginPath();
      ctx.moveTo(r.x, r.y);
      ctx.lineTo(tailX, tailY);
      ctx.stroke();

      r.smoke += dt;
      if (r.smoke >= 3.4) {
        r.smoke = 0;
        var tl = rand(12, 24);
        sparks.push({
          x: r.x + rand(-1.4, 1.4),
          y: r.y + rand(4, 14),
          vx: rand(-0.22, 0.22),
          vy: rand(0.45, 0.95),
          gravity: 0.012,
          drag: 0.97,
          life: tl,
          maxLife: tl,
          r: rand(0.7, 1.35),
          color: r.hue > 0.5 ? [255, 226, 161] : r.color,
          twinkle: false,
          phase: 0,
          streak: false
        });
      }

      ctx.fillStyle = rgb(r.color, 0.2);
      ctx.beginPath();
      ctx.arc(r.x, r.y, 7, 0, Math.PI * 2);
      ctx.fill();
      ctx.fillStyle = "rgba(255, 248, 232, 0.92)";
      ctx.beginPath();
      ctx.arc(r.x, r.y, 2.1, 0, Math.PI * 2);
      ctx.fill();

      if (r.vy >= -0.6 || r.y <= r.targetY) {
        spawnExplosion(r);
        rockets.splice(i, 1);
      } else if (r.y < -40 || r.x < -60 || r.x > width + 60) {
        rockets.splice(i, 1);
      }
    }

    /* Faíscas: desaceleram, caem de leve e cintilam antes de sumir. */
    for (var s = sparks.length - 1; s >= 0; s--) {
      var p = sparks[s];
      p.life -= dt;
      if (p.life <= 0) {
        sparks.splice(s, 1);
        continue;
      }
      p.vx *= Math.pow(p.drag, dt);
      p.vy = p.vy * Math.pow(p.drag, dt) + p.gravity * dt;
      p.x += p.vx * dt;
      p.y += p.vy * dt;

      var t = p.life / p.maxLife;
      var fade = t > 0.75 ? (1 - t) / 0.25 : t / 0.75;
      fade = Math.max(0, Math.min(1, fade));
      if (p.twinkle) fade *= 0.62 + 0.38 * (0.5 + 0.5 * Math.sin(elapsed * 0.026 + p.phase));
      if (fade <= 0.02) continue;

      if (p.streak) {
        ctx.strokeStyle = rgb(p.color, fade * 0.55);
        ctx.lineWidth = p.r * 0.8;
        ctx.lineCap = "round";
        ctx.beginPath();
        ctx.moveTo(p.x, p.y);
        ctx.lineTo(p.x - p.vx * 1.6, p.y - p.vy * 1.6);
        ctx.stroke();
      }
      /* Halo em duas camadas + núcleo: com "lighter" as faíscas se somam e brilham sem gradiente por partícula. */
      ctx.fillStyle = rgb(p.color, fade * 0.14);
      ctx.beginPath();
      ctx.arc(p.x, p.y, p.r * 3.6, 0, Math.PI * 2);
      ctx.fill();
      ctx.fillStyle = rgb(p.color, fade * 0.36);
      ctx.beginPath();
      ctx.arc(p.x, p.y, p.r * 1.9, 0, Math.PI * 2);
      ctx.fill();
      ctx.fillStyle = rgb(p.color, Math.min(1, fade * 1.1));
      ctx.beginPath();
      ctx.arc(p.x, p.y, p.r, 0, Math.PI * 2);
      ctx.fill();
    }

    rafId = window.requestAnimationFrame(step);
  }

  function canRun() {
    return !!(ctx && isAno && !motionQuery.matches && !document.hidden && inView);
  }

  function startFireworks() {
    if (!ctx || running) return;
    resize();
    running = true;
    lastFrame = 0;
    /* Ao voltar de uma pausa (rolagem, aba oculta), não espera o próximo horário sorteado. */
    if (!rockets.length && !sparks.length) nextLaunchIn = Math.min(nextLaunchIn, 180);
    if (!rafId && canRun()) rafId = window.requestAnimationFrame(step);
  }

  function stopFireworks() {
    running = false;
    if (rafId) {
      window.cancelAnimationFrame(rafId);
      rafId = 0;
    }
    rockets.length = 0;
    sparks.length = 0;
    if (ctx) {
      ctx.setTransform(1, 0, 0, 1, 0, 0);
      ctx.clearRect(0, 0, canvas.width, canvas.height);
      ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    }
  }

  function syncRunState() {
    if (canRun()) {
      if (!running) startFireworks();
      else if (!rafId) {
        lastFrame = 0;
        rafId = window.requestAnimationFrame(step);
      }
    } else if (running) {
      stopFireworks();
    }
  }

  function burst() {
    if (!ctx || motionQuery.matches) return;
    forcedLaunches = Math.max(forcedLaunches, 3);
    nextLaunchIn = Math.min(nextLaunchIn, 120);
    syncRunState();
  }

  /* ---------- Tema ---------- */
  function syncThemeUi() {
    if (toggle) {
      toggle.setAttribute("aria-pressed", isAno ? "true" : "false");
      var label = isAno ? (THEME_STR.toNormal || "Voltar ao tema normal") : (THEME_STR.toAnoNovo || "Ativar tema de Ano Novo");
      toggle.setAttribute("aria-label", label);
      toggle.setAttribute("title", label);
    }
    if (themeMeta) {
      themeMeta.setAttribute("content", isAno ? THEME_COLORS.ano : THEME_COLORS.normal);
    }
  }

  function applyTheme(nextAno, persist) {
    isAno = !!nextAno;
    root.setAttribute("data-tema", isAno ? "ano-novo" : "normal");
    syncThemeUi();
    if (isAno) {
      burst();
    } else {
      stopFireworks();
    }
    if (persist) {
      try {
        window.localStorage.setItem(STORAGE_KEY, isAno ? "1" : "0");
      } catch (e) {
        /* sem localStorage: o tema vale só para esta página */
      }
    }
  }

  if (toggle) {
    toggle.addEventListener("click", function () {
      applyTheme(!isAno, true);
    });
  }

  /* Pausa quando a aba fica oculta ou o hero sai da tela; volta ao reaparecer. */
  document.addEventListener("visibilitychange", syncRunState);

  if (ctx && "ResizeObserver" in window && canvas.parentElement) {
    try {
      var ro = new ResizeObserver(function () {
        if (!running) return;
        resize();
      });
      ro.observe(canvas.parentElement);
    } catch (e) {}
  } else {
    window.addEventListener("resize", function () {
      if (!running) return;
      resize();
    });
  }

  if (ctx && "IntersectionObserver" in window) {
    try {
      var io = new IntersectionObserver(function (entries) {
        for (var i = 0; i < entries.length; i++) {
          if (entries[i].target === canvas) inView = entries[i].isIntersecting;
        }
        syncRunState();
      }, { threshold: 0.01 });
      io.observe(canvas);
    } catch (e) {}
  }

  if (motionQuery.addEventListener) {
    motionQuery.addEventListener("change", syncRunState);
  } else if (motionQuery.addListener) {
    motionQuery.addListener(syncRunState);
  }

  syncThemeUi();
  if (isAno && canRun()) {
    startFireworks();
    burst();
  }
})();
