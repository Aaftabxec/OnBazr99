(function(){
var P=window.LP_PRODUCTS,C=window.LP_CONFIG,CATS=window.LP_CATEGORIES;
function esc(s){return String(s).replace(/[&<>"]/g,function(c){return{"&":"&amp;","<":"&lt;",">":"&gt;",'"':"&quot;"}[c]})}
function bottle(){return '<svg viewBox="0 0 56 86" aria-hidden="true"><defs><linearGradient id="g" x1="0" x2="1"><stop offset="0" stop-color="#a77a10"/><stop offset=".5" stop-color="#f3d77a"/><stop offset="1" stop-color="#a77a10"/></linearGradient></defs><rect x="22" y="4" width="12" height="10" rx="2" fill="url(#g)"/><rect x="25" y="14" width="6" height="8" fill="#a77a10"/><path d="M14 30q0-8 8-8h12q8 0 8 8v44q0 8-8 8H22q-8 0-8-8z" fill="#0b1c4a" stroke="url(#g)" stroke-width="2"/><rect x="19" y="40" width="18" height="24" rx="3" fill="none" stroke="#d9a826" stroke-opacity=".7"/><circle cx="28" cy="52" r="3" fill="#2d7be0"/></svg>'}
window.LP_card=function(p){return '<button class="prod" type="button" data-n="'+esc(p.n)+'">'+bottle()+'<span class="nm">'+esc(p.n)+'</span><span class="tags">'+p.c.map(function(c){return '<span class="tag">'+esc(c)+'</span>'}).join("")+'</span></button>'};
var dlg=document.getElementById("dlg");
function open(n){
 var p=P.filter(function(x){return x.n===n})[0];if(!p||!dlg)return;
 var rows=C.sizes.map(function(s,i){var pr=(p.p&&p.p[i])||s.price||"Enquire";return '<tr><td>'+esc(s.label)+(s.ml?' ('+esc(s.ml)+')':'')+'</td><td>'+esc(pr)+'</td></tr>'}).join("");
 dlg.innerHTML='<button class="x" aria-label="Close" type="button">&times;</button><h2>'+esc(p.n)+'</h2><div class="tags" style="justify-content:flex-start">'+p.c.map(function(c){return '<span class="tag">'+esc(c)+'</span>'}).join("")+'</div><p class="note">'+(p.d?esc(p.d):'Description and scent notes coming soon.')+'</p><table>'+rows+'</table><a class="btn wa" href="'+window.LP_wa("Hello, I would like to enquire about "+p.n+" (pure oil perfume).")+'">Enquire on WhatsApp</a>';
 dlg.querySelector(".x").onclick=function(){dlg.close()};
 dlg.showModal();
}
document.addEventListener("click",function(e){var b=e.target.closest&&e.target.closest(".prod");if(b)open(b.getAttribute("data-n"));if(e.target===dlg)dlg.close()});
var grid=document.getElementById("grid");if(!grid)return;
var q=document.getElementById("q"),chips=document.getElementById("chips"),count=document.getElementById("count"),cat="All";
var present=CATS.filter(function(c){return P.some(function(p){return p.c.indexOf(c)>-1})});
chips.innerHTML=["All"].concat(present).map(function(c){return '<button class="chip" type="button" aria-pressed="'+(c==="All")+'" data-c="'+c+'">'+c+'</button>'}).join("");
function render(){
 var s=q.value.trim().toLowerCase();
 var L=P.filter(function(p){return(cat==="All"||p.c.indexOf(cat)>-1)&&(!s||p.n.toLowerCase().indexOf(s)>-1)}).sort(function(a,b){return a.n.localeCompare(b.n)});
 grid.innerHTML=L.map(window.LP_card).join("")||'<p class="empty" style="grid-column:1/-1">No perfume found. Ask us on WhatsApp, we may have it.</p>';
 count.textContent=L.length+" of "+P.length+" fragrances";
}
chips.addEventListener("click",function(e){var b=e.target.closest(".chip");if(!b)return;cat=b.getAttribute("data-c");chips.querySelectorAll(".chip").forEach(function(x){x.setAttribute("aria-pressed",x===b)});render()});
q.addEventListener("input",render);
var h=location.hash.match(/cat=([^&]+)/);if(h){var c=decodeURIComponent(h[1]);if(present.indexOf(c)>-1){cat=c;chips.querySelectorAll(".chip").forEach(function(x){x.setAttribute("aria-pressed",x.getAttribute("data-c")===c)})}}
render();
})();
