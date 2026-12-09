# Tests the ROG Ally's Armoury Crate button in the game menu without an Ally (OASIS_FAKE_ALLY=1, presses made with AllyButton.Press()).
# A stand-in game and a stand-in "ArmouryCrateSE" process (a renamed copy of ping): press 1 must open the menu and close the stand-in
# Armoury Crate, press 2 must close the menu, and a press with no game running must do nothing.
# Run: powershell -STA -File dev\ally-button-test.ps1 [-Shot <png>]
param([string]$Shot = '')
$here = Join-Path (Split-Path $PSScriptRoot -Parent) 'payload\Tools\GameLauncher'
$tmp = Join-Path $env:TEMP "claude\ally$(Get-Random)"; New-Item -ItemType Directory -Force $tmp | Out-Null
Add-Type -Path "$here\src\Pads.cs", "$here\src\Menu.cs", "$here\src\MenuLooks.cs", "$here\src\Fps.cs" -OutputAssembly "$tmp\gl.dll" -OutputType Library -ReferencedAssemblies System, System.Windows.Forms, System.Drawing, System.Xml
Add-Type -Path "$tmp\gl.dll"
Add-Type -ReferencedAssemblies System, System.Drawing, "$tmp\gl.dll" -TypeDefinition @'
using System; using System.Diagnostics; using System.Threading; using System.Runtime.InteropServices; using System.Drawing;
public static class AllyTest {
  delegate bool EnumProc(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr l);
  [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h, out int pid);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
  struct RECT { public int L, T, R, B; }
  public static string Result = "";
  static IntPtr BiggestWindow() {
    IntPtr best = IntPtr.Zero; int area = 0, me = Process.GetCurrentProcess().Id;
    EnumWindows((h, l) => { int pid; GetWindowThreadProcessId(h, out pid); RECT r;
      if (pid == me && IsWindowVisible(h) && GetWindowRect(h, out r) && (r.R - r.L) * (r.B - r.T) > area) { area = (r.R - r.L) * (r.B - r.T); best = h; } return true; }, IntPtr.Zero);
    return best;
  }
  static void Shoot(string file) {
    IntPtr h = BiggestWindow(); RECT r; if (h == IntPtr.Zero || !GetWindowRect(h, out r)) { Result += "no menu window to shoot; "; return; }
    using (var b = new Bitmap(r.R - r.L, r.B - r.T)) { using (var g = Graphics.FromImage(b)) { IntPtr dc = g.GetHdc(); PrintWindow(h, dc, 2); g.ReleaseHdc(dc); } b.Save(file); }
  }
  static bool Running(string name) { var p = Process.GetProcessesByName(name); bool any = p.Length > 0; foreach (var x in p) x.Dispose(); return any; }
  public static void Run(Process game, string fakeAc, string shot) {
    new Thread(() => {
      Thread.Sleep(2000);
      var ac = Process.Start(new ProcessStartInfo(fakeAc, "-n 60 127.0.0.1") { CreateNoWindow = true, UseShellExecute = false });
      Thread.Sleep(300);
      Result += "stand-in Armoury Crate before press 1: " + Running("ArmouryCrateSE") + "; ";
      GameLauncher.AllyButton.Press();                                   // press 1: the menu opens, Armoury Crate is closed
      Thread.Sleep(1500);
      Result += "after press 1: Armoury Crate running " + Running("ArmouryCrateSE") + "; ";
      if (shot != "") Shoot(shot);
      Thread.Sleep(500);
      GameLauncher.AllyButton.Press();                                   // press 2: the menu closes
      Thread.Sleep(2000);
      try { if (!game.HasExited) game.Kill(); } catch { }
    }) { IsBackground = true }.Start();
  }
}
'@
$log = "$tmp\launcher.log"; [GameLauncher.InGameMenu]::LogFile = $log
[GameLauncher.Prompts]::Dir = Join-Path $here 'icons\prompts'
$env:OASIS_FAKE_ALLY = '1'
$err = [GameLauncher.Pads]::Init($here); if ($err) { "SDL: $err" }
# a press before any game: nothing (Active is off)
[GameLauncher.AllyButton]::Start(); [GameLauncher.AllyButton]::Press(); "press with no game counted: $([GameLauncher.AllyButton]::Take())"
Copy-Item "$env:windir\System32\PING.EXE" "$tmp\ArmouryCrateSE.exe"
$game = Start-Process cmd -ArgumentList '/c', 'ping -n 60 127.0.0.1 >nul' -WindowStyle Hidden -PassThru
[AllyTest]::Run($game, "$tmp\ArmouryCrateSE.exe", $Shot)
$spec = New-Object GameLauncher.MenuSpec
$r = [GameLauncher.Pads]::WatchWithMenu($game, 1500, $spec, 0, 0, 0)
"watch result: $r (0 = the game ended by itself)"
[AllyTest]::Result
Get-Content $log | ForEach-Object { '  ' + ($_ -replace '^\S+ \S+\s+', '') } | Where-Object { $_ -match 'menu|ally' }
Get-Process ArmouryCrateSE -ErrorAction SilentlyContinue | Stop-Process -Force
[GameLauncher.Pads]::Shutdown()
