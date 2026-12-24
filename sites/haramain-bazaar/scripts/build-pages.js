/* Generates index.html, shop.html, about.html, contact.html, sitemap.xml, robots.txt
   so header, footer and SEO tags stay identical across pages. Run: node scripts/build-pages.js
   Change DOMAIN here once the real domain is known. */
const fs = require("fs"), path = require("path");
const root = path.join(__dirname, "..");
const DOMAIN = "https://haramain-bazaar.example"; // PLACEHOLDER: replace with the real canonical domain
const NAME = "Haramain Islamic Bazaar";

const esc = s => s.replace(/&/g, "&amp;").replace(/"/g, "&quot;").replace(/</g, "&lt;");

const jsonLd = {
  "@context": "https://schema.org",
  "@type": "Store",
  "@id": DOMAIN + "/#store",
  name: NAME,
  url: DOMAIN + "/",
  image: DOMAIN + "/assets/og-image.jpg",
  logo: DOMAIN + "/assets/haramain-logo-transparent.webp",
  description: "Islamic store in Belgaum, Karnataka: kurta, Hajj and Umrah essentials, topi, perfumes and attar, tasbih, prayer mats and more.",
  address: { "@type": "PostalAddress", addressLocality: "Belgaum", addressRegion: "Karnataka", addressCountry: "IN" }
  // TODO when supplied: telephone, streetAddress, postalCode, openingHours, geo, sameAs
};

const pages = [
  {
    file: "index.html", nav: "Home", prio: "1.0",
    title: "Haramain Islamic Bazaar, Belgaum | Kurta, Hajj and Umrah Items",
    desc: "Haramain Islamic Bazaar in Belgaum, Karnataka. Browse kurta, Hajj and Umrah essentials, topi, attar and perfumes, tasbih, prayer mats and more. Enquire on WhatsApp.",
    body: `
<section class="hero">
  <div class="wrap">
    <div>
      <p class="eyebrow">Belgaum, Karnataka</p>
      <h1>Haramain Islamic Bazaar</h1>
      <p class="lead">Kurta, Hajj and Umrah essentials, topi, attar, tasbih, prayer mats and everyday Islamic items, all in one place in Belgaum.</p>
      <div class="cta">
        <a class="btn solid" href="shop.html">Browse the collection</a>
        <a class="btn" data-wa="Assalamu alaikum, I would like to enquire about an item." href="#">WhatsApp us</a>
      </div>
    </div>
    <div class="hero-logo"><img src="assets/haramain-logo-transparent.webp" width="600" height="900" alt="Al Haramain Islamic Center logo, gold Arabic calligraphy flame"></div>
  </div>
</section>

<section class="block">
  <div class="wrap">
    <div class="sec-head"><h2>Shop by category</h2><div class="orn">&#10022;</div><p>Choose a category to see what we carry.</p></div>
    <div class="grid cats" id="cat-grid"></div>
  </div>
</section>

<section class="block alt">
  <div class="wrap spot">
    <div class="intro">
      <h2>Hajj and Umrah essentials</h2>
      <p>Preparing for Hajj or Umrah? Ask us about ihram and the other items you need for the journey. Message us on WhatsApp with what you are looking for.</p>
      <a class="btn solid" href="shop.html?cat=hajj-umrah">See Hajj and Umrah items</a>
    </div>
    <div class="grid prods" id="hajj-grid"></div>
  </div>
</section>

<section class="block">
  <div class="wrap">
    <div class="sec-head"><h2>Featured</h2><div class="orn">&#10022;</div></div>
    <div class="grid prods" id="featured-grid"></div>
    <p style="text-align:center;margin-top:28px"><a class="btn" href="shop.html">View all items</a></p>
  </div>
</section>`
  },
  {
    file: "shop.html", nav: "Collection", prio: "0.9",
    title: "Collection | Haramain Islamic Bazaar, Belgaum",
    desc: "Browse the Haramain Islamic Bazaar collection in Belgaum: kurta, Hajj and Umrah items, topi, attar, tasbih, prayer mats, Quran stands and more.",
    body: `
<div class="page-title"><div class="wrap"><h1>Collection</h1><p>Filter by category or search by name. Prices and availability on enquiry.</p></div></div>
<section class="block">
  <div class="wrap">
    <div class="controls"><input type="search" id="q" placeholder="Search items" aria-label="Search items"></div>
    <div class="chips" id="chips" role="group" aria-label="Categories"></div>
    <div class="count" id="count" aria-live="polite"></div>
    <div class="grid prods" id="shop-grid"></div>
    <p class="empty" id="empty" hidden>No items match. Try another word, or ask us on WhatsApp.</p>
  </div>
</section>`
  },
  {
    file: "about.html", nav: "About", prio: "0.6",
    title: "About | Haramain Islamic Bazaar, Belgaum",
    desc: "About Haramain Islamic Bazaar, an Islamic items store in Belgaum, Karnataka, offering kurta, Hajj and Umrah essentials, topi, attar, tasbih and more.",
    body: `
<div class="page-title"><div class="wrap"><h1>About us</h1><p>Haramain Islamic Bazaar, Belgaum</p></div></div>
<section class="block">
  <div class="wrap cols">
    <div>
      <h2>Our store</h2>
      <p>Haramain Islamic Bazaar is an Islamic items store in Belgaum, Karnataka. We carry kurta, Hajj and Umrah essentials, topi and caps, perfumes and attar, tasbih, prayer mats, Quran stands and everyday items such as miswak.</p>
      <p>This website shows part of what we stock. Items and availability change, so please message or call us to confirm an item before you visit.</p>
      <a class="btn solid" href="contact.html">Contact us</a>
    </div>
    <div class="panel">
      <h3>What you can find</h3>
      <ul class="list">
        <li>Kurta and pajama</li>
        <li>Ihram and Hajj and Umrah essentials</li>
        <li>Topi and prayer caps</li>
        <li>Attar and perfumes</li>
        <li>Tasbih and prayer mats</li>
        <li>Quran stands, books and miswak</li>
      </ul>
    </div>
  </div>
</section>`
  },
  {
    file: "contact.html", nav: "Contact", prio: "0.8",
    title: "Contact and Location | Haramain Islamic Bazaar, Belgaum",
    desc: "Contact Haramain Islamic Bazaar in Belgaum, Karnataka. Message us on WhatsApp or call to ask about kurta, Hajj and Umrah items, topi, attar and more.",
    body: `
<div class="page-title"><div class="wrap"><h1>Contact and visit</h1><p>Message us on WhatsApp or call to ask about any item.</p></div></div>
<section class="block">
  <div class="wrap cols">
    <div class="panel">
      <h3>Get in touch</h3>
      <p><a class="btn solid" data-wa="Assalamu alaikum, I would like to enquire about an item." href="#">WhatsApp us</a> <a class="btn" data-tel href="#">Call us</a></p>
      <p><strong>Phone:</strong> <span data-site="phone"></span></p>
      <p><strong>Email:</strong> <span data-site="email"></span></p>
      <p><strong>Address:</strong> <span data-site="address"></span><br>Belgaum, Karnataka</p>
      <p><strong>Store hours:</strong> <span data-site="hours"></span></p>
    </div>
    <div class="map" id="map"><p>Map will appear here once the store location is added.</p></div>
  </div>
</section>`
  }
];

const NAV = pages.map(p => ({ href: p.file, label: p.nav }));

function layout(p) {
  const url = DOMAIN + (p.file === "index.html" ? "/" : "/" + p.file);
  const nav = NAV.map(n => `<a href="${n.href}"${n.href === p.file ? ' aria-current="page"' : ""}>${n.label}</a>`).join("");
  const ld = [jsonLd];
  if (p.file !== "index.html") ld.push({
    "@context": "https://schema.org", "@type": "BreadcrumbList",
    itemListElement: [{ "@type": "ListItem", position: 1, name: "Home", item: DOMAIN + "/" }, { "@type": "ListItem", position: 2, name: p.nav, item: url }]
  });
  return `<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>${esc(p.title)}</title>
<meta name="description" content="${esc(p.desc)}">
<link rel="canonical" href="${url}">
<meta name="theme-color" content="#0a0a0a">
<meta property="og:type" content="website">
<meta property="og:site_name" content="${NAME}">
<meta property="og:title" content="${esc(p.title)}">
<meta property="og:description" content="${esc(p.desc)}">
<meta property="og:url" content="${url}">
<meta property="og:image" content="${DOMAIN}/assets/og-image.jpg">
<meta property="og:locale" content="en_IN">
<meta name="twitter:card" content="summary_large_image">
<meta name="twitter:title" content="${esc(p.title)}">
<meta name="twitter:description" content="${esc(p.desc)}">
<meta name="twitter:image" content="${DOMAIN}/assets/og-image.jpg">
<link rel="icon" type="image/png" sizes="32x32" href="assets/favicon-32.png">
<link rel="icon" type="image/png" sizes="192x192" href="assets/favicon-192.png">
<link rel="apple-touch-icon" href="assets/apple-touch-icon.png">
<link rel="preconnect" href="https://fonts.googleapis.com">
<link rel="preconnect" href="https://fonts.gstatic.com" crossorigin>
<link rel="stylesheet" href="https://fonts.googleapis.com/css2?family=Cormorant+Garamond:wght@500;600;700&family=Jost:wght@300;400;500;600&display=swap">
<link rel="stylesheet" href="css/style.css">
${ld.map(o => `<script type="application/ld+json">${JSON.stringify(o)}</script>`).join("\n")}
</head>
<body>
<a class="skip" href="#main">Skip to content</a>
<header class="site-header"><div class="wrap">
  <a class="brand" href="index.html"><img src="assets/haramain-mark.webp" width="31" height="46" alt=""><span>Haramain<small>Islamic Bazaar, Belgaum</small></span></a>
  <button class="menu-btn" aria-expanded="false" aria-controls="nav">Menu</button>
  <nav class="nav" id="nav" aria-label="Main">${nav}</nav>
</div></header>
<main id="main">${p.body}
</main>
<footer class="site-footer"><div class="wrap">
  <div class="foot">
    <div><h3>${NAME}</h3><p>Islamic items store in Belgaum, Karnataka.</p></div>
    <div><h3>Pages</h3><ul>${NAV.map(n => `<li><a href="${n.href}">${n.label}</a></li>`).join("")}</ul></div>
    <div><h3>Contact</h3><ul><li>Phone: <span data-site="phone"></span></li><li>Hours: <span data-site="hours"></span></li><li><a data-wa="Assalamu alaikum" href="#">WhatsApp</a></li></ul></div>
  </div>
  <p class="copy">&copy; <span id="year">2026</span> ${NAME}, Belgaum. Items shown are samples until real products are added.</p>
</div></footer>
<a class="fab" data-wa="Assalamu alaikum, I would like to enquire about an item." href="#" aria-label="Chat on WhatsApp">WhatsApp</a>
<script src="data/site.js"></script>
<script src="data/products.js"></script>
<script src="js/main.js"></script>
</body>
</html>
`;
}

pages.forEach(p => fs.writeFileSync(path.join(root, p.file), layout(p)));
const today = new Date().toISOString().slice(0, 10);
fs.writeFileSync(path.join(root, "sitemap.xml"),
  `<?xml version="1.0" encoding="UTF-8"?>\n<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">\n` +
  pages.map(p => `  <url><loc>${DOMAIN}${p.file === "index.html" ? "/" : "/" + p.file}</loc><lastmod>${today}</lastmod><priority>${p.prio}</priority></url>`).join("\n") + `\n</urlset>\n`);
fs.writeFileSync(path.join(root, "robots.txt"), `User-agent: *\nAllow: /\n\nSitemap: ${DOMAIN}/sitemap.xml\n`);
console.log("built", pages.length, "pages");
