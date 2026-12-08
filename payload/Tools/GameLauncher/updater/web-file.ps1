<#
  Get-WebFile: a download that goes on when the connection stops for a while. Invoke-WebRequest waits 5 minutes on a connection that
  sends nothing, then gives up and starts from zero next time; on a handheld on Wi-Fi this stopped the setup at "Getting ES-DE" with
  "The operation has timed out", twice in a row.
  - nothing comes for -StallSec seconds: it connects again and goes on from where it stopped (HTTP Range); -Tries tries in a row
    without a single byte, then it gives up (a try that brings something starts the count again)
  - what came down so far stays in <file>.part: with -Size (the file's size, from the release), running it again goes on from there
  - -Progress { param($done, $total, $note) } about once a second ($total 0: not known); $note is set while it tries again
  Windows PowerShell 5.1 and 7. (Its variables start with wf so a -Progress block from the caller sees the caller's own.)
#>
function Get-WebFile {
  param([Parameter(Mandatory)][string]$Url, [Parameter(Mandatory)][string]$OutFile, [hashtable]$Headers = @{}, [scriptblock]$Progress,
    [long]$Size = 0, [int]$StallSec = 30, [int]$Tries = 8, [scriptblock]$OnRetry)
  $wfPart = "$OutFile.part"; $wfTotal = $Size
  if (Test-Path -LiteralPath $wfPart) {
    $wfOld = (Get-Item -LiteralPath $wfPart).Length
    if ($Size -le 0 -or $wfOld -gt $Size) { Remove-Item -LiteralPath $wfPart -Force }   # (a part of an unknown or other file is not trusted)
  }
  $wfFails = 0; $wfLast = [datetime]::MinValue; $wfNote = $null
  while ($true) {
    $wfHave = if (Test-Path -LiteralPath $wfPart) { (Get-Item -LiteralPath $wfPart).Length } else { 0 }
    if ($wfTotal -gt 0 -and $wfHave -ge $wfTotal) { break }
    $wfGot = 0
    try {
      $wfRq = [Net.HttpWebRequest]::Create($Url); $wfRq.Timeout = $StallSec * 1000; $wfRq.ReadWriteTimeout = $StallSec * 1000
      $wfRq.UserAgent = 'OasisPlay'
      foreach ($wfK in $Headers.Keys) { if ($wfK -eq 'User-Agent') { $wfRq.UserAgent = $Headers[$wfK] } else { $wfRq.Headers[$wfK] = $Headers[$wfK] } }
      if ($wfHave -gt 0) { $wfRq.AddRange([long]$wfHave) }
      $wfRs = $wfRq.GetResponse()
      try {
        if ([int]$wfRs.StatusCode -eq 206) { if ("$($wfRs.Headers['Content-Range'])" -match '/(\d+)\s*$') { $wfTotal = [long]$Matches[1] } }
        else { $wfHave = 0; if ($wfRs.ContentLength -gt 0) { $wfTotal = $wfRs.ContentLength } }   # (the whole file again: the server did not go on from the middle)
        $wfFs = New-Object IO.FileStream($wfPart, $(if ($wfHave -gt 0) { [IO.FileMode]::Append } else { [IO.FileMode]::Create }), [IO.FileAccess]::Write)
        try {
          $wfSt = $wfRs.GetResponseStream(); $wfBuf = New-Object byte[] 262144
          while (($wfN = $wfSt.Read($wfBuf, 0, $wfBuf.Length)) -gt 0) {
            $wfFs.Write($wfBuf, 0, $wfN); $wfGot += $wfN; $wfNote = $null
            if ($Progress -and ((Get-Date) - $wfLast).TotalMilliseconds -ge 1000) { $wfLast = Get-Date; & $Progress ($wfHave + $wfGot) $wfTotal $null }
          }
        } finally { $wfFs.Dispose() }
      } finally { $wfRs.Close() }
      if ($wfTotal -le 0 -or ($wfHave + $wfGot) -ge $wfTotal) { break }
      throw "the connection closed at $($wfHave + $wfGot) of $wfTotal bytes"
    } catch {
      $wfMsg = $_.Exception.Message; if ($_.Exception.InnerException) { $wfMsg = $_.Exception.InnerException.Message }
      $wfCode = 0; try { $wfCode = [int]$_.Exception.InnerException.Response.StatusCode } catch {}; if (-not $wfCode) { try { $wfCode = [int]$_.Exception.Response.StatusCode } catch {} }
      if ($wfCode -eq 404 -or $wfCode -eq 403 -or $wfCode -eq 401) { throw }   # (not there / not allowed: trying again does not help)
      if ($wfCode -eq 416) { Remove-Item -LiteralPath $wfPart -Force -ErrorAction SilentlyContinue }   # (the part does not fit this file: from zero)
      if ($wfGot -gt 0) { $wfFails = 0 } else { $wfFails++ }
      if ($wfFails -ge $Tries) { throw "$wfMsg (tried $Tries times; $($wfHave + $wfGot) of $wfTotal bytes came down)" }
      if ($OnRetry) { & $OnRetry "connection stopped at $($wfHave + $wfGot) of $wfTotal bytes ($wfMsg): trying again ($($wfFails + 1) of $Tries)" }
      if ($Progress) { & $Progress ($wfHave + $wfGot) $wfTotal "$($wfFails + 1)/$Tries" }
      Start-Sleep -Seconds ([math]::Min(2 * $wfFails + 1, 10))
    }
  }
  Move-Item -LiteralPath $wfPart $OutFile -Force
  if ($Progress) { & $Progress $wfTotal $wfTotal $null }
}
