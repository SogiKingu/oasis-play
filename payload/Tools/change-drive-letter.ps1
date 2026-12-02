# يغيّر حرف القرص في إعدادات كل الايميليترات، مثلاً من E: إلى D:
# الاستخدام (من داخل مجلد Tools في الجهاز الجديد):
#   powershell -ExecutionPolicy Bypass -File change-drive-letter.ps1 -From E -To D
param([Parameter(Mandatory)][string]$From, [Parameter(Mandatory)][string]$To)
$From = $From.TrimEnd(':'); $To = $To.TrimEnd(':')
$root = Split-Path $PSScriptRoot -Parent          # مجلد القرص اللي فيه Emulators و Games و BIOS
$latin = [Text.Encoding]::GetEncoding(28591)
$rx = [regex]::new("(?i)\b$From(:[\\/]+(?:Games|BIOS|Emulators|Tools|Playnite|Covers)(?=[\\/]))")
$exts = '.ini','.cfg','.conf','.xml','.yml','.yaml','.toml','.json'
$n = 0
Get-ChildItem (Join-Path $root 'Emulators') -Recurse -File -Force | Where-Object { $exts -contains $_.Extension.ToLower() -and $_.Length -lt 20MB } | ForEach-Object {
  $b = [IO.File]::ReadAllBytes($_.FullName)
  if($b.Length -ge 2 -and $b[0] -eq 0xFF -and $b[1] -eq 0xFE){ $t = [Text.Encoding]::Unicode.GetString($b,2,$b.Length-2); $u = $true } else { $t = $latin.GetString($b); $u = $false }
  $new = $rx.Replace($t, "$To`$1")
  if($new -ne $t){
    if($u){ [IO.File]::WriteAllBytes($_.FullName, [byte[]](0xFF,0xFE) + [Text.Encoding]::Unicode.GetBytes($new)) } else { [IO.File]::WriteAllBytes($_.FullName, $latin.GetBytes($new)) }
    $n++; $_.FullName
  }
}
"Updated $n files."
