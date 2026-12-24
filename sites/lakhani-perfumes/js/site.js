(function(){
var C=window.LP_CONFIG;
function wa(text){var n=(C.whatsapp||"").replace(/\D/g,"");return n?"https://wa.me/"+n+"?text="+encodeURIComponent(text||"Hello, I would like to enquire about your perfumes."):"contact.html";}
window.LP_wa=wa;
var t=document.querySelector(".menu-btn"),nav=document.querySelector("nav.main");
if(t)t.addEventListener("click",function(){var o=nav.classList.toggle("open");t.setAttribute("aria-expanded",o)});
document.querySelectorAll("[data-wa]").forEach(function(a){a.href=wa(a.getAttribute("data-wa")||undefined)});
document.querySelectorAll("[data-fill]").forEach(function(el){
 var k=el.getAttribute("data-fill"),v=C[k];
 if(v){ if(k==="phone"){el.innerHTML='<a href="tel:'+v.replace(/[^+\d]/g,"")+'">'+v+'</a>'}
  else if(k==="email"){el.innerHTML='<a href="mailto:'+v+'">'+v+'</a>'} else el.textContent=v;}
 else el.innerHTML='<span class="todo">To be added by the owner</span>';
});
document.querySelectorAll("[data-sizes]").forEach(function(box){
 box.innerHTML=C.sizes.map(function(s){return '<div class="card"><h3>'+s.label+'</h3><div class="ml">'+(s.ml?s.ml:'Size to be confirmed')+'</div><div class="pr">'+(s.price||'Price on enquiry')+'</div></div>'}).join("");
});
var f=document.getElementById("featured");
if(f){var by={};window.LP_PRODUCTS.forEach(function(p){by[p.n]=p});
 f.innerHTML=C.featured.map(function(n){return by[n]?window.LP_card(by[n]):""}).join("");}
})();
