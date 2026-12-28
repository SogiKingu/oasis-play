#!/usr/bin/env python3
"""The arcade games RetroArch's FBNeo core knows -> payload/Tools/GameLauncher/arcade.txt
An arcade game's file has a short name ("tekken3.zip") that must stay as it is; the list gives its real name, the game it is a version of
and the system file it needs. From FBNeo's own list (facts only: names and check numbers).

    python data/tools/fbneo-games.py            downloads the list
    python data/tools/fbneo-games.py <file.dat> one on this PC

A line: file | name | parent | a check number (CRC) only its parent's file has | system file | a CRC of it.   "file | *" is a system file, not a game.
"""
import os, sys, urllib.request, xml.etree.ElementTree as ET

URL = 'https://raw.githubusercontent.com/libretro/FBNeo/master/dats/FinalBurn%20Neo%20(ClrMame%20Pro%20XML%2C%20Arcade%20only).dat'
out = os.path.join(os.path.dirname(__file__), '..', '..', 'payload', 'Tools', 'GameLauncher', 'arcade.txt')
raw = open(sys.argv[1], 'rb').read() if len(sys.argv) > 1 else urllib.request.urlopen(URL).read()
games = {g.get('name'): g for g in ET.fromstring(raw).findall('game')}
crcs = {n: {r.get('crc') for r in g.findall('rom') if r.get('crc') and r.get('status') != 'nodump'} for n, g in games.items()}
lines = []
for n in sorted(games):
    g = games[n]
    if g.get('isbios') == 'yes':
        lines.append(f'{n}|*'); continue
    parent = g.get('cloneof') or ''
    up, seen = g.get('romof') or '', set()
    while up and up in games and up not in seen and games[up].get('isbios') != 'yes':
        seen.add(up); up = games[up].get('romof') or ''
    bios = up if up in games else ''
    def shared(other):   # a file of this game that is in the other one's zip (a split set leaves it out here)
        both = sorted(crcs[n] & crcs[other] - (crcs[bios] if bios and other != bios else set())) if other in games else []
        return both[0] if both else ''
    pc, bc = shared(parent) if parent else '', shared(bios) if bios else ''
    title = (g.findtext('description') or n).replace('|', '/').strip()
    lines.append('|'.join((n, title, parent, pc, bios if bc else '', bc)).rstrip('|'))
with open(out, 'w', encoding='utf-8', newline='\n') as f:
    f.write('\n'.join(lines) + '\n')
print(len(lines), 'lines,', os.path.getsize(out), 'bytes')
