# Which DS games can be played over local wireless with a cartridge in each console, for playing with a friend, each on their own PC
# (linux/OasisPlay/DsPlay.cs). From GameTDB's list of DS games, which counts those players apart ("multi cart") from the ones who
# got a small game sent to them ("single cart": not what two PCs with the game do). Facts only; no text or picture of theirs is kept.
#
#   python data/tools/ds-wireless.py <dstdb.zip from gametdb.com>            writes data/online/ds-wireless.json again
#
# By the game's code, which is in the file itself: "A2DE" is A2D here, as the last letter is only the region.
# "more" is written by hand ("ABC": "Name") and is kept; "not" too: games the list has wrong (["ABC"]).
import json, os, re, sys, unicodedata, zipfile
import xml.etree.ElementTree as ET

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'online', 'ds-wireless.json')

def plain(t):
    """as DsPlay.Plain: letters and numbers only, no accents"""
    return re.sub('[^a-z0-9]', '', unicodedata.normalize('NFD', t).encode('ascii', 'ignore').decode().lower())

def main():
    old = json.load(open(OUT, encoding='utf-8')) if os.path.exists(OUT) else {}
    games = {}
    for g in ET.fromstring(zipfile.ZipFile(sys.argv[1]).read('dstdb.xml')).iter('game'):
        i = g.findtext('id') or ''; n = g.find('input')
        if (g.findtext('type') or '') not in ('DS', 'DSi') or not re.fullmatch('[A-Z0-9]{4}', i) or n is None or int(n.get('players-multi-cart') or 0) < 2: continue
        t = {l.get('lang'): re.sub(r'\s+', ' ', l.findtext('title') or '').strip() for l in g.iter('locale')}
        t = t.get('EN') or next(iter(t.values()), '')
        if re.search(r'\((?:Kiosk |Trial )?Demo\)|\(Kiosk\)', t): continue
        # (the name most players know: the American or European game's, before the Japanese one's)
        games.setdefault(i[:3], {})[i[3]] = re.sub(r'\s*\([^)]*\)$', '', t)
    games = {c: next((r[k] for k in 'EPXUVDFSI' if r.get(k)), next(iter(r.values()))) for c, r in games.items() if c not in old.get('not', [])}
    if len(games) < 500: sys.exit(f'only {len(games)} games: the source has changed, nothing written')
    games = {c: games[c] for c in sorted(games, key=lambda c: (plain(games[c]), c))}
    new = {'_about': 'DS games with local wireless play, by the first three letters of the game code. Made by data/tools/ds-wireless.py '
                     'from the facts in GameTDB. more, not: by hand.', 'more': old.get('more', {}), 'not': old.get('not', []), 'games': games}
    with open(OUT, 'w', encoding='utf-8', newline='\n') as f: f.write(json.dumps(new, ensure_ascii=False, indent=1) + '\n')
    print(f'{len(games)} games')

if __name__ == '__main__': main()
