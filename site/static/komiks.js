/* Раздел 02 «Как пользоваться» — инструкция в попапе разворотами комикса (вариант B, Ваня выбрал 04.12). Один файл на сайты Unbound / Heat / HP.
   Подключение: <link rel="stylesheet" href="komiks.css"> в head + <script src="komiks.js" data-tema="unbound|heat|hp"></script> перед </body>.
   Текст, картинки и метки берутся из самой ленты раздела 02 (#use .use-step, .use-copy) и img/use-marks.json — ничего не переписано;
   без JS лента остается как была. Подписи кнопок — по <html lang> (14 языков, ниже), цвета — тема сайта в komiks.css (.kx-tema-*).
   Смена страницы — 4 перехода по кругу, как в заставке NFS Unbound: глитч RGB со срезами, распад на квадраты, пятно краски, граффити-штрихи.
   Все движение — от одних часов (render(e)), кадр можно заморозить: KX.seek(ms) — для проверки покадрово. «Меньше движения» — простая смена прозрачностью. */
(function () {
  "use strict";
  var sec = document.getElementById("use");
  if (!sec || !window.HTMLDialogElement || !window.fetch || !window.requestAnimationFrame || !sec.querySelector(".use-step")) return;
  var me = document.currentScript, TEMA = (me && me.getAttribute("data-tema")) || "unbound";
  var I18N = {
    uk: ["Відкрити інструкцію", "Гортай сторінки, як комікс", "Назад", "Далі", "Закрити"],
    en: ["Open the guide", "Flip the pages like a comic", "Back", "Next", "Close"],
    de: ["Anleitung öffnen", "Blättere wie in einem Comic", "Zurück", "Weiter", "Schließen"],
    es: ["Abrir la guía", "Pasa las páginas como un cómic", "Atrás", "Siguiente", "Cerrar"],
    fr: ["Ouvrir le guide", "Tourne les pages comme une BD", "Retour", "Suivant", "Fermer"],
    it: ["Apri la guida", "Sfoglia le pagine come un fumetto", "Indietro", "Avanti", "Chiudi"],
    pl: ["Otwórz instrukcję", "Przewijaj strony jak komiks", "Wstecz", "Dalej", "Zamknij"],
    pt: ["Abrir o guia", "Folheie as páginas como um quadrinho", "Voltar", "Próximo", "Fechar"],
    tr: ["Rehberi aç", "Sayfaları çizgi roman gibi çevir", "Geri", "İleri", "Kapat"],
    ru: ["Открыть инструкцию", "Листай страницы, как комикс", "Назад", "Далее", "Закрыть"],
    zh: ["打开说明", "像漫画一样翻页", "上一页", "下一页", "关闭"],
    ja: ["ガイドを開く", "マンガのようにページをめくる", "戻る", "次へ", "閉じる"],
    ko: ["가이드 열기", "만화처럼 페이지를 넘기세요", "이전", "다음", "닫기"],
    fi: ["Avaa ohje", "Selaa sivuja kuin sarjakuvaa", "Takaisin", "Seuraava", "Sulje"]
  };
  var T = I18N[(document.documentElement.lang || "en").toLowerCase().split("-")[0]] || I18N.en;
  var h2 = sec.querySelector("h2"), h2n = h2 && h2.querySelector(".n"), h2t = h2 ? h2.cloneNode(true) : null;
  if (h2t && h2t.querySelector(".n")) h2t.querySelector(".n").remove();
  function esc(t) { return String(t).replace(/[&<>"]/g, function (c) { return { "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;" }[c]; }); }
  var dlg = document.createElement("dialog");
  dlg.id = "kx"; dlg.className = "kx kx-tema-" + TEMA; dlg.setAttribute("aria-labelledby", "kxT");
  dlg.innerHTML = '<div class="kx-bar"><h2 class="kx-t" id="kxT"><span class="n">' + esc(h2n ? h2n.textContent : "02") + '</span><span>' + esc(h2t ? h2t.textContent.trim() : "") + '</span></h2>' +
    '<span class="kx-cnt" aria-live="polite"><b>1</b> / <i>1</i></span><button class="kx-x" type="button" aria-label="' + esc(T[4]) + '">✕</button></div>' +
    '<div class="kx-stage"><canvas class="kx-fx" aria-hidden="true"></canvas></div><div class="kx-prog"></div>' +
    '<button class="kx-nav kx-prev" type="button" aria-label="' + esc(T[2]) + '">‹</button><button class="kx-nav kx-next" type="button" aria-label="' + esc(T[3]) + '">›</button>';
  document.body.appendChild(dlg);
  if (!dlg.showModal) { dlg.remove(); return; }
  var lb = document.getElementById("lb"), lbImg = lb && lb.querySelector("img");
  var RM = matchMedia("(prefers-reduced-motion: reduce)"), MOB = matchMedia("(max-width: 760px)");
  var L = sec.getAttribute("data-l") || "uk";
  var stage = dlg.querySelector(".kx-stage"), cv = dlg.querySelector(".kx-fx"), cx = cv.getContext("2d");
  var cntB = dlg.querySelector(".kx-cnt b"), cntI = dlg.querySelector(".kx-cnt i"), prog = dlg.querySelector(".kx-prog");
  var bPrev = dlg.querySelector(".kx-prev"), bNext = dlg.querySelector(".kx-next");
  var CS = getComputedStyle(dlg);
  function cv_(n, d) { return (CS.getPropertyValue(n) || "").trim() || d; }
  var C = { ink: cv_("--kx-ink", "#0a0a0a"), acid: cv_("--kx-a", "#b6ff1a"), sun: cv_("--kx-b", "#ffe600"), red: cv_("--kx-c", "#ff3b5c"), white: cv_("--kx-paper", "#f4f4f0"), pink: "#ff2d8a", cyan: "#19e3ff" };
  var SLANT = parseFloat(cv_("--kx-sl", ".17em")) || .17;   // наклон табличек: смещение в em на высоту 1.2em

  /* шаги — из ленты раздела 02 */
  var steps = [].map.call(sec.querySelectorAll(".use-step"), function (st) {
    var fig = st.querySelector(".use-fig"), im = fig.querySelector("img");
    return { title: st.querySelector(".use-h").innerHTML, use: fig.getAttribute("data-use"), full: fig.querySelector(".shot-btn").getAttribute("data-full"),
      small: im.getAttribute("src"), alt: im.getAttribute("alt") || "", w: +im.getAttribute("width") || 1440, h: +im.getAttribute("height") || 900,
      items: [].map.call(st.querySelectorAll(".use-list > li"), function (li) { var c = li.querySelector(".use-copy"); return (c || li).innerHTML; }) };
  });
  if (!steps.length) return;
  var MARKS = {};
  fetch(sec.getAttribute("data-marks")).then(function (r) { return r.json(); }).then(function (M) { MARKS = M; if (pages.length) build(); }).catch(function () {});
  function marksOf(st) { var f = MARKS[st.use] || {}; return f[L] || f["*"] || []; }

  /* 04.12 правка 3: таблички номеров — цифра по центру плашки. Курсив сдвигает «чернила» цифр относительно строки:
     меряем шрифт сайта на холсте и даем поправку --dx/--dy (в em), тот же расчет — для тега в переходе */
  var mc = document.createElement("canvas").getContext("2d"), TAGFONT = CS.fontFamily;
  function tagFix(text) {
    mc.font = "italic 800 100px " + TAGFONT; var m = mc.measureText(text);
    var fA = m.fontBoundingBoxAscent, fD = m.fontBoundingBoxDescent, base = (100 - (fA + fD)) / 2 + fA;   // базовая линия в строке 1em
    var inkY = base - (m.actualBoundingBoxAscent - m.actualBoundingBoxDescent) / 2, inkX = (m.actualBoundingBoxRight - m.actualBoundingBoxLeft) / 2;
    return { dx: (inkX - m.width / 2) / 100, dy: (inkY - 50) / 100, base: base / 100 };
  }
  function fixTags(root) {
    root.querySelectorAll(".kx-tag").forEach(function (t) { var f = tagFix(t.textContent); t.style.setProperty("--dx", f.dx.toFixed(3) + "em"); t.style.setProperty("--dy", f.dy.toFixed(3) + "em"); });
  }

  /* ---------- на странице: обложки шагов + кнопка ---------- */
  var tz = document.createElement("div");
  tz.className = "kx-teaser kx-tema-" + TEMA;
  tz.innerHTML = '<div class="kx-covers">' + steps.map(function (st, s) {
    return '<button type="button" class="kx-cover" data-s="' + s + '"><span class="kx-cover-img"><img src="' + st.small + '" alt="" loading="lazy" width="' + st.w + '" height="' + st.h + '"></span>' +
      '<b class="kx-num kx-tag sun">0' + (s + 1) + '</b><span class="kx-cover-t">' + st.title + '</span></button>';
  }).join("") + '</div><button type="button" class="kx-open">' + esc(T[0]) + '<small>' + esc(T[1]) + '</small></button>';
  if (h2) h2.after(tz); else sec.prepend(tz);
  sec.classList.add("kx-on");
  fixTags(tz);
  tz.querySelector(".kx-open").addEventListener("click", function () { open(0); });
  tz.querySelectorAll(".kx-cover").forEach(function (b) { b.addEventListener("click", function () { open(stepPage(+b.dataset.s)); }); });

  /* ---------- раскладка: развороты на ПК, одна панель на телефоне ---------- */
  function plan(mob) {
    var P = [], tri = ["L-top", "L-left", "L-right"], two = ["L-two-a", "L-two-b"], t3 = 0, t2 = 0;
    steps.forEach(function (st, s) {
      var sp = { kind: "splash", s: s }, it = st.items.map(function (_, i) { return { kind: "item", s: s, i: i }; });
      if (mob) { P.push({ lay: "L-one", pn: [sp] }); it.forEach(function (p) { P.push({ lay: "L-one", pn: [p] }); }); return; }
      if (it.length <= 2) { P.push({ lay: "L-splash" + (it.length + 1), pn: [sp].concat(it) }); return; }
      P.push({ lay: "L-splash1", pn: [sp] });
      var g = Math.ceil(it.length / 3), base = Math.floor(it.length / g), ex = it.length % g, k = 0;
      for (var j = 0; j < g; j++) {
        var n = base + (j < ex ? 1 : 0), grp = it.slice(k, k + n); k += n;
        P.push({ lay: n === 3 ? tri[t3++ % 3] : n === 2 ? two[t2++ % 2] : "L-solo", pn: grp });
      }
    });
    return P;
  }
  function panelEl(p, mob) {
    var st = steps[p.s], el = document.createElement("div"), item = p.kind === "item";
    el.className = "kx-pn kx-" + p.kind; el.dataset.s = p.s; if (item) el.dataset.i = p.i;
    var mk = marksOf(st).map(function (m) {
      var cls = "mk mk-label" + (Number(m[2]) < 10 ? " mk-below" : "") + (item ? (m[0] === p.i + 1 ? " kx-cur" : " kx-dim") : "");
      return '<span class="' + cls + '" style="left:' + m[1] + '%;top:' + m[2] + '%" aria-hidden="true">' + m[0] + '</span>';
    }).join("");
    var src = item || !mob ? st.full : st.small;
    el.innerHTML = '<div class="kx-in"><div class="kx-body"><div class="kx-crop"><button type="button" class="kx-zoom" aria-label="' + st.alt.replace(/"/g, "&quot;") + '">' +
      '<span class="kx-img use-fig" data-use="' + st.use + '"><img src="' + src + '" alt="" decoding="async" draggable="false">' + mk + '</span></button></div></div></div>' +
      '<b class="kx-num kx-tag' + (item ? "" : " sun") + '" aria-hidden="true">' + tagOf(p) + '</b>';
    el.querySelector(".kx-zoom").addEventListener("click", function () {
      if (!lb || !lb.showModal) { window.open(st.full, "_blank"); return; }
      lbImg.src = st.full; lbImg.alt = st.alt; lb.showModal();
    });
    return el;
  }
  /* 04.12 правка 2 (Ваня выбрал B: «комикс с боку с лева а текст с права»): текст пунктов — колонкой справа, номер = номер в углу панели = метка на кадре */
  function textEl(P) {
    var a = document.createElement("aside"), s = P.pn[0].s, st = steps[s], items = P.pn.filter(function (p) { return p.kind === "item"; });
    a.className = "kx-text";
    a.innerHTML = '<div class="kx-step' + (items.length ? "" : " big") + '"><b class="kx-step-n kx-tag sun">' + tagOf({ kind: "splash", s: s }) + '</b><h3>' + st.title + '</h3></div>' +
      (items.length ? '<ol class="kx-list">' + items.map(function (p) { return '<li><span class="kx-li-n">' + tagOf(p) + '</span><div>' + st.items[p.i] + '</div></li>'; }).join("") + '</ol>' : "");
    return a;
  }
  function tagOf(p) { return p.kind === "item" ? String(p.i + 1) : "0" + (p.s + 1); }   // номер в углу панели: пункт = его метка, заставка = шаг
  function clamp(v, a, b) { return v < a ? a : v > b ? b : v; }
  /* кадр в панели: заставка — целиком; пункт — крупно вокруг своей метки, метка не уходит за край и под номер */
  function place(P) {
    var mob = MOB.matches;
    P.el.querySelectorAll(".kx-pn").forEach(function (el) {
      var st = steps[+el.dataset.s], crop = el.querySelector(".kx-crop"), box = el.querySelector(".kx-img");
      var W = crop.clientWidth, H = crop.clientHeight, a = st.w / st.h, iw, ih, x0, y0, S = mob ? 12 : 22;
      if ((!W || !H) && (el.dataset.i != null || mob)) return;   // заставку на ПК сначала растягиваем до ячейки — у нее своя высота 0
      if (el.dataset.i == null) {
        if (!mob) {   // рамка заставки — по размеру картинки, по центру своей ячейки (без черных полей)
          el.style.maxWidth = el.style.height = ""; el.style.alignSelf = el.style.justifySelf = "stretch";   // замер всей ячейки
          var W0 = el.clientWidth, H0 = el.clientHeight; el.style.alignSelf = el.style.justifySelf = "";
          var fw = Math.min(W0, Math.round((H0 - 6) * a + 2 * S + 6));
          el.style.maxWidth = fw + "px"; el.style.height = Math.round((fw - 2 * S - 6) / a + 6) + "px";
          W = crop.clientWidth; H = crop.clientHeight; if (!W || !H) return;
        }
        iw = Math.min(W - 2 * S, H * a); ih = iw / a; x0 = (W - iw) / 2; y0 = (H - ih) / 2;
      } else {
        var i = +el.dataset.i + 1, m = marksOf(st).filter(function (q) { return q[0] === i; })[0] || [i, 50, 50];
        iw = Math.min(Math.max(W, H * a) / (mob ? 0.68 : 0.58), st.w * 2); iw = Math.max(iw, W, H * a); ih = iw / a;
        var px = m[1] / 100 * iw, py = m[2] / 100 * ih + (m[2] < 10 ? 22 : -16);   // середина между точкой и номером над ней
        x0 = clamp(W / 2 - px, W - iw, 0); y0 = clamp(H / 2 - py, H - ih, 0);
        var ex = Math.min(mob ? 70 : 100, W / 4), ey = Math.min(mob ? 64 : 84, H / 4);
        x0 = clamp(x0, ex - px, W - ex - px); y0 = clamp(y0, ey - py, H - ey - py);
      }
      box.style.width = iw + "px"; box.style.left = Math.round(x0) + "px"; box.style.top = Math.round(y0) + "px";
    });
  }

  var pages = [], cur = 0, mode = null, fxi = 0, run = null;
  function build() {
    var mob = MOB.matches, keep = pages[cur] ? pages[cur].pn[0] : null;
    if (run) end();
    stage.querySelectorAll(".kx-page").forEach(function (e) { e.remove(); });
    pages = plan(mob);
    pages.forEach(function (P, n) {
      var el = document.createElement("section");
      el.className = "kx-page";
      var g = document.createElement("div"); g.className = "kx-grid " + P.lay; el.appendChild(g);
      P.pn.forEach(function (p) { g.appendChild(panelEl(p, mob)); });
      el.appendChild(textEl(P));
      stage.insertBefore(el, cv); P.el = el;
    });
    mode = mob; cur = 0;
    if (keep) pages.forEach(function (P, n) { P.pn.forEach(function (p) { if (p.s === keep.s && p.kind === keep.kind && p.i === keep.i) cur = n; }); });
    pages.forEach(function (P, n) { P.el.setAttribute("aria-label", (n + 1) + " / " + pages.length); });
    fixTags(stage);
    prog.innerHTML = pages.map(function (_, n) { return '<button type="button" aria-label="' + (n + 1) + ' / ' + pages.length + '"></button>'; }).join("");
    [].forEach.call(prog.children, function (b, n) { b.addEventListener("click", function () { go(n); }); });
    show(cur);
  }
  function stepPage(s) { if (mode !== MOB.matches || !pages.length) { mode = null; } var P = plan(MOB.matches); for (var n = 0; n < P.length; n++) if (P[n].pn[0].s === s) return n; return 0; }
  function show(n) {
    pages.forEach(function (P, k) { P.el.classList.toggle("on", k === n); P.el.setAttribute("aria-hidden", k === n ? "false" : "true"); });
    cur = n; place(pages[n]); ui();
  }
  function ui() {
    cntB.textContent = cur + 1; cntI.textContent = pages.length;
    [].forEach.call(prog.children, function (b, k) { b.classList.toggle("on", k === cur); b.classList.toggle("done", k < cur); });
    bPrev.disabled = cur === 0; bNext.disabled = cur === pages.length - 1;
  }
  function sizeCanvas() {
    var r = Math.min(window.devicePixelRatio || 1, 2), w = cv.clientWidth, h = cv.clientHeight;   // холст шире сцены: панель въезжает слева и не торчит из-под перехода
    cv.width = Math.round(w * r); cv.height = Math.round(h * r); cx.setTransform(r, 0, 0, r, 0, 0); cv._w = w; cv._h = h;
  }

  /* ---------- открыть / закрыть / листать ---------- */
  function open(n) {
    if (!dlg.open) { dlg.showModal(); document.documentElement.classList.add("kx-lock"); }
    if (mode !== MOB.matches || !pages.length) build();
    sizeCanvas(); show(clamp(n || 0, 0, pages.length - 1));
    if (document.fonts && document.fonts.load) document.fonts.load('80px "Sedgwick UB"');
    bNext.focus();
  }
  dlg.addEventListener("close", function () { if (run) end(); document.documentElement.classList.remove("kx-lock"); });
  dlg.querySelector(".kx-x").addEventListener("click", function () { dlg.close(); });
  bPrev.addEventListener("click", function () { go(cur - 1); });
  bNext.addEventListener("click", function () { go(cur + 1); });
  document.addEventListener("keydown", function (e) {   // на документе: кнопка «Далі» на последней странице выключается и фокус уходит
    if (!dlg.open || (lb && lb.open)) return;
    var k = e.key;
    if (k === "ArrowRight" || k === "PageDown") { e.preventDefault(); go(cur + 1); }
    else if (k === "ArrowLeft" || k === "PageUp") { e.preventDefault(); go(cur - 1); }
    else if (k === "Home") { e.preventDefault(); go(0); }
    else if (k === "End") { e.preventDefault(); go(pages.length - 1); }
  });
  var sx = null, sy = 0;
  stage.addEventListener("touchstart", function (e) { if (e.touches.length === 1) { sx = e.touches[0].clientX; sy = e.touches[0].clientY; } else sx = null; }, { passive: true });
  stage.addEventListener("touchend", function (e) {
    if (sx == null) return; var t = e.changedTouches[0], dx = t.clientX - sx, dy = t.clientY - sy; sx = null;
    if (Math.abs(dx) > 50 && Math.abs(dx) > Math.abs(dy) * 1.3) go(cur + (dx < 0 ? 1 : -1));
  }, { passive: true });
  if (window.ResizeObserver) new ResizeObserver(function () {
    if (!dlg.open) return;
    sizeCanvas();
    if (mode !== MOB.matches) build(); else { if (run) end(); place(pages[cur]); }
  }).observe(stage);

  /* ---------- переходы ---------- */
  function rng(seed) { return function () { seed |= 0; seed = seed + 0x6D2B79F5 | 0; var t = Math.imul(seed ^ seed >>> 15, 1 | seed); t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) / 4294967296; }; }
  function eIn(p) { return p * p * p; }
  function eOut(p) { return 1 - Math.pow(1 - p, 3); }
  function eIO(p) { return p < .5 ? 4 * p * p * p : 1 - Math.pow(-2 * p + 2, 3) / 2; }
  function eBack(p) { var c = 1.9; return 1 + (c + 1) * Math.pow(p - 1, 3) + c * Math.pow(p - 1, 2); }
  function vis(el, on) { el.style.visibility = on ? "visible" : "hidden"; }
  /* тег-номер страницы граффити-шрифтом сайта (как лого Unbound в заставке) */
  /* 04.12 правка 1 (Ваня: «цифры не правильные»): крупная цифра в переходе = табличка из угла первой панели новой страницы
     (заставка шага — желтая «02», пункт — зеленая «7», как метка на кадре), тем же шрифтом и цветом; раньше был номер разворота */
  function stamp(W, H, p) {   // тег в переходе: та же табличка .kx-tag (наклон .17em на 1.2em, тень .09em, цифра по центру)
    if (p <= 0) return;
    var s = Math.min(W, H) * .34 * (1.35 - .35 * eBack(Math.min(1, p))), f = tagFix(run.label);
    cx.save(); cx.translate(W / 2, H / 2);
    cx.font = "italic 800 " + Math.round(s) + "px " + TAGFONT; cx.textAlign = "center"; cx.textBaseline = "alphabetic";
    var w = Math.max(cx.measureText(run.label).width + s * .84, s * 1.6), h = s * 1.2, k = s * SLANT, sh = s * .09;
    function plate(dx, dy) { cx.beginPath(); cx.moveTo(-w / 2 + k + dx, -h / 2 + dy); cx.lineTo(w / 2 + dx, -h / 2 + dy); cx.lineTo(w / 2 - k + dx, h / 2 + dy); cx.lineTo(-w / 2 + dx, h / 2 + dy); cx.closePath(); }
    plate(sh, sh); cx.fillStyle = C.ink; cx.fill();
    plate(0, 0); cx.fillStyle = run.plate; cx.fill(); cx.lineWidth = Math.max(2, s * .03); cx.strokeStyle = C.ink; cx.stroke();
    cx.fillStyle = C.ink; cx.fillText(run.label, -f.dx * s, -h / 2 + (.1 - f.dy) * s + f.base * s);
    cx.restore();
  }
  function blob(ox, oy, R, amp, seed, t) {   // неровное пятно краски
    var N = 80, r = rng(seed); cx.beginPath();
    for (var k = 0; k <= N; k++) {
      var th = k / N * Math.PI * 2, n1 = Math.sin(th * 3 + seed) * .5 + Math.sin(th * 7 + seed * 2 + t * 3) * .3 + (r() - .5) * .5;
      var spike = r() < .12 ? r() * .18 : 0, rr = R * (1 + amp * n1 + spike);
      var x = ox + Math.cos(th) * rr, y = oy + Math.sin(th) * rr;
      if (k) cx.lineTo(x, y); else cx.moveTo(x, y);
    }
    cx.closePath(); cx.fill();
  }
  var FX = {
    /* 1. глитч: дрожь, сдвиг RGB, полосы-срезы двух страниц вперемешку, шумовые полоски */
    glitch: { D: 620, swap: 60,
      draw: function (e, r, W, H) {
        var p = e / this.D, from = r.from, to = r.to, seed = Math.floor(e / 55), R = rng(seed * 7 + 3);
        var amp = p < .22 ? p / .22 : p < .62 ? 1 : Math.max(0, (1 - p) / .38);
        var rgb = function (a) { var x = Math.round(7 * a); return x ? "drop-shadow(" + x + "px 0 0 rgba(255,45,138,.85)) drop-shadow(" + (-x) + "px 0 0 rgba(25,227,255,.85))" : ""; };
        if (p < .22) { vis(from, 1); vis(to, 0); from.style.transform = "translateX(" + ((R() - .5) * 18 * amp).toFixed(1) + "px)"; from.style.filter = rgb(amp); }
        else if (p < .62) {
          var q = (p - .22) / .4, y = 0, A = [], B = [];
          while (y < 100) { var h = 2 + R() * 12, y2 = Math.min(100, y + h); (R() < q ? B : A).push([y, y2]); y = y2; }
          var poly = function (bands) { return bands.length ? "polygon(" + bands.map(function (b) { return "0 " + b[0] + "%,100% " + b[0] + "%,100% " + b[1] + "%,0 " + b[1] + "%"; }).join(",") + ")" : "inset(50% 50% 50% 50%)"; };
          vis(from, 1); vis(to, 1);
          from.style.clipPath = poly(A); to.style.clipPath = poly(B);
          from.style.transform = "translateX(" + ((R() - .5) * 40).toFixed(1) + "px)"; to.style.transform = "translateX(" + ((R() - .5) * 40).toFixed(1) + "px)";
          from.style.filter = rgb(1); to.style.filter = rgb(1);
        } else {
          vis(from, 0); vis(to, 1); to.style.clipPath = ""; to.style.transform = "translateX(" + ((R() - .5) * 16 * amp).toFixed(1) + "px)"; to.style.filter = rgb(amp);
        }
        if (p > .1 && p < .74) {   // шумовые полоски поверх
          var n = 6 + Math.floor(R() * 8), cols = [C.white, C.acid, C.pink, C.cyan, C.white];
          for (var k = 0; k < n; k++) {
            cx.globalAlpha = .55 + R() * .4; cx.fillStyle = cols[Math.floor(R() * cols.length)];
            var bw = W * (.15 + R() * .85), bh = 2 + R() * 9; cx.fillRect(R() * (W - bw * .5) - bw * .25, R() * H, bw, bh);
            if (R() < .5) cx.fillRect(R() * W, R() * H, 8 + R() * 40, 8 + R() * 22);
          }
          cx.globalAlpha = 1;
        }
      } },
    /* 2. распад на квадраты: страница рассыпается черными и белыми квадратами, из них собирается новая */
    pixels: { D: 700, swap: 270,
      init: function (r, W, H) {
        var c = MOB.matches ? 26 : 40, cols = Math.ceil(W / c), rows = Math.ceil(H / c), R = rng(11), cells = [];
        for (var y = 0; y < rows; y++) for (var x = 0; x < cols; x++) {
          var nx = r.dir > 0 ? x / cols : 1 - x / cols, a = R(), k = R();
          cells.push({ x: x * c, y: y * c, tin: (.55 * a + .45 * nx) * .36 * this.D, tout: .4 * this.D + (.55 * R() + .45 * nx) * .5 * this.D, col: k < .1 ? C.white : k < .15 ? C.acid : C.ink });
        }
        r.c = c; r.cells = cells;
      },
      draw: function (e, r, W, H) {
        var c = r.c, sw = e >= this.swap;
        vis(r.from, !sw); vis(r.to, sw);
        if (!sw) r.from.style.transform = "scale(" + (1 - .015 * e / this.swap).toFixed(4) + ")";
        r.cells.forEach(function (q) {
          if (e >= q.tin && e < q.tout) {
            cx.fillStyle = C.ink; cx.fillRect(q.x, q.y, c + 1, c + 1);
            if (q.col !== C.ink) { cx.fillStyle = q.col; cx.fillRect(q.x + c * .19, q.y + c * .19, c * .62, c * .62); }
          } else if (q.col === C.white && e >= q.tout && e < q.tout + 110) {   // белые квадраты держатся чуть дольше — «распад на пиксели»
            var s = c * .42 * (1 - (e - q.tout) / 110); cx.fillStyle = C.white; cx.fillRect(q.x + (c - s) / 2, q.y + (c - s) / 2, s, s);
          }
        });
      } },
    /* 3. пятно краски: кислотное пятно с розовым краем заливает экран, тег-номер, дыра открывает новую страницу, осколки разлетаются */
    paint: { D: 840, swap: 400,
      init: function (r, W, H) {
        var ox = r.dir > 0 ? -.06 * W : 1.06 * W, oy = 1.08 * H, R = rng(29), sh = [], dots = [];
        r.o = [ox, oy]; r.Rm = Math.hypot(Math.max(ox, W - ox), oy) * 1.08;
        for (var k = 0; k < 34; k++) {
          var ang = -Math.PI / 2 + (r.dir > 0 ? 1 : -1) * (R() * Math.PI / 2.2) + (R() - .5) * .3;
          sh.push({ a: ang, d: R() * .5, v: .6 + R() * 1.1, s: 10 + R() * 34, rot: R() * 6, vr: (R() - .5) * 10, col: [C.white, C.acid, C.ink, C.white][Math.floor(R() * 4)] });
        }
        for (k = 0; k < 46; k++) dots.push({ x: R() * W, y: R() * H, r: 3 + R() * 16, col: C.acid });
        r.sh = sh; r.dots = dots;
      },
      draw: function (e, r, W, H) {
        var D = this.D, sw = e >= this.swap, ox = r.o[0], oy = r.o[1], Rm = r.Rm;
        vis(r.from, !sw); vis(r.to, sw);
        var g = eIO(clamp(e / 380, 0, 1)), Rg = Rm * g;
        if (g >= 1) { cx.fillStyle = C.acid; cx.fillRect(0, 0, W, H); }
        else {
          r.dots.forEach(function (d) { if (Math.hypot(d.x - ox, d.y - oy) < Rg * 1.25 + 30) { cx.fillStyle = d.col; cx.beginPath(); cx.arc(d.x, d.y, d.r, 0, 7); cx.fill(); } });
          cx.fillStyle = C.acid; blob(ox, oy, Rg, .08, 9, e / 1000);   // 04.12 правка 2: розовый край-взрыв снят (Ваня в A: «лишняя одна розовая анимация»)
        }
        stamp(W, H, (e - 280) / 160);
        if (e > this.swap) {   // дыра от того же угла — новая страница проступает, по краю остается краска
          var h = eOut(clamp((e - this.swap) / (D - this.swap - 40), 0, 1));
          cx.globalCompositeOperation = "destination-out"; cx.fillStyle = "#000"; blob(ox, oy, Rm * 1.22 * h, .1, 17, e / 1000);
          cx.globalCompositeOperation = "source-over";
          var f = (e - this.swap) / (D - this.swap);
          r.sh.forEach(function (s) {
            var dist = (Rm * (.25 + s.d) + f * Rm * .9 * s.v) * Math.min(1, h + .2), x = ox + Math.cos(s.a) * dist, y = oy + Math.sin(s.a) * dist;
            cx.save(); cx.globalAlpha = Math.max(0, 1 - f * 1.1); cx.translate(x, y); cx.rotate(s.rot + s.vr * f); cx.fillStyle = s.col;
            cx.beginPath(); cx.moveTo(0, -s.s); cx.lineTo(s.s * .45, s.s * .5); cx.lineTo(-s.s * .55, s.s * .3); cx.closePath(); cx.fill(); cx.restore();
          });
        }
      } },
    /* 4. граффити: широкие штрихи краской закрашивают экран, красные линии, тег-номер; потом штрихи стираются по порядку */
    tag: { D: 840, swap: 400,
      init: function (r, W, H) {
        var nb = 5, bh = H / nb, R = rng(41), st = [], ln = [];
        for (var k = 0; k < nb; k++) {
          var ltr = (k % 2 === 0) === (r.dir > 0), pts = [], y = bh * (k + .5) + (R() - .5) * bh * .2;
          for (var j = 0; j <= 14; j++) { var t = j / 14; pts.push([ltr ? -.08 * W + t * 1.16 * W : 1.08 * W - t * 1.16 * W, y + Math.sin(t * 6 + k) * bh * .18]); }
          st.push(pts);
        }
        for (k = 0; k < 7; k++) {
          var x0 = W * (.3 + R() * .4), pts2 = [];
          for (var j2 = 0; j2 <= 20; j2++) { var t2 = j2 / 20; pts2.push([x0 + (k - 3) * W * .09 * t2 + Math.sin(t2 * 5 + k) * 30, H * 1.05 - t2 * H * 1.15]); }
          ln.push(pts2);
        }
        r.bh = bh; r.st = st; r.ln = ln;
      },
      draw: function (e, r, W, H) {
        var sw = e >= this.swap, bh = r.bh;
        vis(r.from, !sw); vis(r.to, sw);
        function path(pts, f) {   // ломаная до доли f длины
          var n = (pts.length - 1) * f, i = Math.floor(n), fr = n - i;
          cx.beginPath(); cx.moveTo(pts[0][0], pts[0][1]);
          for (var k = 1; k <= i; k++) cx.lineTo(pts[k][0], pts[k][1]);
          if (i < pts.length - 1) cx.lineTo(pts[i][0] + (pts[i + 1][0] - pts[i][0]) * fr, pts[i][1] + (pts[i + 1][1] - pts[i][1]) * fr);
        }
        cx.lineCap = "round"; cx.lineJoin = "round";
        r.st.forEach(function (pts, k) {   // закраска
          var f = eOut(clamp((e - k * 45) / 200, 0, 1)); if (f <= 0) return;
          path(pts, f); cx.strokeStyle = C.acid; cx.lineWidth = bh * 1.5 + 12; cx.stroke();
          path(pts, f); cx.strokeStyle = C.ink; cx.lineWidth = bh * 1.5; cx.stroke();
        });
        if (e > 330) { cx.globalAlpha = clamp((e - 330) / 50, 0, 1); cx.fillStyle = C.ink; cx.fillRect(0, 0, W, H); cx.globalAlpha = 1; }
        r.ln.forEach(function (pts, k) {   // тонкие красные линии, как в заставке
          var f = clamp((e - 60 - k * 25) / 260, 0, 1); if (f <= 0) return;
          path(pts, f); cx.strokeStyle = k % 3 ? C.red : C.acid; cx.lineWidth = 2.5; cx.stroke();
        });
        stamp(W, H, (e - 280) / 160);
        if (e > this.swap + 20) {   // стирание штрихами в том же порядке
          cx.globalCompositeOperation = "destination-out"; cx.strokeStyle = "#000"; cx.lineWidth = bh * 1.35;
          var self = this;
          r.st.forEach(function (pts, k) {
            var f = eIn(clamp((e - self.swap - 20 - k * 50) / 210, 0, 1)) ; if (f <= 0) return;
            var a = pts[0], b = pts[pts.length - 1], y = (k + .5) * bh;
            cx.beginPath(); cx.moveTo(a[0], y); cx.lineTo(a[0] + (b[0] - a[0]) * f, y); cx.stroke();
          });
          cx.globalCompositeOperation = "source-over";
        }
      } },
    /* «меньше движения»: только прозрачность */
    fade: { D: 220, swap: 0, calm: true,
      draw: function (e, r) { var p = clamp(e / this.D, 0, 1); vis(r.from, 1); vis(r.to, 1); r.from.style.opacity = 1 - p; r.to.style.opacity = p; } }
  };
  var ORDER = ["glitch", "pixels", "paint", "tag"];

  function go(n, force) {
    if (n < 0 || n >= pages.length || n === cur) return;
    if (run) end();
    var from = pages[cur], to = pages[n], dir = n > cur ? 1 : -1, name = force || (RM.matches ? "fade" : ORDER[fxi++ % ORDER.length]), fx = FX[name];
    cur = n; ui();
    from.el.classList.add("on"); to.el.classList.add("on"); to.el.setAttribute("aria-hidden", "false"); from.el.setAttribute("aria-hidden", "true");
    place(to);
    var pn = [].slice.call(to.el.querySelectorAll(".kx-pn")), tx = to.el.querySelector(".kx-text");
    pn.forEach(function (el, k) { el._k = k; }); tx._k = 0; pn.push(tx);   // текст — вместе с первой панелью
    run = { name: name, fx: fx, from: from.el, to: to.el, dir: dir, pn: pn, label: tagOf(to.pn[0]), plate: to.pn[0].kind === "item" ? C.acid : C.sun, t0: performance.now(), frozen: null,
      total: fx.calm ? fx.D : Math.max(fx.D, fx.swap + (pn.length - 2) * 130 + 480) };
    if (fx.init) fx.init(run, cv._w, cv._h);
    frame();
  }
  function frame() {
    if (!run) return;
    var e = run.frozen != null ? run.frozen : performance.now() - run.t0;
    render(e);
    if (run && run.frozen == null) run.raf = requestAnimationFrame(frame);
  }
  function render(e) {
    var r = run, W = cv._w, H = cv._h;
    if (e >= r.total) { end(); return; }
    cx.clearRect(0, 0, W, H);
    if (e < r.fx.D) r.fx.draw(e, r, W, H);
    else { vis(r.from, 0); vis(r.to, 1); r.to.style.clipPath = r.to.style.transform = r.to.style.filter = ""; }
    if (r.fx.calm) return;
    r.pn.forEach(function (el) {   // панели появляются по очереди
      var st = r.fx.swap + el._k * 130, p = clamp((e - st) / 340, 0, 1), o = eOut(p), nb = el.querySelector(".kx-num"), p2 = clamp((e - st - 140) / 280, 0, 1);
      el.style.opacity = p <= 0 ? 0 : Math.min(1, p * 2.4);
      el.style.transform = p >= 1 ? "" : "translate(" + ((1 - o) * -54 * r.dir).toFixed(1) + "px," + ((1 - o) * 16).toFixed(1) + "px) scale(" + (1 + (1 - o) * .05).toFixed(4) + ")";
      if (!nb) return;
      nb.style.opacity = p2 > 0 ? 1 : 0;
      nb.style.transform = p2 >= 1 ? "" : "scale(" + (2 - eBack(p2)).toFixed(3) + ") rotate(" + ((1 - p2) * -12).toFixed(1) + "deg)";
    });
  }
  function end() {
    var r = run; if (!r) return;
    cancelAnimationFrame(r.raf); run = null;
    cx.clearRect(0, 0, cv._w || cv.width, cv._h || cv.height);
    [r.from, r.to].forEach(function (el) { el.style.visibility = el.style.clipPath = el.style.transform = el.style.filter = el.style.opacity = ""; });
    if (r.from !== r.to) r.from.classList.remove("on");
    r.pn.forEach(function (el) { el.style.opacity = el.style.transform = ""; var nb = el.querySelector(".kx-num"); if (nb) nb.style.opacity = nb.style.transform = ""; });
  }

  /* для проверки (headless): открыть, перейти заданным переходом и заморозить кадр */
  window.KX = {
    open: open, go: go, pages: function () { return pages.length; }, cur: function () { return cur; },
    seek: function (ms) { if (!run) return false; cancelAnimationFrame(run.raf); run.frozen = ms; frame(); return !!run; },
    play: function () { if (run) { run.t0 = performance.now() - (run.frozen || 0); run.frozen = null; frame(); } },
    busy: function () { return !!run; }, fx: function () { return run && run.name; }, label: function () { return run && run.label; }
  };
})();
