// One player: their account, friends, devices signed in and what they are doing now. One object per username, so everything about a
// player happens in order. Friends' objects are told directly (never through a list of who is online: there is none).
import { DurableObject } from "cloudflare:workers";
import { code, cleanCode, keyOk, nameOf, same, secret, sha, words } from "./names.js";

const Day = 86400e3, Minute = 60e3;
const MaxFriends = 40;        // (the free plan lets one request talk to 50 others)
const MaxAsked = 40, MaxDevices = 12, InviteFor = 5 * Minute, GuestFor = Day, Silent = 3 * Minute;

export class User extends DurableObject {
  constructor(ctx, env) {
    super(ctx, env);
    this.sql = ctx.storage.sql;
    this.pace = new WeakMap();
    ctx.setWebSocketAutoResponse(new WebSocketRequestResponsePair("ping", "pong"));
  }
  // ---------- the account
  /** nothing is written for a name nobody has: asking for one costs and keeps nothing */
  has() { return this.sql.exec("SELECT 1 FROM sqlite_master WHERE type='table' AND name='me'").toArray().length > 0; }
  me() { return this.has() ? this.sql.exec("SELECT * FROM me").toArray()[0] ?? null : null; }
  live() { const m = this.me(); return m && !m.gone ? m : null; }
  other(name) { return this.env.USERS.get(this.env.USERS.idFromName(name)); }

  async signup(shown, key, device, guest) {
    const name = nameOf(shown); if (!name) return { why: "name" };
    if (!keyOk(key)) return { why: "key" };
    if (this.me()) return { why: "taken" };
    const salt = secret(), hash = await sha(salt + key), rec = code(20), recHash = await sha(rec);
    if (this.me()) return { why: "taken" };   // (somebody was quicker while the hashes were made)
    this.sql.exec("CREATE TABLE IF NOT EXISTS me(name TEXT, shown TEXT, salt TEXT, hash TEXT, rec TEXT, mode TEXT, sharegame INTEGER, made INTEGER, bad INTEGER, badsince INTEGER, gone INTEGER)");
    this.sql.exec("CREATE TABLE IF NOT EXISTS devices(id TEXT PRIMARY KEY, name TEXT, guest INTEGER, made INTEGER, seen INTEGER)");
    this.sql.exec("CREATE TABLE IF NOT EXISTS people(name TEXT PRIMARY KEY, shown TEXT, kind TEXT, at INTEGER)");   // kind: friend, in (asked us), out (we asked), block
    this.sql.exec("CREATE TABLE IF NOT EXISTS invites(id TEXT PRIMARY KEY, sender TEXT, body TEXT, until INTEGER)");   // (gone when answered, or after 5 minutes: alarm)
    this.sql.exec("INSERT INTO me VALUES(?,?,?,?,?,'auto',1,?,0,0,0)", name, String(shown).trim(), salt, hash, recHash, Date.now());
    return { token: await this.device(device, guest), name: String(shown).trim(), recovery: rec };
  }
  /** wrong tries on one account: 20 an hour, wherever they come from (devices already signed in go on working) */
  tooMany(m) { return m.bad >= 20 && Date.now() - m.badsince < 60 * Minute; }
  wrong(m) { if (Date.now() - m.badsince >= 60 * Minute) this.sql.exec("UPDATE me SET bad=1, badsince=?", Date.now()); else this.sql.exec("UPDATE me SET bad=bad+1"); }
  async login(key, device, guest) {
    const m = this.live(); if (!m) return { why: "wrong" };   // (the same words as a wrong password)
    if (this.tooMany(m)) return { why: "wait" };
    if (!keyOk(key) || !same(await sha(m.salt + key), m.hash)) { this.wrong(m); return { why: "wrong" }; }
    this.sql.exec("UPDATE me SET bad=0");
    return { token: await this.device(device, guest), name: m.shown };
  }
  /** a forgotten password: the recovery code sets a new one, signs out every device and is replaced by a new code */
  async recover(rec, key, device, guest) {
    const m = this.live(); if (!m) return { why: "wrong" };
    if (this.tooMany(m)) return { why: "wait" };
    if (!keyOk(key)) return { why: "key" };
    if (!same(await sha(cleanCode(rec)), m.rec)) { this.wrong(m); return { why: "wrong" }; }
    const salt = secret(), fresh = code(20);
    this.sql.exec("UPDATE me SET salt=?, hash=?, rec=?, bad=0", salt, await sha(salt + key), await sha(fresh));
    this.outAll();
    return { token: await this.device(device, guest), name: m.shown, recovery: fresh };
  }
  async remove(key) {
    const m = this.live(); if (!m) return { why: "wrong" };
    if (this.tooMany(m)) return { why: "wait" };
    if (!keyOk(key) || !same(await sha(m.salt + key), m.hash)) { this.wrong(m); return { why: "wrong" }; }
    const people = this.sql.exec("SELECT name FROM people WHERE kind<>'block'").toArray();
    this.outAll();
    await Promise.allSettled(people.map(p => this.other(p.name).dropped(m.name)));
    // the name rests for 30 days, so nobody can pass for the player who left; then nothing at all is left
    this.sql.exec("DELETE FROM people"); this.sql.exec("DELETE FROM devices"); this.sql.exec("DELETE FROM invites");
    this.sql.exec("UPDATE me SET shown='', salt='', hash='', rec='', gone=?", Date.now());
    await this.ctx.storage.setAlarm(Date.now() + 30 * Day);
    return { ok: true };
  }
  async alarm() { const m = this.me(); if (m?.gone) await this.ctx.storage.deleteAll(); else if (m) this.forgetInvites(""); }

  // ---------- its devices
  async device(name, guest) {
    const t = secret(), now = Date.now();
    for (const d of this.sql.exec("SELECT id FROM devices WHERE guest=1 AND made<?", now - GuestFor).toArray()) this.out(d.id);
    const old = this.sql.exec("SELECT id FROM devices ORDER BY seen DESC LIMIT -1 OFFSET ?", MaxDevices - 1).toArray();
    for (const d of old) this.out(d.id);
    this.sql.exec("INSERT INTO devices VALUES(?,?,?,?,?)", await sha(t), words(name, 40) || "PC", guest ? 1 : 0, now, now);
    return this.me().name + "." + t;
  }
  async known(token) {
    if (!this.live()) return null;
    const d = this.sql.exec("SELECT * FROM devices WHERE id=?", await sha(token)).toArray()[0];
    if (!d) return null;
    if (d.guest && Date.now() - d.made > GuestFor) { this.out(d.id); return null; }
    return d;
  }
  out(id) {
    this.sql.exec("DELETE FROM devices WHERE id=?", id);
    for (const ws of this.ctx.getWebSockets(id)) { try { ws.send('{"t":"signout"}'); ws.close(4001, "signed out"); } catch { } }
  }
  outAll(but) { for (const d of this.sql.exec("SELECT id FROM devices").toArray()) if (d.id !== but) this.out(d.id); }
  async logout(token, all) {
    const d = await this.known(token); if (!d) return { why: "out" };
    if (all) this.outAll(); else this.out(d.id);
    await this.tell(); return { ok: true };
  }

  // ---------- what this player is doing: from every device signed in, the busiest one counts
  sockets() {
    const now = Date.now();
    return this.ctx.getWebSockets().filter(ws => {
      if (ws.readyState !== WebSocket.OPEN) return false;
      const a = ws.deserializeAttachment(); if (!a || a.left) return false;
      const heard = Math.max(a.at, +(this.ctx.getWebSocketAutoResponseTimestamp(ws) ?? 0));
      return now - heard < Silent;   // (a PC switched off at the wall never says goodbye)
    });
  }
  status() {
    const m = this.live(), all = m ? this.sockets().map(ws => ws.deserializeAttachment()) : [];
    if (!all.length || m.mode === "hidden") return { s: "off" };
    if (m.mode === "busy") return { s: "busy" };
    const play = all.find(a => a.s === "play");
    if (play) return m.sharegame && play.g ? { s: "play", g: play.g } : { s: "play" };
    return { s: all.some(a => a.s === "on") ? "on" : "away" };
  }
  friends() { return this.sql.exec("SELECT name, shown FROM people WHERE kind='friend' ORDER BY name").toArray(); }
  /** friends are told only when what they would see has changed */
  async tell() {
    // (one at a time: two at once, as when a PC comes back on a new line while its old one closes, could reach a friend in the wrong order)
    if (this.telling) { this.again = true; return; }
    this.telling = true;
    try {
      do {
        this.again = false;
        const m = this.live(); if (!m) return;
        const st = this.status(), now = JSON.stringify(st);
        if (now === this.said) continue; this.said = now;
        await Promise.allSettled(this.friends().map(f => this.other(f.name).friendIs(m.name, st)));
      } while (this.again);
    } finally { this.telling = false; }
  }
  send(o, but) { const s = JSON.stringify(o); for (const ws of this.sockets()) if (ws !== but) try { ws.send(s); } catch { } }

  // ---------- told by a friend's object (reached from this service only)
  isFriend(n) { return this.has() && this.sql.exec("SELECT 1 FROM people WHERE name=? AND kind='friend'", n).toArray().length > 0; }
  friendIs(name, st) { if (this.isFriend(name)) this.send({ t: "friend", name, ...st }); }
  /** a friend's app opened: what are you doing? */
  seen(name) { return this.isFriend(name) ? { shown: this.live()?.shown, ...this.status() } : null; }
  asked(name, shown) {
    if (!this.live()) return "nobody";
    const p = this.sql.exec("SELECT kind FROM people WHERE name=?", name).toArray()[0]?.kind;
    if (p === "block") return "sent";                // (the one who is blocked is not told)
    if (p === "friend") return "friend";
    if (p === "out") { this.befriend(name, shown); return "friend"; }   // (both asked: friends)
    if (p === "in") return "sent";
    if (this.count("in") >= MaxAsked) return "full";
    this.sql.exec("INSERT INTO people VALUES(?,?,'in',?)", name, shown, Date.now());
    this.send({ t: "asked", name, shown }); return "sent";
  }
  accepted(name, shown) {
    if (this.sql.exec("SELECT 1 FROM people WHERE name=? AND kind='out'", name).toArray().length === 0) return null;
    if (this.count("friend") >= MaxFriends) return null;
    this.befriend(name, shown); return { shown: this.live().shown, ...this.status() };
  }
  befriend(name, shown) {
    this.sql.exec("INSERT INTO people VALUES(?,?,'friend',?) ON CONFLICT(name) DO UPDATE SET kind='friend', shown=excluded.shown, at=excluded.at", name, shown, Date.now());
    this.send({ t: "added", name, shown });
  }
  dropped(name) {
    if (!this.has()) return;
    this.sql.exec("DELETE FROM people WHERE name=? AND kind<>'block'", name); this.forgetInvites(name);
    this.send({ t: "gone", name });
  }
  async invited(from, inv) {
    if (!this.isFriend(from)) return "notfriend";
    if (this.live().mode === "busy") return "busy";
    if (this.status().s === "off") return "off";
    this.forgetInvites(from); this.sql.exec("INSERT INTO invites VALUES(?,?,?,?)", inv.id, from, JSON.stringify({ from, ...inv }), inv.until);
    await this.ctx.storage.setAlarm(inv.until + 1000);
    this.send({ t: "invite", from, ...inv }); return "ok";
  }
  invites() { return this.sql.exec("SELECT * FROM invites WHERE until>?", Date.now()).toArray(); }
  dropInvite(id) { this.sql.exec("DELETE FROM invites WHERE id=?", id); this.send({ t: "invite-gone", id }); }
  uninvited(from, id) { if (this.has() && this.invites().some(i => i.id === id && i.sender === from)) this.dropInvite(id); }
  answered(from, id, yes) { if (this.isFriend(from)) this.send({ t: "answer", from, id, yes }); }
  /** two PCs finding each other for a game shown from one to the other: passed on as it came, kept nowhere */
  linked(from, id, body) { if (!this.isFriend(from)) return "notfriend"; if (this.sockets().length === 0) return "off"; this.send({ t: "link", from, id, body }); return "ok"; }
  forgetInvites(from) { for (const i of this.sql.exec("SELECT id FROM invites WHERE sender=? OR until<=?", from, Date.now()).toArray()) this.dropInvite(i.id); }
  count(kind) { return this.sql.exec("SELECT COUNT(*) n FROM people WHERE kind=?", kind).one().n; }

  // ---------- the app's own line
  async fetch(req) {
    const token = req.headers.get("X-Token") ?? "", d = await this.known(token);
    if (!d) return new Response("out", { status: 401 });
    if (req.headers.get("Upgrade") !== "websocket") {
      const m = this.live();
      return Response.json({ name: m.shown, mode: m.mode, shareGame: !!m.sharegame, devices: this.sql.exec("SELECT id, name, guest, seen FROM devices ORDER BY seen DESC").toArray().map(x => ({ id: x.id.slice(0, 12), name: x.name, guest: !!x.guest, seen: x.seen, here: x.id === d.id })) });
    }
    const { 0: client, 1: server } = new WebSocketPair();
    this.ctx.acceptWebSocket(server, [d.id]);
    server.serializeAttachment({ id: d.id, s: "on", at: Date.now() });
    this.sql.exec("UPDATE devices SET seen=? WHERE id=?", Date.now(), d.id);
    this.ctx.waitUntil(this.hello(server));
    return new Response(null, { status: 101, webSocket: client });
  }
  async hello(ws) {
    const m = this.live(), fr = this.friends();
    const now = await Promise.allSettled(fr.map(f => this.other(f.name).seen(m.name)));
    const rows = k => this.sql.exec("SELECT name, shown FROM people WHERE kind=? ORDER BY at DESC", k).toArray();
    this.forgetInvites("");
    try {
      ws.send(JSON.stringify({ t: "hello", me: { name: m.name, shown: m.shown, mode: m.mode, shareGame: !!m.sharegame },
        friends: fr.map((f, i) => ({ name: f.name, shown: f.shown, s: "off", ...(now[i].status === "fulfilled" && now[i].value ? now[i].value : {}) })),
        in: rows("in"), out: rows("out"), blocked: rows("block"), invites: this.invites().map(i => JSON.parse(i.body)) }));
    } catch { }
    await this.tell();
  }
  async webSocketMessage(ws, data) {
    if (typeof data !== "string" || data.length > 4096) return ws.close(1009, "too big");
    // (30 things in 10 seconds is no person)
    const p = this.pace.get(ws) ?? { n: 0, t: 0 }; if (Date.now() - p.t > 10e3) { p.n = 0; p.t = Date.now(); } this.pace.set(ws, p);
    if (++p.n > 30) return ws.close(1008, "too fast");
    let m; try { m = JSON.parse(data); } catch { return; }
    if (!m || typeof m !== "object" || !this.live()) return;
    // (a visitor's day ends with the line open too)
    const d = this.sql.exec("SELECT id, guest, made FROM devices WHERE id=?", ws.deserializeAttachment()?.id ?? "").toArray()[0];
    if (!d) return ws.close(4001, "signed out"); if (d.guest && Date.now() - d.made > GuestFor) { this.out(d.id); return this.tell(); }
    let why; try { why = await this.act(ws, m); } catch (e) { why = "error"; }
    if (m.r !== undefined) try { ws.send(JSON.stringify({ t: "done", r: m.r, ...(typeof why === "string" ? { why } : why ?? {}) })); } catch { }
  }
  async act(ws, m) {
    const mine = this.live(), a = ws.deserializeAttachment(), who = nameOf(m.name);
    switch (m.t) {
      case "status": {
        const s = ["on", "away", "play"].includes(m.s) ? m.s : "on";
        const g = s === "play" && m.g ? { name: words(m.g.name, 80), sys: words(m.g.sys, 24) } : undefined;
        ws.serializeAttachment({ id: a.id, s, g, at: Date.now() }); await this.tell(); return;
      }
      case "mode": {
        const mode = ["auto", "busy", "hidden"].includes(m.m) ? m.m : mine.mode, share = typeof m.shareGame === "boolean" ? +m.shareGame : mine.sharegame;
        this.sql.exec("UPDATE me SET mode=?, sharegame=?", mode, share); this.send({ t: "me", mode, shareGame: !!share }); await this.tell(); return;
      }
      case "add": {
        if (!who) return "name"; if (who === mine.name) return "self";
        const k = this.sql.exec("SELECT kind FROM people WHERE name=?", who).toArray()[0]?.kind;
        if (k === "friend") return "friend"; if (k === "in") return await this.accept(mine, who) ?? "friend";
        if (this.count("friend") >= MaxFriends) return "many"; if (k !== "out" && this.count("out") >= MaxAsked) return "many";
        // ours is written first: their answer may already be yes
        this.sql.exec("INSERT INTO people VALUES(?,?,'out',?) ON CONFLICT(name) DO UPDATE SET kind='out', at=excluded.at", who, words(m.name, 16), Date.now());
        const r = await this.other(who).asked(mine.name, mine.shown);
        if (r === "friend") { this.befriend(who, words(m.name, 16)); await this.look(who); return "friend"; }
        if (r !== "sent") { this.sql.exec("DELETE FROM people WHERE name=? AND kind='out'", who); return r; }
        this.send({ t: "asking", name: who, shown: words(m.name, 16) }); return;
      }
      case "accept": return who ? this.accept(mine, who) : "name";
      case "remove": {   // (a friend, a request of ours taken back, one of theirs turned down)
        if (!who) return "name";
        this.sql.exec("DELETE FROM people WHERE name=? AND kind<>'block'", who); this.forgetInvites(who); this.send({ t: "gone", name: who });
        await this.other(who).dropped(mine.name); return;
      }
      case "block": {
        if (!who || who === mine.name) return "name";
        this.sql.exec("INSERT INTO people VALUES(?,?,'block',?) ON CONFLICT(name) DO UPDATE SET kind='block', at=excluded.at", who, words(m.name, 16), Date.now());
        this.forgetInvites(who); this.send({ t: "gone", name: who, blocked: true }); await this.other(who).dropped(mine.name); return;
      }
      case "unblock": if (who) { this.sql.exec("DELETE FROM people WHERE name=? AND kind='block'", who); this.send({ t: "unblocked", name: who }); } return;
      case "invite": {
        if (!who || !this.isFriend(who)) return "notfriend";
        const c = cleanCode(m.code); if (c.length !== 20) return "code";
        const inv = { id: code(12), shown: mine.shown, g: { name: words(m.g?.name, 80), sys: words(m.g?.sys, 24), key: words(m.g?.key, 64), ...(m.g?.how === "screen" ? { how: "screen" } : {}) }, code: c, until: Date.now() + InviteFor };
        const r = await this.other(who).invited(mine.name, inv); return r === "ok" ? { id: inv.id } : r;
      }
      case "link": {
        if (!who || !this.isFriend(who)) return "notfriend"; const id = cleanCode(m.id);
        if (id.length !== 12 || typeof m.body !== "string" || m.body.length > 3000) return "what";
        const r = await this.other(who).linked(mine.name, id, m.body); return r === "ok" ? undefined : r;
      }
      case "uninvite": if (who) await this.other(who).uninvited(mine.name, String(m.id)); return;
      case "answer": {   // (taken on one device: gone from the others)
        const i = this.invites().find(x => x.id === String(m.id)); if (!i) return "late";
        this.sql.exec("DELETE FROM invites WHERE id=?", i.id); this.send({ t: "invite-gone", id: i.id }, ws);
        await this.other(i.sender).answered(mine.name, i.id, !!m.yes); return;
      }
      case "out": {   // (a device signed out from the list, or all but this one)
        if (m.all) this.outAll(a.id);
        else { const d = this.sql.exec("SELECT id FROM devices").toArray().find(x => x.id.slice(0, 12) === m.id); if (!d) return "none"; this.out(d.id); }
        await this.tell(); return;
      }
    }
    return "what";
  }
  async accept(mine, who) {
    const p = this.sql.exec("SELECT shown FROM people WHERE name=? AND kind='in'", who).toArray()[0]; if (!p) return "none";
    if (this.count("friend") >= MaxFriends) return "many";
    const st = await this.other(who).accepted(mine.name, mine.shown);
    if (!st) { this.sql.exec("DELETE FROM people WHERE name=? AND kind='in'", who); this.send({ t: "gone", name: who }); return "none"; }   // (they took it back, or have no room)
    this.befriend(who, p.shown); this.send({ t: "friend", name: who, ...st });
    await this.other(who).friendIs(mine.name, this.status());
  }
  async look(who) { const st = await this.other(who).seen(this.live().name); if (st) this.send({ t: "friend", name: who, ...st }); }
  async webSocketClose(ws) { this.left(ws); await this.tell(); }
  async webSocketError(ws) { this.left(ws); await this.tell(); }
  left(ws) { try { ws.serializeAttachment({ ...ws.deserializeAttachment(), left: true }); } catch { } }
}
