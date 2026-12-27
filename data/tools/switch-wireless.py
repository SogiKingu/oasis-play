# Which Switch and Switch 2 games have local wireless play (each player on their own console), for playing with a friend, each on
# their own PC (linux/OasisPlay/SwitchPlay.cs). From Nintendo of Europe's public game search: the title ID and the number of players
# "local wireless" on each game's page. Facts only; no text or picture of theirs is kept.
#
#   python data/tools/switch-wireless.py            writes data/online/switch-wireless.json again
#
# A game that is not in it plays over the host's screen, like the other consoles. "more" is written by hand (a game sold only in
# another region, "ID": "Name") and is kept.
import json, os, re, sys, unicodedata, urllib.parse, urllib.request

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'online', 'switch-wireless.json')
URL = 'https://searching.nintendo-europe.com/en/select?'

def plain(t):
    """as SwitchPlay.Plain: letters and numbers only, no accents"""
    return re.sub('[^a-z0-9]', '', unicodedata.normalize('NFD', t).encode('ascii', 'ignore').decode().lower())

def clean(t):
    """the game's own name: no marks, no "for Nintendo Switch", no "Switch 2 Edition" """
    t = re.sub('[™®©\xa0]', lambda m: ' ' if m[0] == '\xa0' else '', t)
    t = re.sub(r'\s*[-–—:]?\s*(for\s+)?Nintendo Switch( 2)?( Edition)?( Upgrade Pack)?\b.*$', '', t, flags=re.I)
    return re.sub(r'\s+', ' ', t).strip()

def fetch():
    docs, at = [], 0
    while True:
        q = urllib.parse.urlencode([('q', '*:*'), ('fq', 'type:GAME'), ('fq', 'players_to_local_i:[2 TO *]'), ('sort', 'fs_id asc'),
                                    ('fl', 'title,application_id_s,players_to_local_i'), ('rows', 500), ('start', at), ('wt', 'json')])
        r = json.load(urllib.request.urlopen(urllib.request.Request(URL + q, headers={'User-Agent': 'Mozilla/5.0'}), timeout=60))['response']
        docs += r['docs']; at += 500
        if at >= r['numFound']: return docs

def main():
    old = json.load(open(OUT, encoding='utf-8')) if os.path.exists(OUT) else {}
    games = {}
    for d in fetch():
        i = (d.get('application_id_s') or '').upper()
        if re.fullmatch('[0-9A-F]{13}000', i) and plain(clean(d['title'])): games.setdefault(i, set()).add(clean(d['title']))
    if len(games) < 300: sys.exit(f'only {len(games)} games: the search has changed, nothing written')
    # (the shortest of a game's names: "Mario Kart 8 Deluxe", not its bundle)
    new = {'_about': 'Switch and Switch 2 games with local wireless play, by title ID. Made by data/tools/switch-wireless.py from the facts on '
                     "Nintendo of Europe's public game pages. more: added by hand.", 'more': old.get('more', {}),
           'games': {i: min(games[i], key=lambda n: (len(n), n)) for i in sorted(games, key=lambda i: (plain(min(games[i], key=len)), i))}}
    with open(OUT, 'w', encoding='utf-8', newline='\n') as f: f.write(json.dumps(new, ensure_ascii=False, indent=1) + '\n')
    gone = set(old.get('games', {})) - set(games)
    print(f'{len(games)} games' + (f'; no longer listed: {len(gone)}: ' + ', '.join(sorted(old["games"][i] for i in gone)) if gone else ''))

if __name__ == '__main__': main()
