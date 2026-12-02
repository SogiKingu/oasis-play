<#
  ES-DE's game systems for Linux, made from the Windows ones (ES-DE\custom_systems\es_systems.xml), so both match:
  same systems, folders, file types and emulator choices; each game starts through "oasis-play launch" instead of GameLauncher.exe.
  For now only the emulators the Linux launcher runs (RetroArch); the others are added as the launcher learns them.
  Run: powershell -File make-es-systems.ps1 -App /home/<user>/OasisPlay/oasis-play -Out es_systems.xml [-NoAudio]
  -NoAudio: games without sound (a test machine whose sound card stops RetroArch, like the VMware one)
#>
param(
  [string]$From = 'E:\ES-DE\ES-DE\custom_systems\es_systems.xml',
  [Parameter(Mandatory)][string]$App,
  [Parameter(Mandatory)][string]$Out,
  [switch]$NoAudio
)
$Linux = @('retroarch', 'duckstation', 'pcsx2', 'dolphin', 'rpcs3', 'cemu', 'lichii')   # emulators the Linux launcher knows
[xml]$x = Get-Content -LiteralPath $From -Raw -Encoding UTF8
$prefix = if ($NoAudio) { "env OASIS_NOAUDIO=1 $App" } else { $App }
foreach ($sys in @($x.systemList.system)) {
  $sys.path = $sys.path.Replace('\', '/')
  foreach ($c in @($sys.SelectNodes('command'))) {
    $m = [regex]::Match($c.InnerText, '-Emu (\S+)(?: -Core (\S+))?')
    if (-not $m.Success -or $m.Groups[1].Value -notin $Linux) { [void]$sys.RemoveChild($c); continue }
    $core = if ($m.Groups[2].Success) { " --core $($m.Groups[2].Value)" } else { '' }
    $c.InnerText = "$prefix launch --emu $($m.Groups[1].Value)$core --rom %ROM%"
  }
  if (-not $sys.SelectNodes('command').Count) { [void]$x.systemList.RemoveChild($sys) }
}
$s = New-Object Xml.XmlWriterSettings; $s.Indent = $true; $s.Encoding = New-Object Text.UTF8Encoding $false
$w = [Xml.XmlWriter]::Create($Out, $s); $x.Save($w); $w.Close()
"$Out : $(@($x.systemList.system).Count) systems ($(@($x.systemList.system | ForEach-Object { $_.name }) -join ', '))"
