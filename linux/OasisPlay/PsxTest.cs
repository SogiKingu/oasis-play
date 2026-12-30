// Tests of a PlayStation game with a friend (PsxPlay.cs), without a window:
//   psx-test                                          (OASIS_TEST_STORE) a memory card there and back, its name, a made-up disc, the system file both have
//   psx-test disc <file>...                           a disc's number and mark, and how long it took to read
//   psx-test card <root> <game>...                    the memory card DuckStation has for it there (only its name: nothing is opened)
//   psx-test side <host|join> <root> <game> <folder> <seconds> [<way>]   (OASIS_TEST_STORE, one for each side) one side of a real game over a real tunnel: the
//                                                     two find each other by files in the folder, and what RetroArch is to be started with is written there
using System.Diagnostics;
using Avalonia;
using System.Text;

namespace OasisPlay;

public static class PsxTest
{
    public static int Run(string[] a)
    {
        switch (a.ElementAtOrDefault(1))
        {
            case "disc": foreach (var f in a.Skip(2)) { var w = Stopwatch.StartNew(); var (s, p) = PsxDisc.Of(f); Console.WriteLine($"{s,-12} {p,-34} {w.ElapsedMilliseconds,5} ms  {Path.GetFileName(f)}"); } return 0;
            case "card": Paths.RootOverride = a[2]; foreach (var f in a.Skip(3)) { var s = PsxDisc.Of(f).serial; var c = PsxData.Card(f, s); Console.WriteLine($"{s,-12} {(PsxData.Sticks(s) ? "sticks" : "no sticks"),-10} {(c == null ? "no card" : Path.GetFileName(c))}{(File.Exists(c) ? "   (there)" : "")}  <- {Path.GetFileName(f)}"); } return 0;
            case "side" when a.Length > 6: return Side(a[2] == "host", a[3], a[4], a[5], double.Parse(a[6]), a.ElementAtOrDefault(7) ?? "psx");
            default: return Self();
        }
    }

    static int Side(bool host, string root, string rom, string dir, double secs, string way)
    {
        Avalonia.AppBuilder.Configure<App>().UsePlatformDetect().SetupWithoutStarting();   // (the packed catalog)
        Paths.RootOverride = root; StepPlay.Shift = 100; string me = host ? "host" : "join", you = host ? "join" : "host"; int no = 0; Directory.CreateDirectory(dir);
        var todo = new System.Collections.Concurrent.BlockingCollection<Action>(); var said = new HashSet<string>();
        FriendWay.ForTest(x => todo.Add(x), (_, _, body) => { var f = Path.Combine(dir, $"{me}-{++no}.json"); File.WriteAllText(f + ".new", body); File.Move(f + ".new", f, true); return Task.FromResult(true); });
        var w = Stopwatch.StartNew(); var p = RoomPlay.Make(way, host, rom); p.Add(new Who("1", you)); FriendRoom? room = null; string step = "";
        while (w.Elapsed.TotalSeconds < secs && p.Step != "end" && !File.Exists(Path.Combine(dir, "closed")))
        {
            if (todo.TryTake(out var act, 50)) act();
            if (p.Step != step) Console.WriteLine($"{w.Elapsed.TotalSeconds:0.0} {me}: {step = p.Step}");
            foreach (var f in Directory.GetFiles(dir, you + "-*.json").Order()) if (said.Add(f)) { var b = File.ReadAllText(f); if (b == "bye") p.Finish("1", "bye"); else p.Heard("1", b); }
            if (room == null && p.Room is { } r && p.Step == "on" && (host || File.Exists(r.Out + ".go")))
            {
                // (as the launchers do it: the room as one line, and RetroArch's lines and arguments from it)
                room = FriendRoom.From(r.Line)!; if (room.Line != r.Line) { Console.WriteLine("BAD   the line: " + r.Line); return 1; }
                File.WriteAllLines(Path.Combine(dir, me + ".cfg"), room.Lines(rom, "Player " + me), new UTF8Encoding(false)); room.Going(); room.Wait(); File.WriteAllLines(Path.Combine(dir, me + ".content"), (room as StepRoom)?.Content(rom) ?? new() { rom }); File.WriteAllLines(Path.Combine(dir, me + ".args.new"), room.Args(rom, me)); File.Move(Path.Combine(dir, me + ".args.new"), Path.Combine(dir, me + ".args")); Console.WriteLine($"{w.Elapsed.TotalSeconds:0.0} {me}: {r.Line}");
            }
        }
        if (File.Exists(Path.Combine(dir, "wait"))) while (!File.Exists(Path.Combine(dir, "closed"))) Thread.Sleep(100);   // (the emulators are gone: their cards are written)
        Console.WriteLine($"{me}: {(p.Began ? "both played" : "NOT played")}, ended \"{p.Why}\""); room?.Done(rom); while (todo.TryTake(out var x, 400)) x(); p.Dispose(); return p.Began ? 0 : 1;
    }

    static int Self()
    {
        int bad = 0; void Ok(string w, bool ok, string more = "") { Console.WriteLine((ok ? "OK    " : "BAD   ") + w + (more != "" ? "  " + more : "")); if (!ok) bad++; }
        if (GameSetting.TestStore == null) { Console.WriteLine("OASIS_TEST_STORE first"); return 1; }
        var d = Path.Combine(GameSetting.TestStore, $"psx-{Environment.ProcessId}"); Directory.CreateDirectory(d);   // (a name of its own: what a run a moment ago left behind for the same game counts for nothing)

        // ---- the card there and back
        byte[] Card(int saves, byte fill) { var b = new byte[0x20000]; b[0] = (byte)'M'; b[1] = (byte)'C'; for (int i = 1; i < 16; i++) { b[i * 128] = (byte)(i <= saves ? 0x51 : 0xA0); if (i <= saves) Array.Fill(b, fill, i * 0x2000, 0x2000); } return b; }
        string own = Path.Combine(d, "memcards", "Test Game (USA)_1.mcd"), rom = Path.Combine(d, $"Test Game {Environment.ProcessId}.chd"), dir = Path.Combine(d, "saves"), srm = Path.Combine(dir, $"Test Game {Environment.ProcessId}.srm"), note = Path.Combine(RoomPlay.Folder, "psx-save.json"); Directory.CreateDirectory(Path.GetDirectoryName(own)!);
        var one = Card(1, 7); var two = Card(2, 9); File.WriteAllBytes(own, one);
        PsxSave.Give(rom, own, dir); Ok("the card goes in as it is", File.ReadAllBytes(srm).SequenceEqual(one));
        PsxSave.Back(); Ok("nothing saved: nothing changes", File.ReadAllBytes(own).SequenceEqual(one) && !File.Exists(note) && !OldSpot.Since(rom, DateTime.Now.AddMinutes(-1).ToString("s")));
        PsxSave.Give(rom, own, dir); var mark = (byte[])one.Clone(); mark[63 * 128 + 5] = 1; File.WriteAllBytes(srm, mark); PsxSave.Back(); Ok("only an emulator's mark: not a new save", File.ReadAllBytes(own).SequenceEqual(one));
        PsxSave.Give(rom, own, dir); File.WriteAllBytes(srm, two); PsxSave.Back(); Ok("what was saved comes back", File.ReadAllBytes(own).SequenceEqual(two) && File.ReadAllBytes(Path.Combine(RoomPlay.Folder, "psx-before.mcd")).SequenceEqual(one));
        Ok("the older spot is not offered, a later one is", OldSpot.Since(rom, DateTime.Now.AddMinutes(-1).ToString("s")) && !OldSpot.Since(rom, DateTime.Now.AddMinutes(1).ToString("s")));
        PsxSave.Give(rom, own, dir); File.WriteAllBytes(srm, one); var three = Card(3, 5); File.WriteAllBytes(own, three); PsxSave.Back();
        var kept = Path.Combine(RoomPlay.Folder, "psx-kept"); Ok("saved alone since: that one stays, the other is kept", File.ReadAllBytes(own).SequenceEqual(three) && Directory.GetFiles(kept, "*.srm", SearchOption.AllDirectories).Any(f => File.ReadAllBytes(f).SequenceEqual(one)));
        PsxSave.Give(rom, own, dir); File.WriteAllBytes(srm, two); PsxSave.Give(rom, own, dir); Ok("cut off, then another game: it came back first", File.ReadAllBytes(own).SequenceEqual(two) && File.ReadAllBytes(srm).SequenceEqual(two)); PsxSave.Back();
        File.Delete(own); PsxSave.Give(rom, own, dir); File.WriteAllBytes(srm, Card(0, 0)); PsxSave.Back(); Ok("no card before and nothing saved: none is made", !File.Exists(own));
        PsxSave.Give(rom, own, dir); File.WriteAllBytes(srm, one); PsxSave.Back(); Ok("no card before, one saved: it is there", File.Exists(own) && File.ReadAllBytes(own).SequenceEqual(one));
        PsxSave.Give(rom, null, dir); File.WriteAllBytes(srm, two); PsxSave.Back(); Ok("the friend's side: theirs is not touched", File.ReadAllBytes(own).SequenceEqual(one));
        File.WriteAllBytes(own, new byte[100]); PsxSave.Give(rom, own, dir); File.WriteAllBytes(srm, two); PsxSave.Back(); Ok("not a card: left alone", new FileInfo(own).Length == 100);
        Ok("and what was saved is kept beside", Directory.GetFiles(kept, "*", SearchOption.AllDirectories).Any(f => File.ReadAllBytes(f).SequenceEqual(two)));

        // ---- the other consoles' saves (StepSave)
        string sat = Path.Combine(d, "Beetle Saturn"), sdir = Path.Combine(d, "step"), snote = Path.Combine(RoomPlay.Folder, "step-save.json"), nm = Path.GetFileNameWithoutExtension(rom); Directory.CreateDirectory(sat);
        byte[] Bkr(byte fill) { var b = new byte[0x8000]; for (int i = 0; i < 64; i += 16) Encoding.ASCII.GetBytes("BackUpRam Format").CopyTo(b, i); if (fill > 0) Array.Fill(b, fill, 128, 500); return b; }
        string so = Path.Combine(sat, nm + ".bkr"), sg = Path.Combine(sdir, nm + ".bkr"); byte[] A1 = Bkr(1), A2 = Bkr(2), A3 = Bkr(3); bool Is(string f, byte[] b) => File.Exists(f) && File.ReadAllBytes(f).SequenceEqual(b);
        StepSave.Give(rom, sat, sdir); File.WriteAllBytes(sg, Bkr(0)); File.WriteAllText(Path.Combine(sdir, nm + ".smpc"), "clock"); StepSave.Back(); Ok("Saturn: an empty memory is no save", Directory.GetFiles(sat).Length == 0 && !File.Exists(snote));
        StepSave.Give(rom, sat, sdir); File.WriteAllBytes(sg, A1); StepSave.Back(); Ok("Saturn: the first save comes back", Is(so, A1));
        File.WriteAllBytes(Path.Combine(sat, nm + ".bcr"), A3); File.WriteAllBytes(Path.Combine(sat, nm + " 2.bkr"), A3); StepSave.Give(rom, sat, sdir); Ok("Saturn: both memories go in, another game's does not", Is(sg, A1) && Is(Path.Combine(sdir, nm + ".bcr"), A3) && Directory.GetFiles(sdir).Length == 2);
        File.WriteAllBytes(sg, A2); StepSave.Back(); Ok("Saturn: what was saved comes back, the older one is kept", Is(so, A2) && Is(Path.Combine(RoomPlay.Folder, "step-before", nm + ".bkr"), A1) && Is(Path.Combine(sat, nm + ".bcr"), A3));
        StepSave.Give(rom, sat, sdir); File.WriteAllBytes(sg, A3); File.WriteAllBytes(so, A1); StepSave.Back(); Ok("Saturn: saved alone since: that one stays, the other is kept", Is(so, A1) && Directory.GetFiles(Path.Combine(RoomPlay.Folder, "step-kept"), nm + ".bkr", SearchOption.AllDirectories).Any(f => Is(f, A3)));
        StepSave.Give(rom, sat, sdir); File.WriteAllBytes(sg, A2); StepSave.Give(rom, null, sdir); Ok("Saturn: cut off, then a game at a friend's: it came back first", Is(so, A2) && Directory.GetFiles(sdir).Length == 0); File.WriteAllBytes(sg, A3); StepSave.Back(); Ok("Saturn: the friend's side: theirs is not touched", Is(so, A2));

        // ---- the Game Boy's two saves (GbCable)
        string gdir = Path.Combine(d, "gb"), gown = Path.Combine(d, "mGBA"), grom = Path.Combine(d, "Link Game.gb"), gs = Path.Combine(gown, "Link Game.srm"), p1 = Path.Combine(gdir, "saves", "p1.srm"), p2 = Path.Combine(gdir, "saves", ".netplay", "p2.srm"); Directory.CreateDirectory(gown);
        byte[] Sram(int n, byte fill) { var b = new byte[n]; for (int i = 0; i < n; i++) b[i] = (byte)(i % 7 == 0 ? fill : i); return b; } void GiveGb(bool h) => StepSave.Give(grom, gown, Path.Combine(gdir, "saves"), h ? "p1.srm" : Path.Combine(".netplay", "p2.srm"), h ? "p1.srm" : null);
        byte[] g1 = Sram(0x2000, 1), g2 = Sram(0x2000, 2), g3 = Sram(0x2000, 3), tail = g1.Concat(new byte[] { 9, 8, 7 }).ToArray(); File.WriteAllBytes(gs, tail); GiveGb(true); Ok("Game Boy, host: the save goes in", Is(p1, tail));
        File.WriteAllBytes(p1, g1); StepSave.Back(); Ok("Game Boy: written again but the same: nothing changes", Is(gs, tail) && !File.Exists(snote));
        GiveGb(true); File.WriteAllBytes(p1, g2); File.WriteAllBytes(Path.Combine(gdir, "saves", "p2.srm"), g3); StepSave.Back(); Ok("Game Boy, host: its own console's save comes back, what was behind it stays", Is(gs, g2.Concat(new byte[] { 9, 8, 7 }).ToArray()));
        GiveGb(false); Ok("Game Boy, friend: nothing of theirs is put there", !File.Exists(p1)); Directory.CreateDirectory(Path.GetDirectoryName(p2)!); File.WriteAllBytes(Path.Combine(gdir, "saves", ".netplay", "p1.srm"), g1); File.WriteAllBytes(p2, g3); StepSave.InStep(); StepSave.Back(); Ok("Game Boy, friend: the second console's save comes back", File.ReadAllBytes(gs).AsSpan(0, 0x2000).SequenceEqual(g3));
        // (the line went before the host's state came: the friend's RetroArch played on alone, from nothing)
        void Left(byte[] b, bool met) { GiveGb(false); Directory.CreateDirectory(Path.GetDirectoryName(p2)!); File.WriteAllBytes(p2, b); if (met) StepSave.InStep(); StepSave.Back(); } bool Mine() => File.ReadAllBytes(gs).AsSpan(0, 0x2000).SequenceEqual(g3) && !File.Exists(snote);
        Left(g2, false); Ok("Game Boy, friend: never in step: their own save stays, the other is kept", Mine() && Directory.GetFiles(Path.Combine(RoomPlay.Folder, "step-kept"), "Link Game.srm", SearchOption.AllDirectories).Any(f => Is(f, g2)));
        Left(new byte[0x2000], true); Ok("Game Boy, friend: an empty memory never goes over a save", Mine()); Left(new byte[0x2000], false); Ok("Game Boy, friend: neither when never in step", Mine());
        GiveGb(false); StepSave.Back(); Ok("Game Boy: no save left by the game: nothing changes", File.ReadAllBytes(gs).AsSpan(0, 0x2000).SequenceEqual(g3)); File.Delete(gs); GiveGb(true); File.WriteAllBytes(p1, new byte[0x2000]); StepSave.Back(); Ok("Game Boy: an empty memory is no save", !File.Exists(gs));
        // (the friend's save through the door)
        File.WriteAllBytes(Path.Combine(d, "x.txt"), g1); var came = ""; string at1 = Path.Combine(d, "gb.txt"); string mine2 = Path.Combine(Setup.EmuDirs.RaSavesOf("mGBA"), $"Door {Environment.ProcessId}.srm"); Directory.CreateDirectory(Path.GetDirectoryName(mine2)!); File.WriteAllBytes(mine2, g2);
        using (var to = new GbCable.Door(false, 50872, GbCable.Boy.SaveOf($"Door {Environment.ProcessId}.gb"), Path.Combine(d, "gb2.txt"), () => came += "friend ")) { Thread.Sleep(600); using var inn = new GbCable.Door(true, 50872, "", at1, () => came += "host "); for (int i = 0; i < 80 && !File.Exists(at1 + ".theirs"); i++) Thread.Sleep(50); Ok("Game Boy: the friend's save gets to the host, also when the host is later", Is(at1 + ".theirs", g2) && came == "", came); } File.Delete(mine2);
        var code = new byte[0x8000]; File.WriteAllBytes(Path.Combine(d, "Nobody Knows This.gb"), code); new byte[] { 0x3E, 0x81, 0xE0, 0x02 }.CopyTo(code, 0x4123); File.WriteAllBytes(Path.Combine(d, "Homemade Link.gb"), code);
        Ok("which games have the cable", GbCable.Boy.Has("x/Tetris (World) (Rev 1).gb") && !GbCable.Boy.Has(Path.Combine(d, "Nobody Knows This.gb")) && GbCable.Boy.Has(Path.Combine(d, "Homemade Link.gb")) && !GbCable.Boy.Has("x/Legend of Zelda, The - Link's Awakening DX (USA).gbc"));
        Ok("Game Boy's way", RoomPlay.Way("retroarch", "mgba", "gb", "x/Tetris (World).gb") == "gb" && RoomPlay.Way("retroarch", "mgba", "gba", "x/Tetris (World).gb") == null && RoomPlay.Way("retroarch", "mgba", "gba") == null && RoomPlay.Way("retroarch", "mgba", "gbc") == "gb");

        // ---- consoles joined by the cable (LinkPlay)
        Ok("Game Gear: which games, and its way", GbCable.Gear.Has("x/Sonic Drift 2 (Japan, USA).gg") && !GbCable.Gear.Has("x/Nobody Knows This.gg") && RoomPlay.Way("retroarch", "gearsystem", "gamegear", "x/Columns (USA, Europe).gg") == "gg" && RoomPlay.Way("retroarch", "gearsystem", "mastersystem", "x/Columns.sms") == null && RoomPlay.Way("retroarch", "gearsystem", "gamegear", "x/Nobody Knows This.gg") == null);
        var gba = new byte[0x8000]; File.WriteAllBytes(Path.Combine(d, "Homemade Plain.gba"), gba); BitConverter.GetBytes(0x04000128).CopyTo(gba, 0x5004); File.WriteAllBytes(Path.Combine(d, "Homemade Cable.gba"), gba); int M(string f, string c = "mgba") => LinkPlay.Most("retroarch", c, f);
        Ok("how many consoles", M("x/Pokemon - Emerald Version (USA, Europe).gba") == 4 && M("x/Mario Kart - Super Circuit (Europe).gba") == 4 && M("x/Metroid Fusion (USA).gba") == 0 && M(Path.Combine(d, "Homemade Plain.gba")) == 0 && M(Path.Combine(d, "Homemade Cable.gba")) == 2 && M("x/Tetris (World).gb") == 0 && M("x/Columns (USA, Europe).gg", "gearsystem") == 2 && M("x/Nobody Knows This.gg", "gearsystem") == 0, $"{M("x/Pokemon - Emerald Version (USA, Europe).gba")} {M("x/Mario Kart - Super Circuit (Europe).gba")} {M("x/Metroid Fusion (USA).gba")}");
        string lname = $"Link {Environment.ProcessId}", lrom = Path.Combine(d, lname + ".gba"), lown = Path.Combine(d, "mGBA"), ls = Path.Combine(lown, lname + ".srm"), ldir = Path.Combine(d, "link"), l1 = Path.Combine(ldir, "p1.srm"), l2 = Path.Combine(ldir, "p2.srm"), l2own = Path.Combine(Setup.EmuDirs.RaSavesOf("Link cable"), lname + " P2.srm");
        byte[] Big(byte[] b) { var x = new byte[0x20000]; Array.Fill(x, (byte)0xFF); b.CopyTo(x, 0); return x; } File.WriteAllBytes(ls, g1);
        LinkSave.Give(lrom, lown, ldir, 2); Ok("joined: the first player's save goes in, and a copy for the second", Is(l1, g1) && Is(l2, g1)); File.WriteAllBytes(l1, Big(g1)); File.WriteAllBytes(l2, Big(g3)); StepSave.Back(); LinkSave.Back(); Ok("joined: written longer but the same: nothing changes; the second's is kept", Is(ls, g1) && !File.Exists(snote) && Is(l2own, Big(g3)));
        LinkSave.Give(lrom, lown, ldir, 2); Ok("joined: the second has their own the next time", Is(l1, g1) && Is(l2, Big(g3))); File.WriteAllBytes(l1, Big(g2)); StepRoom.AllBack(); Ok("joined: what the first saved comes back at its own length", Is(ls, g2) && Is(l2own, Big(g3))); File.Delete(l2own);
        File.Delete(ls); LinkSave.Give(lrom, lown, ldir, 3); Ok("joined: no save: nothing goes in", !File.Exists(l1) && !File.Exists(l2)); File.WriteAllBytes(l1, Big(Array.Empty<byte>())); File.WriteAllBytes(l2, Big(Array.Empty<byte>())); StepSave.Back(); LinkSave.Back(); Ok("joined: empty ones are no saves", !File.Exists(ls) && !File.Exists(l2own));
        // (a note that cannot be put back: what the others saved is kept, not emptied with the folder)
        File.WriteAllBytes(ls, g1); LinkSave.Give(lrom, lown, ldir, 2); File.WriteAllBytes(l2, Big(g3)); Directory.CreateDirectory(l2own); LinkSave.Give(lrom, lown, ldir, 2); Directory.Delete(l2own); var lkept = Path.Combine(RoomPlay.Folder, "step-kept"); Ok("joined: a save that could not be put back is kept", Directory.Exists(lkept) && Directory.GetFiles(lkept, lname + " P2.srm", SearchOption.AllDirectories).Any(f => Is(f, Big(g3)))); StepSave.Back(); LinkSave.Back(); if (File.Exists(l2own)) File.Delete(l2own); if (File.Exists(ls)) File.Delete(ls);
        // (the games window does not wait for a file to be read)
        var late = Path.Combine(d, "Homemade Late.gba"); File.WriteAllBytes(late, gba); using (var said = new System.Threading.ManualResetEventSlim()) { LinkPlay.Found += said.Set; int now = LinkPlay.Most("retroarch", "mgba", late, wait: false); bool heard = said.Wait(5000); Ok("an unknown game is read in the background", now == 0 && heard && LinkPlay.Most("retroarch", "mgba", late, wait: false) == 2, $"{now} {heard}"); LinkPlay.Found -= said.Set; }
        foreach (bool boy in new[] { true, false }) try { Ok($"{(boy ? "gpSP" : "Gearsystem")} comes out whole", File.Exists(new LinkRoom(boy, "x.txt").CorePath())); } catch (Exception e) { Ok("a core comes out", false, e.Message); }

        // ---- the other consoles (StepKind)
        foreach (var k in StepKind.All) { try { Ok($"{k.Way}: the core comes out whole", File.Exists(k.File_.Put())); } catch (Exception e) { Ok($"{k.Way}: the core comes out", false, e.Message); } var kr = new KindRoom(true, 5, 3, "x.txt", k); var back = FriendRoom.From(kr.Line); Ok($"{k.Way}: the line there and back", back is KindRoom b && b.Kind == k && b.Buffer == 3 && b.Line == kr.Line, kr.Line); }
        Ok("the way by the game", RoomPlay.Way("retroarch", "mednafen_saturn", "saturn", "x.chd") == "saturn" && RoomPlay.Way("retroarch", "bluemsx", "msx", "x.dsk") == null && RoomPlay.Way("retroarch", "bluemsx", "msx", "x.ROM") == "msx" && RoomPlay.Way("retroarch", "prosystem", "atari7800", "") == "a78" && RoomPlay.Way("retroarch", "mednafen_psx_hw", "psx", "x.chd") == "psx");

        // ---- its name, by DuckStation's own rule
        string ds = Path.Combine(d, "duck"); Directory.CreateDirectory(Path.Combine(ds, "gamesettings")); void Set(string t) => File.WriteAllText(Path.Combine(ds, "settings.ini"), t); string? Name(string s, string f = "My Game.chd", string? p = null) => PsxData.Card(Path.Combine(d, f), s, ds, p) is { } c ? Path.GetRelativePath(d, c).Replace('\\', '/') : null;
        Set("[Main]\nx = 1\n"); Ok("no number: by the file's name", Name("") == "duck/memcards/My Game_1.mcd", Name("")!); Set("[MemoryCards]\nCard1Type = Shared\n"); Ok("one card for all", Name("SLUS-01041") == "duck/memcards/shared_card_1.mcd");
        Set("[MemoryCards]\nCard1Type = PerGame\n[Folders]\nMemoryCards = cards\n"); Ok("by number, not where the last player's are", Name("SLUS-01041") == "duck/memcards/SLUS-01041_1.mcd"); Ok("another player's", Name("SLUS-01041", p: Path.Combine(d, "kid")) == "kid/DuckStation/memcards/SLUS-01041_1.mcd");
        File.WriteAllText(Path.Combine(ds, "gamesettings", "SLUS-01041.ini"), "[MemoryCards]\nCard1Type = None\n"); Ok("this game: none", Name("SLUS-01041") == null);

        // ---- a made-up disc, as .iso, .bin with .cue, and with one byte changed
        var iso = new byte[400 * 2048]; void Text(int at, string t) => Encoding.ASCII.GetBytes(t).CopyTo(iso, at); void Num(int at, int v) => BitConverter.GetBytes(v).CopyTo(iso, at);
        int Row(int at, string n, int lba, int len) { int rl = 33 + n.Length + (n.Length % 2 == 0 ? 1 : 0); iso[at] = (byte)rl; Num(at + 2, lba); Num(at + 10, len); iso[at + 32] = (byte)n.Length; Text(at + 33, n); return at + rl; }
        int pv = 16 * 2048; iso[pv] = 1; Text(pv + 1, "CD001"); Num(pv + 80, 400); Num(pv + 158, 20); Num(pv + 166, 2048); int r = Row(20 * 2048, "SYSTEM.CNF;1", 21, 40); r = Row(r, "EXE", 22, 2048); Text(21 * 2048, "BOOT = cdrom:\\EXE\\SLUS_010.41;1\r\nTCB=4\r\n"); Row(22 * 2048, "SLUS_010.41;1", 23, 5000); Array.Fill(iso, (byte)0x5A, 23 * 2048, 5000);
        string i1 = Path.Combine(d, "a.iso"), b1 = Path.Combine(d, "b.bin"), c1 = Path.Combine(d, "b.cue"), i2 = Path.Combine(d, "c.iso"), m1 = Path.Combine(d, "m.m3u"); File.WriteAllBytes(i1, iso);
        using (var o = File.Create(b1)) for (int s = 0; s < 400; s++) { var x = new byte[2352]; for (int k = 1; k < 11; k++) x[k] = 0xFF; x[15] = 2; x[18] = 8; Buffer.BlockCopy(iso, s * 2048, x, 24, 2048); o.Write(x); }
        File.WriteAllText(c1, "FILE \"b.bin\" BINARY\n  TRACK 01 MODE2/2352\n    INDEX 01 00:00:00\n"); File.WriteAllText(m1, "#EXTM3U\na.iso\n\nb.cue\n"); var A = PsxDisc.Of(i1); var B = PsxDisc.Of(c1); iso[25 * 2048 + 3] ^= 1; File.WriteAllBytes(i2, iso); var C = PsxDisc.Of(i2);
        Ok("a disc's number, in a folder of the disc", A.serial == "SLUS-01041", A.serial); Ok("the same disc in two kinds of file", A.print != "" && A == B); Ok("a byte of the game changed: another version", C.serial == A.serial && C.print != A.print); Ok("two discs", PsxDisc.Of(m1) is { serial: "SLUS-01041", print.Length: 32 } mm && mm.print != A.print);

        // ---- the system file both have
        PsxBios.One Bi(string s, char g) => new(s, s, g); var mine = new List<PsxBios.One> { Bi("1", 'A'), Bi("2", 'E'), Bi("3", 'J') };
        Ok("the game's region first", PsxBios.Pick(mine, new[] { "3", "2", "1" }, "SLES-1") == "2" && PsxBios.Pick(mine, new[] { "3", "2", "1" }, "SLPS-1") == "3"); Ok("another region's when only that is on both", PsxBios.Pick(mine, new[] { "1", "9" }, "SLES-1") == "1"); Ok("none on both", PsxBios.Pick(mine, new[] { "9" }, "SLES-1") == "");
        // ---- what is inside this program
        try { var c = PsxCore.Put(); Ok("the core comes out whole", new FileInfo(c).Length > 14_000_000); File.WriteAllText(c, "x"); } catch (Exception e) { Ok("the core comes out", false, e.Message); }
        string sy = Path.Combine(d, "sys"); Directory.CreateDirectory(sy); PsxBios.Free(sy); Ok("the free system file under every region's name", Directory.GetFiles(sy).Length == 3 && Directory.GetFiles(sy).All(f => new FileInfo(f).Length == 512 * 1024));
        try { Directory.Delete(d, true); } catch { }
        Console.WriteLine(bad == 0 ? "all well" : $"{bad} bad"); return bad == 0 ? 0 : 1;
    }
}
