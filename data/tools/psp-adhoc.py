# Which PSP games have ad hoc play (each player on their own PSP), for playing with a friend, each on their own PC
# (linux/OasisPlay/PspPlay.cs). Facts only, from three public places:
#   the game list of the ad hoc server PPSSPP's players use (github.com/Kethen/aemu_postoffice: disc numbers, and which of them play together),
#   Team XLink's list of the PSP games tried over a network (names),
#   libretro-database's disc numbers (github.com/libretro/libretro-database, CC BY-SA 4.0), to give those names their numbers, every region's.
#
#   python data/tools/psp-adhoc.py            writes data/online/psp-adhoc.json again
#
# A game that is not in it, and has no ad hoc part on its disc either, has no "Play with a friend". "more" is written by hand ("Name": ["ULUS00000"]) and is kept.
import difflib, html, json, os, re, sys, unicodedata, urllib.request

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'online', 'psp-adhoc.json')
SERVER = 'https://raw.githubusercontent.com/Kethen/aemu_postoffice/ppsspp/server_cpp/game_db.json'
XLINK = 'https://www.teamxlink.co.uk/wiki/Supported_Games'
DISCS = 'https://raw.githubusercontent.com/libretro/libretro-database/master/metadat/redump/Sony%20-%20PlayStation%20Portable.dat'
ID = re.compile(r'[A-Z]{4}\d{5}')

def get(url): return urllib.request.urlopen(urllib.request.Request(url, headers={'User-Agent': 'Mozilla/5.0'}), timeout=60).read().decode('utf-8', 'replace')

def plain(t):
    """as PspPlay.Plain: letters and numbers only, no accents, the article gone wherever it stands"""
    t = unicodedata.normalize('NFD', t).encode('ascii', 'ignore').decode().lower()
    t = re.sub(r"\b(the|a|an|psp|portable edition)\b", ' ', t.replace("'", '').replace('&', ' and '))
    return re.sub('[^a-z0-9]', '', t)

def clean(t):
    t = re.sub(r'\s*\([^)]*\)|\s*\[[^\]]*\]', '', html.unescape(t)); t = re.sub('[™®©]', '', t); t = re.sub(r'^(.*), (The|A|An)( - .*)?$', r'\2 \1\3', t)
    return re.sub(r'\s+', ' ', t).strip()

def main():
    db = json.loads(get(SERVER)); page = get(XLINK)
    a = page.index('id="Sony_Playstation_Portable"'); part = page[a:page.index('id="Sony_Playstation_Vita"', a)]
    xlink = [clean(re.sub('<[^>]+>', '', m)) for m in re.findall(r'(?s)<tr>\s*<td[^>]*>(.*?)</td>', part)]
    discs, name_of = {}, {}
    for g in re.findall(r'(?s)\ngame \((.*?)\n\)', get(DISCS)):
        n = re.search(r'\n\tname "([^"]*)"', g)[1]
        for s in re.findall(r'serial "([^"]*)"', g):
            i = re.sub('[^A-Z0-9]', '', s.upper())[:9]
            if ID.fullmatch(i) and not re.search(r'\((Demo|Beta|Proto|Sample|Kiosk|Taikenban)', n): discs.setdefault(plain(clean(n)), set()).add(i); name_of[i] = clean(n)
    if len(xlink) < 250 or len(db['names']) < 150 or len(name_of) < 1500: sys.exit(f"only {len(xlink)}, {len(db['names'])}, {len(name_of)}: a source has changed, nothing written")

    # the numbers that play together are one game
    up = {}
    def top(i):
        while up.setdefault(i, i) != i: i = up[i]
        return i
    def join(x, y): up[top(x)] = top(y)
    links = db['crosslinks']; links = links.items() if isinstance(links, dict) else [(l['from'], l['to']) for l in links]
    for x, y in links:
        if ID.fullmatch(x) and ID.fullmatch(y): join(x, y)
    for i, n in db['names'].items():
        if ID.fullmatch(i) and '(HB)' not in n and i[:4] not in ('ADHT', 'GNFZ'): top(i)
    lost, near = [], []
    digits = lambda p: set(re.findall(r'\d+', p))
    def other(n):
        """the same title written another way: one of them holds the other, or hardly a letter differs; the same numbers in both"""
        p = plain(n); l = [d for d in discs if digits(d) == digits(p) and (min(len(d), len(p)) >= 9 and (p in d or d in p) or difflib.SequenceMatcher(None, d, p).ratio() > .9)]
        l.sort(key=lambda d: -difflib.SequenceMatcher(None, d, p).ratio()); return l[:1]
    for n in xlink:
        ids = sorted(discs.get(plain(n), ()))
        if not ids:
            for d in other(n): ids = sorted(discs[d]); near.append(f'{n} = {name_of[ids[0]]}')
        if not ids: lost.append(n)
        for i in ids: join(i, ids[0])
    # every other disc with the very name of one of them (another region's, a cheap edition)
    for i in list(up):
        for k in discs.get(plain(name_of[i]), ()) if i in name_of else (): join(k, i)
    groups = {}
    for i in up: groups.setdefault(top(i), []).append(i)
    old = json.load(open(OUT, encoding='utf-8')) if os.path.exists(OUT) else {}; no = {plain(n) for n in old.get('not', {})}
    games = {}
    for ids in groups.values():
        west = [i for i in ids if i[2:3] in 'UE' and i in name_of]; best = min([name_of[i] for i in west] or [name_of[i] for i in ids if i in name_of] or [clean(db['names'][i]) for i in ids if i in db['names']] or [''], key=lambda n: (len(n), n))
        if best and plain(best) not in no: games.setdefault(best, set()).update(ids)
    # the names XLink has and the discs' list writes another way: known by the name of the player's file only
    new = {'_about': 'PSP games with ad hoc play, by disc number; the numbers of one line play together. Made by data/tools/psp-adhoc.py from the game list of '
                     "aemu_postoffice (PPSSPP's ad hoc server), Team XLink's list and libretro-database's disc numbers. names: no number known. more, not: by hand (not: ad hoc only to pass something on, nothing to play together, and why).",
           'more': old.get('more', {}), 'not': old.get('not', {}), 'games': {n: sorted(games[n]) for n in sorted(games, key=lambda n: (plain(n), n))}, 'names': sorted(set(lost), key=plain)}
    text = json.dumps(new, ensure_ascii=False, indent=1); text = re.sub(r'\[\s+((?:"[A-Z]{4}\d{5}",?\s+)+)\]', lambda m: '[' + ' '.join(m[1].split()) + ']', text)
    with open(OUT, 'w', encoding='utf-8', newline='\n') as f: f.write(text + '\n')
    print('written another way: ' + '; '.join(near))
    print(f"{len(games)} games, {sum(map(len, games.values()))} numbers; {len(new['names'])} names without a number: " + ', '.join(new['names']))

if __name__ == '__main__': main()
