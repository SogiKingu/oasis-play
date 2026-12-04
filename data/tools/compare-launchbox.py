# Compares Oasis Play's own game database (data/games + data/descriptions) with the LaunchBox game info an
# Oasis Play install already has (Tools\GameLauncher\metadata-auto.json), to see how far ours goes before switching.
# Reads only; writes the report (Markdown) where --out says.
#
#   python data/tools/compare-launchbox.py --root E:\ --out report.md
import argparse, glob, json, os, re, sys
import xml.etree.ElementTree as ET

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from importlib import import_module
wg = import_module('wikidata-games')
norm = wg.norm
DATA = wg.DATA


def company(s):
    s = (s or '').lower()
    s = re.sub(r'\b(inc|ltd|llc|co|corp|corporation|company|entertainment|interactive|studios?|games|software|limited|of america|america|europe|japan|usa)\b\.?', '', s)
    return re.sub(r'[^a-z0-9]', '', s)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--root', required=True, help='an Oasis Play install (E:\\)')
    ap.add_argument('--out', required=True)
    a = ap.parse_args()

    lb = json.load(open(os.path.join(a.root, 'Tools', 'GameLauncher', 'metadata-auto.json'), encoding='utf-8-sig'))
    ours, desc = {}, {}
    for f in glob.glob(os.path.join(DATA, 'games', '*.json')):
        d = json.load(open(f, encoding='utf-8'))
        for g in d['games']:
            for t in [g['title']] + g.get('also', []):
                ours.setdefault(f"{d['system']}|{norm(t)}", g)
    for f in glob.glob(os.path.join(DATA, 'descriptions', '*.json')):
        d = json.load(open(f, encoding='utf-8'))
        for g in d['games']:
            for t in [g['title']] + g.get('also', []):
                desc.setdefault(f"{d['system']}|{norm(t)}", g)
    # the name each game file is shown under (ES-DE's game lists)
    shown = {}
    for gl in glob.glob(os.path.join(a.root, 'ES-DE', 'ES-DE', 'gamelists', '*', 'gamelist.xml')):
        sysname = os.path.basename(os.path.dirname(gl))
        for e in ET.parse(gl).getroot().iter('game'):
            p = os.path.basename((e.findtext('path') or '').replace('./', ''))
            shown[f'{sysname}|{p}'] = e.findtext('name') or ''

    rows = {'games': 0, 'ours': 0, 'date': 0, 'date_same': 0, 'dev': 0, 'dev_same': 0, 'pub': 0, 'pub_same': 0,
            'genre': 0, 'players': 0, 'reviews': 0, 'lb_rating': 0, 'ar': 0, 'en': 0, 'lb_desc': 0}
    diffs, missing = [], []
    for m in lb:
        sysname, file = m['system'], m['file']
        name = shown.get(f'{sysname}|{file}', '')
        base = os.path.splitext(file)[0]
        g = next((ours[k] for k in (f'{sysname}|{norm(name)}', f'{sysname}|{norm(base)}') if k in ours), None)
        d = next((desc[k] for k in (f'{sysname}|{norm(name)}', f'{sysname}|{norm(base)}') if k in desc), None)
        rows['games'] += 1
        rows['lb_desc'] += bool(m.get('desc'))
        rows['lb_rating'] += bool(m.get('rating'))
        rows['ar'] += bool(d and d.get('ar'))
        rows['en'] += bool(d and d.get('en'))
        title = name or base
        if not g or not (g.get('wikidata') or g.get('libretro')):
            missing.append(f'{sysname} | {title}')
            continue
        rows['ours'] += 1
        if g.get('released'):
            rows['date'] += 1
            ly = (m.get('releasedate') or '')[:4]
            if ly == g['released'][:4]:
                rows['date_same'] += 1
            elif ly:
                diffs.append(f'{sysname} | {title} | year | LaunchBox {ly} | ours {g["released"]}')
        for key, lbk, n in (('developer', 'developer', 'dev'), ('publisher', 'publisher', 'pub')):
            if g.get(key):
                rows[n] += 1
                lbv = {company(x) for x in re.split(r'[;,/]', m.get(lbk) or '') if company(x)}
                ov = {company(x) for x in g[key]}
                if lbv & ov or any(x and y and (x in y or y in x) for x in lbv for y in ov):
                    rows[n + '_same'] += 1
                elif lbv:
                    diffs.append(f'{sysname} | {title} | {key} | LaunchBox {m.get(lbk)} | ours {", ".join(g[key])}')
        rows['genre'] += bool(g.get('genre'))
        rows['players'] += bool(g.get('players') or any('multi' in x or 'co-op' in x or 'two-player' in x for x in g.get('modes', [])))
        rows['reviews'] += bool(g.get('reviews'))

    n = rows['games']
    pct = lambda x: f'{x} ({round(100 * x / n) if n else 0}%)'
    out = [
        '# Oasis Play database vs LaunchBox', '',
        f'Games in the game lists with LaunchBox info: **{n}**', '',
        '| | Oasis Play | LaunchBox |', '|---|---|---|',
        f'| Game found | {pct(rows["ours"])} | {n} |',
        f'| Arabic description | {pct(rows["ar"])} | 0 |',
        f'| English description | {pct(rows["en"])} | {pct(rows["lb_desc"])} |',
        f'| Release date | {pct(rows["date"])} (same year as LaunchBox: {rows["date_same"]}) | |',
        f'| Developer | {pct(rows["dev"])} (same as LaunchBox: {rows["dev_same"]}) | |',
        f'| Publisher | {pct(rows["pub"])} (same as LaunchBox: {rows["pub_same"]}) | |',
        f'| Genre | {pct(rows["genre"])} | |',
        f'| Multiplayer known | {pct(rows["players"])} | |',
        f'| Critics\' score | {pct(rows["reviews"])} | community rating: {pct(rows["lb_rating"])} |', '',
        f'## Not found in Wikidata or libretro-database yet ({len(missing)})', ''] + [f'- {x}' for x in sorted(missing)] + [
        '', f'## Different from LaunchBox ({len(diffs)})', '', '| System | Game | What | LaunchBox | Ours |', '|---|---|---|---|---|'] + \
        [f'| {x.replace(" | ", " | ")} |' for x in sorted(diffs)] + ['']
    open(a.out, 'w', encoding='utf-8', newline='\n').write('\n'.join(out))
    print('\n'.join(out[:16]))


if __name__ == '__main__':
    main()
