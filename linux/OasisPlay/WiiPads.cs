// Wii games: which controller each one is played with, and the player's own controller made into it, Windows and Linux the same.
//   A game that takes a GameCube controller gets one (as before: Mario Kart Wii, Smash Bros. Brawl...). The others know the Wii Remote only: Dolphin's
//   own emulated one, alone, on its side, with a Nunchuk or with a Classic Controller, on the player's buttons and sticks. Until 0.32 those
//   games had no controller at all.
// Which game takes what: GameTDB's list (https://www.gametdb.com, free for Wii projects), as three letters of the disc's number, the same in every
// country. The player can pick another on the game's page (Game settings: "wiipad").
using System.Text.RegularExpressions;

namespace OasisPlay;

public static class WiiPads
{
    /// the setting's values: gc (GameCube controller), classic (Wii Remote with the Classic Controller), nunchuk (Wii Remote and Nunchuk), sideways
    /// (Wii Remote held on its side), remote (Wii Remote alone, pointed at the screen)
    public static readonly string[] Kinds = { "gc", "classic", "nunchuk", "sideways", "remote" };
    static readonly HashSet<string> Gc = Cut("DQGDSFR2DR2NR2TR2VR3FR3NR46R4RR4WR7ER7GR7XR8IR96R9QR9RRB4RB6RBBRBHRBXRD4RDBRDDRDGRDNRDSRE4RE5REZRF7RF9RFERG2RGMRHRRJPRJZRKARKFRKMRL8RMCRMLRNCRNERNXRNYRP5RPFRPJRPMRPURPZRQCRQGRQRRS4RS9RSBRSFRSVRX8RX9RXARY4RY9RYVRZSS25S2WS3RS3XS59S5QS72SAFSALSAUSCBSCYSD9SDYSEUSEVSGBSJBSMRSMTSN4SNCSNHSNPSNSSNXSQLSRASRBSS9STKSURSVMSW6"),
        Classic = Cut("DMHR25R2WR35R3LR3RR48R4ER69R6RR76R77R7FR7OR7RR84R8ER9FR9KR9YRBIRBMRBRRBSREVRFRRFSRFURG4RGBRGCRGLRH7RHCRHIRIJRILRJMRJRRJYRKVRM5RM6RMHRMMRMPRMXRN2RNGRNIRNWRO4RO7ROMROQRPORQNRRWRSSRT5RTORTPRTWRTYRU6RUFRUYRVKRXMRXSRXZRYORZNS2MS2PS2QS2TS2ZS3FS3HS3IS4MS5KS5TS7CSA6SA8SAASAKSAZSB3SB5SBASBLSC2SC7SCMSCPSDJSELSENSEZSF4SFWSGASGISGKSH3SHYSI3SIMSJJSJKSJWSKHSKMSKNSKRSKSSKZSL3SLISLLSLSSM8SMLSNISNJSNMSNRSNVSOJSOTSP7SPVSQVSR6SR7SR8SR9SRESRLSRTSRWSTESTGSTJSTQSUXSVHSVTSVYSW4SX3SX4"),
        Sideways = Cut("DSRR3OR7PR8PREXRK5RSRRWLRX3SF8SMNSSQSUKSX2"),
        Alone = Cut("DD2DFNR2FR2QR55R58R59R6XR8KR9NRAARDLRDQREFRFMRIVRJGRJQRJTRK3RM8ROKRP2RQERQIRRMRW5RWGRXJRXKS2CS2VS75S7DS7JS7SSAHSAWSDDSDGSDISESSF7SGNSGUSHBSJTSL4SLJSLWSMPSNTSNZSQTSQUSRVSS3SS4SSSSUPSV6SXASY7SY8");
    static HashSet<string> Cut(string s) => Enumerable.Range(0, s.Length / 3).Select(i => s.Substring(i * 3, 3)).ToHashSet();

    /// a Wii game, by the folder its games are in (a game's key or its whole path, either system's slashes)
    public static bool IsWii(string rom) => Regex.IsMatch(rom, @"(^|[\\/])wii[\\/]", RegexOptions.IgnoreCase);
    /// what this game is played with when nobody picked: a WiiWare or Virtual Console game (.wad) with the GameCube controller, as before
    public static string For(string rom)
    {
        if (rom.EndsWith(".wad", StringComparison.OrdinalIgnoreCase)) return "gc";
        var id = Setup.GameScan.DiscId(DolphinPlay.Disc(rom)); if (id == null) return "nunchuk"; var c = id[..3];
        return Gc.Contains(c) ? "gc" : Classic.Contains(c) ? "classic" : Sideways.Contains(c) ? "sideways" : Alone.Contains(c) ? "remote" : "nunchuk";
    }
    /// own: the player's pick for this game ("" or null: none)
    public static string Of(string rom, string? own) => own != null && Kinds.Contains(own) ? own : For(rom);

    /// one player's Wii Remote for WiimoteNew.ini, on this controller ("SDL/0/<name>"). home: the Home button is the game's too (it does not open our menu)
    public static string Body(string kind, string device, bool home)
    {
        var l = new List<string> { "Device = " + device, "Source = 1", "Rumble/Motor = Motor" };
        void K(string k, string v) => l.Add($"{k} = {v}");
        void Four(string group, string stick, string only = "", string[]? names = null)
        {
            names ??= new[] { "Up", "Down", "Left", "Right" }; var x = new[] { stick + " Y+", stick + " Y-", stick + " X-", stick + " X+" };
            for (int i = 0; i < 4; i++) K(group + "/" + names[i], $"`{x[i]}`{only}");
        }
        void Cross(string group, bool stick) { var x = new[] { "Up:N:Y+", "Down:S:Y-", "Left:W:X-", "Right:E:X+" }; foreach (var y in x) { var p = y.Split(':'); K(group + "/" + p[0], $"`Pad {p[1]}`" + (stick ? $" | `Left {p[2]}`" : "")); } }
        if (kind == "classic")
        {
            K("Extension", "Classic"); if (home) K("Classic/Buttons/Home", "Guide");
            foreach (var x in new[] { "A:Button E", "B:Button S", "X:Button N", "Y:Button W", "ZL:Shoulder L", "ZR:Shoulder R", "-:Back", "+:Start" }) { var p = x.Split(':'); K("Classic/Buttons/" + p[0], $"`{p[1]}`"); }
            foreach (var x in new[] { "L", "R" }) { K("Classic/Triggers/" + x, $"`Trigger {x}`"); K($"Classic/Triggers/{x}-Analog", $"`Trigger {x}`"); }
            Four("Classic/Left Stick", "Left"); Four("Classic/Right Stick", "Right"); Cross("Classic/D-Pad", false);
            return string.Join("\n", l);
        }
        if (home) K("Buttons/Home", "Guide");
        K("Buttons/-", "Back"); K("Buttons/+", "Start");
        // a controller with motion in it (DualSense, DualShock 4, Switch Pro) moves the Wii Remote for real; on one without, these are nothing
        foreach (var x in new[] { "Up", "Down", "Left", "Right", "Forward", "Backward" }) K("IMUAccelerometer/" + x, $"`Accel {x}`");
        foreach (var x in new[] { "Pitch Up", "Pitch Down", "Roll Left", "Roll Right", "Yaw Left", "Yaw Right" }) K("IMUGyroscope/" + x, $"`Gyro {x}`");
        // the pointer: where the right stick left it (not back in the middle when it is let go)
        K("IMUIR/Enabled", "False"); K("IR/Relative Input", "True");
        if (kind == "sideways")
        {
            // held on its side: 1 and 2 are the buttons, the cross and the left stick move. R3 held: turned to the screen, for the games that also point
            K("Extension", "None"); K("Options/Sideways Wiimote", "True"); K("Hotkeys/Sideways Hold", "`Thumb R`"); K("IR/Auto-Hide", "True");
            K("Buttons/2", "`Button S`"); K("Buttons/1", "`Button W`"); K("Buttons/A", "`Button N`"); K("Buttons/B", "`Shoulder L`");
            foreach (var x in new[] { "X", "Y", "Z" }) K("Shake/" + x, "`Button E` | `Shoulder R`");
            K("Tilt/Left", "`Trigger L`"); K("Tilt/Right", "`Trigger R`"); Cross("D-Pad", true); Four("IR", "Right");
            return string.Join("\n", l);
        }
        // pointed at the screen. R1 held: the right stick swings the remote and the left one tilts it
        K("Buttons/A", "`Button S`"); K("Buttons/B", "`Trigger R`"); K("Buttons/1", "`Button W`"); K("Buttons/2", "`Button N`"); K("IR/Recenter", "`Thumb R`");
        foreach (var x in new[] { "X", "Y", "Z" }) K("Shake/" + x, "`Button E`");
        Four("IR", "Right", " & !`Shoulder R`"); Four("Swing", "Right", " & `Shoulder R`"); Four("Tilt", "Left", " & `Shoulder R`", new[] { "Forward", "Backward", "Left", "Right" });
        if (kind == "nunchuk") { K("Extension", "Nunchuk"); K("Nunchuk/Buttons/C", "`Shoulder L`"); K("Nunchuk/Buttons/Z", "`Trigger L`"); Four("Nunchuk/Stick", "Left", " & !`Shoulder R`"); Cross("D-Pad", false); }
        else { K("Extension", "None"); Cross("D-Pad", true); }
        return string.Join("\n", l);
    }

    /// oasis-play wiipads-test: the list and the discs' numbers. wiipads-test body <kind> <device>: that player's part of WiimoteNew.ini
    public static int Test(string[] a)
    {
        if (a.Length > 3 && a[1] == "body") { Console.WriteLine("[Wiimote1]\n" + Body(a[2], a[3], true)); return 0; }
        if (a.Length > 1) { Console.WriteLine($"{Setup.GameScan.DiscId(a[1])} {For(a[1])}"); return 0; }
        int bad = 0; void Ok(string what, string want, string got) { if (want != got) { bad++; Console.WriteLine($"FAIL {what}: {got}, not {want}"); } }
        var dir = Path.Combine(Path.GetTempPath(), "wiipads-test-" + Guid.NewGuid().ToString("N")[..6]); Directory.CreateDirectory(dir);
        try
        {
            string Make(string ext, string id)
            {
                var h = new byte[256]; System.Text.Encoding.ASCII.GetBytes(id).CopyTo(h, 0); byte[] all;
                if (ext == "wbfs") { all = new byte[0x300]; "WBFS"u8.CopyTo(all); all[8] = 9; h.CopyTo(all, 0x200); }
                else if (ext == "ciso") { all = new byte[0x8100]; "CISO"u8.CopyTo(all); h.CopyTo(all, 0x8000); }
                else if (ext == "gcz")
                {
                    using var m = new MemoryStream(); using (var z = new System.IO.Compression.ZLibStream(m, System.IO.Compression.CompressionLevel.Fastest, true)) z.Write(h);
                    all = new byte[32 + 24].Concat(m.ToArray()).ToArray(); BitConverter.GetBytes(0xB10BC001).CopyTo(all, 0); BitConverter.GetBytes(2).CopyTo(all, 28);
                }
                else all = h;
                var f = Path.Combine(dir, "x." + ext); File.WriteAllBytes(f, all); return f;
            }
            foreach (var ext in new[] { "iso", "wbfs", "ciso", "gcz" }) Ok(ext, "RMCE01", Setup.GameScan.DiscId(Make(ext, "RMCE01")) ?? "none");
            foreach (var (id, want) in new[] { ("RMCP01", "gc"), ("RSBE01", "gc"), ("SMNE01", "sideways"), ("SUKJ01", "sideways"), ("RMGE01", "nunchuk"), ("SB4P01", "nunchuk"), ("RSPE01", "nunchuk"), ("SX4E01", "classic"), ("SUPE01", "remote"), ("RZZE8P", "nunchuk") }) Ok(id, want, For(Make("iso", id)));
            Ok("wad", "gc", For(Path.Combine(dir, "x.wad"))); Ok("own", "classic", Of(Make("iso", "RMGE01"), "classic")); Ok("own, not one of them", "nunchuk", Of(Make("iso", "RMGE01"), "x"));
            foreach (var (p, want) in new[] { ("Games/Wii/x.iso", true), (@"Games\Wii\x.iso", true), ("wii/x.iso", true), ("Games/Wii U/x.wux", false), ("Games/GameCube/Wii Sports.iso", false) }) Ok(p, $"{want}", $"{IsWii(p)}");
        }
        finally { Directory.Delete(dir, true); }
        Console.WriteLine(bad == 0 ? "all right" : $"{bad} wrong"); return bad == 0 ? 0 : 1;
    }

    /// the buttons in a few words, for the game's page (PlayStation's names, as everywhere here)
    public static string Word(string kind) => kind switch
    {
        "gc" => Lang.Tr("يد Wii: اللعبة تشتغل بيد GameCube، وأزرارها على يدك على طول.", "Wii controller: this game plays with a GameCube controller, straight on your buttons."),
        "classic" => Lang.Tr("يد Wii: اللعبة تشتغل بيد Classic Controller، وأزرارها على يدك على طول.", "Wii controller: this game plays with the Classic Controller, straight on your buttons."),
        "sideways" => Lang.Tr("يد Wii: ريموت Wii ممسوك بالعرض. ✕ زر 2، و□ زر 1، و△ زر A، وL1 زر B. زر ○ يهزّ الريموت، وL2 وR2 يميّلونه.", "Wii controller: a Wii Remote held sideways. ✕ is 2, □ is 1, △ is A, L1 is B. ○ shakes it, L2 and R2 tilt it."),
        "remote" => Lang.Tr("يد Wii: ريموت Wii. العصا اليمين تحرّك المؤشر، و✕ زر A، وR2 زر B، و□ زر 1، و△ زر 2. زر ○ يهزّ الريموت، وR1 مع العصا اليمين يلوّح به.", "Wii controller: a Wii Remote. The right stick points, ✕ is A, R2 is B, □ is 1, △ is 2. ○ shakes it, R1 with the right stick swings it."),
        _ => Lang.Tr("يد Wii: ريموت Wii مع Nunchuk. العصا اليمين تحرّك المؤشر، و✕ زر A، وR2 زر B، وL1 زر C، وL2 زر Z. زر ○ يهزّ الريموت، وR1 مع العصا اليمين يلوّح به.", "Wii controller: a Wii Remote and Nunchuk. The right stick points, ✕ is A, R2 is B, L1 is C, L2 is Z. ○ shakes the remote, R1 with the right stick swings it."),
    };
}
