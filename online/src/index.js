// Oasis Play's friends service: the front door. Everything a player has is in their own object (user.js); nothing is logged and no
// address is kept (it is only counted, for a minute, against guessing).
import { cleanCode, code, nameOf } from "./names.js";
import { page } from "./page.js";
export { User } from "./user.js";
export { Pair } from "./pair.js";

const no = (why, status = 400) => Response.json({ why }, { status, headers: { "Cache-Control": "no-store" } });
const say = r => r.why ? no(r.why, r.why === "wait" ? 429 : r.why === "taken" ? 409 : 400) : Response.json(r, { headers: { "Cache-Control": "no-store" } });

export default {
  async fetch(req, env) {
    const u = new URL(req.url), path = u.pathname, ip = req.headers.get("CF-Connecting-IP") ?? "local";
    // plain http from outside: only shown the way to https, so nothing typed on the page can go unprotected
    if ((req.headers.get("CF-Visitor") ?? "").includes('"http"')) return req.method === "GET" && !path.startsWith("/v1/") ? Response.redirect("https://" + u.host + path + u.search, 301) : no("https", 403);
    const user = n => env.USERS.get(env.USERS.idFromName(n)), pair = c => env.PAIRS.get(env.PAIRS.idFromName(c));
    const socket = req.headers.get("Upgrade") === "websocket";
    if (path.startsWith("/v1/") && !(await env.OPEN_LIMIT.limit({ key: ip })).success) return no("wait", 429);
    // the app's own line: "Authorization: Bearer name.key"
    if (path === "/v1/line" || path === "/v1/me") {
      const [, n, t] = /^Bearer ([a-z0-9_]{3,16})\.([0-9a-f]{64})$/.exec(req.headers.get("Authorization") ?? "") ?? [];
      if (!n || (path === "/v1/line" && !socket)) return no("out", 401);
      const h = new Headers(req.headers); h.delete("Authorization"); h.set("X-Token", t);
      return user(n).fetch(new Request(req, { headers: h }));
    }
    // a screen that wants to be signed in from a phone
    if (path === "/v1/pair" && socket) {
      const c = code(8), to = new URL(req.url); to.searchParams.set("code", c);
      return pair(c).fetch(new Request(to, req));
    }
    let m; if ((m = /^\/v1\/pair\/([0-9A-Z]{8})$/.exec(path)) && req.method === "GET") { const p = await pair(m[1]).look(); return p ? say(p) : no("old", 404); }
    if (path.startsWith("/v1/") && req.method === "POST") {
      // (a page of another site must not send these for a player: only plain JSON, from our own page or from the app)
      if (!(req.headers.get("Content-Type") ?? "").startsWith("application/json")) return no("type", 415);
      const from = req.headers.get("Origin"); if (from && from !== u.origin) return no("origin", 403);
      if (+(req.headers.get("Content-Length") ?? 0) > 4096) return no("big", 413);
      let b; try { b = JSON.parse((await req.text()).slice(0, 4097)); } catch { return no("json"); }
      const n = nameOf(b?.name); if (!n) return no("name");
      if (path === "/v1/logout") return say(await user(n).logout(String(b.token ?? "").split(".").pop(), !!b.all));
      if (!["/v1/signup", "/v1/login", "/v1/recover", "/v1/delete"].includes(path)) return no("what", 404);
      if (!(await env.SIGN_LIMIT.limit({ key: ip })).success) return no("wait", 429);
      if (path === "/v1/delete") return say(await user(n).remove(b.key));
      const go = (device, guest) => path === "/v1/signup" ? user(n).signup(b.name, b.key, device, guest) : path === "/v1/login" ? user(n).login(b.key, device, guest) : user(n).recover(b.recovery, b.key, device, guest);
      if (b.pair === undefined) return say(await go(b.device, !!b.guest));
      const box = pair(cleanCode(b.pair)), p = await box.take(); if (!p) return no("old", 404);
      const r = await go(p.device, p.guest); if (r.why) { await box.back(); return say(r); }
      await box.give(r.token, r.name);
      return say({ ok: true, name: r.name, recovery: r.recovery });   // (the screen's key goes to the screen only)
    }
    if (req.method === "GET" && (path === "/" || path === "/p")) return page(u);
    return no("what", 404);
  },
};
