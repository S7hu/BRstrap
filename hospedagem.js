/* Página: escolher o HTTPS do site */
(function () {
  "use strict";
  var KEY = "brstrap-host";
  var opts = [
    { id: "github", name: "GitHub Pages", url: "https://s7hu.github.io/BRstrap/",
      desc: "Publica direto do seu repositório no GitHub, de graça, com HTTPS automático.",
      tags: ["Grátis", "HTTPS automático", "Sem domínio próprio"],
      steps: ["Crie um branch <code>gh-pages</code> no repositório <code>S7hu/BRstrap</code> com o conteúdo do site.",
              "Em <code>Settings → Pages</code>, escolha <code>Deploy from a branch</code> e aponte para <code>gh-pages</code> / <code>/ (root)</code>.",
              "Aguarde 1–2 minutos: o certificado HTTPS é emitido sozinho."],
      pros: ["Grátis em repositório público", "HTTPS automático", "Atualiza com git push"],
      cons: ["Endereço usa o seu usuário", "Domínio próprio pede arquivo CNAME", "Repositório público mostra o código"] },
    { id: "cloudflare", name: "Cloudflare Pages", url: "https://brstrap.pages.dev",
      desc: "Hospedagem gratuita e rápida da Cloudflare, com domínio próprio e CDN global.",
      tags: ["Grátis", "Domínio próprio", "CDN global"],
      steps: ["Crie uma conta grátis e abra <code>Workers &amp; Pages → Create → Pages</code>.",
              "Envie a pasta do site (Direct Upload) ou conecte o repositório do GitHub.",
              "Deixe o build vazio e a pasta de saída como <code>/</code>; o site sai em <code>https://brstrap.pages.dev</code>."],
      pros: ["Grátis com banda generosa", "Domínio próprio sem custo extra", "HTTPS e CDN automáticos"],
      cons: ["Precisa criar conta na Cloudflare", "Visualização prévia por deploy"],
      consNote: "" }
    ,
    { id: "netlify", name: "Netlify Drop", url: "https://brstrap.netlify.app",
      desc: "Arraste a pasta do site no navegador e publique em segundos, sem linha de comando.",
      tags: ["Grátis", "Arrastar e soltar", "HTTPS imediato"],
      steps: ["Acesse <code>app.netlify.com/drop</code> (conta grátis).",
              "Arraste a pasta do site (sem a pasta <code>downloads</code> se quiser, mas ela pode ir junto).",
              "Em <code>Site configuration → Change site name</code>, escolha o subdomínio: <code>https://SEUNOME.netlify.app</code>."],
      pros: ["Publica em segundos", "Deploy por arrastar e soltar", "Domínio próprio grátis com HTTPS"],
      cons: ["Precisa de conta Netlify", "Funções pagas não são necessárias aqui"] },
    { id: "dominio", name: "Domínio próprio", url: "https://brstrap.seudominio.com",
      desc: "Use o domínio que você já tem ou compre um. O HTTPS é emitido de graça pelo host escolhido.",
      tags: ["Endereço só seu", "HTTPS grátis (Let's Encrypt)", "Aponta para qualquer host"],
      steps: ["Registre um domínio (ex.: <code>brstrap.com.br</code>) no Registro.br ou outro registrador.",
              "No host escolhido (GitHub Pages, Cloudflare Pages ou Netlify), adicione o domínio em <code>Custom domain</code>.",
              "No DNS do registrador, crie um <code>CNAME</code> para o seu subdomínio (ex.: <code>www</code>) apontando para o endereço do host.",
              "Aguarde a propagação e ative <code>Enforce HTTPS</code>; o certificado sai sozinho."],
      pros: ["Endereço profissional e fácil de lembrar", "HTTPS automático nos hosts gratuitos", "Pode trocar de host sem trocar o domínio"],
      cons: ["Domínio .com.br costuma ser pago", "DNS pode levar até algumas horas para propagar"] }
  ];

  var grid = document.getElementById("host-grid");
  var panel = document.getElementById("host-panel");
  var toast = document.getElementById("toast");
  var timer = null;
  function say(msg) {
    if (!toast) return;
    toast.textContent = msg;
    toast.classList.add("is-visible");
    clearTimeout(timer);
    timer = setTimeout(function () { toast.classList.remove("is-visible"); }, 2200);
  }
  function find(id) {
    for (var i = 0; i < opts.length; i++) if (opts[i].id === id) return opts[i];
    return opts[0];
  }
  function copy(text) {
    if (navigator.clipboard && window.isSecureContext) {
      return navigator.clipboard.writeText(text).then(function () { return true; }, function () { return false; });
    }
    return Promise.resolve(false);
  }
  function select(id, save) {
    var o = find(id);
    if (save) { try { localStorage.setItem(KEY, o.id); } catch (e) {} }
    var inputs = grid.querySelectorAll("input[name=host]");
    for (var i = 0; i < inputs.length; i++) inputs[i].checked = inputs[i].value === o.id;
    var html = "<h2>" + o.name + "</h2><p class=\"host-panel-url\">" + o.url + "</p>";
    html += "<h3>Como publicar</h3><ol class=\"host-steps\">";
    for (var s = 0; s < o.steps.length; s++) html += "<li><span>" + o.steps[s] + "</span></li>";
    html += "</ol><h3>Vale a pena saber</h3><div class=\"host-pros\"><ul>";
    for (var p = 0; p < o.pros.length; p++) html += "<li>" + o.pros[p] + "</li>";
    html += "</ul><ul class=\"host-cons\">";
    for (var c = 0; c < o.cons.length; c++) html += "<li>" + o.cons[c] + "</li>";
    html += "</ul></div><div class=\"host-actions\"><button class=\"btn btn-primary\" type=\"button\" data-copy-url=\"" + o.url + "\">Copiar endereço</button><a class=\"btn btn-ghost\" href=\"index.html\">Voltar ao site</a></div>";
    panel.innerHTML = html;
  }
  function build() {
    for (var i = 0; i < opts.length; i++) {
      var o = opts[i];
      var label = document.createElement("label");
      label.className = "host-option";
      var tags = "";
      for (var t = 0; t < o.tags.length; t++) tags += "<span>" + o.tags[t] + "</span>";
      label.innerHTML = "<input type=\"radio\" name=\"host\" value=\"" + o.id + "\"><span class=\"host-card\"><span class=\"host-card-top\"><strong>" + o.name + "</strong><span class=\"host-radio\" aria-hidden=\"true\"></span></span><span class=\"host-url\">" + o.url + "</span><span class=\"host-desc\">" + o.desc + "</span><span class=\"host-tags\">" + tags + "</span></span>";
      grid.appendChild(label);
    }
    grid.addEventListener("change", function (e) {
      if (e.target && e.target.name === "host") select(e.target.value, true);
    });
    panel.addEventListener("click", function (e) {
      var btn = e.target.closest ? e.target.closest("[data-copy-url]") : null;
      if (!btn) return;
      copy(btn.getAttribute("data-copy-url")).then(function (ok) { say(ok ? "Endereço copiado" : "Não foi possível copiar. Selecione o texto."); });
    });
    var saved = opts[0].id;
    try { saved = localStorage.getItem(KEY) || saved; } catch (e) {}
    select(saved, false);
  }
  build();
})();
