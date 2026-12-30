// Tests of a Dreamcast game with a friend (DreamcastPlay.cs), without a window of our own:
//   dreamcast-test                                    (OASIS_TEST_STORE) the memory cards there and back, the start's one line, the controllers' lists
//   dreamcast-test side <host|join> <root> <game> <folder> <seconds> [nogame]   (OASIS_TEST_STORE, one for each side) one side of a real game over a real
//                                                     tunnel: the two find each other by files in the folder (on two PCs: copied across), and Flycast is started as the launchers do it
using System.Diagnostics;
using Avalonia;

namespace OasisPlay;

public static class DreamcastTest
{
    public static int Run(string[] a) => a.ElementAtOrDefault(1) == "side" && a.Length > 6 ? Side(a[2] == "host", a[3], a[4], a[5], double.Parse(a[6]), a.Contains("nogame")) : Self();

    static int Side(bool host, string root, string rom, string dir, double secs, bool noGame)
    {
        Avalonia.AppBuilder.Configure<App>().UsePlatformDetect().SetupWithoutStarting();
        Paths.RootOverride = root; string me = host ? "host" : "join", you = host ? "join" : "host"; int no = 0; Directory.CreateDirectory(dir);
        var todo = new System.Collections.Concurrent.BlockingCollection<Action>(); var said = new HashSet<string>();
        FriendWay.ForTest(x => todo.Add(x), (_, _, body) => { var f = Path.Combine(dir, $"{me}-{++no}.json"); File.WriteAllText(f + ".new", body); File.Move(f + ".new", f, true); return Task.FromResult(true); });
        var w = Stopwatch.StartNew(); var p = new DreamcastPlay(host, rom); p.Add(new Who("1", you)); FriendRoom? room = null; string step = ""; Process? emu = null;
        while (w.Elapsed.TotalSeconds < secs && p.Step != "end" && !File.Exists(Path.Combine(dir, "closed-" + me)))
        {
            if (todo.TryTake(out var act, 50)) act();
            if (p.Step != step) Console.WriteLine($"{w.Elapsed.TotalSeconds:0.0} {me}: {step = p.Step}");
            foreach (var f in Directory.GetFiles(dir, you + "-*.json").Order()) if (said.Add(f)) { var b = File.ReadAllText(f); if (b == "bye") p.Finish("1", "bye"); else p.Heard("1", b); }
            if (room == null && p.Room is { } r && p.Step == "on")
            {
                room = FriendRoom.From(r.Line)!; if (room.Line != r.Line) { Console.WriteLine("BAD   the line: " + r.Line); return 1; }
                room.Prepare(rom, "", ""); Console.WriteLine($"{w.Elapsed.TotalSeconds:0.0} {me}: ready, {string.Join(" ", Directory.GetFiles(FlycastRoom.Data).Select(Path.GetFileName))}");
                var psi = new ProcessStartInfo(OnlineKit.FlycastExe) { UseShellExecute = false, WorkingDirectory = OnlineKit.FlycastDir }; foreach (var x in room.Args(rom, me)) psi.ArgumentList.Add(x); foreach (var (k, x) in room.Env(rom)) psi.Environment[k] = x;
                room.Going(); if (!noGame) { emu = Process.Start(psi)!; Console.WriteLine($"{w.Elapsed.TotalSeconds:0.0} {me}: Flycast is {emu.Id}"); }
            }
            if (emu is { HasExited: true }) { Console.WriteLine($"{w.Elapsed.TotalSeconds:0.0} {me}: Flycast closed itself, {emu.ExitCode}"); break; }
        }
        Console.WriteLine($"{w.Elapsed.TotalSeconds:0.0} {me}: {(p.Began ? "both played" : "NOT played")}, ended \"{p.Why}\"");
        if (emu is { HasExited: false }) { emu.CloseMainWindow(); if (!emu.WaitForExit(4000)) { emu.Kill(true); emu.WaitForExit(3000); } }
        room?.Done(rom); var e = Stopwatch.StartNew(); while (e.ElapsedMilliseconds < 1500) if (todo.TryTake(out var x, 100)) x(); p.Dispose(); return p.Began ? 0 : 1;
    }

    static int Self()
    {
        int bad = 0; void Ok(string w, bool ok, string more = "") { Console.WriteLine((ok ? "OK    " : "BAD   ") + w + (more != "" ? "  " + more : "")); if (!ok) bad++; }
        if (GameSetting.TestStore == null) { Console.WriteLine("OASIS_TEST_STORE first"); return 1; }
        var d = Path.Combine(GameSetting.TestStore, $"dc-{Environment.ProcessId}"); string home = Path.Combine(d, "dc"), data = Path.Combine(d, "data"), other = Path.Combine(d, "other"), rom = Path.Combine(d, $"Test {Environment.ProcessId}.chd"), kept = Path.Combine(RoomPlay.Folder, "dreamcast-kept"); foreach (var x in new[] { home, other }) Directory.CreateDirectory(x);
        byte[] Card(int saves, byte fill) { var b = new byte[DcCard.Size]; Array.Fill(b, (byte)0x55, 255 * 512, 16); for (int i = 0; i < saves; i++) { b[253 * 512 + i * 32] = 0x33; Array.Fill(b, fill, i * 512, 512); } return b; }
        string a1 = Path.Combine(home, "vmu_save_A1.bin"), b1 = Path.Combine(home, "vmu_save_B1.bin"), ca = Path.Combine(data, "vmu_save_A1.bin"), cb = Path.Combine(data, "vmu_save_B1.bin"); byte[] one = Card(1, 7), two = Card(2, 9), three = Card(3, 5); File.WriteAllBytes(a1, one);
        bool Is(string f, byte[] b) => File.Exists(f) && File.ReadAllBytes(f).AsSpan().SequenceEqual(b); bool Kept(byte[] b) => Directory.Exists(kept) && Directory.GetFiles(kept, "*", SearchOption.AllDirectories).Any(f => Is(f, b));

        DcCard.Give(rom, true, home, data); Ok("the host's card goes in as it is, the second player's is not there yet", Is(ca, one) && !File.Exists(cb));
        var pack = DcCard.Pack(data); DcCard.Take(pack, other); Ok("the friend's side gets the same", Is(Path.Combine(other, "vmu_save_A1.bin"), one) && !File.Exists(Path.Combine(other, "vmu_save_B1.bin")), $"{pack.Length} bytes");
        pack[^3] ^= 1; try { DcCard.Take(pack, other); Ok("one that did not come whole is not taken", false); } catch (InvalidDataException) { Ok("one that did not come whole is not taken", true); }
        DcCard.Back(); Ok("nothing saved: nothing changes", Is(a1, one) && !DcCard.Waiting && !OldSpot.Since(rom, DateTime.Now.AddMinutes(-1).ToString("s")));
        DcCard.Give(rom, true, home, data); File.WriteAllBytes(cb, Card(0, 0)); DcCard.Back(); Ok("a new empty card for the second player: none is made", !File.Exists(b1));
        DcCard.Give(rom, true, home, data); File.WriteAllBytes(ca, two); File.WriteAllBytes(cb, three); DcCard.Back(); Ok("what was saved comes back, both cards", Is(a1, two) && Is(b1, three) && Is(Path.Combine(RoomPlay.Folder, "dreamcast-before-vmu_save_A1.bin"), one));
        Ok("the older spot is not offered, a later one is", OldSpot.Since(rom, DateTime.Now.AddMinutes(-1).ToString("s")) && !OldSpot.Since(rom, DateTime.Now.AddMinutes(1).ToString("s")));
        var spot = Path.Combine(d, "Other game.state.auto"); File.WriteAllText(spot, ""); File.SetLastWriteTimeUtc(spot, DateTime.UtcNow.AddMinutes(-1)); bool before = OldSpot.Is("Other game.chd", spot, "flycast"), else1 = OldSpot.Is("Other game.chd", spot, "snes9x"); File.SetLastWriteTimeUtc(spot, DateTime.UtcNow.AddMinutes(1));
        Ok("another Dreamcast game's older spot is not offered either (one card for all), a later one and other consoles' are", before && !else1 && !OldSpot.Is("Other game.chd", spot, "flycast"));
        DcCard.Give(rom, true, home, data); Ok("both cards go in", Is(ca, two) && Is(cb, three)); File.WriteAllBytes(ca, one); File.WriteAllBytes(a1, three); DcCard.Back(); Ok("saved alone since: that one stays, the other is kept", Is(a1, three) && Kept(one));
        DcCard.Give(rom, true, home, data); File.WriteAllBytes(ca, two); DcCard.Give(rom, true, home, data); Ok("cut off, then another game: it came back first", Is(a1, two) && Is(ca, two)); DcCard.Back();
        DcCard.Give(rom, true, home, data); File.WriteAllBytes(ca, one); DcCard.Give(rom, false, home, data); Ok("the friend's side after it: empty, and the own card came back", Is(a1, one) && Directory.GetFiles(data).Length == 0 && !DcCard.Waiting);
        File.WriteAllBytes(ca, two); DcCard.Back(); Ok("the friend's side: theirs is not touched", Is(a1, one));
        File.WriteAllBytes(a1, new byte[100]); var four = Card(4, 3); DcCard.Give(rom, true, home, data); File.WriteAllBytes(ca, four); DcCard.Back(); Ok("not a card: left alone, and what was saved is kept beside", new FileInfo(a1).Length == 100 && Kept(four));

        var r = new FlycastRoom(true, 5000, 1, Path.Combine(d, "x.txt"), "192.168.1.5:50123"); Ok("the start's one line", FriendRoom.From(r.Line) is FlycastRoom q && q == r && q.Line == r.Line, r.Line[..40]);
        var maps = FlycastRoom.NoSelect(new[] { "030000005e0400008e02000000007801,Xbox 360,a:b0,b:b1,back:b6,start:b7,dpup:h0.1,platform:Windows,", "03000000,Pad,a:b0,back:b4,crc:1234,", "", "0300,No select,a:b0," });
        Ok("the controllers without Select", maps.Count == 2 && !maps.Any(m => m.Contains("back")) && maps.All(m => m.Contains(",platform:") && m.IndexOf("platform") == m.LastIndexOf("platform")) && maps[0].Contains("start:b7"), maps[0]);
        var c = r.Config("1440", true); Ok("the settings", c.Contains("GGPO = yes\nActAsServer = yes\nserver = 192.168.1.5:50123\nGGPODelay = 1\n") && c.Contains("device2 = 0\ndevice2.1 = 1\n") && c.Contains("UseReios = yes\n"));
        try { Directory.Delete(d, true); Directory.Delete(kept, true); } catch { }
        Console.WriteLine(bad == 0 ? "all well" : $"{bad} bad"); return bad == 0 ? 0 : 1;
    }
}
