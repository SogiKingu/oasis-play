# Which Game Boy and Game Boy Color games have something for two players over the link cable, for playing with a friend, each on their own PC
# (linux/OasisPlay/GbCable.cs). From libretro-database's count of players (metadat/maxusers; CC BY-SA 4.0): a Game Boy has one set of buttons, so a
# game for two or more is one for the cable. Facts only.
#
#   python data/tools/gb-link.py <"Nintendo - Game Boy.dat"> <"Nintendo - Game Boy Color.dat">        writes data/online/gb-link.json again
#
# "two": names of games without their region. The list gives one player to many a game that only trades or fights over the cable (Pokemon Gold), so
# a game that is not in it is looked at itself (GbCable.Starts). "not" is written by hand and is kept: games that use the cable for the printer only.
import io, json, os, re, sys, unicodedata

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'online', 'gb-link.json')

def plain(t):
    """as GbCable.Plain: no brackets, "X, The - Y" as "The X - Y", letters and numbers only, no accents"""
    t = re.sub(r'\[[^\]]*\]|\([^)]*\)', '', t).strip(); t = re.sub(r'^(.*?), (The|A|An)\b', r'\2 \1', t)
    return re.sub('[^a-z0-9]', '', unicodedata.normalize('NFD', t).encode('ascii', 'ignore').decode().lower())

def main():
    old = json.load(open(OUT, encoding='utf-8')) if os.path.exists(OUT) else {}
    two, no = {}, old.get('not', [])
    for f in sys.argv[1:3]:
        for n, u in re.findall(r'comment "([^"]*)"\s+users (\d+)', io.open(f, encoding='utf-8').read()):
            n = re.sub(r'\s*[\[(].*$', '', n).strip()
            if int(u) > 1 and plain(n) not in {plain(x) for x in no}: two.setdefault(plain(n), n)
    if len(two) < 300: sys.exit(f'only {len(two)} games: the source has changed, nothing written')
    out = {'_about': 'Game Boy games with play over the link cable. Made by data/tools/gb-link.py from the facts in libretro-database (CC BY-SA 4.0). not: by hand.', 'not': no, 'two': sorted(two.values())}
    with io.open(OUT, 'w', encoding='utf-8', newline='\n') as f: f.write(json.dumps(out, ensure_ascii=False, indent=1) + '\n')
    print(len(two), 'games')

main()
