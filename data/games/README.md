# Game facts · معلومات الألعاب

Oasis Play's own game database, made without LaunchBox: one file per system (`<system>.json`, the ES-DE system name).
The descriptions (Arabic and English, written by Oasis Play) are in `data/descriptions`, matched by the same title.
The facts here come from [Wikidata](https://www.wikidata.org) (CC0: free to use for anything, no attribution needed).

Not used by the app yet: the game lists still take dates, developers and the rest from LaunchBox until the switch is decided.

## Format

```json
{ "title": "Sonic The Hedgehog 2", "wikidata": "Q35627", "released": "1992-11-21", "developer": ["Sonic Team"], "publisher": ["Sega"],
  "genre": ["2D platform game"], "genre_ar": ["لعبة منصات ثنائية الأبعاد"], "modes": ["single-player video game", "co-op mode"],
  "reviews": [{"by": "Electronic Games", "score": "91%"}] }
```

- `title`, `also`: the game's names (as in `data/descriptions`). `wikidata`: the Wikidata item it was found as.
- `released`: the first release on this system when Wikidata says which system, else the game's first release anywhere (`YYYY`, `YYYY-MM` or `YYYY-MM-DD`).
- `developer`, `publisher`: the ones Wikidata gives for this system, else the game's own (often the original, not the company that made this system's version).
- `genre` / `genre_ar`, `modes`: Wikidata's names for them. `players`: only when Wikidata knows the number.
- `reviews`: critics' scores Wikidata keeps (Metacritic, Famitsu, magazines...) for this system's version, with who gave them.
- `keep`: fields a person corrected by hand; the tool never replaces them.

## Making it again

`python data/tools/wikidata-games.py` finds new games (every game in `data/descriptions`, or `--add "system|title"`) and refreshes every game's facts.
Only exact name matches are taken; the ones it cannot be sure of are listed so a person can write the `wikidata` id by hand.
`python data/tools/compare-launchbox.py --root E:\ --out report.md` compares this database with the LaunchBox info an install has.

These files are planned to move as they are to their own public repository (`oasis-play-data`).
