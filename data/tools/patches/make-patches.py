# Builds data/patches/ar.json (Arabic fan translations): the rows below (romhack.ing / RomHack Plaza pages, checked by hand) plus new-entries.jsonl
# (make-patches2.py rh-new.json > new-entries.jsonl: the raw romhack.ing pages). The No-Intro dats (libretro-database metadat) add every
# SHA-1 of each game (with and without the NES header). Run: python make-patches.py data/patches/ar.json payload/Tools/GameLauncher/patches/ar.json
import re, json, sys, collections
D = r'E:/Build/game-data-check/sources/libretro/metadat/no-intro/'
dats = {'nes': 'Nintendo - Nintendo Entertainment System.dat', 'snes': 'Nintendo - Super Nintendo Entertainment System.dat', 'gb': 'Nintendo - Game Boy.dat',
        'gbc': 'Nintendo - Game Boy Color.dat', 'gba': 'Nintendo - Game Boy Advance.dat', 'genesis': 'Sega - Mega Drive - Genesis.dat', 'nds': 'Nintendo - Nintendo DS.dat'}
byname = collections.defaultdict(set)
for sysk, f in dats.items():
    for m in re.finditer(r'rom \( name "(.*?)\.(\w+)" size \d+ crc \w+ (?:md5 \w+ )?sha1 (\w+)', open(D + f, encoding='utf-8', errors='replace').read()):
        byname[(sysk, m.group(1))].add(m.group(3).lower())
RH = 'https://www.romhack.ing/database/content/entry/'
ED = 'EternalDreamAR (Mansour Sorosoro, R-K)'; ATH = 'Athbi Alshlyh (AthbiStudio)'
# id/page, title, by, version, complete, systems, names, rom (No-Intro), sha1 from the page, header (None = not known)
rows = [
 ('s9Nw5JQBNs8FWu0CCo0_', 'Battle City - Arabic Translation', 'Neptune Ringgs', '1.0', True, ['nes'], ['Battle City', 'BattleCity'], 'BattleCity (Japan) (En)', ['E1061C9241B06A965FB7845CB951D921ACA010EF', '65185A71DBBC4C2BE3CDB80182B10F761D75E848'], True),
 ('6M1aq7OkQ5iWwDRpyF_zgg', 'Super Mario Bros. 3 - Arabic Translation', ED, '1.0', True, ['nes'], ['Super Mario Bros. 3', 'Super Mario Brothers 3'], 'Super Mario Bros. 3 (Japan)', ['c181eaa6e750ddfc2c516fbba60e9a3e0e0a9c87', 'ec90c560a5ce5c0cf7fcbe9c6af422540f8be10e'], True),
 ('v6kTNxeLRR6eQCZSetEHHQ', "Disney's Aladdin - Arabic localization", ED, '0.9.9', True, ['genesis'], ['Aladdin', "Disney's Aladdin"], 'Aladdin (Japan)', ['43753dafd0b816c39aca87fc0788e598fb4bb4f3'], False),
 ('Tu_amTEkR4ill7aWG6ZpCQ', 'Moon Crystal - Arabic Translation', ED, '0.9', True, ['nes'], ['Moon Crystal'], 'Moon Crystal (Japan)', ['e2c69fcd38538ee38b7138a752936ec9fc827664', '3dc0cf9ebcfa2ca98073ea5f0b34c4ce67d2582b'], True),
 ('hFhM6DYgR8mH4dly442GUw', "Luigi's Mansion - Arabic Translation", ED, '1.0', True, ['gc'], ["Luigi's Mansion"], "Luigi's Mansion (Europe) (En,Fr,De,Es,It)", ['93805bf1f56983b5cf973e61208e431320f42df7'], None, 'other'),
 ('eNNv5JQBNs8FWu0C74ac', 'Binary Land - Arabic Translation', 'R-K', '1.0', True, ['nes'], ['Binary Land'], 'Binary Land (Japan) (En)', ['C63E9EEB109260E7007EFC3F80DF5785526DF6D9', '511A74517D20C6DEA4F95F8E30A3F93B757B54CF'], True),
 ('-tNv5JQBNs8FWu0CyXyq', 'Chrono Trigger - Arabic Translation', 'ExtraOrdinary', '1.2', True, ['snes'], ['Chrono Trigger'], 'Chrono Trigger (USA)', ['DE5822F4F2F7A55ACB8926D4C0EAA63D5D989312'], False),
 ('GdNw5JQBNs8FWu0CB43k', 'Shatterhand - Arabic Translation', 'Shadow501', '1.5', True, ['nes'], ['Shatterhand'], 'Shatterhand (USA)', ['BABDA9F84894BBF6BAE56D1EE9C94376C731F08F', '503EB23955475D105029FDD6AE082BCC14E7306A'], True),
 ('BtNv5JQBNs8FWu0CyX3j', 'Shatterhand (Tokkyuu Shirei Solbrain) - Arabic Translation', 'Shadow501', '2.0', True, ['nes'], ['Tokkyuu Shirei Solbrain', 'Shatterhand'], 'Tokkyuu Shirei Solbrain (Japan)', ['811E64EA272265DF5D623238D5A02B1D781E4639', '5BD2FB8D783090D50357A3941C3B3433B3EB2B36'], True),
 ('hdNw5JQBNs8FWu0CAoto', '999: Nine Hours, Nine Persons, Nine Doors - Arabic Translation', 'EternalDreamAR', '1.0a', True, ['nds'], ['Nine Hours, Nine Persons, Nine Doors', '999: Nine Hours, Nine Persons, Nine Doors', '999'], 'Nine Hours, Nine Persons, Nine Doors (USA)', ['C6EC10D88C3E0561B1F3DC171BBAADFA5ED3CC49'], None, 'other'),
 ('sfdh0ILjQaG154MVGmKWhw', 'Wario Land 4 - Arabic Translation', ED, '0.9.9', True, ['gba'], ['Wario Land 4'], 'Wario Land 4 (USA, Europe)', ['b9fe05a8080e124b67bce6a623234ee3b518a2c1'], None),
 ('wv8dWIBVSn6FoFzN9sSolg', 'Hebereke - Arabic Translation', ED, '1.0', True, ['nes'], ['Hebereke', 'Ufouria - The Saga'], 'Hebereke (Japan)', ['c5c6f638d98b011d5bda71cd960b728ace3a98e7', '7d10c6dd141da35a1672f127791639b5816c692d'], True),
 ('G_lKMit6QkGfyTZpJVi4xQ', 'Mitsume ga Tooru - Arabic Translation', ED, '1.0', True, ['nes'], ['Mitsume ga Tooru'], 'Mitsume ga Tooru (Japan)', ['935a8f0c6af755f2f06382f94cb2fd02247b2287', '260d54b2605075945767e1adee382c81ce9c4513'], True),
 ('z9Nv5JQBNs8FWu0C7IW0', 'Journey to Silius - Arabic Translation', 'EternalDreamAR', '1.0', True, ['nes'], ['Journey to Silius'], 'Journey to Silius (USA)', ['275244538589393B552B159AB1D380090C8E8996', 'E12500475AE3F76F36A2C49175B3A6B783DD904C'], True),
 ('3tNv5JQBNs8FWu0CwHpd', 'Fire Emblem: Shadow Dragon and the Blade of Light - Arabic Translation', 'Adil Al-Amiri', '1.1', True, ['nes'], ['Fire Emblem', 'Fire Emblem - Ankoku Ryuu to Hikari no Tsurugi'], 'Fire Emblem - Ankoku Ryuu to Hikari no Tsurugi (Japan)', ['0179C550D424E0397496078789E7B116601D120C', 'DD1D51FF6D57E83F2BE0517F1DE821C85ABE86AE'], True),
 ('wdNv5JQBNs8FWu0CsHf0', 'Pokémon Red Version - Arabic Translation', 'Diariko', '1.0', False, ['gb', 'gbc'], ['Pokemon - Red Version', 'Pokemon Red Version', 'Pokemon Red'], 'Pokemon - Red Version (USA, Europe) (SGB Enhanced)', ['EA9BCAE617FDF159B045185467AE58B2E4A48B9A'], None),
 ('c9Nv5JQBNs8FWu0Cr3et', 'Mega Man 3 - Arabic Translation', 'megamanz', '1.0', True, ['nes'], ['Mega Man 3', 'Megaman 3'], 'Mega Man 3 (USA)', ['53197445E137E47A73FD4876B87E288ED0FED5C6', '6780B3FCC547C013EE45AFAC6BB30C6FC6D8B46E'], True),
 ('OdNw5JQBNs8FWu0CDI5t', 'Double Dragon III: The Sacred Stones - Arabic Translation', 'megamanz', '1.0', True, ['nes'], ['Double Dragon III - The Sacred Stones', 'Double Dragon III'], 'Double Dragon III - The Sacred Stones (USA)', ['18ECC9CAD3B1C36653867EA02A8465F2046AA459', '15A70240CB7D6D029E67E6AA6C66F5987DA68101'], True),
 ('GtNv5JQBNs8FWu0CwXtm', 'Clu Clu Land - Arabic Translation', 'megamanz', '1.0', True, ['nes'], ['Clu Clu Land'], 'Clu Clu Land (World)', ['CEB12245283A1CBC98141D0109192F9CDE2A3BE8', 'B04D740D624329826035E9FFCEFA6BEDEBB4A80F'], True),
 ('T9Nv5JQBNs8FWu0Cs3he', 'Metroid II: Return of Samus - Arabic Translation', 'Diariko', '1.0', True, ['gb', 'gbc'], ['Metroid II - Return of Samus', 'Metroid II'], 'Metroid II - Return of Samus (World)', ['74A2FAD86B9A4C013149B1E214BC4600EFB1066D'], None),
 ('8NNv5JQBNs8FWu0C3YFX', 'Sqoon - Arabic Translation', 'Diariko', '1.0', True, ['nes'], ['Sqoon'], 'Sqoon (USA)', ['4F1D13418ADABCC8B96CBA6B2DE7CF75F6917289', 'D2327AC8751BA04B09E420B6E259BA21B3FFFF81'], True),
 ('-dNw5JQBNs8FWu0CB4wn', 'Donkey Kong - Arabic Translation', 'Diariko', '1.0', True, ['nes'], ['Donkey Kong'], 'Donkey Kong (World) (Rev 1)', ['D8DFACBFEC34CDC871D73C901811551FE1706923', 'D222DBBA5BD3716BBF62CA91167C6A9D15C60065'], True),
 ('QdNv5JQBNs8FWu0Cxnw9', 'Kid Icarus - Arabic Translation', 'Diariko', '1.0', True, ['nes'], ['Kid Icarus'], 'Kid Icarus (USA, Europe) / Kid Icarus (USA, Europe) (Rev 1)', ['F756958266B6F356F6502E117FB3326B87B0E5FF', '85DE67A28E01EF680F2FF6AAE80E4315491CEEE9', '11713A9514934B60724960DB9FD1F367ABCC8D07', '920B7E56F917690B89258A627EDACF2A4650685D'], True),
 ('1NNv5JQBNs8FWu0C4IL8', 'Metroid - Arabic Translation', 'Diariko', '1.0', True, ['nes'], ['Metroid'], 'Metroid (USA)', ['ECF39EC5A33E6A6F832F03E8FFC61C5D53F4F90B', 'FDBFC7871962F72A1EF57E5A7E456164FB93430B'], True),
 ('bNNv5JQBNs8FWu0C8ofr', 'Pac-Man - Arabic Translation', 'Diariko', '1.0', True, ['nes'], ['Pac-Man', 'Pac Man'], 'Pac-Man (USA) (Namco)', ['E7D818E128593109B5C480497A050FACC0744F1B', '92C3361B9E3B28A51FD30E7845C988A6D576EE65'], True),
 ('9tNv5JQBNs8FWu0C-Ijn', 'Ice Climber - Arabic Translation', 'megamanz', '1.0', True, ['nes'], ['Ice Climber'], 'Ice Climber (USA, Europe, Asia) (En) / Ice Climber (Japan) (En)', ['09D97003BF9D676F24A75CF3E1DCED28CDA3BE59', '22D57AC6066529D199FCD299159D94820042C7D0', '1690E419BC2435739EFBE59A64D83538FF7E16B4', '4D55F5E718E6BEEA1AC0E72ECFC2D4C04DA68ECF'], True),
 ('QdNv5JQBNs8FWu0C2oE5', 'Balloon Fight - Arabic Translation', 'Diariko', '1.0', True, ['nes'], ['Balloon Fight'], 'Balloon Fight (USA)', ['F5E4CD9F287A8233EEE35AD1881B2770D9F2C453', '57F86E49372AE44DA79F269973E7DB4F443D0B98'], True),
 ('9dNv5JQBNs8FWu0Cu3n0', 'Excitebike - Arabic Translation', 'megamanz', '1.0', True, ['nes'], ['Excitebike'], 'Excitebike (Japan, USA) (En)', ['2E9897846E54A4A9865E87DE7517C6710BDEC255', 'BA8D9227A0D02B62EE6CB9E691FA5A5134C303A8'], True),
 ('rtNv5JQBNs8FWu0CsHeh', 'Super Mario Land 2: 6 Golden Coins - Arabic Translation', 'Diariko', '1.0', True, ['gb', 'gbc'], ['Super Mario Land 2 - 6 Golden Coins', 'Super Mario Land 2'], 'Super Mario Land 2 - 6 Golden Coins (USA, Europe)', ['BBA408539ECBF8D322324956D859BC86E2A9977B'], None),
 ('odNv5JQBNs8FWu0ConXG', 'The Legend of Zelda - Arabic Translation', 'Diariko', '1.0', True, ['nes'], ['Legend of Zelda, The', 'The Legend of Zelda'], 'Legend of Zelda, The (USA) / Legend of Zelda, The (Europe)', ['8C26F12E74BA7D6CAC9C5F746BCFE6776F1554A3', '6322960A969E008CC63BF14879D98412096BC795', 'DAB79C84934F9AA5DB4E7DAD390E5D0C12443FA2', 'A12D74C73A0481599A5D832361D168F4737BBCF6'], True),
 ('NdNv5JQBNs8FWu0C6oWb', 'Takahashi Meijin no Bouken Jima IV - Arabic Translation', 'Shadow501', '2.8', True, ['nes'], ['Takahashi Meijin no Bouken-jima IV', 'Takahashi Meijin no Bouken Jima IV'], 'Takahashi Meijin no Bouken-jima IV (Japan)', ['E73EFD3E932B9E3501CE9C77418BDBF0D59D75CD', '60BA08558D5316686195F8F0B9765B4EE8B4543A'], True),
 ('R9Nv5JQBNs8FWu0C_Ypw', 'Adventure Island III - Arabic Translation', 'Shadow501', '1.7', True, ['nes'], ['Adventure Island 3', 'Adventure Island III'], 'Adventure Island 3 (USA)', ['9F8D51762125DF0C1A6AB6EFF41FBF7D0E65D465', 'F77EB86932844A92834EF12C059A3F5B815DAC07'], True),
 ('htNv5JQBNs8FWu0C6IQy', 'Adventures of Dino Riki - Arabic Translation', 'Shadow501', '1.2', True, ['nes'], ['Shin Jinrui - The New Type', 'Adventures of Dino Riki'], 'Shin Jinrui - The New Type (Japan)', ['8CC55253A20BDB8B43FF8DA77D75DC6593835B29', '35E12D1FAE4BD494C72A874B1323F0D210B83E7B'], True),
 ('YdNv5JQBNs8FWu0Cs3i7', 'Ninja Gaiden II: The Dark Sword of Chaos - Arabic Translation', 'ExtraOrdinary', '1.0', True, ['nes'], ['Ninja Gaiden II - The Dark Sword of Chaos', 'Ninja Gaiden II'], 'Ninja Gaiden II - The Dark Sword of Chaos (USA)', ['B1796660E4A4CEFC72181D4BF4F97999BC048A77', '951A19474A1D9C2984F3D966FBC41C0F0360105E'], True),
 ('pdNv5JQBNs8FWu0C4II0', 'Dragon Warrior - Arabic Translation', ATH, '1.0.3', True, ['nes'], ['Dragon Warrior'], 'Dragon Warrior (USA) (Rev 1)', ['1ECC63AAAC50A9612EAA8B69143858C3E48DD0AE', '240E445AB95C3A5AFBEF63E9239EACC9F9FE1E19'], True),
 ('N9Nv5JQBNs8FWu0CwXvm', "Castlevania III: Dracula's Curse - Arabic Translation", ATH, '0.99', True, ['nes'], ['Akumajou Densetsu', "Castlevania III - Dracula's Curse", 'Castlevania III'], 'Akumajou Densetsu (Japan)', ['1D4755F8E8B047E469895860ED6FD51E1B3B438E', '935B89C881FB2AD148A957CD0FFCF3D1FF191F32'], True),
 ('ZNNv5JQBNs8FWu0C03-W', 'Dementium: The Ward - Arabic Translation', ATH, '1.0', True, ['nds'], ['Dementium - The Ward', 'Dementium'], 'Dementium - The Ward (USA)', ['AD07F28B2B31411E5DA8C342BA6CBEC372392385'], None, 'other'),
 ('-NNv5JQBNs8FWu0CpXVS', "Demon's Crest - Arabic Translation", 'EternalDreamAR, ' + ATH, '0.95', True, ['snes'], ["Demon's Crest"], "Demon's Crest (USA)", ['743D60EE1536B0C7C24DBB8BA39D14ED5937C0D5'], False),
 ('I9Nv5JQBNs8FWu0C1oBR', 'Final Fantasy I & II: Dawn of Souls - Arabic Translation', ATH, '1.0.2', True, ['gba'], ['Final Fantasy I & II - Dawn of Souls'], 'Final Fantasy I & II - Dawn of Souls (USA)', ['6472695D69661490F78245E2982E1E676C080BE7'], None),
 ('WNNv5JQBNs8FWu0CxnyX', 'Dragon Ball Z: Super Saiya Densetsu - Arabic Translation', ATH, '0.99', False, ['snes'], ['Dragon Ball Z - Super Saiya Densetsu'], 'Dragon Ball Z - Super Saiya Densetsu (Japan) (Rev 1)', ['E5DDE1BEB6E45AFD0F2A43EC78640ADAFD3FA244', '6B5725765DDDE078350EC61221DDB9BB252066A7'], True),
 ('hdNv5JQBNs8FWu0Cz37f', 'Final Fantasy Tactics: The War of the Lions - Arabic Translation', ATH, '0.99a', False, ['psp'], ['Final Fantasy Tactics - The War of the Lions'], 'Final Fantasy Tactics - The War of the Lions (USA)', ['5120FF66F78CFD31F6E90D8EF4BE8200ECA563F7'], None, 'other'),
 ('69Nv5JQBNs8FWu0C7YUg', 'Final Fantasy V Advance - Arabic Translation', ATH, '1.0e', True, ['gba'], ['Final Fantasy V Advance'], 'Final Fantasy V Advance (Europe) (En,Fr,De,Es,It)', ['4FC4BC7C1C3ABE9D2F9C59A3AE4172B5CB57BD2C'], None),
 ('j9Nv5JQBNs8FWu0C74b0', 'Final Fantasy III (VI) - Arabic Translation', ATH + ', Mansour Sorosoro', 'Beta 1.3.7', True, ['snes'], ['Final Fantasy III', 'Final Fantasy VI'], 'Final Fantasy III (USA)', ['4F37E4274AC3B2EA1BEDB08AA149D8FC5BB676E7'], False),
 ('RNNv5JQBNs8FWu0C8odk', 'Kunio-kun no Nekketsu Soccer League - Arabic Translation', ATH, '1.0', True, ['nes'], ['Kunio-kun no Nekketsu Soccer League', 'Kunio Kun no Nekketsu Soccer League'], 'Kunio-kun no Nekketsu Soccer League (Japan)', ['EDF933EEE8D6B99B7743367EDA089B9850CE51EC'], None),
 ('ENNv5JQBNs8FWu0CpXbx', 'Nintendo World Cup - Arabic Translation', ATH, '1.0', False, ['nes'], ['Nintendo World Cup'], 'Nintendo World Cup (USA)', ['F73DB36EFCDFB5CDF70A514552F0C33C9716C4E6'], None),
 ('https://romhackplaza.org/translations/pokemon-crystal-version-arabic-translation-game-boy-color', 'Pokémon Crystal Version - Arabic Translation', 'OmegaStar, Chakri Ayoub', '1.0', True, ['gbc', 'gb'], ['Pokemon - Crystal Version', 'Pokemon Crystal Version', 'Pokemon Crystal'], 'Pokemon - Crystal Version (USA, Europe) (Rev 1)', ['f2f52230b536214ef7c9924f483392993e226cfb'], None),
]
out = []; bad = 0
for r in rows:
    pid, title, by, ver, done, systems, names, rom, sha, header = r[:10]; fmt = r[10] if len(r) > 10 else 'patch'
    sha = [s.lower() for s in sha]; fromdat = set()
    for part in rom.split(' / '):
        for s in systems: fromdat |= byname.get((s, part), set())
    if systems[0] in dats:
        miss = [s for s in sha if s not in fromdat]
        if not fromdat: print('NOT IN DAT:', rom)
        elif miss: print('page sha not in dat:', rom, miss); 
    allsha = sorted(set(sha) | fromdat)
    e = {'title': title, 'by': by, 'version': ver, 'complete': done, 'systems': systems, 'names': names, 'rom': rom, 'sha1': allsha}
    if header is not None: e['header'] = header
    e['format'] = fmt
    e['page'] = pid if pid.startswith('http') else RH + pid
    out.append(e)
import os
nf = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'new-entries.jsonl')
if os.path.exists(nf): out += [json.loads(l) for l in open(nf, encoding='utf-8') if l.strip()]
out.sort(key=lambda e: (e['systems'][0], e['title'].lower()))
doc = {'about': "Arabic fan translations of games: where to get each one (its own page: Oasis Play never hosts or downloads a patch), who made it, and the game file it is made for (No-Intro name and SHA-1, with and without the NES / SNES header). Game files > a game > 'Arabic translation…' opens the page and puts the patch the player downloaded on their own file as '<game> - AR'. format: patch = an IPS, BPS or UPS file (Oasis Play applies it), other = the translator's own way (the page says how). header: whether the patch was made on the file with its header (NES 16 bytes, SNES 512); left out when not known. Sources: romhack.ing (its Arabic list) and romhackplaza.org.",
       'patches': out}
s = json.dumps(doc, ensure_ascii=False, indent=1)
s = re.sub(r'\[\s+([^\[\]{}]*?)\s+\]', lambda m: '[' + re.sub(r'\s*\n\s*', ' ', m.group(1)) + ']', s)
for p in sys.argv[1:]:
    open(p, 'w', encoding='utf-8', newline='\n').write(s + '\n')
print(len(out), 'entries')
