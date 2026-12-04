# Oasis Play game database: adds facts about each system's own version of a game from libretro-database
# (github.com/libretro/libretro-database, CC BY-SA 4.0, the database RetroArch uses): the number of players,
# the release date on this system, the developer and publisher of this system's version, and Edge / Famitsu scores.
#
#   python data/tools/libretro-games.py            add them to data/games (wikidata-games.py also does this itself)
#
# Wikidata mostly describes the game itself (its first release, often in the arcade or in Japan); libretro-database
# describes the version on this system, so its date, developer, publisher and players are taken over Wikidata's.
# A game is matched by its name (title, then "also") the way the game lists compare names (Norm); the version shown
# is the USA one first, then World, Europe, Japan. Betas, demos, prototypes and later re-releases are left out.
# "libretro" in a game is the version's name; a person can write it by hand. Fields in "keep" are never replaced.
# Only facts are taken: libretro's descriptions are not used. Nothing here comes from LaunchBox.
import argparse, glob, json, os, re, sys, time, urllib.parse, urllib.request

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from importlib import import_module
wg = import_module('wikidata-games')
norm = wg.norm

RAW = 'https://raw.githubusercontent.com/libretro/libretro-database/master/metadat/'
# ES-DE system -> libretro-database systems
SYSTEMS = {
    'genesis': ['Sega - Mega Drive - Genesis'], 'sega32x': ['Sega - 32X'], 'dreamcast': ['Sega - Dreamcast'],
    'snes': ['Nintendo - Super Nintendo Entertainment System'], 'nes': ['Nintendo - Nintendo Entertainment System'],
    'n64': ['Nintendo - Nintendo 64'], 'nds': ['Nintendo - Nintendo DS'], 'n3ds': ['Nintendo - Nintendo 3DS'],
    'psx': ['Sony - PlayStation'], 'ps2': ['Sony - PlayStation 2'], 'psp': ['Sony - PlayStation Portable'],
    'msx': ['Microsoft - MSX', 'Microsoft - MSX2', 'Microsoft - MSX 2'],
}
# the folders a system's facts are spread over ('' = the system's own file, with every fact in it)
FOLDERS = ['', 'maxusers', 'releaseyear', 'releasemonth', 'developer', 'publisher', 'genre', 'magazine/edge', 'magazine/famitsu']
NOT_THIS = re.compile(r'\((Beta|Proto|Prototype|Sample|Demo|Kiosk|Pirate|Hack|Program|Unl|Aftermarket|Virtual Console|'
                      r'Switch Online|Sega Channel|Sega Ages|Wii|Collection|Mega Drive Mini|Genesis Mini|Classic Mini|Debug)\b', re.I)
FIELDS = ('released', 'developer', 'publisher', 'players')   # this system's version: taken over Wikidata's


def fetch(cache, folder, sysname):
    """one libretro .dat file (kept in the cache for a week); None when libretro has no such file"""
    path = os.path.join(cache, 'libretro', (folder.replace('/', '_') or 'all') + '_' + sysname + '.dat')
    if os.path.exists(path) and time.time() - os.path.getmtime(path) < 7 * 86400:
        return open(path, encoding='utf-8').read() or None
    os.makedirs(os.path.dirname(path), exist_ok=True)
    url = RAW + (folder + '/' if folder else '') + urllib.parse.quote(sysname + '.dat')
    try:
        text = urllib.request.urlopen(urllib.request.Request(url, headers=wg.UA), timeout=120).read().decode('utf-8', 'replace')
    except urllib.error.HTTPError as e:
        if e.code != 404:
            raise
        text = ''
    open(path, 'w', encoding='utf-8').write(text)
    return text or None


def games_in(text):
    """the game ( ... ) blocks of a clrmamepro .dat file: [(name, {field: value})] (the rom part is skipped)"""
    out = []
    for block in re.split(r'\n\s*game\s*\(', text)[1:]:
        fields = {}
        depth = 0
        for line in block.split('\n'):
            s = line.strip()
            if depth == 0:
                m = re.match(r'(\w+)\s+"(.*)"\s*$', s) or re.match(r'(\w+)\s+([^\s()]+)\s*$', s)
                if m and m.group(1) not in fields:
                    fields[m.group(1)] = m.group(2)
            depth += s.count('(') - s.count(')')
            if depth < 0:
                break
        name = fields.get('name') or fields.get('comment')
        if name:
            out.append((name, fields))
    return out


def versions(cache, sysname):
    """every version of every game libretro knows on this ES-DE system: {norm(name): {version name: {field: value}}}"""
    byname = {}
    for lr in SYSTEMS.get(sysname, []):
        for folder in FOLDERS:
            text = fetch(cache, folder, lr)
            if not text:
                continue
            for name, fields in games_in(text):
                if NOT_THIS.search(name):
                    continue
                v = byname.setdefault(name, {})
                v.update({k: x for k, x in fields.items() if k not in v and k not in ('name', 'comment', 'description')})
    out = {}
    for name, fields in byname.items():
        out.setdefault(norm(name), {})[name] = fields
        if ' ~ ' in name:   # "Daimakaimura ~ Ghouls'n Ghosts (World)": both names are the game's
            for part in re.sub(r'\s*[(\[].*$', '', name).split(' ~ '):
                out.setdefault(norm(part), {})[name] = fields
    return out


def by_part(idx, title):
    """a title with no subtitle that is one part of exactly one game's name ("Gran Turismo" for
    "Gran Turismo - The Real Driving Simulator", "Knightmare" for "Knightmare - Majou Densetsu")"""
    if re.search(r':|\s-\s', title):
        return None
    t = norm(title)
    found = []
    for key, vers in idx.items():
        for name in vers:
            base = re.sub(r'\s*[(\[].*$', '', name)
            parts = [p for p in re.split(r':\s+|\s+-\s+|\s+~\s+', base) if p]
            if len(parts) > 1 and t in {norm(p) for p in parts}:
                found.append(key)
                break
    found = list(dict.fromkeys(found))
    return found[0] if len(found) == 1 else None


def region(name):
    """USA first, then World, Europe, Japan, the rest"""
    r = ' '.join(re.findall(r'\(([^)]*)\)', name))
    for i, k in enumerate((r'\bUSA?\b', r'\bWorld\b', r'\bEurope\b', r'\bJapan\b')):
        if re.search(k, r):
            return i
    return 4


def rank(name):
    """the version to show: USA first (then World, Europe, Japan), the first release before an alternative dump"""
    return (region(name), bool(re.search(r'\((Alt|Rev|v\d)', name)), len(name), name)


def date(f):
    y = f.get('releaseyear', '')
    if not re.fullmatch(r'\d{4}', y):
        return None
    m, d = f.get('releasemonth', ''), f.get('releaseday', '')
    if re.fullmatch(r'\d{1,2}', m):
        y += f'-{int(m):02d}'
        if re.fullmatch(r'\d{1,2}', d):
            y += f'-{int(d):02d}'
    return y


def facts(vers, shown):
    """the facts of one game from its versions; shown = the version whose developer, publisher, players are used"""
    out = {}
    order = [shown] + sorted((n for n in vers if n != shown), key=rank)
    dates = [d for d in (date(vers[n]) for n in vers) if d]
    if dates:
        out['released'] = sorted(dates, key=lambda d: (d[:4], d))[0]   # its first release on this system
    for key, k in (('developer', 'developer'), ('publisher', 'publisher')):
        # "Sega ???", "Nintendo R&D?": libretro is not sure who made it (Wikidata's is used instead)
        v = next((vers[n][k] for n in order if vers[n].get(k) and '?' not in vers[n][k]), None)
        if v:
            out[key] = [x.strip() for x in re.split(r'\s+/\s+', v) if x.strip()]
    u = next((vers[n]['users'] for n in order if re.fullmatch(r'\d+', vers[n].get('users', ''))), None)
    if u and int(u) > 0:
        out['players'] = u
    g = next((vers[n]['genre'] for n in order if vers[n].get('genre')), None)
    if g:
        out['genre'] = [x.strip() for x in re.split(r'\s*/\s*', g) if x.strip()]
    reviews = []
    for k, by, of in (('edge_rating', 'Edge', 10), ('famitsu_rating', 'Famitsu', 40)):
        v = next((vers[n][k] for n in order if re.fullmatch(r'\d+', vers[n].get(k, ''))), None)
        if v:
            reviews.append({'by': by, 'score': f'{v}/{of}'})
    if reviews:
        out['reviews'] = reviews
    return out


def overlay(sysname, games, cache, report=None):
    """adds libretro-database's facts to one system's games (data/games entries), in place"""
    if sysname not in SYSTEMS:
        return
    idx = versions(cache, sysname)
    for g in games:
        keep = set(g.get('keep', []))
        vers = None
        if g.get('libretro'):
            vers = idx.get(norm(g['libretro']))
            shown = g['libretro']
        else:
            names = [g['title']] + g.get('also', [])
            for t in names + [None]:
                vers = idx.get(norm(t)) if t else None
                if t is None:   # no exact name: a title that is one part of exactly one game's name
                    key = next((k for k in (by_part(idx, x) for x in names) if k), None)
                    vers = idx.get(key) if key else None
                    if vers and report is not None:
                        report.append(f'{sysname}|{g["title"]}: matched by part of the name, check it: "{sorted(vers, key=rank)[0]}"')
                if vers:
                    shown = sorted(vers, key=rank)[0]
                    g['libretro'] = shown
                    break
        if not vers or shown not in vers:
            if report is not None:
                report.append(f'{sysname}|{g["title"]}: not found' + (f' ("{g["libretro"]}")' if g.get('libretro') else ''))
            continue
        f = facts(vers, shown)
        for k in FIELDS:
            if k in f and k not in keep:
                if k == 'released' and len(g.get(k, '')) > len(f[k]) and g[k].startswith(f[k]):
                    continue   # Wikidata knows the same date more exactly (1992-11-21, not just 1992)
                g[k] = f[k]
        if 'genre' in f and not g.get('genre') and 'genre' not in keep:
            g['genre'] = f['genre']
        if 'reviews' in f and 'reviews' not in keep:
            have = {r['by'] for r in g.get('reviews', [])}
            g['reviews'] = g.get('reviews', []) + [r for r in f['reviews'] if r['by'] not in have]


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--cache', default=os.path.join(os.environ.get('TEMP', '/tmp'), 'oasis-wikidata'))
    ap.add_argument('--only', help='one system')
    a = ap.parse_args()
    report = []
    for f in sorted(glob.glob(os.path.join(wg.GAMES, '*.json'))):
        d = json.load(open(f, encoding='utf-8'))
        if a.only and d['system'] != a.only:
            continue
        overlay(d['system'], d['games'], a.cache, report)
        wg.write(f, d['system'], d['games'])
        gs = d['games']
        print(f'{d["system"]}: {len(gs)} games, {sum(1 for g in gs if g.get("libretro"))} in libretro, '
              f'{sum(1 for g in gs if g.get("players"))} players, {sum(1 for g in gs if g.get("reviews"))} reviews', flush=True)
    if report:
        print('\nNot in libretro-database (write "libretro": "<its name>" in the game to match it by hand):')
        print('\n'.join(report))


if __name__ == '__main__':
    main()
