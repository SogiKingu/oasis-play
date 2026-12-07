<#
  Oasis Play - cheats and patches.
  1. With -Online (or -Auto once a week): the newest lists from each emulator's own source
       RetroArch  libretro's cheat database                    Dolphin  Gecko codes for the GameCube / Wii games on this PC (the same source as Dolphin's "Download Codes")
       RPCS3      the patch list (the same as its Patch Manager's "Download latest patches")
       Cemu       the community graphic packs (the same as Cemu's "Download community graphic packs")
     DuckStation and PCSX2 lists come inside the emulators and are updated with them.
  2. Scans the games (game-files.ps1) and builds the in-game cheat lists (Build-CheatMenus.ps1).
  -Auto (the settings guard, at every start): does nothing unless the games changed or a week passed since the last download.
  Progress: Tools\cheats-update-status.txt ("English|Arabic"), log: Tools\cheats-update-log.txt
#>
param([switch]$Online, [switch]$Auto, [string[]]$Sources = @('retroarch', 'dolphin', 'rpcs3', 'cemu', 'pcsx2', 'switch'), [string]$Root = (Split-Path (Split-Path (Split-Path $PSScriptRoot -Parent) -Parent) -Parent))
$ErrorActionPreference = 'Continue'
. "$PSScriptRoot\CheatLib.ps1"
$R = $Root.TrimEnd('\'); $EM = "$R\Emulators"; $GM = "$R\Games"; $TL = "$R\Tools"
$statusFile = "$TL\cheats-update-status.txt"; $logFile = "$TL\cheats-update-log.txt"
$onlineStamp = "$TL\cheats-online.txt"; $gamesStamp = "$TL\cheats-games.txt"
$ua = @{ 'User-Agent' = 'OasisPlay' }
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
function Say($en, $ar) { try { [IO.File]::WriteAllText($statusFile, "$en|$ar", (New-Object Text.UTF8Encoding $false)) } catch {}; Log $en }
function Log($s) { "$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')  $s" | Out-File $logFile -Append -Encoding utf8 }

# what is on disk now: every system folder's entries (name, size, time); a game added or removed changes it
function Games-Now { $sb = New-Object Text.StringBuilder; foreach ($d in Get-ChildItem -LiteralPath $GM -Directory -ErrorAction SilentlyContinue) { foreach ($x in Get-ChildItem -LiteralPath $d.FullName -ErrorAction SilentlyContinue) { [void]$sb.Append("$($d.Name)\$($x.Name)|$(if ($x.PSIsContainer) { 0 } else { $x.Length })|$($x.LastWriteTimeUtc.Ticks);") } }
  # game numbers learned later (PCSX2 / DuckStation scanning their games, the launcher noting a played game) also count: they bring new cheat lists
  foreach ($f in "$EM\PCSX2\cache\gamelist.cache", "$EM\DuckStation\cache\gamelist.cache", "$TL\game-ids-played.json") { if (Test-Path -LiteralPath $f) { [void]$sb.Append("$f|$((Get-Item -LiteralPath $f).LastWriteTimeUtc.Ticks);") } }
  $h = [Security.Cryptography.SHA1]::Create(); [BitConverter]::ToString($h.ComputeHash([Text.Encoding]::UTF8.GetBytes($sb.ToString()))) -replace '-' }

if ($Auto) {
  $last = try { [datetime]([IO.File]::ReadAllText($onlineStamp).Trim()) } catch { [datetime]::MinValue }
  $Online = ((Get-Date) - $last).TotalDays -ge 7
  $now = Games-Now; $before = try { [IO.File]::ReadAllText($gamesStamp).Trim() } catch { '' }
  if (-not $Online -and $now -eq $before) { return }
  if ($Online) { try { Invoke-WebRequest 'https://api.github.com' -Method Head -UseBasicParsing -TimeoutSec 5 -Headers $ua | Out-Null } catch { $Online = $false; if ($now -eq $before) { return } } }
}
# one at a time
$lock = "$TL\cheats-update.lock"
try { $lockStream = [IO.File]::Open($lock, 'OpenOrCreate', 'ReadWrite', 'None') } catch { Log 'already running'; return }

try {
  $gamesJson = "$TL\game-files.json"
  if ($Online) {
    # ---------- RetroArch: libretro's cheat database (folders named after the systems; ours are named after the cores)
    if ($Sources -contains 'retroarch' -and (Test-Path "$EM\RetroArch")) { try {   # (each one only where that emulator is: no folders for one this PC does not have)
      Say 'Downloading the RetroArch cheat list' 'تنزيل أكواد غش RetroArch'
      $z = Join-Path $env:TEMP 'oasis-ra-cheats.zip'
      Invoke-WebRequest 'https://buildbot.libretro.com/assets/frontend/cheats.zip' -OutFile $z -UseBasicParsing -Headers $ua -TimeoutSec 300
      $ch = "$EM\RetroArch\cheats"; New-Item -ItemType Directory -Force $ch | Out-Null
      Add-Type -AssemblyName System.IO.Compression.FileSystem; $za = [IO.Compression.ZipFile]::OpenRead($z); try { foreach ($en in $za.Entries) { if (-not $en.Name) { continue }; $to = Join-Path $ch $en.FullName; $dir = Split-Path $to; if (-not (Test-Path -LiteralPath $dir)) { New-Item -ItemType Directory -Force $dir | Out-Null }; [IO.Compression.ZipFileExtensions]::ExtractToFile($en, $to, $true) } } finally { $za.Dispose() }; Remove-Item $z -ErrorAction SilentlyContinue
      Log "   RetroArch: $((Get-ChildItem $ch -Directory).Count) folders"
    } catch { Log "   RetroArch cheats: $($_.Exception.Message)" } }

    # ---------- Dolphin: Gecko codes for each GameCube / Wii game (codes.rc24.xyz, what Dolphin's "Download Codes" uses)
    if ($Sources -contains 'dolphin' -and (Test-Path "$EM\Dolphin")) { try {
      if (-not (Test-Path $gamesJson)) { & "$R\Tools\GameLauncher\game-files.ps1" -Root $R | Out-Null }
      $ids = @(((Read-Utf8 $gamesJson) | ConvertFrom-Json).games | Where-Object { $_.system -in 'gc', 'wii' -and $_.id -match '^[A-Z0-9]{6}$' } | ForEach-Object id | Select-Object -Unique)
      $gs = "$EM\Dolphin\User\GameSettings"; New-Item -ItemType Directory -Force $gs | Out-Null
      foreach ($id in $ids) {
        Say "Dolphin codes: $id" "أكواد Dolphin: $id"
        try { $txt = (Invoke-WebRequest "https://codes.rc24.xyz/txt.php?txt=$id" -UseBasicParsing -Headers $ua -TimeoutSec 30).Content } catch { Log "   $id : $($_.Exception.Message)"; continue }
        # the list: game ID, game name, then blocks split by empty lines: "Name [author]", code lines "XXXXXXXX XXXXXXXX", notes
        $lines = @($txt -split "`r?`n"); if ($lines.Count -lt 3 -or $lines[0].Trim() -ne $id) { continue }
        $codes = @(); $cur = $null
        foreach ($l in ($lines | Select-Object -Skip 2) + '') {
          $l = $l.TrimEnd()
          if (-not $l) { if ($cur -and $cur.codes.Count) { $codes += $cur }; $cur = $null; continue }
          if (-not $cur) { $cur = @{ head = $l; codes = @(); notes = @() }; continue }
          if ($l -match '^[0-9A-Fa-f]{8} [0-9A-Fa-f]{8}$') { $cur.codes += $l.ToUpper() } else { $cur.notes += $l }
        }
        if (-not $codes) { continue }
        $ini = "$gs\$id.ini"; $x = if (Test-Path $ini) { Read-Utf8 $ini } else { '' }
        $old = @(Get-IniSectionLines $x 'Gecko')
        $have = @{}; foreach ($l in $old) { if ($l -match '^\$(.*?)\s*(\[.*)?$') { $have[$matches[1].Trim()] = 1 } }
        $add = @(); $n = 0
        foreach ($c in $codes) { $name = ($c.head -split '\[', 2)[0].Trim(); if (-not $name -or $have[$name]) { continue }; $have[$name] = 1; $add += "`$$($c.head)"; $add += $c.codes; $add += @($c.notes | ForEach-Object { "*$_" }); $n++ }
        if ($n) { Write-Utf8 $ini (Set-IniSectionLines $x 'Gecko' ($old + $add)); Log "   Dolphin $id : $n new codes" }
      }
    } catch { Log "   Dolphin codes: $($_.Exception.Message)" } }

    # ---------- RPCS3: the patch list
    if ($Sources -contains 'rpcs3' -and (Test-Path "$EM\RPCS3")) { try {
      Say 'Downloading the RPCS3 patches' 'تنزيل باتشات RPCS3'
      $resp = (Invoke-WebRequest 'https://rpcs3.net/compatibility?patch&api=v1&v=1.2' -UseBasicParsing -Headers $ua -TimeoutSec 60).Content | ConvertFrom-Json
      if ($resp.return_code -eq 0 -and $resp.patch) {
        $bytes = (New-Object Text.UTF8Encoding $false).GetBytes($resp.patch)
        $sha = [BitConverter]::ToString([Security.Cryptography.SHA256]::Create().ComputeHash($bytes)).Replace('-', '').ToLower()
        if (-not $resp.sha256 -or $sha -eq $resp.sha256.ToLower()) { $pd = "$EM\RPCS3\patches"; New-Item -ItemType Directory -Force $pd | Out-Null; [IO.File]::WriteAllBytes("$pd\patch.yml", $bytes); Log "   RPCS3: patch.yml $([int]($bytes.Length / 1KB)) KB" }
        else { Log '   RPCS3: checksum did not match, kept the old list' }
      }
    } catch { Log "   RPCS3 patches: $($_.Exception.Message)" } }

    # ---------- Cemu: the community graphic packs
    if ($Sources -contains 'cemu') { try {
      if (Test-Path "$EM\Cemu") {
        $rel = Invoke-RestMethod 'https://api.github.com/repos/cemu-project/cemu_graphic_packs/releases/latest' -Headers $ua -TimeoutSec 30
        $dg = "$EM\Cemu\graphicPacks\downloadedGraphicPacks"; $vf = "$dg\version.txt"
        $have = try { [int]([regex]::Match((Read-Utf8 $vf), '\d+').Value) } catch { 0 }
        $newest = [int]([regex]::Match("$($rel.tag_name)", '\d+').Value)
        $asset = @($rel.assets | Where-Object { $_.name -like '*.zip' })[0]
        if ($asset -and $newest -gt $have) {
          Say 'Downloading the Cemu graphic packs' 'تنزيل حزم جرافيك Cemu'
          $z = Join-Path $env:TEMP 'oasis-cemu-packs.zip'; $tmp = Join-Path $env:TEMP 'oasis-cemu-packs'
          Invoke-WebRequest $asset.browser_download_url -OutFile $z -UseBasicParsing -Headers $ua -TimeoutSec 300
          Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue; Expand-Archive $z $tmp -Force
          if (Get-ChildItem $tmp -Recurse -Filter rules.txt | Select-Object -First 1) {
            Remove-Item $dg -Recurse -Force -ErrorAction SilentlyContinue; New-Item -ItemType Directory -Force $dg | Out-Null
            Get-ChildItem $tmp | Move-Item -Destination $dg -Force
            [IO.File]::WriteAllText($vf, "Cemu Graphic Packs: v$newest", (New-Object Text.UTF8Encoding $false)); Log "   Cemu: graphic packs v$newest"
          }
          Remove-Item $z, $tmp -Recurse -Force -ErrorAction SilentlyContinue
        }
      }
    } catch { Log "   Cemu packs: $($_.Exception.Message)" } }

    # ---------- PS2: PCSX2 has no cheat list of its own; the community collection (github.com/xs1l3n7x/pcsx2_cheats_collection, <CRC>.pnach)
    # (files named <CRC>.pnach or <SERIAL>_<CRC>.pnach) goes into PCSX2\cheats-db (PCSX2 does not read it); Build-CheatMenus makes the tidied Arabic files in PCSX2\cheats for the games on disk
    if ($Sources -contains 'pcsx2') { try {
      if (Test-Path "$EM\PCSX2") {
        Say 'Downloading the PS2 cheats' 'تنزيل أكواد غش PS2'
        $z = Join-Path $env:TEMP 'oasis-ps2-cheats.zip'
        Invoke-WebRequest 'https://codeload.github.com/xs1l3n7x/pcsx2_cheats_collection/zip/refs/heads/main' -OutFile $z -UseBasicParsing -Headers $ua -TimeoutSec 120
        $cd = "$EM\PCSX2\cheats-db"; [void][IO.Directory]::CreateDirectory($cd); $n = 0
        Add-Type -AssemblyName System.IO.Compression.FileSystem; $za = [IO.Compression.ZipFile]::OpenRead($z)
        try { foreach ($en in $za.Entries) { if ($en.FullName -match '/cheats/(?:[A-Z]{4}-\d{5}_)?([0-9A-Fa-f]{8})\.pnach$') { [IO.Compression.ZipFileExtensions]::ExtractToFile($en, (Join-Path $cd "$($matches[1].ToUpper()).pnach"), $true); $n++ } } } finally { $za.Dispose() }
        Remove-Item $z -ErrorAction SilentlyContinue; Log "   PS2: $n cheat files"
      }
    } catch { Log "   PS2 cheats: $($_.Exception.Message)" } }

    # ---------- Switch: the community's 60 FPS / resolution / graphics cheats (github.com/ChanseyIsTheBest/NX-60FPS-RES-GFX-Cheats, made for real Switch
    # consoles: some may not work in an emulator). Each cheat becomes its own add-on "[Community] <name>", off until turned on (Game files > mods).
    if ($Sources -contains 'switch') { try {
      $lc = "$EM\Lichii\user"; $cfg = "$lc\config\qt-config.ini"
      if ((Test-Path $cfg) -and (Test-Path $gamesJson)) {
        if ((Read-Utf8 $cfg) -notmatch '(?m)^\[DisabledAddOns\]') { Write-Utf8 $cfg ((Read-Utf8 $cfg).TrimEnd() + "`r`n`r`n[DisabledAddOns]`r`nsize=0`r`n") }
        $tids = @(((Read-Utf8 $gamesJson) | ConvertFrom-Json).games | Where-Object { $_.system -in 'switch', 'switch2' -and $_.id -match '^[0-9A-Fa-f]{16}$' } | ForEach-Object { $_.id.ToUpper() } | Select-Object -Unique)
        $repo = 'ChanseyIsTheBest/NX-60FPS-RES-GFX-Cheats'; $inRepo = @{}
        if ($tids) { $ls = Invoke-RestMethod "https://api.github.com/repos/$repo/contents/titles" -Headers $ua -TimeoutSec 30; foreach ($x in $ls) { $inRepo[$x.name.ToUpper()] = 1 } }   # (a JSON list comes back as one object: into a variable first, then one by one)
        foreach ($tid in $tids | Where-Object { $inRepo[$_] }) {
          Say "Switch cheats: $tid" "أكواد غش السويتش: $tid"
          $made = @()
          $ls = Invoke-RestMethod "https://api.github.com/repos/$repo/contents/titles/$tid/cheats" -Headers $ua -TimeoutSec 30
          foreach ($f in @($ls) | Where-Object { $_.name -match '^[0-9A-Fa-f]{16}\.txt$' }) {
            $txt = (Invoke-WebRequest $f.download_url -UseBasicParsing -Headers $ua -TimeoutSec 30).Content
            # a file per game version (build ID): "{master code}" blocks go into every part, each "[name]" block becomes its own add-on
            $master = ''; $parts = [ordered]@{}; $cur = $null; $inMaster = $false
            foreach ($l in $txt -split "`r?`n") {
              if ($l -match '^\s*\{.*\}\s*$') { $inMaster = $true; $cur = $null; $master += "$l`r`n"; continue }
              if ($l -match '^\s*\[(.+)\]\s*$') { $inMaster = $false; $cur = $matches[1].Trim(); if (-not $parts.Contains($cur)) { $parts[$cur] = "$l`r`n" }; continue }
              if ($inMaster) { $master += "$l`r`n" } elseif ($cur) { $parts[$cur] += "$l`r`n" }
            }
            foreach ($n in $parts.Keys) {
              if ($parts[$n] -notmatch '(?m)^[0-9A-Fa-f]{8}\b') { continue }   # a heading or a note, no codes
              $dn = ('[Community] ' + (($n -replace '[\\/:*?"<>|]', '-') -replace '\s+', ' ').Trim()); if ($dn.Length -gt 80) { $dn = $dn.Substring(0, 80).Trim() }
              $mod = "$lc\load\$tid\$dn"; if (-not (Test-Path -LiteralPath $mod)) { $made += $dn }
              [void][IO.Directory]::CreateDirectory("$mod\cheats")
              Write-Utf8 "$mod\cheats\$($f.name.Substring(0, 16).ToUpper()).txt" ($master + $parts[$n])
            }
          }
          if ($made) { $dec = "$([Convert]::ToUInt64($tid, 16))"; Set-LichiiDisabled $cfg $dec ([string[]]@(@(Get-LichiiDisabled $cfg $dec) + $made | Select-Object -Unique)); Log "   Switch $tid : $($made.Count) new cheats (off)" }
        }
      }
    } catch { Log "   Switch cheats: $($_.Exception.Message)" } }
    [IO.File]::WriteAllText($onlineStamp, (Get-Date).ToString('o'))
  }

  # ---------- the games and their cheat lists
  Say 'Reading the games' 'قراءة الألعاب'
  & "$R\Tools\GameLauncher\game-files.ps1" -Root $R | Out-Null
  Say 'Building the cheat lists' 'تجهيز قوائم أكواد الغش'
  & "$PSScriptRoot\Build-CheatMenus.ps1" -Root $R | ForEach-Object { Log "   $_" }
  [IO.File]::WriteAllText($gamesStamp, (Games-Now))
  Say 'Done' 'خلص'
} finally { $lockStream.Close(); Remove-Item $lock -ErrorAction SilentlyContinue }
