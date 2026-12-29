# Which PSP games play online with people over the internet again ("infrastructure" on the PSP), through the servers PPSSPP knows
# (linux/OasisPlay/PspNet.cs). Facts only, from the list PPSSPP itself reads when such a game goes online: the game, its disc numbers and how
# well it works (score: 5 perfect, 4 playable, less: not yet). Only 4 and 5, and only the disc numbers that list names: another region's is often another server.
#
#   python data/tools/psp-infra.py            writes data/online/psp-infra.json again
import json, os, re, urllib.request

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'online', 'psp-infra.json')
LIST = 'http://metadata.ppsspp.org/infra-dns.json'

req = urllib.request.Request(LIST, headers={'User-Agent': 'Mozilla/5.0'})
games = {}
for g in json.loads(urllib.request.urlopen(req, timeout=60).read().decode('utf-8'))['games']:
    ids = sorted({i for i in g.get('known_working_ids', []) if re.fullmatch(r'[A-Z]{4}\d{5}', i)} - set(g.get('not_working_ids', [])))
    if (g.get('score') or 0) >= 4 and ids: games[g['name']] = ids
with open(OUT, 'w', encoding='utf-8', newline='\n') as f:
    f.write('{\n "source": "' + LIST + '",\n "games": {\n' + ',\n'.join(f'  {json.dumps(n, ensure_ascii=False)}: {json.dumps(i)}' for n, i in sorted(games.items())) + '\n }\n}\n')
print(len(games), 'games,', sum(map(len, games.values())), 'disc numbers')
