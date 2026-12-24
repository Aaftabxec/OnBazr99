/* CATALOGUE. To add a product, copy one line in PRODUCTS and edit it.
   - category: must match an id in CATEGORIES
   - image: path like "assets/products/white-kurta.webp", or "" to show the pattern tile
   - price: a number in rupees (e.g. 1299), or null to show "Price on enquiry"
   - featured: true shows it on the Home page "Featured" row
   - hajj: true shows it in the Hajj and Umrah spotlight
   - sample: true shows a "Sample listing" badge. Remove it for real products.
   Do not state any claim (fabric, origin, guarantee) unless it is true for that item. */

window.CATEGORIES = [
  { id: "kurta",     name: "Kurta",                 blurb: "Kurta and pajama sets for everyday wear, Jumuah and Eid.", icon: "kurta" },
  { id: "hajj-umrah",name: "Hajj and Umrah",        blurb: "Ihram and the essentials for your journey.", icon: "kaaba" },
  { id: "topi",      name: "Topi and Caps",         blurb: "Prayer caps and topis in a range of styles.", icon: "cap" },
  { id: "perfumes",  name: "Perfumes and Attar",    blurb: "Alcohol-free attar and traditional fragrances.", icon: "bottle" },
  { id: "tasbih",    name: "Tasbih",                blurb: "Tasbih in beads of different kinds.", icon: "beads" },
  { id: "prayer",    name: "Prayer Mats",           blurb: "Janamaz for home, travel and the masjid.", icon: "mat" },
  { id: "quran",     name: "Quran and Stands",      blurb: "Quran, rehal stands and books.", icon: "book" },
  { id: "essentials",name: "Miswak and Essentials", blurb: "Miswak and small daily items.", icon: "leaf" }
];

window.PRODUCTS = [
  { id: "p-kurta-1",  name: "Kurta Pajama Set (sample)",   category: "kurta",      price: null, image: "", featured: true,  hajj: false, sample: true, desc: "Sample listing. Replace with a real kurta and add its sizes and colours." },
  { id: "p-kurta-2",  name: "Pathani Suit (sample)",       category: "kurta",      price: null, image: "", featured: false, hajj: false, sample: true, desc: "Sample listing. Replace with a real product." },
  { id: "p-hajj-1",   name: "Ihram Set (sample)",          category: "hajj-umrah", price: null, image: "", featured: true,  hajj: true,  sample: true, desc: "Sample listing. Replace with your ihram set details." },
  { id: "p-hajj-2",   name: "Ihram Belt (sample)",         category: "hajj-umrah", price: null, image: "", featured: false, hajj: true,  sample: true, desc: "Sample listing. Replace with a real product." },
  { id: "p-hajj-3",   name: "Hajj and Umrah Guide Book (sample)", category: "hajj-umrah", price: null, image: "", featured: false, hajj: true, sample: true, desc: "Sample listing. Replace with a real product." },
  { id: "p-hajj-4",   name: "Travel Pouch (sample)",       category: "hajj-umrah", price: null, image: "", featured: false, hajj: true,  sample: true, desc: "Sample listing. Replace with a real product." },
  { id: "p-topi-1",   name: "Prayer Cap (sample)",         category: "topi",       price: null, image: "", featured: true,  hajj: false, sample: true, desc: "Sample listing. Replace with a real topi." },
  { id: "p-topi-2",   name: "Embroidered Topi (sample)",   category: "topi",       price: null, image: "", featured: false, hajj: false, sample: true, desc: "Sample listing. Replace with a real topi." },
  { id: "p-attar-1",  name: "Attar Roll-on (sample)",      category: "perfumes",   price: null, image: "", featured: true,  hajj: false, sample: true, desc: "Sample listing. Replace with a real fragrance and its notes." },
  { id: "p-attar-2",  name: "Oud Perfume (sample)",        category: "perfumes",   price: null, image: "", featured: false, hajj: false, sample: true, desc: "Sample listing. Replace with a real fragrance." },
  { id: "p-tasbih-1", name: "Tasbih (sample)",             category: "tasbih",     price: null, image: "", featured: false, hajj: false, sample: true, desc: "Sample listing. Replace with a real tasbih." },
  { id: "p-mat-1",    name: "Janamaz Prayer Mat (sample)", category: "prayer",     price: null, image: "", featured: true,  hajj: false, sample: true, desc: "Sample listing. Replace with a real prayer mat." },
  { id: "p-quran-1",  name: "Rehal Quran Stand (sample)",  category: "quran",      price: null, image: "", featured: false, hajj: false, sample: true, desc: "Sample listing. Replace with a real stand." },
  { id: "p-misc-1",   name: "Miswak (sample)",             category: "essentials", price: null, image: "", featured: false, hajj: false, sample: true, desc: "Sample listing. Replace with a real product." }
];
