// Usage: node tools/build-seo.mjs
// Reads siteUrl from data/config.js, rewrites the base URL in every HTML file, and regenerates sitemap.xml and robots.txt.
import fs from 'fs';
const cfg = new Function('window', fs.readFileSync('data/config.js','utf8') + ';return window.LP_CONFIG')({});
const base = cfg.siteUrl.replace(/\/$/, '');
const pages = ['index.html','collection.html','about.html','contact.html'];
const old = fs.readFileSync('index.html','utf8').match(/rel="canonical" href="(.*?)\/"/)[1];
for (const f of fs.readdirSync('.').filter(x => x.endsWith('.html'))) {
  fs.writeFileSync(f, fs.readFileSync(f,'utf8').split(old).join(base));
}
const today = new Date().toISOString().slice(0,10);
fs.writeFileSync('sitemap.xml', '<?xml version="1.0" encoding="UTF-8"?>\n<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">\n' +
  pages.map(p => `  <url><loc>${base}/${p==='index.html'?'':p}</loc><lastmod>${fs.statSync(p).mtime.toISOString().slice(0,10)}</lastmod></url>`).join('\n') + '\n</urlset>\n');
fs.writeFileSync('robots.txt', `User-agent: *\nAllow: /\n\nSitemap: ${base}/sitemap.xml\n`);
console.log('SEO files built for', base);
