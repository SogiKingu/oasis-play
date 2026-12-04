# Game descriptions · وصف الألعاب

Oasis Play's own Arabic descriptions of games, one file per system (`<system>.json`, the ES-DE system name).
They are written by the Oasis Play project, in simple Modern Standard Arabic, like a store page: 2 to 4 sentences, no spoilers, only facts we are sure of.
They are **not** translations or paraphrases of any other database (LaunchBox, ScreenScraper, etc.): every text is written from scratch.

These files are planned to move as they are to their own public repository (`oasis-play-data`, CC BY-SA 4.0).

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

- Windows: `Make-Payload.ps1` copies them to `payload\Tools\GameLauncher\descriptions` (an update brings them; the settings guard makes the lists again when they change).
- Linux: built into the program (`OasisPlay.csproj`); a new version makes the lists again when they change.
