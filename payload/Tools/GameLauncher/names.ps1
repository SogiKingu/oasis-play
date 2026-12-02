# الأسماء الواضحة للألعاب وتنظيف أسماء الملفات (مشترك)
# أسماء أوضح لملفات أسماؤها غير واضحة
$names = @{
  'tsu_ar' = 'Captain Tsubasa Vol. II (Arabic)'; 'Captain Tsubasa (J) [T+Eng1.0_lestat]' = 'Captain Tsubasa'
  'Captain Tsubasa Vol. II - Super Striker (J)' = 'Captain Tsubasa Vol. II: Super Striker'
  'Final Fantasy (Mystic Quest)' = 'Final Fantasy Mystic Quest'; 'Coolspot' = 'Cool Spot'; 'Castlevania X' = 'Castlevania: Dracula X'
  'F-Zero 2' = 'BS F-Zero Grand Prix 2'; 'Mario and Wario' = 'Mario & Wario'
  'd-y6aon' = 'Ys VI: The Ark of Napishtim'; 'pa-3rdu' = 'The 3rd Birthday'; 'pspking-ytoif' = 'Ys: The Oath in Felghana'
  '0033 - Legend of Zelda - Ocarina of Time 3D, The (US)(M3)' = 'The Legend of Zelda: Ocarina of Time 3D'
  'Akumajou Dracula X - Gekka no Yasoukyoku (J)(Saturn)' = 'Castlevania: Symphony of the Night (Saturn)'
  'android_assault_-_sega_CD_T-163015-00' = 'Android Assault'
  # MSX
  'nemesis1' = 'Nemesis'; 'nemesis2' = 'Nemesis 2'; 'nemesis3' = 'Nemesis 3: The Eve of Destruction'; 'salamander' = 'Salamander'; 'parodius' = 'Parodius'
  'kvalley' = "King's Valley"; 'kvalley22' = "King's Valley II"; 'knightmare' = 'Knightmare'; 'galious' = 'The Maze of Galious'; 'mgear' = 'Metal Gear'
  'vkiller' = 'Vampire Killer'; 'GOONIES' = 'The Goonies'; 'GOEMON' = 'Ganbare Goemon'; 'usas' = 'Usas'; 'f1spirit' = 'F1 Spirit'; 'twinbee' = 'TwinBee'
  'penguin' = 'Penguin Adventure'; 'antadv' = 'Antarctic Adventure'; 'Hsport1' = 'Hyper Sports'; 'Hsport2' = 'Hyper Sports 2'; 'Hsport3' = 'Hyper Sports 3'
  'Track1' = 'Track & Field'; 'Track2' = 'Track & Field 2'; 'Pingpong' = "Konami's Ping-Pong"; 'Konbill' = "Konami's Billiards"; 'KO-BOX' = "Konami's Boxing"
  'Soccer' = "Konami's Soccer"; 'Tennis' = "Konami's Tennis"; 'GOLF' = "Konami's Golf"; 'spmanbow' = 'Space Manbow'; 'GRYZOR' = 'Gryzor'; 'monkey' = 'Monkey Academy'
  'Road' = 'Road Fighter'; 'circus' = 'Circus Charlie'; 'HRALLY' = 'Hyper Rally'; 'kungfu' = 'Yie Ar Kung-Fu'; 'kungfu2' = 'Yie Ar Kung-Fu II'; 'Skyjag' = 'Sky Jaguar'
  'Tmpilot' = 'Time Pilot'; 'frogger' = 'Frogger'; 'qbert' = 'Q*bert'; 'gberet' = 'Green Beret'; 'Mpranger' = 'Mopiranger'; 'kinkong2' = 'King Kong 2'; 'quarth' = 'Quarth'
  'zanac-ex' = 'Zanac EX'; 'Aleste' = 'Aleste'; 'guardic' = 'Guardic'; 'golvelli' = 'Golvellius'; 'Gulkave' = 'Gulkave'; 'pacman' = 'Pac-Man'; 'galaga' = 'Galaga'
  'GALAXIAN' = 'Galaxian'; 'DIGDUG' = 'Dig Dug'; 'MAPPY' = 'Mappy'; 'XEVIOUS' = 'Xevious'; 'TowerofDruaga' = 'The Tower of Druaga'; 'Tetris' = 'Tetris'
  'ARKANOID' = 'Arkanoid'; 'arkan2' = 'Arkanoid II: Revenge of Doh'; 'loderun1' = 'Lode Runner'; 'Loderunner2' = 'Lode Runner II'; 'LODERUN3' = 'Lode Runner III'
  'ChampionshipLodeRunner' = 'Championship Lode Runner'; 'BOMBMAN' = 'Bomberman'; 'Bombermanspecial' = 'Bomberman Special'; 'BurgerTime' = 'BurgerTime'
  'ElevatorAction' = 'Elevator Action'; 'CHOPLIFT' = 'Choplifter'; 'RiverRaid' = 'River Raid'; 'Pitfall1' = 'Pitfall!'; 'Pitfall2' = 'Pitfall II: Lost Caverns'
  'Hero' = 'H.E.R.O.'; 'spelunk' = 'Spelunker'; 'Commando' = 'Commando'; '1942-1' = '1942'; 'higemaru' = 'Pirate Ship Higemaru'; 'Exerion1' = 'Exerion'
  'FantasyZone1' = 'Fantasy Zone'; 'fantasyzone2' = 'Fantasy Zone II'; 'OUTRUN' = 'Out Run'; 'SuperLaydock' = 'Super Laydock'; 'thexder' = 'Thexder'
  'Hydlide3' = 'Hydlide 3'; 'Dragonslayer4' = 'Dragon Slayer IV: Drasle Family'; 'Ninjakage' = 'Ninja Kage'; 'NinjaPrincess' = 'Ninja Princess'; 'NinjaKun' = 'Ninja-kun'
  'ChacknPop' = "Chack'n Pop"; 'Bankpanic' = 'Bank Panic'; 'flicky' = 'Flicky'; 'Kung-FuMaster' = 'Kung-Fu Master'; 'Legendofkage' = 'The Legend of Kage'
  'rastan' = 'Rastan Saga'; 'Starforce' = 'Star Force'; 'StarSoldier' = 'Star Soldier'; 'firebird' = 'Firebird'; 'Pippols' = 'Pippols'; 'shalome' = 'Shalom: Knightmare III'
  'donkey' = 'Donkey Kong'; 'mario2' = 'Mario Bros.'; 'penguinland' = 'Penguin Land'
}

$discRx = '(?i)[\s\-_]*\(?\b(disc|disk|cd)\s*\d+\)?'
function Clean([string]$base) {
  if ($names.ContainsKey($base)) { return $names[$base] }
  $n = $base -replace '_', ' ' -replace '(?i)\.nkit', ''
  if ($n -match ' ~ ') { $n = ($n -split ' ~ ')[-1] }
  $n = $n -replace $discRx, ''
  $n = $n -replace '\[[^\]]*\]', '' -replace '\([^)]*\)', ''
  $n = $n -replace '\b[A-Z]{4}-?\d{5}\b', '' -replace '\bPSN\b', ''
  $n = ($n -replace '\s+', ' ').Trim(' ', '-', '.')
  if ($n -match '^(.*), (The|A|An)$') { $n = "$($Matches[2]) $($Matches[1])" }
  elseif ($n -match '^(.*), (The|A|An)( - .*)$') { $n = "$($Matches[2]) $($Matches[1])$($Matches[3])" }
  if ($post.ContainsKey($n)) { $n = $post[$n] }
  return $n
}
# تصحيح أسماء بعد التنظيف
$post = @{
  'THE LEGEND OF ZELDA The Wind Waker for USA' = 'The Legend of Zelda: The Wind Waker'; 'RESIDENT EVIL2' = 'Resident Evil 2'; 'resident evil 4' = 'Resident Evil 4'
  'Resident Evil CVX' = 'Resident Evil Code: Veronica X'; 'Resident Evil Code - Veronica' = 'Resident Evil Code: Veronica'; 'Android' = 'Android Assault'
  'MARIO KART 8' = 'Mario Kart 8'; 'Demons Souls' = "Demon's Souls"; 'DARK SOULS REMASTERED' = 'Dark Souls: Remastered'
  'The Legend of Zelda - Twilight Princess' = 'The Legend of Zelda: Twilight Princess'; 'Pitfall The Lost Expedition' = 'Pitfall: The Lost Expedition'
}
function Rel([string]$full) { $full.Substring($root.Length).TrimStart('\') }
function Add-Game($name, $platform, $emu, $core, $rom) {
  $games.Add([pscustomobject]@{ Name = $name; Platform = $platform; Emu = $emu; Core = $core; Rom = (Rel $rom) })
}
function Files($dir, $extRx) { Get-ChildItem -LiteralPath (Join-Path $root "Games\$dir") -File -ErrorAction SilentlyContinue | Where-Object { $_.Extension -match $extRx } }

