<#
  The language of Oasis Play on this PC: Tools\language.txt ("en" = English, anything else or no file = Arabic).
  Dot-source it:  . (Join-Path <Tools>\GameLauncher 'language.ps1')
    L '<Arabic>' '<English>'      the text in this PC's language (the Arabic stays exactly as it was)
    Set-EsdeLanguage <root>      ES-DE in the same language (its menus, the theme's system names, the multiplayer collection); ES-DE must be closed
#>
$global:OasisLangFile = Join-Path (Split-Path $PSScriptRoot -Parent) 'language.txt'
$global:OasisLang = try { if (([IO.File]::ReadAllText($global:OasisLangFile)).Trim() -eq 'en') { 'en' } else { 'ar' } } catch { 'ar' }
function global:L($ar, $en) { if ($global:OasisLang -eq 'en') { $en } else { $ar } }
# the "multiplayer games" collection (build-esde.ps1) in each language
$global:OasisMpNames = @{ ar = -join [char[]](0x0623, 0x0644, 0x0639, 0x0627, 0x0628, 0x0020, 0x062C, 0x0645, 0x0627, 0x0639, 0x064A, 0x0629); en = 'Local Multiplayer' }   # English: games played together on one screen, not online (its picture: esde-theme\system\systemart\Local Multiplayer.webp)
function global:Set-EsdeLanguage($root) {
  $es = Join-Path $root 'ES-DE\ES-DE\settings\es_settings.xml'
  if (-not (Test-Path -LiteralPath $es)) { return }
  $code = L 'ar_SA' 'en_US'
  $t = [IO.File]::ReadAllText($es, [Text.Encoding]::UTF8); $n = $t
  foreach ($k in 'ApplicationLanguage', 'ThemeLanguage') {
    if ($n -match "<string name=`"$k`" value=`"[^`"]*`" />") { $n = [regex]::Replace($n, "<string name=`"$k`" value=`"[^`"]*`" />", "<string name=`"$k`" value=`"$code`" />") }
    else { $n = $n -replace '</config>', "<string name=`"$k`" value=`"$code`" />`r`n</config>" }
  }
  # the multiplayer collection: its file and its name in the settings follow the language
  $mine = $global:OasisMpNames[$global:OasisLang]; $other = $global:OasisMpNames[$(L 'en' 'ar')]
  $col = Join-Path $root 'ES-DE\ES-DE\collections'
  $from = Join-Path $col "custom-$other.cfg"; $to = Join-Path $col "custom-$mine.cfg"
  if ((Test-Path -LiteralPath $from) -and -not (Test-Path -LiteralPath $to)) { try { Move-Item -LiteralPath $from $to } catch {} }
  elseif (Test-Path -LiteralPath $from) { Remove-Item -LiteralPath $from -ErrorAction SilentlyContinue }
  $n = $n.Replace("<string name=`"CollectionSystemsCustom`" value=`"$other`" />", "<string name=`"CollectionSystemsCustom`" value=`"$mine`" />")
  if ($n -ne $t) { [IO.File]::WriteAllText($es, $n, (New-Object Text.UTF8Encoding $false)) }
}
