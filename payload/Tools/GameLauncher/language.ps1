<#
  The language of Oasis Play on this PC: Tools\language.txt ("en" = English, anything else or no file = Arabic).
  Dot-source it:  . (Join-Path <Tools>\GameLauncher 'language.ps1')
    L '<Arabic>' '<English>'      the text in this PC's language (the Arabic stays exactly as it was)
    Set-EsdeLanguage <root>      the multiplayer list's name and picture in the same language (es_systems.xml; and ES-DE's own language setting, left from ES-DE)
#>
$global:OasisLangFile = Join-Path (Split-Path $PSScriptRoot -Parent) 'language.txt'
$global:OasisLang = try { if (([IO.File]::ReadAllText($global:OasisLangFile)).Trim() -eq 'en') { 'en' } else { 'ar' } } catch { 'ar' }
function global:L($ar, $en) { if ($global:OasisLang -eq 'en') { $en } else { $ar } }
# the "multiplayer games" list's name (build-esde.ps1) in each language
$global:OasisMpNames = @{ ar = -join [char[]](0x0623, 0x0644, 0x0639, 0x0627, 0x0628, 0x0020, 0x062C, 0x0645, 0x0627, 0x0639, 0x064A, 0x0629); en = 'Local Multiplayer' }   # English: games played together on one screen, not online (its picture: esde-theme\system\systemart\multiplayer.webp, multiplayer-en.webp)
function global:Set-EsdeLanguage($root) {
  $es = Join-Path $root 'ES-DE\ES-DE\settings\es_settings.xml'
  if (-not (Test-Path -LiteralPath $es)) { return }
  $code = L 'ar_SA' 'en_US'
  $t = [IO.File]::ReadAllText($es, [Text.Encoding]::UTF8); $n = $t
  foreach ($k in 'ApplicationLanguage', 'ThemeLanguage') {
    if ($n -match "<string name=`"$k`" value=`"[^`"]*`" />") { $n = [regex]::Replace($n, "<string name=`"$k`" value=`"[^`"]*`" />", "<string name=`"$k`" value=`"$code`" />") }
    else { $n = $n -replace '</config>', "<string name=`"$k`" value=`"$code`" />`r`n</config>" }
  }
  if ($n -ne $t) { [IO.File]::WriteAllText($es, $n, (New-Object Text.UTF8Encoding $false)) }
  # the multiplayer list (ES-DE system "multiplayer", build-esde.ps1): its name and picture follow the language
  $sys = Join-Path $root 'ES-DE\ES-DE\custom_systems\es_systems.xml'
  if (Test-Path -LiteralPath $sys) {
    $x = [IO.File]::ReadAllText($sys, [Text.Encoding]::UTF8)
    $y = [regex]::Replace($x, '(<name>multiplayer</name>\s*<fullname>)[^<]*(</fullname>)', "`${1}$($global:OasisMpNames[$global:OasisLang])`${2}")
    $y = [regex]::Replace($y, '<theme>multiplayer(-en)?</theme>', "<theme>$(L 'multiplayer' 'multiplayer-en')</theme>")
    if ($y -ne $x) { [IO.File]::WriteAllText($sys, $y, (New-Object Text.UTF8Encoding $false)) }
  }
  # 0.14 and before had a collection instead (custom-<name>.cfg), or the list's lines (each system's number of games) are in the other
  # language: the lists are made again
  $col = Join-Path $root 'ES-DE\ES-DE\collections'; $mpl = Join-Path $root 'ES-DE\ES-DE\gamelists\multiplayer\gamelist.xml'
  $otherLang = (Test-Path -LiteralPath $mpl) -and ([IO.File]::ReadAllText($mpl, [Text.Encoding]::UTF8) -match $(if ($global:OasisLang -eq 'en') { '<desc>[^<]{0,24}\u062C\u0645\u0627\u0639\u064A[^<]{0,6}</desc>' } else { '<desc>\d+ local multiplayer game' }))
  if ($otherLang -or @($global:OasisMpNames.Values | Where-Object { Test-Path -LiteralPath (Join-Path $col "custom-$_.cfg") }).Count) {
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'build-esde.ps1') | Out-Null }
}
