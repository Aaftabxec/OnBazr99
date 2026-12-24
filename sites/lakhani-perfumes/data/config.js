/* ONE FILE for the details that change. Edit here, then run: node tools/build-seo.mjs
   Empty values show as "coming soon" on the site. */
window.LP_CONFIG = {
  brand: "Lakhani Perfumes",
  siteUrl: "https://www.example.com",   // TODO owner: real domain (no trailing slash)
  whatsapp: "",                         // TODO owner: digits only with country code, e.g. 91XXXXXXXXXX
  phone: "",                            // TODO owner: e.g. +91 XXXXX XXXXX
  email: "",
  address: "",                          // TODO owner: shop address
  hours: "",                            // TODO owner: opening hours
  mapUrl: "",
  instagram: "",
  // Three bottle sizes shown on every product. Fill ml and price (e.g. "Rs 500"); empty price shows "Enquire".
  sizes: [
    { label: "Small bottle",  ml: "", price: "" },
    { label: "Medium bottle", ml: "", price: "" },
    { label: "Large bottle",  ml: "", price: "" }
  ],
  // Names shown on the home page (must match names in products.js exactly)
  featured: ["Black Bloom", "Creed Aventus", "Shanaya", "Zamzam", "Musk Tahara", "Royal Prophecy", "Eternal Oud", "Amir Al Oud"]
};
