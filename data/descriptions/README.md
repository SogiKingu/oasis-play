# Game descriptions · وصف الألعاب

Oasis Play's own Arabic descriptions of games, one file per system (`<system>.json`, the ES-DE system name).
They are written by the Oasis Play project, in simple Modern Standard Arabic, like a store page: 2 to 4 sentences, no spoilers, only facts we are sure of.
They are **not** translations or paraphrases of any other database (LaunchBox, ScreenScraper, etc.): every text is written from scratch.

These files are planned to move as they are to their own public repository (`oasis-play-data`, CC BY-SA 4.0).

## Translated from LaunchBox (`launchbox/`)

`launchbox/<system>.json` holds LaunchBox Games Database descriptions translated to Arabic (the owner's decision, 2026-12-04), for well-known games
we have not written a text of our own for: `{ "title", "also"?, "launchbox": "<its DatabaseID>", "ar" }`.
They are kept apart from ours: they are LaunchBox's texts (often the publisher's box text), not under our license, and do not go to `oasis-play-data`.
The original texts and their rights belong to LaunchBox and their authors; we only translated them, and the translations are open here for anyone to use and share (credit LaunchBox).
A text of ours always wins over a translated one. Only the Arabic is kept here, never LaunchBox's English.
Made a batch at a time with `data/tools/launchbox-batch.py` (most voted games first; see the top of the file).

## Format

```json
{
  "system": "snes",
  "games": [
    { "title": "Chrono Trigger", "ar": "..." },
    { "title": "Sonic 3D Blast", "also": ["Sonic 3D Flickies' Island"], "ar": "..." }
  ]
}
```

- `title`: the game's name as it is commonly known. `also` (optional): other names the same game is listed under.
- `ar`: the description in Arabic. `en`: the same in English, also written by Oasis Play (not used yet: the English version still shows LaunchBox's text). Another language can be added later as its own field beside them.
- Write quotes as «» inside the text, never `"` (apostrophes are fine in English).
- The other facts about a game (date, developer, genre...) are in `data/games` (from Wikidata and libretro-database), matched by the same title.

## How a game is matched

The game list builders (Windows `payload/Tools/GameLauncher/build-esde.ps1`, Linux `linux/OasisPlay/Setup/GameList.cs`) compare names the way the LaunchBox game info is matched:
lower case, text in `()` and `[]` removed, `&` / `and` / `_` as spaces, `the` removed, `II`..`V` as numbers, then only `a-z` and `0-9` kept.
So `Castlevania: Dracula X`, `Castlevania - Dracula X` and `Castlevania Dracula X (USA)` are the same game. The game's shown name is tried first, then its file name.

Used only when Oasis Play is in Arabic. The multiplayer line ("لعب جماعي: ...") stays first; a description someone already wrote in Arabic by hand (Tools\GameLauncher\metadata.json) is kept.

## Where they go

- Windows: the package build (`installer/src/Copy-Data.ps1`, run by `release.yml` and `Make-Payload.ps1`) copies them to `Tools\GameLauncher\descriptions` in the package; this folder is their only copy in the repository (an update brings them; the settings guard makes the lists again when they change).
- Linux: built into the program (`OasisPlay.csproj`); a new version makes the lists again when they change.
