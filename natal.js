/* ==========================================================================
   BRStrap 3.0 - tema de Natal (temporário)
   - Botão no header alterna entre o tema de Natal e o normal (Blueprint).
   - Neve em canvas: flocos em camadas, cristais de seis pontas que giram,
     rajadas de vento suaves; pausa em aba oculta e some com prefers-reduced-motion.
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
  var elapsed = 0;

  /* Redemoinhos ocasionais e brisa que segue o ponteiro. */
  var gusts = [];
  var nextGustIn = 1800;
  var pointer = { x: -1, y: -1, active: false };

  function rand(min, max) {
    return min + Math.random() * (max - min);
  }

  function makeFlake(initial) {
    var crystal = Math.random() < 0.18;
    var depth = rand(0.55, 1.25);
    var radius = crystal
      ? rand(2.8, 4.6)
      : 0.8 + Math.pow(Math.random(), 1.7) * 2.1;
    return {
      x: rand(0, width || window.innerWidth),
      y: initial ? rand(-20, height || window.innerHeight) : rand(-36, -8),
      r: radius,
      depth: depth,
      crystal: crystal,
      rot: rand(0, Math.PI),
      spin: rand(-0.011, 0.011),
      vy: rand(0.34, 0.78) * (0.68 + depth * 0.38) + radius * 0.08,
      vx: rand(-0.08, 0.14),
      wind: rand(0.55, 1.15),
      swayAmp: rand(8, 26),
      swaySpeed: rand(0.0008, 0.0018),
      phase: rand(0, Math.PI * 2),
      twinkleSpeed: rand(0.001, 0.0024),
      twinkleAmp: rand(0.05, 0.2),
      alpha: Math.min(0.82, rand(0.34, 0.72) * (0.72 + depth * 0.32)),
      gold: Math.random() < 0.1
    };
  }

  /* Monta o caminho de um floco de seis pontas com raminhos. Quem chama define
     cor e espessura e dá o stroke (halo + traço, ou só o traço). */
  function crystalPath(x, y, r, rot) {
    ctx.beginPath();
    for (var a = 0; a < 6; a++) {
      var ang = rot + a * Math.PI / 3;
      var cx = Math.cos(ang);
      var cy = Math.sin(ang);
      ctx.moveTo(x, y);
      ctx.lineTo(x + cx * r, y + cy * r);
      var bx = x + cx * r * 0.58;
      var by = y + cy * r * 0.58;
      var twig = r * 0.38;
      ctx.moveTo(bx, by);
      ctx.lineTo(bx + Math.cos(ang + 0.62) * twig, by + Math.sin(ang + 0.62) * twig);
      ctx.moveTo(bx, by);
      ctx.lineTo(bx + Math.cos(ang - 0.62) * twig, by + Math.sin(ang - 0.62) * twig);
    }
  }

  function resizeSnow() {
    if (!ctx) return;
    width = window.innerWidth;
    height = window.innerHeight;
    var dpr = Math.min(window.devicePixelRatio || 1, 2);
    canvas.width = Math.max(1, Math.round(width * dpr));
    canvas.height = Math.max(1, Math.round(height * dpr));
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);

    var target = Math.min(150, Math.max(46, Math.round((width * height) / 10500)));
    if (flakes.length > target) flakes.length = target;
    while (flakes.length < target) flakes.push(makeFlake(true));

    for (var i = 0; i < flakes.length; i++) {
      var f = flakes[i];
      if (f.x > width + 70) f.x = rand(0, width);
      if (f.y > height + 24) f.y = rand(-height, -8);
    }
  }

  function drawSnow(time) {
    if (!ctx) return;
    ctx.clearRect(0, 0, width, height);
    ctx.lineCap = "round";

    for (var i = 0; i < flakes.length; i++) {
      var f = flakes[i];
      var sway = Math.sin(time * f.swaySpeed + f.phase) * f.swayAmp
        + Math.sin(time * f.swaySpeed * 2.3 + f.phase * 1.7) * f.swayAmp * 0.24;
      var x = f.x + sway;
      var y = f.y;
      if (x < -60 || x > width + 60) continue;

      var twinkle = 1 + f.twinkleAmp * Math.sin(time * f.twinkleSpeed + f.phase * 1.3);
      var alpha = Math.max(0.06, f.alpha * twinkle);
      var rgb = f.gold ? "246, 215, 143" : "244, 249, 255";

      if (f.crystal) {
        crystalPath(x, y, f.r, f.rot);
        ctx.strokeStyle = "rgba(" + rgb + ", " + (alpha * 0.16).toFixed(3) + ")";
        ctx.lineWidth = Math.max(2.2, f.r * 0.85);
        ctx.stroke();
        ctx.strokeStyle = "rgba(" + rgb + ", " + Math.min(0.92, alpha + 0.1).toFixed(3) + ")";
        ctx.lineWidth = Math.max(0.9, f.r * 0.27);
        ctx.stroke();
      } else {
        var a = Math.min(0.9, alpha);
        if (f.r > 1.45) {
          ctx.beginPath();
          ctx.arc(x, y, f.r * 1.9 + 1.4, 0, Math.PI * 2);
          ctx.fillStyle = "rgba(" + rgb + ", " + (a * 0.14).toFixed(3) + ")";
          ctx.fill();
        }
        ctx.beginPath();
        ctx.arc(x, y, f.r, 0, Math.PI * 2);
        ctx.fillStyle = "rgba(" + rgb + ", " + a.toFixed(3) + ")";
        ctx.fill();
      }
    }

    /* Pequenos redemoinhos: flocos que giram juntos, sobem e se abrem, como
       uma lufada de vento pegando a neve. */
    for (var g = 0; g < gusts.length; g++) {
      var gust = gusts[g];
      for (var k = 0; k < gust.flakes.length; k++) {
        var gf = gust.flakes[k];
        if (gf.progress <= 0 || gf.progress >= 1) continue;
        var p = gf.progress;
        var flare = Math.sin(Math.PI * p);
        var ease = 1 - Math.pow(1 - p, 2.2);
        var radius = gf.r0 + (gf.r1 - gf.r0) * ease;
        var angle = gf.angle + gust.dir * (0.6 + p * 4.8);
        var gx = gust.x + Math.cos(angle) * radius;
        var gy = gust.y + Math.sin(angle) * radius * 0.62 - gf.lift * p;
        if (gx < -12 || gx > width + 12 || gy < -12 || gy > height + 12) continue;
        ctx.beginPath();
        ctx.arc(gx, gy, gf.r * (0.75 + flare * 0.45), 0, Math.PI * 2);
        ctx.fillStyle = "rgba(" + gf.rgb + ", " + (gf.alpha * flare).toFixed(3) + ")";
        ctx.fill();
      }
    }
  }

  function spawnGust() {
    if (width < 320 || height < 320) return;
    var count = Math.round(rand(9, 15));
    var flakes = [];
    for (var i = 0; i < count; i++) {
      var r0 = rand(4, 64);
      var gold = Math.random() < 0.16;
      flakes.push({
        angle: rand(0, Math.PI * 2),
        r0: r0,
        r1: r0 + rand(50, 118),
        lift: rand(48, 150),
        speed: rand(0.00024, 0.00038),
        r: rand(1.05, 2.2),
        alpha: rand(0.5, 0.9),
        rgb: gold ? "246, 215, 143" : "244, 249, 255",
        progress: -rand(0, 0.24)
      });
    }
    gusts.push({
      x: rand(width * 0.14, width * 0.86),
      y: rand(height * 0.44, height * 0.84),
      dir: Math.random() < 0.5 ? -1 : 1,
      vx: rand(-0.3, 0.3),
      life: 0,
      maxLife: 6400,
      flakes: flakes
    });
  }

  function step(now) {
    rafId = 0;
    if (!isNatal || motionQuery.matches || document.hidden) return;

    if (!lastFrame) lastFrame = now;
    var delta = Math.min(48, now - lastFrame);
    lastFrame = now;
    var dt = delta / 16.6667;
    elapsed += delta;

    /* Rajadas lentas: o vento muda de direção e de força ao longo do tempo,
       e um redemoinho de vez em quando levanta os flocos mais próximos. */
    var wind = Math.sin(elapsed * 0.00021) * 0.34 + Math.sin(elapsed * 0.000067 + 1.3) * 0.18;
    var gust = 0.72 + 0.45 * (0.5 + 0.5 * Math.sin(elapsed * 0.000115 + 0.6));

    for (var i = 0; i < flakes.length; i++) {
      var f = flakes[i];
      f.x += (f.vx + wind * f.wind * gust) * dt;
      f.y += f.vy * dt * (0.9 + gust * 0.14);
      if (f.crystal) f.rot += f.spin * dt;

      /* Brisa perto do ponteiro: afasta de leve os flocos ao redor. */
      if (pointer.active) {
        var dx = f.x - pointer.x;
        var dy = f.y - pointer.y;
        if (dx > -170 && dx < 170 && dy > -130 && dy < 130) {
          var push = (1 - Math.abs(dx) / 170) * (1 - Math.abs(dy) / 130);
          f.x += (dx >= 0 ? 1 : -1) * push * 0.78 * f.depth * dt;
          f.y -= push * 0.18 * dt;
        }
      }

      if (f.y - f.r * 2 > height + 8) {
        f.y = -f.r * 2 - rand(4, 46);
        f.x = rand(-10, width + 10);
      }
      if (f.x < -70) f.x = width + 66;
      else if (f.x > width + 70) f.x = -66;
    }

    nextGustIn -= delta;
    if (nextGustIn <= 0 && gusts.length < 3) {
      spawnGust();
      nextGustIn = rand(6500, 12500);
    }
    for (var g = gusts.length - 1; g >= 0; g--) {
      var swirl = gusts[g];
      swirl.life += delta;
      swirl.x += (swirl.vx + wind * 0.34) * dt;
      var alive = swirl.life < swirl.maxLife;
      for (var k = 0; k < swirl.flakes.length; k++) {
        var gf = swirl.flakes[k];
        if (gf.progress < 1) {
          gf.progress += delta * gf.speed;
          if (gf.progress < 1) alive = true;
        }
      }
      if (!alive) gusts.splice(g, 1);
    }

    drawSnow(elapsed);
    rafId = window.requestAnimationFrame(step);
  }

  function startSnow() {
    if (!ctx) return;
    resizeSnow();
    drawSnow(0);

    if (motionQuery.matches || document.hidden) return;
    nextGustIn = Math.min(nextGustIn, 1600);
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
    gusts.length = 0;
    nextGustIn = 1800;
    pointer.active = false;
    if (ctx && width && height) ctx.clearRect(0, 0, width, height);
  }

  if (ctx) {
    window.addEventListener("pointermove", function (e) {
      if (!isNatal || motionQuery.matches || e.pointerType === "touch") return;
      pointer.x = e.clientX;
      pointer.y = e.clientY;
      pointer.active = true;
    }, { passive: true });
    window.addEventListener("blur", function () {
      pointer.active = false;
    });
    document.documentElement.addEventListener("pointerleave", function () {
      pointer.active = false;
    });

    window.addEventListener("resize", function () {
      if (!isNatal) return;
      resizeSnow();
      if (motionQuery.matches || !rafId) drawSnow(elapsed);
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
      pointer.active = false;
      if (motionQuery.matches) {
        if (rafId) {
          window.cancelAnimationFrame(rafId);
          rafId = 0;
        }
        gusts.length = 0;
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
