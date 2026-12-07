# second part of the catalog: romhack.ing entries straight from their pages (raw JSON: id -> {t, p, v, a, tags, dat}),
# the No-Intro name found from the page's own SHA-1 in the dats. Prints the entries as JSON lines for make-patches.py to add.
import re, json, sys, collections
D = r'E:/Build/game-data-check/sources/libretro/metadat/no-intro/'
dats = {'nes': 'Nintendo - Nintendo Entertainment System.dat', 'snes': 'Nintendo - Super Nintendo Entertainment System.dat', 'gb': 'Nintendo - Game Boy.dat',
        'gbc': 'Nintendo - Game Boy Color.dat', 'gba': 'Nintendo - Game Boy Advance.dat', 'genesis': 'Sega - Mega Drive - Genesis.dat', 'nds': 'Nintendo - Nintendo DS.dat'}
plat = {'NES': ['nes'], 'FDS': ['nes'], 'SNES': ['snes'], 'GB': ['gb', 'gbc'], 'GBC': ['gbc', 'gb'], 'GBA': ['gba'], 'GEN': ['genesis'], 'NDS': ['nds'], 'PSP': ['psp'], 'GCN': ['gc'], 'SMS': ['mastersystem'], 'GG': ['gamegear'], 'N64': ['n64'], 'SegaCD': ['segacd'], 'PSX': ['psx'], 'PS1': ['psx'], 'PS2': ['ps2']}
bysha = {}; byname = collections.defaultdict(set)
for sysk, f in dats.items():
    for m in re.finditer(r'rom \( name "(.*?)\.(\w+)" size \d+ crc \w+ (?:md5 \w+ )?sha1 (\w+)', open(D + f, encoding='utf-8', errors='replace').read()):
        bysha[m.group(3).lower()] = (sysk, m.group(1), m.group(2)); byname[(sysk, m.group(1))].add(m.group(3).lower())
ED = 'EternalDreamAR (Mansour Sorosoro, R-K)'; ATH = 'Athbi Alshlyh (AthbiStudio)'
def who(a):
    a = [x for x in a]
    if a == ['q8fft']: return ATH
    if set(a) >= {'EternalDreamAR', 'MansourSorosoro'}: return ED
    return ', '.join(a)
ROM = {'sNNv5JQBNs8FWu0Cqnbm': 'Captain Tsubasa II - Super Striker (Japan)', 'EdNv5JQBNs8FWu0C2YGT': 'Captain Tsubasa II - Super Striker (Japan)',
 'C9Nv5JQBNs8FWu0C8Yei': 'Kunio-kun no Nekketsu Soccer League (Japan)', 'YtNv5JQBNs8FWu0Cs3i-': 'Nekketsu Kakutou Densetsu (Japan)',
 '69Nv5JQBNs8FWu0CpHXt': 'Majou Densetsu II - Daimashikyou Galious (Japan)', '8NNw5JQBNs8FWu0CAIpd': 'Super Mario Bros. (World)', 'idNv5JQBNs8FWu0CsHcI': 'Gimmick! (Japan) (En)',
 'I9Nv5JQBNs8FWu0C_Ir3': 'Contra Force (USA)', 'rNNv5JQBNs8FWu0C7IU5': 'Double Dragon (USA)', 'PdNv5JQBNs8FWu0C2oEr': 'Super Arabian (Japan) (En)', 'otNv5JQBNs8FWu0C1H9-': 'Super Mario Bros. (World)',
 'fdNv5JQBNs8FWu0C24Gb': 'Prince of Persia (USA)', 'YNNv5JQBNs8FWu0C24ER': 'Bomberman (Japan) (En)', 'gtNv5JQBNs8FWu0C44Pa': 'Aladdin (Unl)', 'AtNw5JQBNs8FWu0CAIum': 'Aladdin 3 (Unl)',
 'F9Nv5JQBNs8FWu0CwXtZ': 'Bad Dudes (USA)', 'qtNv5JQBNs8FWu0C8IZU': 'Baseball (Japan) (En)', 'P9Nv5JQBNs8FWu0C-Ynt': 'Galaxian (Japan) (En)', '9NNv5JQBNs8FWu0C1X-w': 'Adventure Island (USA)',
 '7NNv5JQBNs8FWu0C_Ik_': 'Double Dragon II - The Revenge (USA)', 'pNNw5JQBNs8FWu0CBowU': 'Legend of Zelda, The - Ocarina of Time (Europe) (En,Fr,De) (Rev 1)', '_tNv5JQBNs8FWu0C0X6f': 'Captain Tsubasa (Japan)'}
def clean(n): return re.sub(r'\s*\([^)]*\)', '', n).strip()
raw = json.load(open(sys.argv[1], encoding='utf-8')); skip = set(sys.argv[2].split(',')) if len(sys.argv) > 2 else set()
for pid, j in raw.items():
    if pid in skip or j.get('err'): continue
    systems = plat.get((j.get('p') or ['?'])[0])
    if not systems: print('# no system:', pid, j['t'], j.get('p'), file=sys.stderr); continue
    dat = j.get('dat') or ''
    shas = [s.lower() for s in re.findall(r'\b[0-9A-Fa-f]{40}\b', re.sub(r'(?<=[0-9A-Fa-f]{8}) (?=[0-9A-Fa-f]{8})', '', dat))]
    hit = [bysha[s] for s in shas if s in bysha]
    names = sorted({h[1] for h in hit})
    if not names and pid in ROM: names = [ROM[pid]]
    if not names:   # the page's own name
        m = re.search(r'(?:No-Intro Name|Database match|Game|File|Name):?\s*(.+?)(?:\.\w{2,3})?\s*(?:\||$| - NOINTRO)', dat) or re.search(r'\*\s*(?:\d{4} - )?(.+?)\.(?:nes|sfc|smc|gba|gb|gbc|md|bin|nds)', dat)
        names = [m.group(1).strip()] if m else []
        print('# not in the dats:', pid, j['t'], names, file=sys.stderr)
    for n in names:
        if systems[0] in dats and not any((x, n) in byname for x in systems): print('# name not in the dat:', n, file=sys.stderr)
    allsha = set(shas)
    for n in names:
        for s in systems: allsha |= byname.get((s, n), set())
    header = None
    if systems[0] in ('nes', 'snes') and hit:
        exts = {h[2] for h in hit}
        # the page's "File" and "ROM" hashes differ: the patch was made on the file with its header (NES 16 bytes, SNES 512)
        if len(set(shas)) >= 2: header = True
        elif systems[0] == 'nes': header = 'nes' in exts
        else: header = False
    title = j['t'].replace('&amp;', '&').replace('&#39;', "'")
    game = re.sub(r'\s*-?\s*Arabic (Translation|localization)$', '', title, flags=re.I).strip()
    match = sorted({clean(n) for n in names} | {game, game.replace(': ', ' - ')})
    fmt = 'patch' if systems[0] in ('nes', 'snes', 'gb', 'gbc', 'gba', 'genesis', 'mastersystem', 'gamegear', 'n64') else 'other'
    e = {'title': title if 'Arabic' in title else title + ' - Arabic Translation', 'by': who(j.get('a') or []), 'version': j.get('v') or '',
         'complete': 'Unfinished' not in (j.get('tags') or []), 'systems': systems, 'names': match, 'rom': ' / '.join(names), 'sha1': sorted(allsha)}
    if header is not None: e['header'] = header
    e['format'] = fmt; e['page'] = 'https://www.romhack.ing/database/content/entry/' + pid
    print(json.dumps(e, ensure_ascii=False))
