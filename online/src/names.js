// names, codes and hashes shared by the service's parts

/** a username: 3-16 of a-z 0-9 _ (kept in small letters; shown as it was typed) */
export const nameOf = s => { const n = String(s ?? "").trim().toLowerCase(); return /^[a-z0-9_]{3,16}$/.test(n) && !Reserved.has(n) ? n : null; };
const Reserved = new Set(["admin", "administrator", "oasis", "oasisplay", "oasis_play", "support", "help", "system", "moderator", "official", "sogi", "null", "undefined"]);

/** no I, L, O, U: read aloud or typed from a screen they are taken for 1, 1, 0, V (the same letters as the games' code) */
const Letters = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
export const code = n => { const b = crypto.getRandomValues(new Uint8Array(n)); return Array.from(b, x => Letters[x & 31]).join(""); };
export const cleanCode = s => String(s ?? "").toUpperCase().replace(/[IL]/g, "1").replace(/O/g, "0").replace(/U/g, "V").replace(/[^0-9A-Z]/g, "");

const hex = b => Array.from(new Uint8Array(b), x => x.toString(16).padStart(2, "0")).join("");
export const secret = () => hex(crypto.getRandomValues(new Uint8Array(32)));
export const sha = async s => hex(await crypto.subtle.digest("SHA-256", new TextEncoder().encode(s)));
export const same = (a, b) => { if (typeof a !== "string" || typeof b !== "string" || a.length !== b.length) return false; let d = 0; for (let i = 0; i < a.length; i++) d |= a.charCodeAt(i) ^ b.charCodeAt(i); return d === 0; };
/** the password never comes here: only a key made from it on the player's own device (PBKDF2, 600,000 rounds), 64 hex digits */
export const keyOk = k => typeof k === "string" && /^[0-9a-f]{64}$/.test(k);

/** words from another player (a game's or a PC's name): one line, no control or direction marks, short */
export const words = (s, max) => Array.from(String(s ?? "").replace(/[\p{Cc}\p{Cf}\u2028\u2029]/gu, " ").replace(/\s+/g, " ").trim()).slice(0, max).join("");
