# Arabic translations of LaunchBox Games Database descriptions, a batch at a time (the owner's decision, 2026-12-04):
# for the games Oasis Play has not written its own text for. They go to data/descriptions/launchbox/<system>.json,
# apart from Oasis Play's own texts (data/descriptions), so they can be told apart (or taken out) at any time.
# The English texts are never kept in the repository: only the Arabic translation, the LaunchBox name and id.
#
#   python data/tools/launchbox-batch.py pick --system genesis --min-votes 50 --count 25 --out batch.json
#       the next games to translate (most voted first), with LaunchBox's English text, into a work file (not the repo)
#   python data/tools/launchbox-batch.py add --system genesis --file ar.json
#       ar.json = {"<LaunchBox DatabaseID>": "<Arabic text>", ...}: adds them to data/descriptions/launchbox/<system>.json
#   python data/tools/launchbox-batch.py count --min-votes 50
#       how many are done and left, per system
#   launchbox-skip.txt: games never translated (sexual, or speaking badly of Islam); pick skips them, add refuses them
import argparse, glob, json, os, sys
import xml.etree.ElementTree as ET

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from importlib import import_module
norm = import_module('wikidata-games').norm
DESC = os.path.join(os.path.dirname(HERE), 'descriptions')
OUT = os.path.join(DESC, 'launchbox')

# ES-DE system -> LaunchBox platforms (the same as linux/OasisPlay/Setup/GameList.cs and get-metadata.ps1)
PLATFORMS = {
    'psx': ['Sony Playstation'], 'ps2': ['Sony Playstation 2'], 'ps3': ['Sony Playstation 3'], 'psp': ['Sony PSP'],
    'switch': ['Nintendo Switch'], 'switch2': ['Nintendo Switch 2'], 'wiiu': ['Nintendo Wii U'], 'wii': ['Nintendo Wii'],
    'gc': ['Nintendo GameCube'], 'n64': ['Nintendo 64'], 'n3ds': ['Nintendo 3DS'], 'nds': ['Nintendo DS'],
    'snes': ['Super Nintendo Entertainment System'], 'nes': ['Nintendo Entertainment System'], 'dreamcast': ['Sega Dreamcast'],
    'saturn': ['Sega Saturn'], 'genesis': ['Sega Genesis'], 'segacd': ['Sega CD'], 'sega32x': ['Sega 32X'],
    'msx': ['Microsoft MSX', 'Microsoft MSX2', 'Microsoft MSX2+'],
    'gb': ['Nintendo Game Boy'], 'gbc': ['Nintendo Game Boy Color'], 'gba': ['Nintendo Game Boy Advance'],
    'mastersystem': ['Sega Master System'], 'gamegear': ['Sega Game Gear'],
    'atari2600': ['Atari 2600'], 'atari7800': ['Atari 7800'], 'arcade': ['Arcade'],
    'pcenginecd': ['NEC TurboGrafx-CD'], 'xbox': ['Microsoft Xbox'], 'xbox360': ['Microsoft Xbox 360'], 'psvita': ['Sony Playstation Vita'],
}
SYS_OF = {p: s for s, ps in PLATFORMS.items() for p in ps}
SKIP_FILE = os.path.join(HERE, 'launchbox-skip.txt')   # games never translated (pornographic, insulting Islam or Saudi Arabia)
DEFAULT_XML = os.path.join(os.environ.get('TEMP', '/tmp'), 'launchbox-meta', 'Metadata.xml')


def launchbox(xml):
    """LaunchBox's games on our systems: {system: [{id, name, alt, votes, overview}]}"""
    games, alt = {}, {}
    for _, e in ET.iterparse(xml):
        if e.tag == 'Game':
            sysname = SYS_OF.get(e.findtext('Platform') or '')
            if sysname and (e.findtext('Overview') or '').strip():
                games.setdefault(sysname, []).append({
                    'id': e.findtext('DatabaseID'), 'name': e.findtext('Name') or '', 'alt': [],
                    'votes': int(e.findtext('CommunityRatingCount') or 0), 'overview': e.findtext('Overview').strip()})
            e.clear()
        elif e.tag == 'GameAlternateName':
            alt.setdefault(e.findtext('DatabaseID'), []).append(e.findtext('AlternateName') or '')
            e.clear()
        elif e.tag in ('GameImage', 'PlatformAlternateName', 'Emulator', 'EmulatorPlatform', 'Files'):   # (not Platform: a game's platform is one too)
            e.clear()
    for lst in games.values():
        for g in lst:
            g['alt'] = [a for a in dict.fromkeys(alt.get(g['id'], [])) if a and norm(a) and norm(a) != norm(g['name'])]
    return games


def skipped():
    """{(system, id)} from launchbox-skip.txt"""
    if not os.path.exists(SKIP_FILE):
        return set()
    return {tuple(l.split('#')[0].split()[:2]) for l in open(SKIP_FILE, encoding='utf-8') if l.split('#')[0].strip()}


def own(sysname):
    """the names Oasis Play wrote its own text for (data/descriptions), normalized"""
    p = os.path.join(DESC, f'{sysname}.json')
    if not os.path.exists(p):
        return set()
    return {norm(t) for g in json.load(open(p, encoding='utf-8'))['games'] if g.get('ar') for t in [g['title']] + g.get('also', [])}


def done(sysname):
    p = os.path.join(OUT, f'{sysname}.json')
    return json.load(open(p, encoding='utf-8'))['games'] if os.path.exists(p) else []


def todo(lb, sysname, min_votes):
    mine, have, skip = own(sysname), {g['launchbox'] for g in done(sysname)}, skipped()
    left, seen = [], set()
    for g in sorted(lb.get(sysname, []), key=lambda g: (-g['votes'], g['name'])):
        names = {norm(n) for n in [g['name']] + g['alt']}
        if g['votes'] < min_votes or g['id'] in have or (sysname, g['id']) in skip or names & mine or norm(g['name']) in seen:
            continue
        seen.add(norm(g['name']))
        left.append(g)
    return left


def write(sysname, games):
    os.makedirs(OUT, exist_ok=True)
    games = sorted(games, key=lambda g: (norm(g['title']), g['launchbox']))
    lines = ['{', f'  "system": "{sysname}",', '  "source": "LaunchBox Games Database (gamesdb.launchbox-app.com), translated to Arabic by Oasis Play",', '  "games": [']
    for i, g in enumerate(games):
        body = ', '.join(json.dumps(k) + ': ' + json.dumps(g[k], ensure_ascii=False) for k in ('title', 'also', 'launchbox', 'ar') if g.get(k))
        lines.append('    { ' + body + ' }' + (',' if i < len(games) - 1 else ''))
    lines += ['  ]', '}', '']
    open(os.path.join(OUT, f'{sysname}.json'), 'w', encoding='utf-8', newline='\n').write('\n'.join(lines))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('cmd', choices=['pick', 'add', 'count'])
    ap.add_argument('--xml', default=DEFAULT_XML)
    ap.add_argument('--system')
    ap.add_argument('--min-votes', type=int, default=50)
    ap.add_argument('--count', type=int, default=25)
    ap.add_argument('--out')
    ap.add_argument('--file')
    a = ap.parse_args()
    lb = launchbox(a.xml)
    if a.cmd == 'count':
        for s in sorted(PLATFORMS):
            print(f'{s}: {len(done(s))} done, {len(todo(lb, s, a.min_votes))} left (>= {a.min_votes} votes)')
    elif a.cmd == 'pick':
        batch = todo(lb, a.system, a.min_votes)[:a.count]
        json.dump(batch, open(a.out, 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
        print(f'{len(batch)} games -> {a.out}')
    else:
        ar = json.load(open(a.file, encoding='utf-8'))
        byid = {g['id']: g for g in lb.get(a.system, [])}
        games = {g['launchbox']: g for g in done(a.system)}
        for i, text in ar.items():
            if (a.system, i) in skipped():
                raise SystemExit(f'{i} is in launchbox-skip.txt')
            g = byid[i]
            if text.startswith('COPY:'):   # the same LaunchBox text, already translated on another system: "COPY:<system>:<id>"
                _, s, other = text.split(':')
                text = next(x['ar'] for x in done(s) if x['launchbox'] == other)
            if '"' in text:
                raise SystemExit(f'{g["name"]}: write quotes as «», not "')
            games[i] = {'title': g['name'], 'also': g['alt'], 'launchbox': i, 'ar': text.strip()}
        write(a.system, list(games.values()))
        print(f'{a.system}: {len(games)} translated')


if __name__ == '__main__':
    main()
