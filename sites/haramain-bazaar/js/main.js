(function () {
  "use strict";
  var S = window.SITE || {}, CATS = window.CATEGORIES || [], PRODS = window.PRODUCTS || [];

  var ICONS = {
    kurta: "M8 3l4 2 4-2 5 4-3 4-2-1v11H8V10L6 11 3 7z",
    kaaba: "M4 8l8-4 8 4v11l-8 3-8-3zM4 8l8 3 8-3M12 11v11M7 13h2M15 13h2",
    cap: "M4 16c0-5 3-9 8-9s8 4 8 9zM3 16h18v3H3zM12 7V5",
    bottle: "M10 3h4v3h-4zM8 6h8l1 4v10a1 1 0 0 1-1 1H8a1 1 0 0 1-1-1V10zM9 13h6",
    beads: "M12 3a2 2 0 1 0 0 .01M18 7a2 2 0 1 0 0 .01M20 14a2 2 0 1 0 0 .01M16 20a2 2 0 1 0 0 .01M8 20a2 2 0 1 0 0 .01M4 14a2 2 0 1 0 0 .01M6 7a2 2 0 1 0 0 .01M12 22v-3M12 19l0 0",
    mat: "M6 3h12l2 18H4zM12 7l3 4-3 4-3-4zM6 3v0M8 21v-2M16 21v-2",
    book: "M4 5a2 2 0 0 1 2-2h13v16H6a2 2 0 0 0-2 2zM4 19V5M9 7h6M9 11h6",
    leaf: "M5 19C5 9 11 4 20 4c0 9-5 15-15 15zM5 19l8-8"
  };
  function svg(name) {
    var s = document.createElementNS("http://www.w3.org/2000/svg", "svg");
    s.setAttribute("viewBox", "0 0 24 24"); s.setAttribute("aria-hidden", "true");
    var p = document.createElementNS("http://www.w3.org/2000/svg", "path");
    p.setAttribute("d", ICONS[name] || ICONS.leaf); s.appendChild(p); return s;
  }
  function el(tag, cls, text) {
    var e = document.createElement(tag); if (cls) e.className = cls; if (text != null) e.textContent = text; return e;
  }
  function catById(id) { return CATS.filter(function (c) { return c.id === id; })[0]; }
  function waLink(msg) {
    return "https://wa.me/" + (S.whatsapp || "") + "?text=" + encodeURIComponent(msg);
  }

  function productCard(p) {
    var c = catById(p.category) || {};
    var card = el("article", "prod");
    var ph = el("div", "ph");
    if (p.image) { var im = el("img"); im.src = p.image; im.alt = p.name; im.loading = "lazy"; ph.appendChild(im); }
    else ph.appendChild(svg(c.icon));
    if (p.sample) ph.appendChild(el("span", "badge", "Sample listing"));
    card.appendChild(ph);
    var b = el("div", "body");
    b.appendChild(el("span", "cat-name", c.name || ""));
    b.appendChild(el("h3", "", p.name));
    if (p.desc) b.appendChild(el("p", "desc", p.desc));
    b.appendChild(el("div", "price", typeof p.price === "number" ? "Rs. " + p.price.toLocaleString("en-IN") : "Price on enquiry"));
    var a = el("a", "btn small solid", "Enquire on WhatsApp");
    a.href = waLink("Assalamu alaikum, I would like to enquire about: " + p.name);
    a.target = "_blank"; a.rel = "noopener";
    b.appendChild(a); card.appendChild(b);
    return card;
  }
  function fill(id, list) {
    var box = document.getElementById(id); if (!box) return;
    box.textContent = ""; list.forEach(function (p) { box.appendChild(productCard(p)); });
  }

  // Category tiles
  var cg = document.getElementById("cat-grid");
  if (cg) CATS.forEach(function (c) {
    var a = el("a", "cat"); a.href = "shop.html?cat=" + encodeURIComponent(c.id);
    a.appendChild(svg(c.icon)); a.appendChild(el("h3", "", c.name)); a.appendChild(el("p", "", c.blurb));
    cg.appendChild(a);
  });
  fill("hajj-grid", PRODS.filter(function (p) { return p.hajj; }).slice(0, 4));
  fill("featured-grid", PRODS.filter(function (p) { return p.featured; }).slice(0, 8));

  // Shop
  var sg = document.getElementById("shop-grid");
  if (sg) {
    var chips = document.getElementById("chips"), q = document.getElementById("q"), count = document.getElementById("count");
    var state = { cat: new URLSearchParams(location.search).get("cat") || "all", q: "" };
    if (state.cat !== "all" && !catById(state.cat)) state.cat = "all";
    var all = [{ id: "all", name: "All" }].concat(CATS);
    all.forEach(function (c) {
      var b = el("button", "chip", c.name); b.type = "button"; b.dataset.id = c.id; chips.appendChild(b);
    });
    function render() {
      Array.prototype.forEach.call(chips.children, function (b) { b.setAttribute("aria-pressed", String(b.dataset.id === state.cat)); });
      var t = state.q.trim().toLowerCase();
      var list = PRODS.filter(function (p) {
        if (state.cat !== "all" && p.category !== state.cat) return false;
        if (!t) return true;
        var c = catById(p.category) || {};
        return (p.name + " " + (p.desc || "") + " " + (c.name || "")).toLowerCase().indexOf(t) > -1;
      });
      fill("shop-grid", list);
      count.textContent = list.length + (list.length === 1 ? " item" : " items");
      var em = document.getElementById("empty"); em.hidden = list.length > 0;
    }
    chips.addEventListener("click", function (e) {
      var b = e.target.closest("button"); if (!b) return; state.cat = b.dataset.id;
      history.replaceState(null, "", state.cat === "all" ? "shop.html" : "shop.html?cat=" + state.cat); render();
    });
    q.addEventListener("input", function () { state.q = q.value; render(); });
    render();
  }

  // Site details
  document.querySelectorAll("[data-site]").forEach(function (n) {
    var v = S[n.dataset.site];
    if (v) n.textContent = v; else { n.textContent = "To be added"; n.classList.add("todo"); }
  });
  document.querySelectorAll("[data-wa]").forEach(function (a) {
    a.href = waLink(a.dataset.wa || "Assalamu alaikum"); a.target = "_blank"; a.rel = "noopener";
  });
  document.querySelectorAll("[data-tel]").forEach(function (a) {
    if (S.phone) a.href = "tel:" + S.phone.replace(/[^\d+]/g, ""); else { a.setAttribute("aria-disabled", "true"); a.removeAttribute("href"); }
  });
  var mp = document.getElementById("map");
  if (mp && S.mapEmbedUrl) {
    mp.textContent = ""; var f = document.createElement("iframe");
    f.src = S.mapEmbedUrl; f.loading = "lazy"; f.title = "Map to " + S.name; mp.style.padding = "0"; mp.appendChild(f);
  }

  // Mobile nav
  var mb = document.querySelector(".menu-btn"), nav = document.getElementById("nav");
  if (mb) mb.addEventListener("click", function () {
    var o = nav.classList.toggle("open"); mb.setAttribute("aria-expanded", String(o));
  });
  var y = document.getElementById("year"); if (y) y.textContent = new Date().getFullYear();
})();
