// The service's own test: node test.mjs [http://127.0.0.1:8788] (npm run dev first). Made-up players, a new name each run.
// Node's WebSocket sends no headers, so the line is opened by hand (enough of the protocol for a test).
import net from "node:net"; import tls from "node:tls"; import { randomBytes, createHash } from "node:crypto";
const base = process.argv[2] ?? "http://127.0.0.1:8788", U = new URL(base), run = Date.now().toString(36).slice(-6);
let fail = 0, n = 0; const ok = (what, good, more = "") => { n++; if (!good) fail++; console.log((good ? "OK    " : "FAIL  ") + what + (good ? "" : "  " + more)); };
const key = p => createHash("sha256").update(p).digest("hex"), wait = ms => new Promise(r => setTimeout(r, ms));
let ipNo = 1; const ip = () => `203.0.113.${ipNo++ % 250}`;   // (the local service takes the address given: every call from another place)
const post = async (path, body, h = {}) => { const r = await fetch(base + path, { method: "POST", headers: { "Content-Type": "application/json", "CF-Connecting-IP": ip(), ...h }, body: JSON.stringify(body) }); return { code: r.status, ...(await r.json()) }; };
function line(path, token) {
  return new Promise((yes, no) => {
    const s = (U.protocol === "https:" ? tls : net).connect({ host: U.hostname, port: U.port || (U.protocol === "https:" ? 443 : 80), servername: U.hostname }), got = []; let up = false, buf = Buffer.alloc(0), r = 0, over = null;
    const o = { got, get closed() { return over; }, raw(t) { const b = Buffer.from(t), m = randomBytes(4), h = b.length < 126 ? Buffer.from([0x81, 0x80 | b.length]) : Buffer.from([0x81, 0xfe, b.length >> 8, b.length & 255]); s.write(Buffer.concat([h, m, Buffer.from(b.map((x, i) => x ^ m[i & 3]))])); },
      async do(x) { const id = ++r; this.raw(JSON.stringify({ ...x, r: id })); const a = await this.until(m => m.t === "done" && m.r === id); return a; },
      async until(f, ms = 4000) { const end = Date.now() + ms; while (Date.now() < end) { const i = got.findIndex(f); if (i >= 0) return got.splice(i, 1)[0]; await wait(15); } return null; }, end() { s.destroy(); } };
    s.on("connect", () => {}).on("error", no).on("close", () => { over ??= "gone"; });
    s.write(`GET ${path} HTTP/1.1\r\nHost: ${U.host}\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nCF-Connecting-IP: ${ip()}\r\nSec-WebSocket-Version: 13\r\nSec-WebSocket-Key: ${randomBytes(16).toString("base64")}\r\n${token ? `Authorization: Bearer ${token}\r\n` : ""}\r\n`);
    s.on("data", d => {
      buf = Buffer.concat([buf, d]);
      if (!up) { const i = buf.indexOf("\r\n\r\n"); if (i < 0) return; const st = +buf.toString("latin1", 9, 12); buf = buf.subarray(i + 4); if (st !== 101) { s.destroy(); return yes({ refused: st, end() { } }); } up = true; yes(o); }
      while (buf.length >= 2) { let l = buf[1] & 127, p = 2; if (l === 126) { if (buf.length < 4) return; l = buf.readUInt16BE(2); p = 4; } if (buf.length < p + l) return; const op = buf[0] & 15, b = buf.subarray(p, p + l); buf = buf.subarray(p + l); if (op === 8) over = b.length >= 2 ? b.readUInt16BE(0) : 1000; else if (op === 1) { const t = b.toString(); got.push(t === "pong" ? { t: "pong" } : JSON.parse(t)); } }
    });
  });
}
const A = "Faisal_" + run, B = "sara_" + run, C = "omar_" + run, a = A.toLowerCase();
// accounts
const s1 = await post("/v1/signup", { name: A, key: key("one"), device: "PC\u202Eabc\n1" }); ok("a new account", s1.token?.startsWith(a + ".") && s1.recovery?.length === 20, JSON.stringify(s1));
ok("the same name again, in capitals: taken", (await post("/v1/signup", { name: A.toUpperCase(), key: key("x") })).why === "taken");
for (const bad of ["ab", "a b c", "فيصل", "x".repeat(17), "admin", "", null]) ok(`no such username: ${JSON.stringify(bad)}`, (await post("/v1/signup", { name: bad, key: key("x") })).why === "name");
ok("a password itself is refused", (await post("/v1/signup", { name: "zz_" + run, key: "hello" })).why === "key");
ok("wrong password", (await post("/v1/login", { name: A, key: key("two") })).why === "wrong");
ok("nobody has that name: the same answer", (await post("/v1/login", { name: "nobody_" + run, key: key("two") })).why === "wrong");
ok("a page of another site is refused", (await post("/v1/login", { name: A, key: key("one") }, { Origin: "https://evil.example" })).code === 403);
const s2 = await post("/v1/login", { name: A, key: key("one"), device: "ROG" }); ok("a second device", !!s2.token && s2.token !== s1.token);
const sb = await post("/v1/signup", { name: B, key: key("b"), device: "Sara PC" }), sc = await post("/v1/signup", { name: C, key: key("c"), device: "Omar PC" });
ok("a line with a made-up key is refused", (await line("/v1/line", a + "." + "0".repeat(64))).refused === 401);
ok("a line with no key is refused", (await line("/v1/line")).refused === 401);
const l1 = await line("/v1/line", s1.token), l2 = await line("/v1/line", s2.token), lb = await line("/v1/line", sb.token);
let h = await l1.until(m => m.t === "hello"); ok("hello: my name, no friends", h?.me.shown === A && h.friends.length === 0); await l2.until(m => m.t === "hello"); await lb.until(m => m.t === "hello");
l1.raw("ping"); ok("still there?", !!(await l1.until(m => m.t === "pong")));
// friends
ok("a friend nobody has", (await l1.do({ t: "add", name: "nobody_" + run })).why === "nobody"); ok("myself", (await l1.do({ t: "add", name: A })).why === "self");
ok("asked", (await l1.do({ t: "add", name: B })).why === undefined);
ok("she sees who asks", (await lb.until(m => m.t === "asked"))?.shown === A); ok("my other device sees it too", !!(await l2.until(m => m.t === "asking")));
ok("not friends yet: no invite", (await l1.do({ t: "invite", name: B, code: "0".repeat(20), g: {} })).why === "notfriend");
ok("she accepts", (await lb.do({ t: "accept", name: A })).why === undefined);
ok("both are friends", !!(await l1.until(m => m.t === "added")) && !!(await lb.until(m => m.t === "added")));
ok("she sees me online", (await lb.until(m => m.t === "friend" && m.s === "on")) !== null); ok("I see her online", (await l1.until(m => m.t === "friend" && m.name === B && m.s === "on")) !== null);
await l1.do({ t: "status", s: "play", g: { name: "Metal\nSlug \u202EX", sys: "psx" } });
let f = await lb.until(m => m.t === "friend" && m.s === "play"); ok("she sees the game, its name on one line with no tricks", f?.g.name === "Metal Slug X", JSON.stringify(f));
await l1.do({ t: "mode", m: "auto", shareGame: false }); f = await lb.until(m => m.t === "friend"); ok("the game's name hidden", f?.s === "play" && !f.g);
await l1.do({ t: "mode", m: "hidden" }); ok("hidden: she sees me away from it all", (await lb.until(m => m.t === "friend"))?.s === "off");
await l1.do({ t: "mode", m: "busy", shareGame: true }); ok("busy", (await lb.until(m => m.t === "friend"))?.s === "busy"); ok("busy: no invites", (await lb.do({ t: "invite", name: A, code: "0".repeat(20), g: {} })).why === "busy");
await l1.do({ t: "mode", m: "auto" }); await l1.do({ t: "status", s: "on" }); await lb.until(m => m.t === "friend" && m.s === "on");
// invites
let inv = await lb.do({ t: "invite", name: A, code: "ABCDE-FGH0J-KMNPQ-RSTVW", g: { name: "Sonic", sys: "megadrive", key: "k1" } }); ok("an invite", inv.id?.length === 12, JSON.stringify(inv));
let i1 = await l1.until(m => m.t === "invite"), i2 = await l2.until(m => m.t === "invite"); ok("on both my devices, with the code", i1?.code === "ABCDEFGH0JKMNPQRSTVW" && i2?.g.name === "Sonic" && i1.shown === B);
const l4 = await line("/v1/line", s2.token); ok("a device opened now gets it too", (await l4.until(m => m.t === "hello"))?.invites.length === 1); l4.end();
ok("taken on one", (await l1.do({ t: "answer", id: i1.id, yes: true })).why === undefined); ok("gone from the other", (await l2.until(m => m.t === "invite-gone"))?.id === i1.id); ok("she knows", (await lb.until(m => m.t === "answer"))?.yes === true);
ok("not twice", (await l2.do({ t: "answer", id: i1.id, yes: true })).why === "late");
inv = await lb.do({ t: "invite", name: A, code: "0".repeat(20), g: { name: "x" } }); await l1.until(m => m.t === "invite"); await lb.do({ t: "uninvite", name: A, id: inv.id }); ok("taken back", (await l1.until(m => m.t === "invite-gone"))?.id === inv.id);
ok("a wrong code is not passed on", (await lb.do({ t: "invite", name: A, code: "123", g: {} })).why === "code");
// a game shown from one PC to the other: the invite says so, and the two PCs' words to each other pass through
inv = await lb.do({ t: "invite", name: A, code: "0".repeat(20), g: { name: "Crash", sys: "psx", how: "screen" } }); i1 = await l1.until(m => m.t === "invite" && m.id === inv.id); ok("an invite to the screen", i1?.g.how === "screen");
await l1.do({ t: "answer", id: inv.id, yes: true }); await lb.until(m => m.t === "answer");
ok("a word to the friend's PC", (await l1.do({ t: "link", name: B, id: inv.id, body: "x".repeat(2900) })).why === undefined); let ln = await lb.until(m => m.t === "link"); ok("it arrives as it was", ln?.from === a && ln.id === inv.id && ln.body.length === 2900);
ok("too long: not passed on", (await l1.do({ t: "link", name: B, id: inv.id, body: "x".repeat(3001) })).why === "what"); ok("a wrong number: not passed on", (await l1.do({ t: "link", name: B, id: "1", body: "x" })).why === "what");
ok("not a friend: not passed on", (await l1.do({ t: "link", name: C, id: inv.id, body: "x" })).why === "notfriend");
// block, remove
const lc = await line("/v1/line", sc.token); await lc.until(m => m.t === "hello"); await l1.do({ t: "block", name: C });
ok("blocked: he is not told", (await lc.do({ t: "add", name: A })).why === undefined); ok("and nobody asks me", (await l1.until(m => m.t === "asked", 500)) === null);
await lb.do({ t: "remove", name: A }); ok("removed on both sides", (await l1.until(m => m.t === "gone" && m.name === B)) !== null && (await lb.until(m => m.t === "gone")) !== null);
await l1.do({ t: "add", name: B }); ok("both asked: friends", (await lb.do({ t: "add", name: A })).why === "friend" && !!(await l1.until(m => m.t === "added")));
// a phone signs in a screen
const tv = await line("/v1/pair?guest=1&device=Living%20room"), c = await tv.until(m => m.t === "code"); ok("a code for the screen", c?.code.length === 8);
const look = await (await fetch(base + "/v1/pair/" + c.code)).json(); ok("the phone sees which screen, and that it is for a guest", look.device === "Living room" && look.guest === true);
ok("a wrong password does not use the code up", (await post("/v1/login", { name: B, key: key("no"), pair: c.code })).why === "wrong");
const pr = await post("/v1/login", { name: B, key: key("b"), pair: c.code }); ok("the phone is told yes, and gets no key", pr.ok && !pr.token, JSON.stringify(pr));
const tin = await tv.until(m => m.t === "in"); ok("the screen gets its own key", tin?.name === B && tin.token.startsWith(B + "."));
ok("the code is used up", (await post("/v1/login", { name: B, key: key("b"), pair: c.code })).why === "old");
const me = await (await fetch(base + "/v1/me", { headers: { Authorization: "Bearer " + tin.token, "CF-Connecting-IP": ip() } })).json(); ok("her devices, the guest one marked", me.devices?.length === 2 && me.devices.find(d => d.here)?.guest === true, JSON.stringify(me));
// signing out
const lt = await line("/v1/line", tin.token); await lt.until(m => m.t === "hello"); await post("/v1/logout", { name: B, token: tin.token }); ok("signed out: its line closes", (await lt.until(m => m.t === "signout")) !== null); ok("and its key is dead", (await line("/v1/line", tin.token)).refused === 401);
l1.end(); l2.end(); f = await lb.until(m => m.t === "friend" && m.s === "off", 6000); ok("my devices closed: she sees me gone", f !== null);
// a forgotten password, deleting
ok("a wrong recovery code", (await post("/v1/recover", { name: A, recovery: "0".repeat(20), key: key("three") })).why === "wrong");
const rc = await post("/v1/recover", { name: A, recovery: s1.recovery.toLowerCase().match(/.{5}/g).join("-"), key: key("three") }); ok("the right one: a new password, a new code", !!rc.token && rc.recovery !== s1.recovery);
ok("every device signed out by it", (await line("/v1/line", s1.token)).refused === 401); ok("the old password is dead", (await post("/v1/login", { name: A, key: key("one") })).why === "wrong");
ok("deleting needs the password", (await post("/v1/delete", { name: A, key: key("one") })).why === "wrong");
ok("deleted", (await post("/v1/delete", { name: A, key: key("three") })).ok === true); ok("gone from her list", (await lb.until(m => m.t === "gone" && m.name === a)) !== null);
ok("the name is not free for another at once", (await post("/v1/signup", { name: A, key: key("x") })).why === "taken"); ok("and nobody can add it", (await lb.do({ t: "add", name: A })).why === "nobody");
let w; for (let i = 0; i < 22; i++) w = (await post("/v1/login", { name: C, key: key("guess" + i) })).why; ok("guessing one account's password stops", w === "wait");
const same = "198.51.100.9"; let q; for (let i = 0; i < 13; i++) q = (await post("/v1/login", { name: "guess" + i, key: key("x") }, { "CF-Connecting-IP": same })).why; ok("guessing from one place stops", q === "wait", q);
for (let i = 0; i < 40; i++) lc.raw('{"t":"status","s":"on"}'); await wait(300); ok("a flood closes the line", lc.closed === 1008, String(lc.closed));
const pg = await fetch(base + "/p"); ok("the phone's page, with its rules", pg.status === 200 && /default-src 'none'/.test(pg.headers.get("content-security-policy")));
lb.end(); console.log(`${n - fail} of ${n} right`); process.exit(fail ? 1 : 0);
