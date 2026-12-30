# Which Game Boy, Game Boy Color, Game Boy Advance and Game Gear games have something for two players over the link cable, for playing with a friend
# (linux/OasisPlay/GbCable.cs, LinkPlay.cs). From libretro-database's count of players (metadat/maxusers; CC BY-SA 4.0): each of these consoles has one
# set of buttons, so a game for two or more is one for the cable. Facts only.
#
#   python data/tools/gb-link.py gb <"Nintendo - Game Boy.dat"> <"Nintendo - Game Boy Color.dat">        writes data/online/gb-link.json again
#   python data/tools/gb-link.py gba <"Nintendo - Game Boy Advance.dat">                                 writes data/online/gba-link.json again
#   python data/tools/gb-link.py gear <"Sega - Game Gear.dat">                                           writes data/online/gear-link.json again
#
# "two": names of games without their region; "four": the ones for three or more. The list gives one player to many a Game Boy game that only trades or
# fights over the cable (Pokemon Gold), so one that is not in it is looked at itself (GbCable.Starts). "not" and "also" are written by hand and are kept:
# games that use the cable for the printer only, and games for two that the list has as one player's. "one" (Game Boy Advance): the list's games for one
# player, letters and numbers only: a game that is in neither (a translated or homemade one) is looked at itself (LinkPlay.cs).
import io, json, os, re, sys, unicodedata

HERE = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'online')
KINDS = {'gb': ('gb-link.json', 'Game Boy', 300), 'gba': ('gba-link.json', 'Game Boy Advance', 400), 'gear': ('gear-link.json', 'Game Gear', 80)}

def plain(t):
    """as GbCable.Plain: no brackets, "X, The - Y" as "The X - Y", letters and numbers only, no accents"""
    t = re.sub(r'\[[^\]]*\]|\([^)]*\)', '', t).strip(); t = re.sub(r'^(.*?), (The|A|An)\b', r'\2 \1', t)
    return re.sub('[^a-z0-9]', '', unicodedata.normalize('NFD', t).encode('ascii', 'ignore').decode().lower())

def main():
    if len(sys.argv) < 3 or sys.argv[1] not in KINDS: sys.exit('gb, gba or gear, then the lists')
    name, console, least = KINDS[sys.argv[1]]; out = os.path.join(HERE, name)
    old = json.load(open(out, encoding='utf-8')) if os.path.exists(out) else {}
    no, also = old.get('not', []), old.get('also', []); bad = {plain(x) for x in no}; two, four, one = {}, {}, {}
    for f in sys.argv[2:]:
        for n, u in re.findall(r'comment "([^"]*)"\s+users (\d+)', io.open(f, encoding='utf-8').read()):
            n = re.sub(r'\s*[\[(].*$', '', n).strip(); k = plain(n)
            if int(u) < 2: one.setdefault(k, n)
            if int(u) > 1 and k not in bad: (four if int(u) > 2 and sys.argv[1] == 'gba' else two).setdefault(k, n)
    two = {k: n for k, n in two.items() if k not in four}
    if len(two) + len(four) < least: sys.exit(f'only {len(two) + len(four)} games: the source has changed, nothing written')
    j = {'_about': f'{console} games with play over the link cable. Made by data/tools/gb-link.py from the facts in libretro-database (CC BY-SA 4.0). not, also: by hand.', 'not': no}
    if also: j['also'] = also
    j['two'] = sorted(two.values())
    if four: j['four'] = sorted(four.values())
    if sys.argv[1] == 'gba': j['one'] = sorted(k for k in one if k not in two and k not in four)
    with io.open(out, 'w', encoding='utf-8', newline='\n') as f: f.write(json.dumps(j, ensure_ascii=False, indent=1) + '\n')
    print(len(two), 'games for two,', len(four), 'for more')

main()
