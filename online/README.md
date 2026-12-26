# Oasis Play's friends service

Usernames, friends, status and invites for the friends list in Oasis Play. A Cloudflare Worker with SQLite-backed Durable Objects:
one object per player (`src/user.js`), one short-lived object per QR code on a screen (`src/pair.js`), the front door
(`src/index.js`) and the page a phone opens to sign in (`src/page.js`). What it keeps and what it never gets: [PRIVACY.md](../PRIVACY.md).

The games themselves do not go through here. An invite carries the code that RetroArch's play servers already use, so a game can
still be started with a code when this service is down. For a game on the host's screen the invite says so (`how: "screen"`), and the
two PCs then swap up to 3000 letters at a time through `link`: their addresses and one-time keys, friends only, handed on and never
stored. The picture goes straight from one PC to the other (`linux/OasisPlay/FriendTunnel.cs`, `ScreenPlay.cs`).

## Run it on your PC

```
npm install
npm run dev     # http://127.0.0.1:8788, nothing leaves the PC
npm test        # in another terminal: the whole protocol, against the one running
```

Oasis Play uses another address with `OASIS_FRIENDS_URL=http://127.0.0.1:8788` (plain http only for this PC itself).

## Publish it

`npx wrangler deploy`, signed in to the Cloudflare account it belongs to, then give the Worker its address under Settings > Domains.
The address the program uses is in one place: `Friends.Site` in `linux/OasisPlay/Friends.cs`. If it moves, keep the old address
answering too: versions already installed know only that one.

Made for the free plan: up to 40 friends each (a change of status is one call per friend), lines that sleep while nothing happens,
and no request logs.

## The password

The program and the page make a key from it (PBKDF2-SHA256, 600,000 rounds, the username in the salt) and send only that. The
service keeps a salted hash of the key. A forgotten password: the recovery code shown once when the account was made.
