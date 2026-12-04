# Game facts · معلومات الألعاب

Oasis Play's own game database, made without LaunchBox: one file per system (`<system>.json`, the ES-DE system name).
The descriptions (Arabic and English, written by Oasis Play) are in `data/descriptions`, matched by the same title.

The facts come from two open sources:
- [Wikidata](https://www.wikidata.org) (CC0): the game itself: genre, game modes, critics' scores, and the date, developer and publisher when the other source has none.
- [libretro-database](https://github.com/libretro/libretro-database) (CC BY-SA 4.0, the database RetroArch uses): the version on this system: its release date, developer, publisher, number of players, and Edge / Famitsu scores.

Because of libretro-database, these files are shared under **CC BY-SA 4.0**: anyone can use them, naming the sources above and sharing changes under the same license.
Only facts are taken; libretro-database's game descriptions are not used.

Not used by the app yet: the game lists still take dates, developers and the rest from LaunchBox until the switch is decided.

## Format

```json
{ "title": "Sonic The Hedgehog 2", "wikidata": "Q35627", "libretro": "Sonic The Hedgehog 2 (World)", "released": "1992-11-21",
  "developer": ["Sega Technical Institute"], "publisher": ["Sega"], "genre": ["2D platform game"], "genre_ar": ["لعبة منصات ثنائية الأبعاد"],
  "modes": ["single-player video game", "co-op mode"], "players": "2", "reviews": [{"by": "Electronic Games", "score": "91%"}] }
```

- `title`, `also`: the game's names (as in `data/descriptions`).
- `wikidata`: the Wikidata item it was found as. `libretro`: the name of the version in libretro-database (the USA one first, then World, Europe, Japan).
- `released`: the first release on this system (libretro-database, else Wikidata when it says which system, else the game's first release anywhere): `YYYY`, `YYYY-MM` or `YYYY-MM-DD`.
- `developer`, `publisher`: the ones of this system's version (libretro-database), else Wikidata's (often the original, not the company that made this system's version).
- `players`: how many can play at once (libretro-database, else Wikidata). `modes`: Wikidata's game modes (co-op, versus...).
- `genre` / `genre_ar`: Wikidata's names for them (libretro-database's when Wikidata has none).
- `reviews`: critics' scores for this system's version, with who gave them (Wikidata: Metacritic, Famitsu, magazines...; libretro-database: Edge, Famitsu).
- `keep`: fields a person corrected by hand; the tools never replace them.

## Making it again

`python data/tools/wikidata-games.py` finds new games (every game in `data/descriptions`, or `--add "system|title"`) and refreshes every game's facts from both sources.
Only exact name matches are taken (and, for libretro-database, a title that is one part of exactly one version's name, listed to be checked);
the ones it cannot be sure of are listed so a person can write the `wikidata` id or the `libretro` name by hand.
`python data/tools/libretro-games.py` adds only libretro-database's facts to the files as they are.
`python data/tools/compare-launchbox.py --root E:\ --out report.md` compares this database with the LaunchBox info an install has.

These files are planned to move as they are to their own public repository (`oasis-play-data`).
