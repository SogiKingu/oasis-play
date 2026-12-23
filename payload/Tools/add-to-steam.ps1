<#
  Adds "Oasis Play" to the Steam library as a non-Steam game, with its pictures (cover, wide cover, hero, logo, icon),
  so it can be started from Steam / Big Picture / the ROG Ally's Armoury Crate.
  - every Steam user on this PC (userdata\<id>\config\shortcuts.vdf); an old "Oasis Play" entry is replaced
  - Steam must be closed while its shortcut file is written: a running Steam is asked to close (steam -shutdown) and started again after
  Use: powershell -File add-to-steam.ps1 [-Remove] [-Pictures]   (-Pictures: only the pictures again, where they already are; Steam stays open)
#>
param([switch]$Remove, [switch]$Pictures, [string]$TestSteamPath = '')   # -TestSteamPath: a copy of a Steam folder, Steam itself is left alone
$ErrorActionPreference = 'Stop'
$tools = $PSScriptRoot
$exe = Join-Path $tools 'GameLauncher\StartGames.exe'
$icon = Join-Path $tools 'GameLauncher\icons\oasis-play.ico'
$art = Join-Path $tools 'GameLauncher\icons\steam'
# the pictures' look picked on the Steam card (steam-look.txt: day / night); nothing picked = the app's own look (setup-look.txt)
$stLook = ''; foreach ($lf in 'steam-look.txt', 'setup-look.txt') { if (-not $stLook) { try { $v = (Get-Content (Join-Path $env:LOCALAPPDATA "EmuLauncher\$lf") -Raw -ErrorAction Stop).Trim(); if ($v -in 'day', 'night') { $stLook = $v } } catch {} } }
if ($stLook -eq 'day' -and (Test-Path -LiteralPath (Join-Path $art 'day\wide.jpg'))) { $art = Join-Path $art 'day' }
$name = 'Oasis Play'
. (Join-Path $tools 'steam-input.ps1')   # Steam Input off for Oasis Play only
$steam = if ($TestSteamPath) { $TestSteamPath } else { (Get-ItemProperty 'HKCU:\Software\Valve\Steam' -ErrorAction SilentlyContinue).SteamPath }
if (-not $steam -or -not (Test-Path $steam)) { 'Steam is not installed'; exit 2 }
$steam = $steam.Replace('/', '\')

# ---------- binary VDF (shortcuts.vdf): 0x00 map, 0x01 string, 0x02 int32, 0x08 end of map ----------
function Read-Vdf([byte[]]$b) {
  $script:p = 0
  function Str { $s = $script:p; while ($b[$script:p] -ne 0) { $script:p++ }; $t = [Text.Encoding]::UTF8.GetString($b, $s, $script:p - $s); $script:p++; $t }
  function Map {
    $m = [ordered]@{}
    while ($script:p -lt $b.Length) {
      $ty = $b[$script:p]; $script:p++
      if ($ty -eq 8) { return $m }
      $k = Str
      if ($ty -eq 0) { $m[$k] = Map }
      elseif ($ty -eq 1) { $m[$k] = [string](Str) }
      elseif ($ty -eq 2) { $m[$k] = [int][BitConverter]::ToInt32($b, $script:p); $script:p += 4 }
      else { throw "unknown VDF type $ty" }
    }
    $m
  }
  Map
}
function Write-Vdf($m) {
  $ms = New-Object IO.MemoryStream
  function Put([byte[]]$x) { $ms.Write($x, 0, $x.Length) }
  function PutStr($s) { Put ([Text.Encoding]::UTF8.GetBytes([string]$s)); $ms.WriteByte(0) }
  function PutMap($mm) {
    foreach ($k in $mm.Keys) {
      $v = $mm[$k]
      if ($v -is [Collections.IDictionary]) { $ms.WriteByte(0); PutStr $k; PutMap $v; $ms.WriteByte(8) }
      elseif ($v -is [int]) { $ms.WriteByte(2); PutStr $k; Put ([BitConverter]::GetBytes([int]$v)) }
      else { $ms.WriteByte(1); PutStr $k; PutStr $v }
    }
  }
  PutMap $m; $ms.WriteByte(8); $ms.ToArray()
}

# Steam's id for a non-Steam game: crc32(exe + name) with the top bit set (the pictures in config\grid use it)
Add-Type -TypeDefinition 'public static class OasisCrc { public static uint Crc32(byte[] d) { uint c = 0xFFFFFFFF; foreach (byte x in d) { c ^= x; for (int i = 0; i < 8; i++) c = (c & 1) != 0 ? (c >> 1) ^ 0xEDB88320u : c >> 1; } return c ^ 0xFFFFFFFF; } }'
function Crc32([byte[]]$d) { [OasisCrc]::Crc32($d) }
$exeQ = "`"$exe`""
$appid = [uint32]((Crc32 ([Text.Encoding]::UTF8.GetBytes($exeQ + $name))) -bor [uint32]2147483648)
$appidSigned = [BitConverter]::ToInt32([BitConverter]::GetBytes($appid), 0)

# ---------- after an update: the new pictures over the old ones (make-shortcuts.ps1) ----------
# (png in Steam's folder whatever they are here, so they go over the ones an older version put: Steam would keep both)
function Put-Picture($src, $dst) {
  if ($src -like '*.png') { Copy-Item -LiteralPath $src $dst -Force; return }
  Add-Type -AssemblyName System.Drawing
  $im = [Drawing.Image]::FromFile($src); try { $im.Save($dst, [Drawing.Imaging.ImageFormat]::Png) } finally { $im.Dispose() }
}
$pics = @(@('capsule.jpg', "${appid}p.png"), @('wide.jpg', "$appid.png"), @('hero.jpg', "${appid}_hero.png"), @('logo.png', "${appid}_logo.png"))
if ($Pictures) {
  $n = 0
  foreach ($g in @(Get-Item (Join-Path $steam 'userdata\*\config\grid') -ErrorAction SilentlyContinue)) {
    foreach ($pair in $pics) { $dst = Join-Path $g.FullName $pair[1]; $new = Join-Path $art $pair[0]; if ((Test-Path $dst) -and (Test-Path $new)) { Put-Picture $new $dst; $n++ } }
  }
  "Steam pictures: $n"; exit 0
}

# ---------- close Steam while writing ----------
$wasRunning = -not $TestSteamPath -and [bool](Get-Process steam -ErrorAction SilentlyContinue)
if ($wasRunning) {
  Start-Process (Join-Path $steam 'steam.exe') -ArgumentList '-shutdown'
  for ($i = 0; $i -lt 60 -and (Get-Process steam -ErrorAction SilentlyContinue); $i++) { Start-Sleep 1 }
  if (Get-Process steam -ErrorAction SilentlyContinue) { 'Steam did not close: nothing changed'; exit 3 }
}

$done = 0
foreach ($u in Get-ChildItem (Join-Path $steam 'userdata') -Directory -ErrorAction SilentlyContinue) {
  if ($u.Name -eq '0') { continue }
  $cfg = Join-Path $u.FullName 'config'; New-Item -ItemType Directory -Force $cfg | Out-Null
  $file = Join-Path $cfg 'shortcuts.vdf'
  $root = if (Test-Path $file) { try { Read-Vdf ([IO.File]::ReadAllBytes($file)) } catch { $null } } else { [ordered]@{ shortcuts = [ordered]@{} } }
  if (-not $root -or -not $root.Contains('shortcuts')) { "skipped $($u.Name): shortcuts.vdf not readable"; continue }
  if (Test-Path $file) { Copy-Item $file "$file.before-oasis-play" -Force }
  # keep every other shortcut, renumbered; drop an old Oasis Play
  $list = @($root.shortcuts.Values | Where-Object { $_['AppName'] -ne $name -and $_['appname'] -ne $name })
  if (-not $Remove) {
    $list += [ordered]@{
      appid = $appidSigned; AppName = $name; Exe = $exeQ; StartDir = "`"$(Split-Path $exe)`""; icon = $icon; ShortcutPath = ''
      LaunchOptions = 'kiosk'; IsHidden = 0; AllowDesktopConfig = 1; AllowOverlay = 1; OpenVR = 0; Devkit = 0; DevkitGameID = ''; DevkitOverrideAppID = 0
      LastPlayTime = 0; FlatpakAppID = ''; tags = [ordered]@{}
    }
  }
  $sc = [ordered]@{}; for ($i = 0; $i -lt $list.Count; $i++) { $sc["$i"] = $list[$i] }
  [IO.File]::WriteAllBytes($file, (Write-Vdf ([ordered]@{ shortcuts = $sc })))
  # Steam Input off for Oasis Play only (steam-input.ps1): the controller as it is from the desktop, not Steam's copy of it
  $lc = Join-Path $cfg 'localconfig.vdf'
  if (-not $Remove -and (Test-Path $lc)) { try { $r = Set-SteamInputOff ([IO.File]::ReadAllText($lc)) $appid
    if ($r.text) { if (-not (Test-Path "$lc.before-oasis-play")) { Copy-Item $lc "$lc.before-oasis-play" }; [IO.File]::WriteAllBytes($lc, (New-Object Text.UTF8Encoding $false).GetBytes($r.text)) } } catch { "Steam Input $($u.Name): $_" } }
  # pictures: <appid>p.png cover, <appid>.png wide cover, <appid>_hero.png, <appid>_logo.png
  $grid = Join-Path $cfg 'grid'; New-Item -ItemType Directory -Force $grid | Out-Null
  foreach ($pair in $pics) {
    $dst = Join-Path $grid $pair[1]
    if ($Remove) { Remove-Item $dst -ErrorAction SilentlyContinue } elseif (Test-Path (Join-Path $art $pair[0])) { Put-Picture (Join-Path $art $pair[0]) $dst }
  }
  $done++
}
if ($wasRunning) { Start-Process (Join-Path $steam 'steam.exe') }
$(if ($Remove) { 'removed from' } else { 'added to' }) + " Steam for $done user(s) (id $appid)"
