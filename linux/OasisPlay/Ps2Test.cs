// Tests of a PlayStation 2 game with a friend (Ps2Play.cs) and the PS Vita's parts of one (VitaPlay.cs), without a window of our own:
//   ps2-test [system file, disc or state...]          (OASIS_TEST_STORE) the memory cards there and back, the console's settings, the starts' lines, a state made smaller; files: what is read out of them
//   ps2-test door <root>                            (Windows) the firewall in front of Vita3K, asked for
//   ps2-test side <host|join> <root> <game> <folder> <seconds> [nogame]   (OASIS_TEST_STORE, one for each side) one side of a real game over a real tunnel: the two find each
//                                                     other by files in the folder (on two PCs: copied across), and RetroArch is started as the launchers do it
using System.Diagnostics;
using System.Text;
using Avalonia;

namespace OasisPlay;

public static class Ps2Test
{
    public static int Run(string[] a) => a.ElementAtOrDefault(1) == "door" && a.Length > 2 ? Door(a[2]) : a.ElementAtOrDefault(1) == "side" && a.Length > 6 ? Side(a[2] == "host", a[3], a[4], a[5], double.Parse(a[6]), a.Contains("nogame")) : Self(a.Skip(1).ToArray());

    static int Door(string root) { Paths.RootOverride = root; Console.WriteLine($"open: {VitaDoor.Open}"); Console.WriteLine($"asked: {VitaDoor.Ask()}"); return VitaDoor.Open ? 0 : 1; }
    static int Side(bool host, string root, string rom, string dir, double secs, bool noGame)
    {
        Avalonia.AppBuilder.Configure<App>().UsePlatformDetect().SetupWithoutStarting();
        Paths.RootOverride = root; string me = host ? "host" : "join", you = host ? "join" : "host"; int no = 0; Directory.CreateDirectory(dir);
        var todo = new System.Collections.Concurrent.BlockingCollection<Action>(); var said = new HashSet<string>();
        FriendWay.ForTest(x => todo.Add(x), (_, _, body) => { var f = Path.Combine(dir, $"{me}-{++no}.json"); File.WriteAllText(f + ".new", body); File.Move(f + ".new", f, true); return Task.FromResult(true); });
        var w = Stopwatch.StartNew(); var p = new Ps2Play(host, rom); p.Add(new Who("1", you)); Ps2Room? room = null; string step = ""; Process? emu = null; Task? start = null;
        while (w.Elapsed.TotalSeconds < secs && p.Step != "end" && !File.Exists(Path.Combine(dir, "closed-" + me)))
        {
            if (todo.TryTake(out var act, 50)) act();
            if (p.Step != step) Console.WriteLine($"{w.Elapsed.TotalSeconds:0.0} {me}: {step = p.Step}");
            foreach (var f in Directory.GetFiles(dir, you + "-*.json").Order()) if (said.Add(f)) { var b = File.ReadAllText(f); if (b == "bye") p.Finish("1", "bye"); else p.Heard("1", b); }
            if (start == null && p.Room is { } r && p.Step == "on")
            {
                room = FriendRoom.From(r.Line) as Ps2Room; if (room?.Line != r.Line) { Console.WriteLine("BAD   the line: " + r.Line); return 1; }
                start = Task.Run(() =>
                {
                    var cfg = Path.Combine(dir, me + ".cfg"); File.WriteAllLines(cfg, room.Lines(rom, me)); room.Prepare(rom, "", ""); if (room.Stopped) return;
                    var psi = new ProcessStartInfo(OnlineKit.Ps2Exe) { UseShellExecute = false, WorkingDirectory = OnlineKit.Ps2Dir }; foreach (var x in room.Args(rom, me).Concat(room.Start(cfg))) psi.ArgumentList.Add(x);
                    room.Going(); if (!noGame) { emu = Process.Start(psi)!; Console.WriteLine($"{w.Elapsed.TotalSeconds:0.0} {me}: RetroArch is {emu.Id}"); }
                });
            }
            if (start is { IsFaulted: true }) { Console.WriteLine("BAD   " + start.Exception); break; }
            if (emu is { HasExited: true }) { Console.WriteLine($"{w.Elapsed.TotalSeconds:0.0} {me}: RetroArch closed itself, {emu.ExitCode}"); break; }
        }
        Console.WriteLine($"{w.Elapsed.TotalSeconds:0.0} {me}: {(p.Began ? "both played" : "NOT played")}, ended \"{p.Why}\"");
        if (emu is { HasExited: false }) { RetroArch.Send("QUIT"); if (!emu.WaitForExit(8000)) { emu.Kill(true); emu.WaitForExit(3000); } }
        room?.Done(rom); var e = Stopwatch.StartNew(); while (e.ElapsedMilliseconds < 1500) if (todo.TryTake(out var x, 100)) x(); p.Dispose(); return p.Began ? 0 : 1;
    }

    static int Self(string[] files)
    {
        int bad = 0; void Ok(string w, bool ok, string more = "") { Console.WriteLine((ok ? "OK    " : "BAD   ") + w + (more != "" ? "  " + more : "")); if (!ok) bad++; }
        if (GameSetting.TestStore == null) { Console.WriteLine("OASIS_TEST_STORE first"); return 1; }
        var d = Path.Combine(GameSetting.TestStore, $"ps2-{Environment.ProcessId}"); string home = Path.Combine(d, "own"), data = Path.Combine(d, "data"), other = Path.Combine(d, "other"), rom = Path.Combine(d, $"Test {Environment.ProcessId}.iso"), kept = Path.Combine(RoomPlay.Folder, "ps2-kept"); foreach (var x in new[] { home, data, other }) Directory.CreateDirectory(x);
        byte[] Card(byte fill, int times = 1) { var b = new byte[8650752 * times]; "Sony PS2 Memory Card Format "u8.CopyTo(b); Array.Fill(b, fill, 5000, 70000); return b; }
        string[] own = { Path.Combine(home, "Mcd001.ps2"), Path.Combine(home, "Mcd002.ps2") }; string ca = Path.Combine(data, "Mcd001.ps2"), cb = Path.Combine(data, "Mcd002.ps2"); byte[] one = Card(7), two = Card(9), big = Card(5, 2); File.WriteAllBytes(own[0], one);
        bool Is(string f, byte[] b) => File.Exists(f) && File.ReadAllBytes(f).AsSpan().SequenceEqual(b); bool Kept(byte[] b) => Directory.Exists(kept) && Directory.GetFiles(kept, "*", SearchOption.AllDirectories).Any(f => Is(f, b)); var all = Ps2Card.All;
        all.Give(rom, true, own, data); Ok("the host's card goes in as it is", Is(ca, one) && !File.Exists(cb)); var pack = all.Pack(data); all.Take(pack, other); Ok("the friend's side gets the same", Is(Path.Combine(other, "Mcd001.ps2"), one) && !File.Exists(Path.Combine(other, "Mcd002.ps2")), $"{pack.Length} bytes");
        var xp = Path.Combine(Path.GetTempPath(), $"oasis-xpads-{Environment.ProcessId}"); Ps2Room.XboxPads(xp); var xt = File.ReadAllText(Path.Combine(xp, "sdl3", "XInput Controller.cfg")); Ok("an Xbox controller's directions and shoulders", xt.Contains("input_device = \"XInput Controller\"") && xt.Contains("input_up_btn = \"11\"") && xt.Contains("input_l_btn = \"9\"") && xt.Contains("input_select_btn = \"4\"") && xt.Contains("input_l2_axis = \"+4\"")); Directory.Delete(xp, true);
        var ra = Ps2Room.Base("input_joypad_driver = \"sdl2\"\ninput_driver = \"dinput\"\njoypad_autoconfig_dir = \":\\autoconfig\"\nvideo_driver = \"vulkan\"\n").Split('\n').Where(x => x != "").Select(x => x.Split(" = ")).ToList(); var drv = ra.FirstOrDefault(x => x[0] == "input_joypad_driver")?[1];
        Ok("the player's RetroArch settings: each once, and the controllers as this one reads them", ra.Select(x => x[0]).Distinct().Count() == ra.Count && drv == (OperatingSystem.IsWindows() ? "\"sdl3\"" : "\"sdl2\"") && ra.Count == 4, drv ?? "");
        all.Back(); Ok("nothing saved: nothing changes", Is(own[0], one) && !all.Waiting);
        all.Give(rom, true, own, data); File.WriteAllBytes(ca, two); File.WriteAllBytes(cb, big); all.Back(); Ok("what was saved comes back, both cards", Is(own[0], two) && Is(own[1], big) && Is(Path.Combine(RoomPlay.Folder, "ps2-before-Mcd001.ps2"), one));
        all.Give(rom, true, own, data); File.WriteAllBytes(ca, one); File.WriteAllBytes(own[0], big); all.Back(); Ok("saved alone since: that one stays, the other is kept", Is(own[0], big) && Kept(one));
        all.Give(rom, false, own, data); File.WriteAllBytes(ca, two); all.Back(); Ok("the friend's side: theirs is not touched", Is(own[0], big));
        var blank = new byte[8650752]; Array.Fill(blank, (byte)0xFF); File.WriteAllBytes(own[0], blank); all.Give(rom, true, own, data); File.WriteAllBytes(cb, blank); File.Delete(own[1]); all.Back(); Ok("a new card nothing was saved on: goes in, and none is made", Is(ca, blank) && !File.Exists(own[1])); all.Give(rom, true, own, data); File.WriteAllBytes(ca, one); all.Back(); Ok("the first thing saved on it comes back", Is(own[0], one)); File.WriteAllBytes(own[0], big);
        // a card that is a folder: the saves go in and come back, and the others stay as they are
        File.Delete(own[1]); var fo = own[1]; Directory.CreateDirectory(fo); all.Give(rom, true, own, data, "SLUS-20238"); Ok("a new folder: no card yet", !File.Exists(cb)); var rnd = new Random(5); byte[] By(int size) { var x = new byte[size]; rnd.NextBytes(x); return x; }
        Ps2Folder.Item F(string name, byte[] b, uint mode = 0x8497) => new() { Name = name, Mode = mode, Data = b, Made = 1700000000, Changed = 1700000100 }; Ps2Folder.Item S(string name, uint mode, params Ps2Folder.Item[] f) => new() { Name = name, Mode = mode, Kids = f.ToList(), Made = 1700000000, Changed = 1700000200 };
        var s1 = S("BASLUS-20238slot00", 0x8427, F("icon.sys", By(964)), F("BASLUS-20238slot00", By(70000)), F("a.ico", By(1024)), F("empty", By(0))); var s2 = S("BESLES-50000 X", 0x8427, F("z.bin", By(3)), F("b:c", By(2049))); var s3 = S("BASLUS-29999", 0x842F, F("game", By(1025), 0x849F));
        File.WriteAllBytes(cb, Ps2Folder.Make(new() { s1, s2, s3 })); all.Back(); string At(string n) => Path.Combine(fo, n); Ok("the first saves make the folder", Is(At("BASLUS-20238slot00/BASLUS-20238slot00"), s1.Kids![1].Data) && File.Exists(At("_pcsx2_superblock")) && Is(At("BESLES-50000 X/b_c"), s2.Kids![1].Data) && File.Exists(At("BESLES-50000 X/_pcsx2_meta/b_c")) && File.Exists(At("BASLUS-29999/_pcsx2_meta_directory")) && File.ReadAllText(At("BASLUS-20238slot00/_pcsx2_index")).Contains("a.ico:\n  order: 3\n") && !all.Waiting);
        all.Give(rom, true, own, data, "SLES-50000"); var on = Ps2Folder.Read(File.ReadAllBytes(cb))!; Ok("the folder as a card: the same, this game's first", on.Count == 3 && on[0].Name == "BESLES-50000 X" && on.Any(s1.Same) && on.Any(s2.Same) && on.Any(s3.Same) && on.First(s1.Same).Kids!.Select(k => k.Name).SequenceEqual(s1.Kids.Select(k => k.Name)) && on.First(s1.Same).Kids![0].Made == 1700000000 && Ps2Folder.Make(on).AsSpan().SequenceEqual(File.ReadAllBytes(cb)), string.Join(", ", on.Select(k => k.Name)));
        var twoB = By(70000); var s1b = S("BASLUS-20238slot00", 0x8427, s1.Kids[0], F("BASLUS-20238slot00", twoB), s1.Kids[2], s1.Kids[3]); var s4 = S("BASLUS-20238slot01", 0x8427, F("icon.sys", By(964)));
        File.WriteAllBytes(cb, Ps2Folder.Make(new() { s1b, s3, s4 })); all.Back(); string bf = Path.Combine(RoomPlay.Folder, "ps2-before-Mcd002.ps2"); Ok("only what is new is written, the one before is kept, a deleted one goes", Is(At("BASLUS-20238slot00/BASLUS-20238slot00"), twoB) && Is(Path.Combine(bf, "BASLUS-20238slot00/BASLUS-20238slot00"), s1.Kids[1].Data) && Directory.Exists(At("BASLUS-20238slot01")) && !Directory.Exists(At("BESLES-50000 X")) && Is(Path.Combine(bf, "BESLES-50000 X/z.bin"), s2.Kids[0].Data) && !Directory.EnumerateDirectories(fo).Any(x => Path.GetFileName(x).StartsWith("_pcsx2_")));
        all.Give(rom, true, own, data, "SLUS-20238"); all.Back(); Ok("nothing saved: the folder is as it was", !all.Waiting && Is(At("BASLUS-20238slot00/BASLUS-20238slot00"), twoB)); File.WriteAllText(At("BASLUS-20238slot01/_pcsx2_index"), "{$ROOT: {timeCreated: 1700000000,timeModified: 1700000001},icon.sys: {order: 1,timeCreated: 1600000000,timeModified: 1600000001}}"); var (one1, _) = Ps2Folder.Pack(fo, ""); Ok("a list written in one line", Ps2Folder.Read(one1!)!.First(k => k.Name.EndsWith("slot01")).Kids![0].Changed == 1600000001);
        all.Give(rom, true, own, data, "SLUS-20238"); var late = Ps2Folder.Make(new() { s4 }); File.WriteAllBytes(cb, late); File.WriteAllBytes(At("BASLUS-20238slot01/icon.sys"), By(964)); all.Back(); Ok("saved alone since: the folder stays, the card is kept", Is(At("BASLUS-20238slot00/BASLUS-20238slot00"), twoB) && Kept(late));
        Store2(); void Store2() { for (int k = 0; k < 9; k++) { Directory.CreateDirectory(At($"BASLUS-3000{k}")); File.WriteAllBytes(At($"BASLUS-3000{k}/x"), By(1000000)); } } var (full, fit) = Ps2Folder.Pack(fo, "SLUS-30008"); Ok("more than a card holds: this game's, and room for new saves", full!.Length == 8650752 && fit[0] == "BASLUS-30008" && fit.Count is > 3 and < 9, fit.Count + ""); all.Give(rom, true, own, data, "SLUS-30008"); File.WriteAllBytes(cb, Ps2Folder.Make(new() { s4 })); all.Back(); Ok("one that did not fit is not taken for deleted", Directory.EnumerateDirectories(fo).Count(x => x.Contains("BASLUS-3000")) == 9 - fit.Count(x => x.Contains("BASLUS-3000")));
        // cut off half-way, at each of its steps; and a save of the same name that had not fitted
        Directory.Delete(fo, true); Directory.CreateDirectory(fo); all.Give(rom, true, own, data, "SLUS-20238"); File.WriteAllBytes(cb, Ps2Folder.Make(new() { s1, s2, s3 })); all.Back(); var after = Ps2Folder.Make(new() { s1b, s4 }); var note = Path.Combine(RoomPlay.Folder, "ps2-card.json"); var zero = Path.Combine(d, "zero"); Copy(fo, zero);
        void Copy(string from, string to) { Directory.CreateDirectory(to); foreach (var f in Directory.GetFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true); foreach (var x in Directory.GetDirectories(from)) Copy(x, Path.Combine(to, Path.GetFileName(x))); }
        string Cut(Action half, Action<string>? alone = null)
        {
            Directory.Delete(fo, true); Copy(zero, fo); all.Give(rom, true, own, data, "SLUS-20238"); File.WriteAllBytes(cb, after); var j = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(note))!; j["cards"]![1]!["each"] = new System.Text.Json.Nodes.JsonObject(Ps2Folder.Each(fo).Select(x => KeyValuePair.Create(x.Key, (System.Text.Json.Nodes.JsonNode?)x.Value))); File.WriteAllText(note, j.ToJsonString());
            half(); alone?.Invoke(fo); all.Back(); return string.Join(" ", Directory.GetFileSystemEntries(fo).Select(x => Path.GetFileName(x)).Order(StringComparer.Ordinal)) + (all.Waiting ? " WAITS" : "");
        }
        string Name(int i) => At(new[] { "BASLUS-20238slot00", "BESLES-50000 X", "BASLUS-29999" }[i]); string want = "BASLUS-20238slot00 BASLUS-20238slot01 _pcsx2_superblock"; bool New2() => Is(At("BASLUS-20238slot00/BASLUS-20238slot00"), twoB);
        var r1 = Cut(() => { }); Ok("cut off before the first change: done after", r1 == want && New2(), r1); r1 = Cut(() => Directory.Move(Name(0), At("_pcsx2_old_BASLUS-20238slot00"))); Ok("the old one moved away, nothing in its place", r1 == want && New2(), r1);
        r1 = Cut(() => { Directory.Move(Name(0), At("_pcsx2_old_BASLUS-20238slot00")); Directory.CreateDirectory(At("_pcsx2_new_BASLUS-20238slot00")); }); Ok("and the new one half written", r1 == want && New2(), r1);
        r1 = Cut(() => { Directory.Move(Name(1), At("_pcsx2_gone_BESLES-50000 X")); File.Delete(At("_pcsx2_gone_BESLES-50000 X/z.bin")); }); Ok("a deleted one half away", r1 == want && New2(), r1);
        r1 = Cut(() => { }, x => File.WriteAllBytes(At("BASLUS-20238slot00/BASLUS-20238slot00"), one)); Ok("saved alone in between: that one stays, the rest goes on, the card is kept", r1 == want && Is(At("BASLUS-20238slot00/BASLUS-20238slot00"), one) && Kept(after), r1);
        Directory.Delete(fo, true); Copy(zero, fo); var most = Enumerable.Range(0, 6).Select(k => S($"BASLUS-3000{k}", 0x8427, F("x", By(1000000)))).ToList(); foreach (var m in most) { Directory.CreateDirectory(At(m.Name)); File.WriteAllBytes(At(m.Name + "/x"), m.Kids![0].Data); }
        all.Give(rom, true, own, data, "SLUS-99999"); var sat = Ps2Folder.Read(File.ReadAllBytes(cb))!; var offc = most.First(m => !sat.Any(q => q.Name == m.Name)); var madeNew = Ps2Folder.Make(sat.Append(S(offc.Name, 0x8427, F("x", By(5000)))).ToList()); File.WriteAllBytes(cb, madeNew); all.Back(); Ok("one that did not fit and was made anew in the game: his own stays, the card is kept", Is(At(offc.Name + "/x"), offc.Kids![0].Data) && Kept(madeNew) && !all.Waiting, offc.Name);
        Directory.Delete(fo, true); Copy(zero, fo); Copy(Name(2), At("BASLUS-29999 - Copy")); all.Give(rom, true, own, data, "SLUS-29999"); sat = Ps2Folder.Read(File.ReadAllBytes(cb))!; Ok("a save copied by hand: two names", sat.Count == 4 && sat.Any(q => q.Name == "BASLUS-29999 - Copy")); sat.First(q => q.Name == "BASLUS-29999").Kids![0].Data = By(1025); var played = sat.First(q => q.Name == "BASLUS-29999").Kids![0].Data; File.WriteAllBytes(cb, Ps2Folder.Make(sat)); all.Back(); Ok("and the one played on is not written over", Is(At("BASLUS-29999/game"), played) && Is(At("BASLUS-29999 - Copy/game"), s3.Kids![0].Data));
         all.Give(rom, true, own, data, "SLUS-20238"); var torn = File.ReadAllBytes(cb); int line = 42 * 1056; Array.Fill(torn, (byte)0xFF, line, 1056); File.WriteAllBytes(cb, torn); all.Back(); Ok("a list half written: nothing is taken for deleted, the card is kept", Directory.Exists(Name(0)) && Directory.Exists(Name(1)) && Directory.Exists(Name(2)) && Kept(torn) && !all.Waiting);

        bool threw = false; var broken = Ps2Folder.Make(new() { s1 }); Array.Fill(broken, (byte)0xFF, 9 * 1056, 32 * 1056); try { Ps2Folder.Read(broken); } catch (InvalidDataException) { threw = true; } Ok("a broken card is not read", threw);

        Directory.Delete(fo, true);

        // the console's settings, against the files the core itself made (USA 2.30) and one of an older console (USA 1.20)
        var n = Ps2Bios.Nvm("0230AC20080220"); Ok("the console's settings, 1.70 and later", Convert.ToHexString(n, 0x2C0, 16) == "30218000007000000000000000000041" && Convert.ToHexString(n, 0x1E0, 10) == "00ACFFFFFFFFB9860018" && Encoding.ASCII.GetString(n, 0x180, 7) == "AAengAU" && n.Length == 1024);
        n = Ps2Bios.Nvm("0120AC20000902"); Ok("before 1.70", Convert.ToHexString(n, 0x310, 16) == "30218000007000000000000000000041" && Convert.ToHexString(n, 0x1C0, 8) == "00ACFFFFFFFFB986" && n[0x180] == 0); Ok("a Japanese console speaks Japanese", Ps2Bios.Nvm("0200JC20040614")[0x2C1] == 0x20);
        Ok("a game's region", Ps2Bios.Fits("SLUS-20001", 'A') && !Ps2Bios.Fits("SLES-50001", 'A') && Ps2Bios.Fits("SLES-50001", 'E') && Ps2Bios.Fits("SLPM-62001", 'J') && Ps2Bios.Fits("SLKA-25001", 'H') && Ps2Bios.Fits("", 'C'));

        // a state of [16][some data, the empty part, more][one more part]
        int need = 100000; var core = new byte[300001]; new Random(3).NextBytes(core); for (int i = 0; i < core.Length; i++) if (core[i] == 0) core[i] = 1; Array.Clear(core, 150000, need); byte[] tail = Encoding.ASCII.GetBytes("END \0\0\0\0"); int up = (core.Length + 7) & ~7; var st = new byte[16 + up + 8]; Encoding.ASCII.GetBytes("RASTATE\u0001MEM ").CopyTo(st, 0); BitConverter.GetBytes(core.Length).CopyTo(st, 12); core.CopyTo(st, 16); tail.CopyTo(st, 16 + up);
        var sf = Path.Combine(d, "x.state"); File.WriteAllBytes(sf, st); string cut = Ps2Play.Cut(sf, need); var sm = File.ReadAllBytes(sf); int less = core.Length - need; Ok("a state made smaller", cut == "" && BitConverter.ToInt32(sm, 12) == less && sm.AsSpan(16, 150000).SequenceEqual(core.AsSpan(0, 150000)) && sm.AsSpan(16 + 150000, less - 150000).SequenceEqual(core.AsSpan(150000 + need)) && sm.AsSpan(sm.Length - 8).SequenceEqual(tail) && sm.Length == 16 + ((less + 7) & ~7) + 8, cut);

        var r = new Ps2Room(true, 5000, 1, Path.Combine(d, "x.txt")); Ok("the start's one line", FriendRoom.From(r.Line) is Ps2Room q && q == r && q.Line == r.Line, r.Line[..30]); var vr = new VitaRoom(false, 0, 0, Path.Combine(d, "y.txt"), "192.168.1.5", 3); Ok("PS Vita's", FriendRoom.From(vr.Line) is VitaRoom vq && vq.Line == vr.Line && vq.Net == "192.168.1.5" && vq.Seat == 3, vr.Line[..40]);
        var cards = VitaRoom.Cards(); Ok("this PC's network cards", cards.Count > 0 && !cards.Contains("127.0.0.1"), cards.Count + ""); Ok("PS Vita games by name", VitaPlay.Can("vita3k", "psvita", "Mortal Kombat (USA) [PCSE00023].vpk") && VitaPlay.Can("vita3k", "psvita", "WipEout 2048.zip") && VitaPlay.Can("vita3k", "psvita", "Under Night In-Birth Exe-Late[st] (USA).zip") && !VitaPlay.Can("vita3k", "psvita", "Persona 4 Golden.zip"));
        foreach (var f in files)
        {
            var x = Path.GetExtension(f).ToLowerInvariant(); var sw = Stopwatch.StartNew();
            if (File.Exists(Path.Combine(f, "_pcsx2_superblock"))) { var (b, l) = Ps2Folder.Pack(f, ""); Console.WriteLine($"  {Path.GetFileName(f)}: {string.Join(", ", l)}"); if (b != null) foreach (var k in Ps2Folder.Read(b)!) { Console.WriteLine($"    {k.Name} {k.Mode:X} {k.Changed}: {string.Join(", ", k.Kids!.Select(q => $"{q.Name} {q.Data.Length} {q.Changed} {q.Mode:X}"))}"); } }
            else if (Directory.Exists(f)) { var l = Ps2Bios.Here(f); foreach (var g in l.GroupBy(b => b.Region)) Console.WriteLine($"  {g.Key}: {g.Count()}, picked {Path.GetFileName(l.FirstOrDefault(b => b.Sum == Ps2Bios.Pick(g.ToList(), l.Select(y => y.Sum).ToHashSet()))?.File)}"); }
            else if (x == ".ps2") { var b = File.ReadAllBytes(f); var l = Ps2Folder.Read(b); Console.WriteLine($"  {Path.GetFileName(f)}: {(l == null ? "new" : string.Join(", ", l.Select(k => $"{k.Name} {k.Size} KB")))}"); if (l != null) Ok("made again: the same on it", Ps2Folder.Read(Ps2Folder.Make(l))!.Zip(l).All(p => p.First.Same(p.Second))); }
            else { var (s, p) = PsxDisc.Of(f); Console.WriteLine($"  {Path.GetFileName(f)}: {s} {(p.Length > 12 ? p[..12] : p)}, {sw.ElapsedMilliseconds} ms"); }
        }
        Console.WriteLine($"  graphics good enough: {VulkanGpu.Good}; the way to PS Vita open: {VitaDoor.Open}");
        try { Directory.Delete(d, true); Directory.Delete(kept, true); } catch { }
        Console.WriteLine(bad == 0 ? "all well" : $"{bad} bad"); return bad == 0 ? 0 : 1;
    }
}
