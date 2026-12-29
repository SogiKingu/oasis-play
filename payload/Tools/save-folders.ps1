# every save folder (relative to the install folder) -> its name in the shared folder; used by setup-save-sync.ps1 and save-backup.ps1
$map = [ordered]@{
  'Emulators\RetroArch\states'                                = 'RetroArch-states'
  'BIOS\RetroArch\dc'                                         = 'RetroArch-Dreamcast-VMU'
  'Emulators\RetroArch\saves\dolphin-emu\User\GC'             = 'RetroArch-saves-dolphin-GC'
  'Emulators\RetroArch\saves\dolphin-emu\User\Wii'            = 'RetroArch-saves-dolphin-Wii'
  'Emulators\RetroArch\saves\dolphin-emu\User\StateSaves'     = 'RetroArch-saves-dolphin-StateSaves'
  'Emulators\RetroArch\saves\PPSSPP\PSP\SAVEDATA'             = 'RetroArch-saves-PPSSPP-SAVEDATA'
  'Emulators\RetroArch\saves\PPSSPP\PSP\PPSSPP_STATE'         = 'RetroArch-saves-PPSSPP-STATE'
  'Emulators\Dolphin\User\GC'                                 = 'RetroArch-saves-dolphin-GC'      # standalone Dolphin shares the
  'Emulators\Dolphin\User\Wii'                                = 'RetroArch-saves-dolphin-Wii'     # same saves as RetroArch's Dolphin
  'Emulators\Dolphin\User\StateSaves'                         = 'RetroArch-saves-dolphin-StateSaves'
  'Emulators\DuckStation\memcards'                            = 'DuckStation-memcards'
  'Emulators\DuckStation\savestates'                          = 'DuckStation-savestates'
  'Emulators\PCSX2\memcards'                                  = 'PCSX2-memcards'
  'Emulators\PCSX2\sstates'                                   = 'PCSX2-sstates'
  'Emulators\Lichii\user\nand\user\save'                      = 'Lichii-save'
  'Emulators\Cemu\mlc01\usr\save'                             = 'Cemu-save'
  'Emulators\Vita3K\portable\fs\ux0\user'                    = 'Vita3K-user'
  'Emulators\RPCS3\dev_hdd0\home\00000001\savedata'           = 'RPCS3-savedata'
}
# every other core folder in RetroArch\saves (new cores get linked automatically next run)
$raSaves = Join-Path $root 'Emulators\RetroArch\saves'
foreach ($d in Get-ChildItem -LiteralPath $raSaves -Directory -Force) {
  if ($d.Name -in 'dolphin-emu', 'PPSSPP') { continue }
  $map["Emulators\RetroArch\saves\$($d.Name)"] = "RetroArch-saves-$($d.Name)"
}
# Xbox 360: each profile's folder (its saves), not the installed DLC and updates beside them
foreach ($d in Get-ChildItem -LiteralPath (Join-Path $root 'Emulators\Xenia\content') -Directory -Force -ErrorAction SilentlyContinue | Where-Object { $_.Name -match '^E0[0-9A-F]{14}$' }) { $map["Emulators\Xenia\content\$($d.Name)"] = "Xenia-content-$($d.Name)" }
# every player's own saves (Settings > Players, "every player has their own saves") and their PS3 users (Lichii's and Cemu's are in the folders above)
foreach ($d in Get-ChildItem -LiteralPath (Join-Path $root 'Players') -Directory -Force -ErrorAction SilentlyContinue) { $map["Players\$($d.Name)"] = "Players-$($d.Name)" }
foreach ($d in Get-ChildItem -LiteralPath (Join-Path $root 'Emulators\RPCS3\dev_hdd0\home') -Directory -Force -ErrorAction SilentlyContinue | Where-Object { $_.Name -ne '00000001' }) {
  $map["Emulators\RPCS3\dev_hdd0\home\$($d.Name)\savedata"] = "RPCS3-savedata-$($d.Name)" }
