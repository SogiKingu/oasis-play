# Which 3DS games have local wireless play (each player on their own console), for playing with a friend, each on their own PC
# (linux/OasisPlay/ThreeDsPlay.cs). From Nintendo of Europe's public game search ("local play") and GameTDB's list of 3DS games
# (more than one player: a handheld's players are each on their own). Facts only; no text or picture of theirs is kept.
#
#   python data/tools/3ds-wireless.py <3dstdb.zip from gametdb.com>            writes data/online/3ds-wireless.json again
#
# By the game's product code, which is in the file itself: "CTR-P-AMKP" is AMK here, as the last letter is only the region.
# "names": games whose code neither says. "more" is written by hand ("ABC": "Name") and is kept.
import json, os, re, sys, unicodedata, urllib.parse, urllib.request, zipfile
import xml.etree.ElementTree as ET

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'online', '3ds-wireless.json')
URL = 'https://searching.nintendo-europe.com/en/select?'

def plain(t):
    """as ThreeDsPlay.Plain: letters and numbers only, no accents"""
    return re.sub('[^a-z0-9]', '', unicodedata.normalize('NFD', t).encode('ascii', 'ignore').decode().lower())

def clean(t): return re.sub(r'\s+', ' ', re.sub('[™®©\xa0\ufffd\x80-\x9f]', lambda m: ' ' if m[0] == '\xa0' else '', t)).strip()

def europe():
    q = urllib.parse.urlencode([('q', '*:*'), ('fq', 'type:GAME'), ('fq', 'system_names_txt:3ds'), ('fq', 'local_play:true'),
                                ('fl', 'title,product_code_txt,system_names_txt'), ('rows', 1000), ('wt', 'json')])
    r = json.load(urllib.request.urlopen(urllib.request.Request(URL + q, headers={'User-Agent': 'Mozilla/5.0'}), timeout=60))['response']
    for d in r['docs']:
        if 'Nintendo 3DS' not in d.get('system_names_txt', []) or 'Nintendo DSi' in d['system_names_txt']: continue
        yield clean(d['title']), [m[1] for c in d.get('product_code_txt', []) if (m := re.fullmatch(r'(?:CTR|KTR)[A-Z]([A-Z0-9]{3})[A-Z0-9]', c))]

def gametdb(path):
    for g in ET.fromstring(zipfile.ZipFile(path).read('3dstdb.xml')).iter('game'):
        i = g.findtext('id') or ''; n = g.find('input'); w = g.find('wi-fi'); t = g.findtext("locale[@lang='EN']/title") or ''
        if (g.findtext('type') or '') in ('Homebrew',) or not re.fullmatch('[A-Z0-9]{4}', i) or not plain(t): continue
        if int(n.get('players') or 0) < 2 if n is not None else True: continue
        yield clean(re.sub(r'\s*\((?:Demo|Kiosk)[^)]*\)', '', t)), i[:3]

def main():
    old = json.load(open(OUT, encoding='utf-8')) if os.path.exists(OUT) else {}
    codes, names = {}, set()
    for n, cs in europe():
        for c in cs: codes.setdefault(c, []).append(n)
        if not cs: names.add(n)
    eu = len(codes)
    for n, c in gametdb(sys.argv[1]): codes.setdefault(c, []).append(n)
    if eu < 80 or len(codes) < 150: sys.exit(f'only {eu} and {len(codes)} games: a source has changed, nothing written')
    games = {c: codes[c][0] for c in sorted(codes, key=lambda c: (plain(codes[c][0]), c))}
    names = sorted((n for n in names if plain(n) not in {plain(x) for l in codes.values() for x in l}), key=plain)
    new = {'_about': '3DS games with local wireless play, by the first three letters of the product code. Made by data/tools/3ds-wireless.py '
                     "from the facts on Nintendo of Europe's public game pages and in GameTDB. more: added by hand.",
           'more': old.get('more', {}), 'names': names, 'games': games}
    with open(OUT, 'w', encoding='utf-8', newline='\n') as f: f.write(json.dumps(new, ensure_ascii=False, indent=1) + '\n')
    print(f'{len(games)} games by code ({eu} from Nintendo), {len(names)} by name')

if __name__ == '__main__': main()
