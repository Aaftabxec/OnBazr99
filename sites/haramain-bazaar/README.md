# Haramain Islamic Bazaar, Belgaum

Static product-display site (plain HTML, CSS, JS). No backend, no checkout. Enquiries go through WhatsApp or phone.

## Run locally
    python -m http.server 5183
Then open http://localhost:5183/

## Edit content
- `data/site.js`: phone, WhatsApp number, address, map, hours (empty = shows "To be added").
- `data/products.js`: categories and products. Add one line per product. Remove `sample: true` for real items.
- Product photos: put in `assets/products/` and set `image` in the product line.

## Pages and SEO
HTML pages are generated so header, footer and SEO tags stay identical:

    node scripts/build-pages.js

This also writes `sitemap.xml` and `robots.txt`. Set the real domain in `DOMAIN` at the top of `scripts/build-pages.js` (currently a placeholder) and add phone, street address and hours to the LocalBusiness JSON-LD there.

Branch workflow: work on `Dev`; do not merge to `master` without the owner's instruction.
