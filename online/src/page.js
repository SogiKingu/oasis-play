// The phone's page (/p#CODE from the QR code, or / and the 8 letters typed): sign in, a new account, a forgotten password. Arabic and
// English, by the phone's language. The key is made from the password here, on the phone; the password itself is never sent.
const Html = String.raw`<!doctype html><html lang="ar" dir="rtl"><head><meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1"><meta name="robots" content="noindex"><meta name="referrer" content="no-referrer"><title>Oasis Play</title>
<style nonce="NONCE">
:root{color-scheme:dark light;--bg:#15171d;--card:#1d2029;--ink:#f4f1ec;--dim:#b9b2a8;--line:#ffffff1f;--sand:#e8b878;--on:#1a1206;--bad:#ff8a5c}
@media(prefers-color-scheme:light){:root{--bg:#f4f1ec;--card:#fff;--ink:#1a1d25;--dim:#4a443d;--line:#0000001f;--sand:#d99a4e;--bad:#b4471b}}
*{box-sizing:border-box}body{margin:0;background:var(--bg);color:var(--ink);font:17px/1.55 system-ui,"Segoe UI",sans-serif;min-height:100dvh;display:grid;place-items:center;padding:20px}
main{width:100%;max-width:420px}h1{font-size:26px;line-height:1.3;margin:0 0 6px}p{margin:0 0 16px;color:var(--dim)}
.dev{background:var(--card);border:1px solid var(--line);border-radius:14px;padding:12px 16px;margin:0 0 18px}.dev b{color:var(--ink);unicode-bidi:isolate}
label{display:block;margin:0 0 14px;font-size:15px;color:var(--dim)}input{display:block;width:100%;margin-top:6px;padding:14px;border-radius:12px;border:1px solid var(--line);background:var(--card);color:var(--ink);font:inherit;font-size:18px;direction:ltr}
input:focus,button:focus-visible{outline:2px solid var(--sand);outline-offset:2px}
button{width:100%;padding:14px;border-radius:999px;border:0;background:var(--sand);color:var(--on);font:inherit;font-weight:700;margin:4px 0 10px;cursor:pointer}
button.b{background:none;color:var(--ink);border:1px solid var(--line);font-weight:500}button:disabled{opacity:.6}
.bad{color:var(--bad);min-height:26px;margin:0 0 6px}.code{direction:ltr;text-align:center;font:700 22px ui-monospace,Consolas,monospace;letter-spacing:1px;background:var(--card);border:1px dashed var(--sand);border-radius:14px;padding:16px;margin:0 0 14px;user-select:all;overflow-wrap:anywhere}
[hidden]{display:none!important}
</style></head><body><main id="m"></main>
<script nonce="NONCE">
const ar=!/^en/i.test(navigator.language||"ar"),T=(a,e)=>ar?a:e,$=(t,p={},...k)=>{const e=Object.assign(document.createElement(t),p);e.append(...k);return e},m=document.getElementById("m");
document.documentElement.lang=ar?"ar":"en";document.documentElement.dir=ar?"rtl":"ltr";
const Why={taken:T("هاليوزر مأخوذ. جرّب غيره","That username is taken. Try another"),wrong:T("اليوزر أو كلمة السر غلط","Wrong username or password"),wait:T("محاولات كثيرة. انتظر شوي وجرّب","Too many tries. Wait a little and try again"),name:T("اليوزر من 3 إلى 16: حروف إنجليزية وأرقام و _","A username is 3 to 16 letters, numbers or _"),old:T("الرمز انتهى. طلّع رمز جديد من الشاشة","That code is over. Get a new one on the screen"),short:T("كلمة السر 8 خانات أو أكثر","The password needs 8 characters or more"),net:T("ما قدرت أوصل. تأكد من الإنترنت","Couldn't connect. Check the internet"),rec:T("اليوزر أو رمز الاسترجاع غلط","Wrong username or recovery code")};
async function key(name,pass){const k=await crypto.subtle.importKey("raw",new TextEncoder().encode(pass),"PBKDF2",false,["deriveBits"]);const b=await crypto.subtle.deriveBits({name:"PBKDF2",hash:"SHA-256",iterations:600000,salt:new TextEncoder().encode("oasis-play|"+name.trim().toLowerCase())},k,256);return[...new Uint8Array(b)].map(x=>x.toString(16).padStart(2,"0")).join("")}
let code="",dev=null;
const clean=s=>s.toUpperCase().replace(/[IL]/g,"1").replace(/O/g,"0").replace(/U/g,"V").replace(/[^0-9A-Z]/g,"");
const head=(h,p)=>[$("h1",{textContent:h}),$("p",{textContent:p})];
function devBox(){const b=$("b",{textContent:dev.device});return $("p",{className:"dev"},T("بتدخل على جهاز ","You are signing in on "),b,dev.guest?T("، كضيف: يطلع حسابك لما ينقفل Oasis Play هناك",", as a guest: you are signed out when Oasis Play closes there"):T("، ويبقى حسابك فيه",", and stay signed in there"))}
function ask(why){const i=$("input",{autocomplete:"off",autocapitalize:"characters",maxLength:12,id:"c"}),bad=$("p",{className:"bad",role:"alert",textContent:why||""});
 const f=$("form",{},$("label",{},T("الرمز اللي على الشاشة","The code on the screen"),i),bad,$("button",{textContent:T("كمّل","Continue")}));
 f.onsubmit=e=>{e.preventDefault();code=clean(i.value);look()};m.replaceChildren(...head("Oasis Play",T("اكتب الرمز اللي طلع لك على شاشة اللعب.","Type the code shown on the game's screen.")),f);i.focus()}
async function look(){if(code.length!==8)return ask(code?Why.old:"");try{const r=await fetch("/v1/pair/"+code);if(!r.ok)return ask((await r.json()).why==="wait"?Why.wait:Why.old);dev=await r.json();sign("login")}catch{ask(Why.net)}}
function sign(kind){const isNew=kind==="signup",rec=kind==="recover";
 const n=$("input",{name:"username",autocomplete:"username",autocapitalize:"none",spellcheck:false,maxLength:16,required:true}),p=$("input",{name:"password",type:"password",autocomplete:isNew||rec?"new-password":"current-password",required:true,maxLength:128}),r=$("input",{name:"recovery",autocomplete:"off",autocapitalize:"characters",maxLength:30}),bad=$("p",{className:"bad",role:"alert"});
 const go=$("button",{textContent:isNew?T("سوّ الحساب وادخل","Create it and sign in"):rec?T("غيّر كلمة السر وادخل","Set it and sign in"):T("ادخل","Sign in")});
 const f=$("form",{},$("label",{},T("اليوزر","Username"),n),...(rec?[$("label",{},T("رمز الاسترجاع","Recovery code"),r)]:[]),$("label",{},isNew||rec?T("كلمة سر جديدة، 8 خانات أو أكثر","A new password, 8 characters or more"):T("كلمة السر","Password"),p),bad,go);
 f.onsubmit=async e=>{e.preventDefault();if(!/^[a-z0-9_]{3,16}$/i.test(n.value.trim()))return bad.textContent=Why.name;if(p.value.length<8&&(isNew||rec))return bad.textContent=Why.short;
  go.disabled=true;bad.textContent="";try{const q=await fetch("/v1/"+kind,{method:"POST",headers:{"Content-Type":"application/json"},body:JSON.stringify({name:n.value.trim(),key:await key(n.value,p.value),pair:code,recovery:r.value})}),a=await q.json();
   if(q.ok)return done(a);if(a.why==="old")return ask(Why.old);bad.textContent=rec&&a.why==="wrong"?Why.rec:Why[a.why]||Why.net}catch{bad.textContent=Why.net}go.disabled=false};
 const other=(k,t)=>{const b=$("button",{className:"b",type:"button",textContent:t});b.onclick=()=>sign(k);return b};
 m.replaceChildren(...head(isNew?T("حساب جديد","New account"):rec?T("نسيت كلمة السر","Forgotten password"):T("سجّل دخولك","Sign in"),isNew?T("اليوزر يشوفه أصدقاؤك. لا تحط اسمك الكامل ولا رقمك.","Friends see your username. Don't use your full name or your number."):T("كلمة السر تبقى في جوالك وما تنرسل.","Your password stays on your phone and is never sent.")),devBox(),f,...(isNew||rec?[other("login",T("عندي حساب","I have an account"))]:[other("signup",T("سوّ حساب جديد","Create an account")),other("recover",T("نسيت كلمة السر","I forgot my password"))]));n.focus()}
function done(a){const k=head(T("دخلت، "+a.name,"You are in, "+a.name),T("ارجع للشاشة وكمّل من هناك.","Go back to the screen and carry on there."));
 if(!a.recovery)return m.replaceChildren(...k);const c=a.recovery.match(/.{5}/g).join("-"),b=$("button",{textContent:T("انسخ الرمز","Copy the code")});
 b.onclick=async()=>{try{await navigator.clipboard.writeText(c);b.textContent=T("انتسخ","Copied")}catch{}};
 m.replaceChildren(k[0],$("p",{textContent:T("احفظ رمز الاسترجاع هذا في مكان آمن. ما فيه إيميل مع الحساب، فلو نسيت كلمة السر ما ترجع إلا فيه، وما راح يطلع مرة ثانية.","Keep this recovery code somewhere safe. The account has no email, so it is the only way back if you forget your password, and it is shown only once.")}),$("div",{className:"code",textContent:c}),b,k[1])}
code=clean(location.hash.slice(1));if(code)history.replaceState(null,"",location.pathname);look();
</script></body></html>`;
export function page() {
  const nonce = btoa(String.fromCharCode(...crypto.getRandomValues(new Uint8Array(12))));
  return new Response(Html.replaceAll("NONCE", nonce), { headers: {
    "Content-Type": "text/html; charset=utf-8", "Cache-Control": "no-store", "Referrer-Policy": "no-referrer", "X-Content-Type-Options": "nosniff", "X-Frame-Options": "DENY",
    "Strict-Transport-Security": "max-age=31536000",
    "Content-Security-Policy": `default-src 'none'; script-src 'nonce-${nonce}'; style-src 'nonce-${nonce}'; connect-src 'self'; form-action 'none'; base-uri 'none'; frame-ancestors 'none'` } });
}
