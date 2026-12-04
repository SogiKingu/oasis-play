# Oasis Play game database: fills data/games/<system>.json from Wikidata (CC0: free to use, no attribution needed).
#
#   python data/tools/wikidata-games.py            match new games, refresh the facts of every game
#   python data/tools/wikidata-games.py --add "msx|Guardic"   add a game (system|title) and fill it
#
# A game is found by its name (title, then "also") among Wikidata's games on that system, compared the way the
# game lists compare names (Norm). Only exact name matches are taken; the others are listed at the end so a person
# can look them up and write their "wikidata" id by hand (a game with an id is never matched again).
# Wikidata's facts are mostly about the game itself (its first release, the original developer), not one system's
# version: a field a person corrects by hand is named in the game's "keep" list and is never replaced.
# Wikidata's query service may allow only one request a minute: each system's list is kept in --cache for a week.
# Then each system's own version is added from libretro-database (libretro-games.py).
# Nothing here comes from LaunchBox.
import argparse, glob, json, os, re, sys, time, urllib.parse, urllib.request
from importlib import import_module

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
HERE = os.path.dirname(os.path.abspath(__file__))
DATA = os.path.dirname(HERE)
GAMES = os.path.join(DATA, 'games')
DESC = os.path.join(DATA, 'descriptions')
UA = {'User-Agent': 'OasisPlayGameData/0.1 (https://github.com/SogiKingu/oasis-play) python-urllib'}   # Wikimedia asks every tool to say who it is

# ES-DE system -> Wikidata platforms (first = preferred)
PLATFORMS = {
    'genesis': ['Q10676'], 'psx': ['Q10677'], 'ps2': ['Q10680'], 'ps3': ['Q10683'], 'psp': ['Q170325'],
    'switch': ['Q19610114'], 'switch2': ['Q122761124', 'Q19610114'], 'wiiu': ['Q56942'], 'wii': ['Q8079'],
    'gc': ['Q182172'], 'n64': ['Q184839'], 'n3ds': ['Q203597'], 'nds': ['Q170323'], 'snes': ['Q183259'],
    'nes': ['Q172742'], 'dreamcast': ['Q184198'], 'saturn': ['Q200912'], 'segacd': ['Q1047516'],
    'sega32x': ['Q1063978'], 'msx': ['Q853547', 'Q11232203', 'Q11232199'],
}


# "instance of" a game (video game, its remake / port / expansion), not a series or a franchise
GAME_KINDS = {'Q7889', 'Q65963104', 'Q4393107', 'Q209163'}   # video game, remaster, remake, expansion


def norm(s):
    """The game lists' name rule (build-esde.ps1 / GameList.cs / get-metadata.ps1)."""
    if not s:
        return ''
    s = re.sub(r'\[[^\]]*\]', '', s)
    s = re.sub(r'\([^)]*\)', '', s)
    s = s.lower()
    s = re.sub(r'&|\band\b|_', ' ', s)
    s = re.sub(r'\bthe\b', '', s)
    for a, b in (('ii', '2'), ('iii', '3'), ('iv', '4'), ('v', '5')):
        s = re.sub(r'\b' + a + r'\b', b, s)
    return re.sub(r'[^a-z0-9]', '', s)


def get_json(url, accept='application/json'):
    for attempt in range(8):
        try:
            req = urllib.request.Request(url, headers={**UA, 'Accept': accept})
            with urllib.request.urlopen(req, timeout=300) as r:
                return json.load(r)
        except Exception as e:  # 429 / 502 while the service is busy: wait and try again
            print('  waiting:', str(e)[:70], flush=True)
            time.sleep(70)
    raise SystemExit('Wikidata did not answer: ' + url[:120])


def index_add(idx, rank, qid, names):
    for n in names:
        k = norm(re.sub(r'\s*\((?:video ?game|[0-9]{4}[^)]*)\)$', '', n))  # "Doom (1993 video game)"
        if k:
            lst = idx.setdefault(k, [])
            if (rank, qid) not in lst:
                lst.append((rank, qid))


def search_index(sysname, titles, cache):
    """the same as platform_index, but only for these games: Wikidata's search (not its query service), one
    request a game and system, for systems whose whole list is not in --cache"""
    idx = {}
    for rank, p in enumerate(PLATFORMS[sysname]):
        found = []
        for t in titles:
            f = os.path.join(cache, 'search.json')
            sc = json.load(open(f, encoding='utf-8')) if os.path.exists(f) else {}
            key = f'{p}|{t}'
            if key not in sc:
                url = 'https://www.wikidata.org/w/api.php?' + urllib.parse.urlencode(
                    {'action': 'query', 'list': 'search', 'srsearch': f'{t} haswbstatement:P400={p}', 'srlimit': 10, 'format': 'json'})
                sc[key] = [r['title'] for r in get_json(url).get('query', {}).get('search', [])]
                json.dump(sc, open(f, 'w', encoding='utf-8'))
                time.sleep(0.5)
            found += sc[key]
        items = entities(found, cache, props='labels|aliases|sitelinks', langs='en|mul')
        for q in dict.fromkeys(found):
            e = items.get(q, {})
            names = [v['value'] for l, v in e.get('labels', {}).items()]
            names += [a['value'] for l in e.get('aliases', {}).values() for a in l]
            if 'enwiki' in e.get('sitelinks', {}):
                names.append(e['sitelinks']['enwiki']['title'])
            index_add(idx, rank, q, names)
    return idx


def platform_index(sysname, cache):
    """{norm name: [qid, ...]} of every Wikidata game on this system (labels, aliases, English Wikipedia title)."""
    idx = {}
    for rank, p in enumerate(PLATFORMS[sysname]):
        f = os.path.join(cache, f'idx_{sysname}_{p}.json')
        if os.path.exists(f) and time.time() - os.path.getmtime(f) < 7 * 86400:
            rows = json.load(open(f, encoding='utf-8'))
        else:
            q = f'''SELECT ?g (SAMPLE(?en) AS ?l) (SAMPLE(?mul) AS ?m) (GROUP_CONCAT(DISTINCT ?a; separator="|") AS ?alts) (SAMPLE(?wt) AS ?w) WHERE {{
  ?g wdt:P400 wd:{p} .
  OPTIONAL {{ ?g rdfs:label ?en FILTER(LANG(?en)="en") }}
  OPTIONAL {{ ?g rdfs:label ?mul FILTER(LANG(?mul)="mul") }}
  OPTIONAL {{ ?g skos:altLabel ?a FILTER(LANG(?a)="en") }}
  OPTIONAL {{ ?s schema:about ?g; schema:isPartOf <https://en.wikipedia.org/>; schema:name ?wt }}
}} GROUP BY ?g'''
            print(f'  {sysname}: asking Wikidata for its games on {p}', flush=True)
            url = 'https://query.wikidata.org/sparql?' + urllib.parse.urlencode({'query': q, 'format': 'json'})
            rows = get_json(url, 'application/sparql-results+json')['results']['bindings']
            json.dump(rows, open(f, 'w', encoding='utf-8'))
            time.sleep(65)
        for b in rows:
            qid = b['g']['value'].rsplit('/', 1)[1]
            names = [b[k]['value'] for k in ('l', 'm', 'w') if k in b]
            names += [a for a in b.get('alts', {}).get('value', '').split('|') if a]
            index_add(idx, rank, qid, names)
    return idx


def entities(ids, cache, props='claims|labels|descriptions', langs='en|ar|mul'):
    """Wikidata items by id (50 a request), kept in --cache for a week."""
    f = os.path.join(cache, 'entities-' + re.sub(r'\W', '', props) + '.json')
    have = json.load(open(f, encoding='utf-8')) if os.path.exists(f) and time.time() - os.path.getmtime(f) < 7 * 86400 else {}
    need = [i for i in dict.fromkeys(ids) if i not in have]
    for n in range(0, len(need), 50):
        part = need[n:n + 50]
        url = 'https://www.wikidata.org/w/api.php?' + urllib.parse.urlencode(
            {'action': 'wbgetentities', 'ids': '|'.join(part), 'props': props, 'languages': langs, 'format': 'json',
             **({'sitefilter': 'enwiki'} if 'sitelinks' in props else {})})
        for k, v in get_json(url).get('entities', {}).items():
            have[k] = v
        time.sleep(1)
    if need:
        json.dump(have, open(f, 'w', encoding='utf-8'))
    return have


def label(e, lang):
    ls = (e or {}).get('labels', {})
    for l in ([lang, 'mul'] if lang == 'en' else [lang]):
        if l in ls:
            return ls[l]['value']
    return None


def statements(item, prop):
    return [s for s in item.get('claims', {}).get(prop, []) if s.get('rank') != 'deprecated' and s['mainsnak'].get('datavalue')]


def quals(s, prop):
    return [q['datavalue']['value'] for q in s.get('qualifiers', {}).get(prop, []) if q.get('datavalue')]


def for_platform(stmts, plats):
    """the statements about this system if any say so; else the ones about no system in particular"""
    on = [s for s in stmts if any(isinstance(v, dict) and v.get('id') in plats for v in quals(s, 'P400'))]
    return on or [s for s in stmts if not quals(s, 'P400')]


def facts(item, plats, names):
    out = {}
    # release date: the first one on this system, else the first one anywhere
    dates = []
    allp = statements(item, 'P577')
    onp = [s for s in allp if any(isinstance(v, dict) and v.get('id') in plats for v in quals(s, 'P400'))]
    for s in onp or allp:
        v = s['mainsnak']['datavalue']['value']
        m = re.match(r'[+]?(\d{4})-(\d\d)-(\d\d)', v['time'])
        if not m:
            continue
        p = v.get('precision', 9)
        d = m.group(1) + ('-' + m.group(2) if p >= 10 else '') + ('-' + m.group(3) if p >= 11 else '')
        dates.append(d)
    if dates:
        out['released'] = sorted(dates, key=lambda d: (d[:4], d))[0]
    for prop, key in (('P178', 'developer'), ('P123', 'publisher')):
        ids = [s['mainsnak']['datavalue']['value']['id'] for s in for_platform(statements(item, prop), plats)]
        vals = [label(names.get(i), 'en') for i in dict.fromkeys(ids)]
        if any(vals):
            out[key] = [v for v in vals if v]
    gids = list(dict.fromkeys(s['mainsnak']['datavalue']['value']['id'] for s in statements(item, 'P136')))
    if gids:
        out['genre'] = [label(names.get(i), 'en') or i for i in gids]
        ar = [label(names.get(i), 'ar') for i in gids]
        if any(ar):
            out['genre_ar'] = [a for a in ar if a]
    mids = list(dict.fromkeys(s['mainsnak']['datavalue']['value']['id'] for s in statements(item, 'P404')))
    if mids:
        out['modes'] = [label(names.get(i), 'en') or i for i in mids]
    lo = [s['mainsnak']['datavalue']['value'] for s in statements(item, 'P1872')]
    hi = [s['mainsnak']['datavalue']['value'] for s in statements(item, 'P1873')]
    if hi:
        a = int(float(lo[0]['amount'])) if lo else 1
        b = int(float(hi[0]['amount']))
        out['players'] = str(b) if a == b else f'{a}-{b}'
    # review scores: the ones for this system; ones that name no system only when the game is on one system
    rs = statements(item, 'P444')
    on = [s for s in rs if any(v.get('id') in plats for v in quals(s, 'P400') if isinstance(v, dict))]
    if not on and len(statements(item, 'P400')) == 1:
        on = [s for s in rs if not quals(s, 'P400')]
    reviews, seen = [], set()
    for s in on:
        by = [v['id'] for v in quals(s, 'P447') if isinstance(v, dict)]
        who = label(names.get(by[0]), 'en') if by else None
        score = s['mainsnak']['datavalue']['value']
        if not who or not isinstance(score, str) or who in seen:
            continue
        seen.add(who)
        reviews.append({'by': who, 'score': score})
    if reviews:
        out['reviews'] = reviews
    return out


def write(path, sysname, games):
    keyorder = ['title', 'also', 'wikidata', 'libretro', 'keep', 'released', 'developer', 'publisher', 'genre', 'genre_ar', 'modes', 'players', 'reviews']
    lines = ['{', f'  "system": "{sysname}",', '  "source": "Wikidata (CC0), libretro-database (CC BY-SA 4.0)",', '  "games": [']
    for i, g in enumerate(games):
        body = ', '.join(json.dumps(k) + ': ' + json.dumps(g[k], ensure_ascii=False) for k in keyorder if g.get(k))
        lines.append('    { ' + body + ' }' + (',' if i < len(games) - 1 else ''))
    lines += ['  ]', '}', '']
    open(path, 'w', encoding='utf-8', newline='\n').write('\n'.join(lines))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--cache', default=os.path.join(os.environ.get('TEMP', '/tmp'), 'oasis-wikidata'))
    ap.add_argument('--add', action='append', default=[], help='system|title')
    ap.add_argument('--only', help='one system')
    ap.add_argument('--whole', action='store_true', help="download each system's whole game list (query service, slow) instead of searching game by game")
    a = ap.parse_args()
    os.makedirs(a.cache, exist_ok=True)
    os.makedirs(GAMES, exist_ok=True)

    # the games: data/games, and every game that has a description but is not there yet
    db = {}
    for f in glob.glob(os.path.join(GAMES, '*.json')):
        d = json.load(open(f, encoding='utf-8'))
        db[d['system']] = d['games']
    for f in glob.glob(os.path.join(DESC, '*.json')):
        d = json.load(open(f, encoding='utf-8'))
        lst = db.setdefault(d['system'], [])
        known = {norm(t) for g in lst for t in [g['title']] + g.get('also', [])}
        for g in d['games']:
            if norm(g['title']) not in known:
                lst.append({k: g[k] for k in ('title', 'also') if k in g})
    for s in a.add:
        sysname, title = s.split('|', 1)
        lst = db.setdefault(sysname, [])
        if norm(title) not in {norm(t) for g in lst for t in [g['title']] + g.get('also', [])}:
            lst.append({'title': title})

    report, lr_report = [], []
    for sysname in sorted(db):
        if a.only and sysname != a.only:
            continue
        plats = PLATFORMS[sysname]
        games = db[sysname]
        idx = None
        todo = [g for g in games if not g.get('wikidata')]
        for g in todo:
            if idx is None:
                whole = all(os.path.exists(os.path.join(a.cache, f'idx_{sysname}_{p}.json')) for p in plats)
                idx = platform_index(sysname, a.cache) if whole or a.whole else \
                    search_index(sysname, [t for x in todo for t in [x['title']] + x.get('also', [])], a.cache)
            hits = []
            for t in [g['title']] + g.get('also', []):
                hits = sorted(idx.get(norm(t), []))
                if hits:
                    break
            ids = list(dict.fromkeys(q for _, q in hits))
            if len(ids) > 1:
                # more than one: keep the games (not a series or a franchise), then the ones whose own name is this one
                cand = entities(ids, a.cache)
                isgame = [i for i in ids if any(s['mainsnak']['datavalue']['value']['id'] in GAME_KINDS for s in statements(cand.get(i, {}), 'P31'))]
                ids = isgame or ids
                if len(ids) > 1:
                    own = [i for i in ids if norm(label(cand.get(i), 'en') or '') in {norm(t) for t in [g['title']] + g.get('also', [])}]
                    ids = own or ids
            if len(ids) == 1:
                g['wikidata'] = ids[0]
            elif ids:
                cand = entities(ids, a.cache)
                report.append(f'{sysname}|{g["title"]}: more than one: ' + '; '.join(
                    f'{i} {label(cand.get(i), "en")} ({cand.get(i, {}).get("descriptions", {}).get("en", {}).get("value", "")})' for i in ids))
            else:
                report.append(f'{sysname}|{g["title"]}: not found')
        items = entities([g['wikidata'] for g in games if g.get('wikidata')], a.cache)
        refs = set()
        for g in games:
            it = items.get(g.get('wikidata'), {})
            for p in ('P178', 'P123', 'P136', 'P404'):
                refs.update(s['mainsnak']['datavalue']['value']['id'] for s in statements(it, p))
            for s in statements(it, 'P444'):
                refs.update(v['id'] for v in quals(s, 'P447') if isinstance(v, dict))
        names = entities(sorted(refs), a.cache, props='labels')
        for g in games:
            keep = set(g.get('keep', []))   # fields a person wrote by hand: never replaced
            for k in ('released', 'developer', 'publisher', 'genre', 'genre_ar', 'modes', 'players', 'reviews'):
                if k not in keep:
                    g.pop(k, None)
            if g.get('wikidata') in items:
                g.update({k: v for k, v in facts(items[g['wikidata']], plats, names).items() if k not in keep})
        import_module('libretro-games').overlay(sysname, games, a.cache, lr_report)   # this system's own version
        games.sort(key=lambda g: norm(g['title']))
        write(os.path.join(GAMES, f'{sysname}.json'), sysname, games)
        n = len(games)
        print(f'{sysname}: {n} games, {sum(1 for g in games if g.get("wikidata"))} found, '
              f'{sum(1 for g in games if g.get("released"))} dates, {sum(1 for g in games if g.get("reviews"))} reviews', flush=True)
    if report:
        print('\nTo look up by hand (write "wikidata": "Q..." in the game):')
        print('\n'.join(report))
    if lr_report:
        print('\nNot in libretro-database (write "libretro": "<its name>" in the game to match it by hand):')
        print('\n'.join(lr_report))


if __name__ == '__main__':
    main()
