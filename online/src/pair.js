// Signing in on a PC or a TV from the phone: the screen shows a QR code and 8 letters, the phone signs in on our own page, and the
// screen gets a key of its own. The password is never typed on, sent to or kept by the screen. One object per code, gone in 10 minutes.
import { DurableObject } from "cloudflare:workers";
import { words } from "./names.js";

const Minutes = 10;
export class Pair extends DurableObject {
  constructor(ctx, env) { super(ctx, env); ctx.setWebSocketAutoResponse(new WebSocketRequestResponsePair("ping", "pong")); }
  /** the screen's line; the code is good only while it is open */
  async fetch(req) {
    if (this.ctx.getWebSockets().length || await this.ctx.storage.get("p")) return new Response("used", { status: 409 });
    const u = new URL(req.url), p = { device: words(u.searchParams.get("device"), 40) || "PC", guest: u.searchParams.get("guest") === "1", until: Date.now() + Minutes * 60e3 };
    await this.ctx.storage.put("p", p); await this.ctx.storage.setAlarm(p.until);
    const { 0: client, 1: server } = new WebSocketPair(); this.ctx.acceptWebSocket(server);
    server.send(JSON.stringify({ t: "code", code: u.searchParams.get("code"), minutes: Minutes }));
    return new Response(null, { status: 101, webSocket: client });
  }
  open() { return this.ctx.getWebSockets().filter(ws => ws.readyState === WebSocket.OPEN); }
  /** what the phone is about to sign in: said on the phone before anything is typed */
  async look() { const p = await this.ctx.storage.get("p"); return p && p.until > Date.now() && this.open().length ? { device: p.device, guest: p.guest } : null; }
  /** one sign-in per code: held while the phone's name and password are looked at */
  async take() { const p = await this.look(); if (!p || this.busy) return null; this.busy = true; return p; }
  give(token, name) { for (const ws of this.open()) { ws.send(JSON.stringify({ t: "in", token, name })); ws.close(1000, "done"); } return this.ctx.storage.deleteAll(); }
  back() { this.busy = false; }
  async alarm() { for (const ws of this.open()) { try { ws.send('{"t":"old"}'); ws.close(1000, "old"); } catch { } } await this.ctx.storage.deleteAll(); }
  async webSocketClose() { if (!this.open().length) { await this.ctx.storage.deleteAlarm(); await this.ctx.storage.deleteAll(); } }
}
