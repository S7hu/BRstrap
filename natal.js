/* ==========================================================================
   BRStrap 3.0 - tema de Natal (temporário)
   - Botão no header alterna entre o tema de Natal e o normal (Blueprint).
   - Neve em canvas, leve, pausa em aba oculta e some com prefers-reduced-motion.
   - A escolha do visitante fica salva em localStorage ("brstrap-natal-ativo").
   ========================================================================== */
(function () {
  "use strict";

  var root = document.documentElement;
  var toggle = document.getElementById("tema-toggle");
  var themeMeta = document.querySelector('meta[name="theme-color"]');
  var canvas = document.getElementById("natal-snow");
  var STORAGE_KEY = "brstrap-natal-ativo";

  var motionQuery = window.matchMedia
    ? window.matchMedia("(prefers-reduced-motion: reduce)")
    : { matches: false, addEventListener: null, addListener: null };

  var isNatal = root.getAttribute("data-tema") !== "normal";

  /* ---------- Neve ---------- */
  var ctx = canvas && canvas.getContext ? canvas.getContext("2d") : null;
  var flakes = [];
  var width = 0;
  var height = 0;
  var rafId = 0;
  var lastFrame = 0;

  function rand(min, max) {
    return min + Math.random() * (max - min);
  }

  function makeFlake(initial) {
    var radius = Math.random() < 0.08 ? rand(2.4, 3.2) : rand(0.7, 2.2);
    return {
      x: rand(0, width || window.innerWidth),
      y: initial ? rand(-20, height || window.innerHeight) : rand(-36, -8),
      r: radius,
      vy: rand(0.32, 0.72) + radius * 0.12,
      vx: rand(-0.16, 0.2),
      amp: rand(0.25, 0.9),
      speed: rand(0.0006, 0.0016),
      phase: rand(0, Math.PI * 2),
      alpha: rand(0.26, 0.72),
      gold: Math.random() < 0.12
    };
  }

  function resizeSnow() {
    if (!ctx) return;
    width = window.innerWidth;
    height = window.innerHeight;
    var dpr = Math.min(window.devicePixelRatio || 1, 2);
    canvas.width = Math.max(1, Math.round(width * dpr));
    canvas.height = Math.max(1, Math.round(height * dpr));
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);

    var target = Math.round(Math.min(100, Math.max(34, width / 14)));
    if (flakes.length > target) flakes.length = target;
    while (flakes.length < target) flakes.push(makeFlake(true));

    for (var i = 0; i < flakes.length; i++) {
      var f = flakes[i];
      if (f.x > width + 24) f.x = rand(0, width);
      if (f.y > height + 24) f.y = rand(-height, -8);
    }
  }

  function drawSnow(time) {
    if (!ctx) return;
    ctx.clearRect(0, 0, width, height);

    for (var i = 0; i < flakes.length; i++) {
      var f = flakes[i];
      var x = f.x + Math.sin(time * f.speed + f.phase) * f.amp * 18;
      var y = f.y;

      ctx.beginPath();
      ctx.arc(x, y, f.r, 0, Math.PI * 2);
      ctx.fillStyle = f.gold
        ? "rgba(246, 215, 143, " + f.alpha + ")"
        : "rgba(255, 255, 255, " + f.alpha + ")";
      ctx.fill();
    }
  }

  function step(now) {
    rafId = 0;
    if (!isNatal || motionQuery.matches || document.hidden) return;

    if (!lastFrame) lastFrame = now;
    var dt = Math.min(48, now - lastFrame) / 16.6667;
    lastFrame = now;

    for (var i = 0; i < flakes.length; i++) {
      var f = flakes[i];
      f.x += f.vx * dt;
      f.y += f.vy * dt;

      if (f.y - f.r > height + 6) {
        f.y = -f.r - rand(0, 28);
        f.x = rand(0, width);
      }
      if (f.x < -10) f.x = width + 8;
      else if (f.x > width + 10) f.x = -8;
    }

    drawSnow(now);
    rafId = window.requestAnimationFrame(step);
  }

  function startSnow() {
    if (!ctx) return;
    resizeSnow();
    drawSnow(0);

    if (motionQuery.matches || document.hidden) return;
    if (!rafId) {
      lastFrame = 0;
      rafId = window.requestAnimationFrame(step);
    }
  }

  function stopSnow() {
    if (rafId) {
      window.cancelAnimationFrame(rafId);
      rafId = 0;
    }
    lastFrame = 0;
    if (ctx && width && height) ctx.clearRect(0, 0, width, height);
  }

  if (ctx) {
    window.addEventListener("resize", function () {
      if (!isNatal) return;
      resizeSnow();
      if (motionQuery.matches || !rafId) drawSnow(0);
    }, { passive: true });

    document.addEventListener("visibilitychange", function () {
      if (!isNatal) return;
      if (document.hidden) {
        if (rafId) {
          window.cancelAnimationFrame(rafId);
          rafId = 0;
        }
      } else if (!motionQuery.matches && !rafId) {
        lastFrame = 0;
        rafId = window.requestAnimationFrame(step);
      }
    });

    var onMotionChange = function () {
      if (!isNatal) return;
      if (motionQuery.matches) {
        if (rafId) {
          window.cancelAnimationFrame(rafId);
          rafId = 0;
        }
        resizeSnow();
        drawSnow(0);
      } else if (!rafId && !document.hidden) {
        lastFrame = 0;
        rafId = window.requestAnimationFrame(step);
      }
    };
    if (motionQuery.addEventListener) motionQuery.addEventListener("change", onMotionChange);
    else if (motionQuery.addListener) motionQuery.addListener(onMotionChange);
  }

  /* ---------- Alternar tema ---------- */
  function syncThemeUi() {
    if (themeMeta) themeMeta.setAttribute("content", isNatal ? "#07130f" : "#0a0c10");
    if (!toggle) return;

    var label = isNatal ? "Voltar ao tema normal" : "Ativar tema de Natal";
    toggle.setAttribute("aria-pressed", isNatal ? "true" : "false");
    toggle.setAttribute("aria-label", label);
    toggle.setAttribute("title", label);
  }

  function applyTheme(nextNatal, persist) {
    isNatal = nextNatal;
    root.setAttribute("data-tema", isNatal ? "natal" : "normal");
    syncThemeUi();

    if (isNatal) startSnow();
    else stopSnow();

    if (persist) {
      try {
        window.localStorage.setItem(STORAGE_KEY, isNatal ? "1" : "0");
      } catch (e) {
        /* sem localStorage: o tema vale só para esta página */
      }
    }
  }

  if (toggle) {
    toggle.addEventListener("click", function () {
      applyTheme(!isNatal, true);
    });
  }

  syncThemeUi();
  if (isNatal) startSnow();
})();
