using System.Text.Json;

namespace OnBazr.Application.Sites;

/// <summary>The cart and checkout that get added to a shop's page when it lists products and orders are on.</summary>
internal static class CartKit
{
    public const string Markup = """
<button type="button" id="cart-open" class="cart-open" aria-haspopup="dialog">Cart (<span id="cart-count">0</span>)</button>
<div id="cart" class="cart-overlay" hidden>
<div class="cart-box" role="dialog" aria-modal="true" aria-labelledby="cart-title">
<button type="button" id="cart-close" class="cart-x" aria-label="Close">&times;</button>
<h2 id="cart-title">Your cart</h2>
<div id="cart-view">
<ul id="cart-items" class="cart-items"></ul>
<p id="cart-empty">Your cart is empty. Add something from the products.</p>
<p id="cart-total" class="cart-total" hidden></p>
<form id="cart-form" novalidate>
<label>Your name<input id="o-name" maxlength="80" autocomplete="name" required></label>
<label>Phone number<input id="o-phone" maxlength="20" inputmode="tel" autocomplete="tel" required></label>
<label>Address for delivery (optional)<textarea id="o-address" maxlength="300" rows="2" autocomplete="street-address"></textarea></label>
<label>Note for the shop (optional)<textarea id="o-note" maxlength="300" rows="2"></textarea></label>
<p class="cart-pay">You pay the shop directly, at the shop or on delivery. Nothing is charged online.</p>
<p id="cart-error" class="cart-error" role="alert" hidden></p>
<button type="submit" id="cart-submit" class="btn">Place order</button>
</form>
</div>
<div id="cart-done" hidden>
<p class="cart-ok" id="cart-done-text"></p>
<p><a id="cart-wa" class="btn" href="#" rel="noopener" hidden>Message the shop on WhatsApp</a></p>
<button type="button" id="cart-done-close" class="btn">Keep shopping</button>
</div>
</div>
</div>
""";

    public const string Css = """
.buy{display:flex;gap:8px;margin-top:10px;flex-wrap:wrap}
.buy button{font:inherit;font-weight:600;padding:8px 14px;border-radius:999px;cursor:pointer;border:1px solid var(--accent);background:var(--accent);color:var(--accent-ink)}
.buy button.add{background:transparent;color:var(--accent)}
.cart-open{position:fixed;right:16px;bottom:16px;z-index:50;font:inherit;font-weight:700;padding:12px 20px;border-radius:999px;border:0;cursor:pointer;background:var(--accent);color:var(--accent-ink);box-shadow:0 6px 20px rgba(0,0,0,.25)}
.cart-overlay{position:fixed;inset:0;z-index:60;background:rgba(0,0,0,.5);display:flex;align-items:flex-end;justify-content:center}
.cart-overlay[hidden]{display:none}
.cart-box{position:relative;background:var(--bg);color:var(--ink);width:100%;max-width:520px;max-height:92vh;overflow:auto;padding:20px;border-radius:16px 16px 0 0}
@media(min-width:600px){.cart-overlay{align-items:center}.cart-box{border-radius:16px}}
.cart-x{position:absolute;right:10px;top:6px;font-size:1.8rem;line-height:1;background:none;border:0;cursor:pointer;color:var(--ink)}
.cart-items{list-style:none;padding:0;margin:0 0 8px}
.cart-items li{display:flex;gap:10px;align-items:center;justify-content:space-between;padding:8px 0;border-bottom:1px solid color-mix(in srgb,var(--ink) 12%,transparent)}
.cart-items .ci-name{flex:1;font-weight:600}
.cart-items .ci-price{display:block;font-weight:400;color:var(--muted);font-size:.9rem}
.cart-items button{font:inherit;min-width:32px;height:32px;border-radius:8px;border:1px solid color-mix(in srgb,var(--ink) 25%,transparent);background:var(--surface);color:var(--ink);cursor:pointer}
.cart-total{font-weight:700}
#cart-form label{display:block;margin:10px 0;font-weight:600}
#cart-form input,#cart-form textarea{display:block;width:100%;margin-top:4px;font:inherit;padding:9px 10px;border-radius:8px;border:1px solid color-mix(in srgb,var(--ink) 25%,transparent);background:var(--surface);color:var(--ink)}
.cart-pay{color:var(--muted);font-size:.92rem}
.cart-error{color:#b3261e;font-weight:600}
.cart-ok{font-weight:700;font-size:1.1rem}
""";

    private const string Script = """
(function(){
var SHOP=__SHOP__,WA=__WA__,KEY="onbazr-cart-"+SHOP,cart=[];
var preview=location.protocol==="about:";
try{cart=JSON.parse(localStorage.getItem(KEY)||"[]");if(!Array.isArray(cart))cart=[]}catch(e){cart=[]}
function $(id){return document.getElementById(id)}
function save(){try{localStorage.setItem(KEY,JSON.stringify(cart))}catch(e){}}
function paise(t){if(!t)return null;var m=String(t).match(/\d[\d,]*(?:\.\d{1,2})?/g);if(!m||m.length!==1)return null;var n=parseFloat(m[0].replace(/,/g,""));return n>0?Math.round(n*100):null}
function rs(p){return "Rs "+(p/100).toLocaleString("en-IN",{maximumFractionDigits:2})}
function render(){
 var n=0,total=0,known=true,ul=$("cart-items");ul.textContent="";
 cart.forEach(function(it,i){
  n+=it.qty;var p=paise(it.price);if(p===null)known=false;else total+=p*it.qty;
  var li=document.createElement("li"),nm=document.createElement("span");nm.className="ci-name";nm.textContent=it.name;
  if(it.price){var pr=document.createElement("span");pr.className="ci-price";pr.textContent=it.price;nm.appendChild(pr)}
  function b(label,aria,fn){var x=document.createElement("button");x.type="button";x.textContent=label;x.setAttribute("aria-label",aria+" "+it.name);x.onclick=fn;return x}
  var q=document.createElement("span");q.textContent=it.qty;q.style.minWidth="1.5em";q.style.textAlign="center";
  li.appendChild(nm);
  li.appendChild(b("\u2212","Fewer",function(){it.qty--;if(it.qty<1)cart.splice(i,1);save();render()}));
  li.appendChild(q);
  li.appendChild(b("+","More",function(){if(it.qty<20){it.qty++;save();render()}}));
  li.appendChild(b("\u00d7","Remove",function(){cart.splice(i,1);save();render()}));
  ul.appendChild(li)});
 $("cart-count").textContent=n;$("cart-empty").hidden=cart.length>0;$("cart-form").hidden=cart.length===0;
 var t=$("cart-total");t.hidden=cart.length===0||!known;if(known&&cart.length)t.textContent="Total about "+rs(total)+". The shop confirms the final price."}
function add(li){
 var name=li.getAttribute("data-name"),price=li.getAttribute("data-price")||"";
 var f=cart.filter(function(c){return c.name===name})[0];
 if(f){if(f.qty<20)f.qty++}else{if(cart.length>=30){alert("A cart can hold up to 30 different products.");return false}cart.push({name:name,price:price,qty:1})}
 save();render();return true}
function open(){$("cart-view").hidden=false;$("cart-done").hidden=true;$("cart-error").hidden=true;$("cart").hidden=false;render();(cart.length?$("o-name"):$("cart-close")).focus()}
function close(){$("cart").hidden=true;$("cart-open").focus()}
document.addEventListener("click",function(e){
 var t=e.target;if(!t.closest)return;var li=t.closest("li.product");if(!li)return;
 if(t.classList.contains("add")){if(add(li)){t.textContent="Added \u2713";setTimeout(function(){t.textContent="Add to cart"},1200)}}
 else if(t.classList.contains("buynow")){if(add(li))open()}});
$("cart-open").onclick=open;$("cart-close").onclick=close;$("cart-done-close").onclick=close;
$("cart").addEventListener("click",function(e){if(e.target===$("cart"))close()});
document.addEventListener("keydown",function(e){if(e.key==="Escape"&&!$("cart").hidden)close()});
$("cart-form").addEventListener("submit",function(e){
 e.preventDefault();var err=$("cart-error"),btn=$("cart-submit");err.hidden=true;
 function fail(m){err.textContent=m;err.hidden=false}
 if(preview){fail("This is only a preview. Orders work on your live website.");return}
 var name=$("o-name").value.trim(),phone=$("o-phone").value.trim();
 if(!name){fail("Please enter your name.");return}
 if(phone.replace(/\D/g,"").length<7){fail("Please enter a phone number the shop can call.");return}
 btn.disabled=true;btn.textContent="Placing order\u2026";
 fetch("/api/sites/"+encodeURIComponent(SHOP)+"/orders",{method:"POST",headers:{"Content-Type":"application/json"},
  body:JSON.stringify({name:name,phone:phone,address:$("o-address").value,note:$("o-note").value,
   items:cart.map(function(c){return{name:c.name,quantity:c.qty}})})})
 .then(function(r){return r.json().catch(function(){return{}}).then(function(j){return{ok:r.ok,j:j}})})
 .then(function(x){
  btn.disabled=false;btn.textContent="Place order";
  if(!x.ok){fail(x.j.detail||x.j.title||"We could not place your order. Please try again.");return}
  var ref=x.j.reference;cart=[];save();render();
  $("cart-view").hidden=true;$("cart-done").hidden=false;
  $("cart-done-text").textContent="Thank you! Your order "+ref+" has been sent to "+x.j.shopName+". They will call you on "+phone+" to confirm. Please pay the shop directly.";
  var wa=$("cart-wa");if(WA){wa.href="https://wa.me/"+WA+"?text="+encodeURIComponent("Hello, I placed order "+ref+" on your website.");wa.hidden=false}})
 .catch(function(){btn.disabled=false;btn.textContent="Place order";fail("We could not reach the shop. Check your internet and try again.")})});
render();
})();
""";

    /// <summary>The script with this shop's address and WhatsApp number put in as safe JavaScript strings.</summary>
    public static string ScriptFor(string shop, string whatsAppDigits) =>
        Script.Replace("__SHOP__", Quote(shop)).Replace("__WA__", Quote(whatsAppDigits));

    private static string Quote(string s) => JsonSerializer.Serialize(s).Replace("<", "\\u003c");
}
