# Which Xbox games have System Link (each player on their own Xbox, on one network), for playing with a friend, each on their own PC
# (linux/OasisPlay/XboxPlay.cs). Facts only, from two public places:
#   MobCat's list of the Xbox's title numbers (github.com/MobCat/MobCats-original-xbox-game-list): every number, and for a part of them what the box says,
#   Team XLink's list of the Xbox games tried over a network (names), given their numbers by the first one's names, every region's.
#
#   python data/tools/xbox-syslink.py            writes data/online/xbox-syslink.json again
#
# The number is in the game itself (default.xbe). "more" is written by hand ("Name": ["4D530004"]) and is kept, and so is "not".
import difflib, html, json, os, re, sqlite3, sys, tempfile, unicodedata, urllib.request

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'online', 'xbox-syslink.json')
IDS = 'https://raw.githubusercontent.com/MobCat/MobCats-original-xbox-game-list/main/MobCatsOGXboxTitleIDs.db'
XLINK = 'https://www.teamxlink.co.uk/wiki/Supported_Games'

def get(url): return urllib.request.urlopen(urllib.request.Request(url, headers={'User-Agent': 'Mozilla/5.0'}), timeout=60).read()

def plain(t):
    t = unicodedata.normalize('NFD', t).encode('ascii', 'ignore').decode().lower()
    t = re.sub(r"\b(the|a|an|xbox)\b", ' ', t.replace("'", '').replace('&', ' and '))
    for r, n in (('viii', '8'), ('vii', '7'), ('vi', '6'), ('iv', '4'), ('iii', '3'), ('ii', '2')): t = re.sub(rf'\b{r}\b', n, t)
    return re.sub('[^a-z0-9]', '', t)

def clean(t): return re.sub(r'\s+', ' ', re.sub('[™®©]', '', re.sub(r'\s*\([^)]*\)|\s*\[[^\]]*\]', '', html.unescape(t)))).strip()

def main():
    with tempfile.TemporaryDirectory() as d:
        f = os.path.join(d, 'ids.db'); open(f, 'wb').write(get(IDS)); c = sqlite3.connect(f)
        rows = c.execute('select Title_ID, Full_Name, Title_Name, Filename, AKA, Features from TitleIDs').fetchall(); c.close()
    page = get(XLINK).decode('utf-8', 'replace'); a = page.index('id="Microsoft_Xbox"'); part = page[a:page.index('id="Microsoft_Xbox_360"', a)]
    xlink = [clean(re.sub('<[^>]+>', '', m)) for m in re.findall(r'(?s)<tr>\s*<td[^>]*>(.*?)</td>', part)]
    if len(rows) < 1500 or len(xlink) < 100: sys.exit(f'only {len(rows)}, {len(xlink)}: a source has changed, nothing written')
    by, name_of, box = {}, {}, set()
    for i, full, title, fn, aka, feat in rows:
        i = i.upper().removeprefix('0X')
        if not re.fullmatch('[0-9A-F]{8}', i): continue
        if re.search(r'\b(demo|beta|disc|disk|kiosk|sampler|magazine)\b', (full or '') + ' ' + (fn or ''), re.I) and not feat: continue
        name_of.setdefault(i, clean(full or fn or title or ''))
        for n in (full, title, fn): by.setdefault(plain(clean(n or '')), set()).add(i)
        for k in (json.loads(feat).values() if feat else []):   # (what the box says: 2 is System Link, then for how many)
            if any(x[0] == 1 and x[1] == 2 for x in k): box.add(i)
    by.pop('', None); found, lost = set(), []
    for n in xlink:
        p = plain(n); m = [p] if p in by else difflib.get_close_matches(p, list(by), 1, 0.93)
        if m and re.findall(r'\d+', m[0]) != re.findall(r'\d+', p): m = []   # (Madden 2004 is not Madden 2005)
        if m: found |= by[m[0]]
        else: lost.append(n)
    old = json.load(open(OUT, encoding='utf-8')) if os.path.exists(OUT) else {}; more, no = old.get('more', {}), old.get('not', {})
    out = {i for i in box | found if i not in no}; games = {}
    for i in out: games.setdefault(name_of[i], []).append(i)
    print(f'box {len(box)}, Team XLink {len(xlink)} names -> {len(found)} numbers (both {len(box & found)}), {len(out)} numbers, {len(games)} names; no number: {lost}')
    about = "Xbox games with System Link, by title number (default.xbe). Made by data/tools/xbox-syslink.py from MobCat's list of title numbers and Team XLink's list of games. names: no number known. more, not: by hand."
    with open(OUT, 'w', encoding='utf-8', newline='\n') as f:
        f.write('{\n "_about": ' + json.dumps(about) + ',\n "more": ' + json.dumps(more, ensure_ascii=False) + ',\n "not": ' + json.dumps(no, ensure_ascii=False) + ',\n "names": ' + json.dumps(sorted(lost), ensure_ascii=False) + ',\n "games": {\n')
        f.write(',\n'.join(f'  {json.dumps(n, ensure_ascii=False)}: {json.dumps(sorted(v))}' for n, v in sorted(games.items(), key=lambda x: plain(x[0]))) + '\n }\n}\n')

main()
