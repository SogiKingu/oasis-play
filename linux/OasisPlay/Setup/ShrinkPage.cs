using Avalonia.VisualTree;
// Settings > Games and library > «صغّر ألعابك» / "Make games smaller" (the work: Shrink.cs). What it does for the person, top to bottom:
// how much room there is to win, one button; the games' discs need a tool of 84 MB, which comes only when they press for it and can be
// removed again; then the systems with a switch each, and behind «الألعاب» every game with its own. Before anything is touched it says what
// will happen to the old files and about how long; it goes on behind the games, waits while one is played, and stops when told to.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Threading;
using static OasisPlay.Lang;

namespace OasisPlay.Setup;

public partial class SettingsView
{
    Control ShrinkPage()
    {
        var p = KitPage(); titles[p] = Tr("صغّر ألعابك", "Make games smaller");
        var head = KBox(p); var tool = KBox(p); var list = KBox(p, pad: new Thickness(26, 8)); Border Box(Panel b) => (Border)b.Parent!; Box(tool).IsVisible = Box(list).IsVisible = false;
        var headline = new TextBlock { FontSize = Ds.BoxTitle, FontWeight = Ds.Strong, Foreground = ShText, TextWrapping = TextWrapping.Wrap }; var msg = KSmall(""); msg.Margin = new Thickness(0, 4, 0, 0); head.Children.Add(headline); head.Children.Add(msg);
        var bar = new ProgressBar { Height = 8, MinHeight = 8, Minimum = 0, Maximum = 1, Foreground = ShAcc, Background = ShGlass, Margin = new Thickness(0, 14, 0, 0), IsVisible = false }; head.Children.Add(bar);
        var btns = new WrapPanel { Margin = new Thickness(0, 14, 0, 0) }; head.Children.Add(btns);
        var all = new List<Shrink.Item>(); var off = new HashSet<Shrink.Item>(); var open = new HashSet<string>(); int rest = 0; bool looking = false, getting = false, asked = false, looked = false, was = false; string said = ""; Control? first = null; var test = Environment.GetEnvironmentVariable("OASIS_SHRINK");
        Border Chip(Panel to, int icon, string text, Action a, bool main = false) { var c = KChip(icon, text, a, main); c.Margin = new Thickness(0, 0, 10, 0); if (Limited) Lock(c); to.Children.Add(c); return c; }
        bool Can(Shrink.Item i) => !i.NeedsTool || Shrink.Tool.Ready; List<Shrink.Item> Picked() => all.Where(i => !off.Contains(i) && Can(i)).ToList();
        static long Win(IEnumerable<Shrink.Item> l) => l.Sum(i => i.Est < 0 ? 0 : i.Size - i.Est);
        static string Mins(double s) => s < 60 ? Tr("أقل من دقيقة", "under a minute") : Tr("نحو ", "about ") + Num((int)Math.Ceiling(s / 60), "دقيقة", "دقيقتين", "دقايق", "دقيقة", "minute", "minutes");
        // (what each kind took on a PC of 16 threads, with room to spare; a slow disk takes longer, and it is measured again once it runs)
        static double Secs(IEnumerable<Shrink.Item> l) => l.Sum(i => (i.Size >> 20) / (i.How switch { Shrink.How.Cd => 45.0, Shrink.How.Dvd => 60, Shrink.How.Z3ds => 200, _ => 150 })) * Math.Max(1, 16.0 / Environment.ProcessorCount);

        void Top()
        {
            btns.Children.Clear(); bar.IsVisible = false; msg.Foreground = ShText2; var pick = Picked(); long win = Win(pick), size = pick.Sum(i => i.Size); int blind = pick.Count(i => i.Est < 0);
            if (Shrink.Running) { Now(); return; }
            if (looking) { headline.Text = Tr("ندوّر على الألعاب اللي تصغر …", "Looking for games that can get smaller …"); msg.Text = Tr("ثواني. ما نغيّر شي لين تختار.", "A few seconds. Nothing changes until you choose."); return; }
            if (all.Count == 0) { headline.Text = said != "" ? said : Tr("ألعابك بأصغر حجم لها", "Your games are as small as they get"); msg.Text = Tr("ما لقينا لعبة تصغر أكثر. لو ضفت ألعاب جديدة ارجع لهنا.", "No game here can get smaller. Come back when you add new ones."); Chip(btns, 0xf2f1, Tr("دوّر مرة ثانية", "Look again"), () => _ = Look()); return; }
            if (asked && pick.Count > 0)
            {
                headline.Text = Tr($"نصغّر {Games(pick.Count)}؟", $"Make {Games(pick.Count)} smaller?");
                msg.Text = Tr($"نسوي من كل لعبة نسخة أصغر ونقارنها بالأصل كلها. إذا طلعت نفسها نحط الصغيرة مكانها ونحذف القديمة. مفضلتك وملفات الحفظ ووقت اللعب تبقى. تاخذ {Mins(Secs(pick))}، وأطول لو القرص بطيء{(InGames ? "، وتقدر تتصفّح ألعابك وهي شغّالة" : "")}.",
                    $"Each game gets a smaller copy, compared with the original from start to end. When they match, the small one takes its place and the old file is deleted. Favourites, saves and play time stay. It takes {Mins(Secs(pick))}, longer on a slow disk{(InGames ? ", and you can go on using Oasis Play" : "")}.");
                first = Chip(btns, 0xf00c, Tr("إيه، صغّرها", "Yes, make them smaller"), () => { asked = false; said = ""; Shrink.Start(pick); }, true); Chip(btns, 0xf00d, Tr("لا", "No"), () => { asked = false; Top(); Focus(); }); return;
            }
            asked = false; long could = Win(all.Where(i => !off.Contains(i)));
            headline.Text = said != "" ? said : could > 0 ? Tr($"تقدر توفّر نحو {Shrink.Big(could)}", $"You can free about {Shrink.Big(could)}") : Tr("فيه ألعاب تقدر تصغّرها", "Some games can get smaller");
            msg.Text = Tr("اللعبة ما يتغيّر فيها شي: نفس الصورة والصوت، والمحاكي يشغّلها وهي صغيرة.", "The game itself does not change: the same picture and sound, and the emulator plays it as it is.")
                + (pick.Count == 0 ? "" : " " + (blind == pick.Count ? "" : Tr($"المختار الحين ياخذ {Shrink.Big(size)} ويصير نحو {Shrink.Big(size - win)}.", $"What is chosen now takes {Shrink.Big(size)} and will take about {Shrink.Big(size - win)}.")) + (blind > 0 ? Tr(" ألعاب Wii نعرف توفيرها بعد ما نصغّرها.", " For Wii games, how much shows only after.") : ""));
            if (pick.Count > 0) first = Chip(btns, 0xf066, Tr($"صغّر {Games(pick.Count)}", $"Make {Games(pick.Count)} smaller"), () => { asked = true; Top(); Focus(); }, true);
            Chip(btns, 0xf2f1, Tr("دوّر مرة ثانية", "Look again"), () => { said = ""; _ = Look(); });
        }
        void Focus() => Dispatcher.UIThread.Post(() => { if (PadNav.ByPad()) (first ?? btns.Children.FirstOrDefault())?.Focus(); });
        void Now()
        {
            int at = Math.Min(Shrink.At, Shrink.Jobs.Count - 1); if (at < 0) return; var it = Shrink.Jobs[at]; long total = Math.Max(1, Shrink.Jobs.Sum(j => j.Size)); double done = Math.Min(1, (Shrink.DoneBytes + (Shrink.At < Shrink.Jobs.Count ? it.Size * Shrink.Part : 0)) / total), t = (DateTime.Now - Shrink.Since).TotalSeconds;
            headline.Text = Shrink.Jobs.Count == 1 ? Tr("نصغّر اللعبة", "Making the game smaller") : Tr($"نصغّر اللعبة {at + 1} من {Shrink.Jobs.Count}", $"Making game {at + 1} of {Shrink.Jobs.Count} smaller");
            msg.Text = it.Name + "\n" + Shrink.Step + (done > 0.03 && t > 5 ? Tr("، باقي ", ", ") + Mins(t / done * (1 - done)) + Tr("", " left") : "") + (InGames ? Tr(". تقدر تطلع من هنا وتكمل بالخلفية، ولو شغّلت لعبة تنتظرك.", ". You can leave this page and it goes on; it waits while you play.") : Tr(". خل الإعدادات مفتوحة لين تخلص.", ". Keep Settings open until it is done."));
            bar.IsVisible = true; bar.Value = done; if (btns.Children.Count == 0) first = Chip(btns, 0xf04d, Tr("وقّف", "Stop"), () => { Shrink.Stop(); msg.Text = Tr("نوقّف …", "Stopping …"); });
        }
        void ToolBox()
        {
            tool.Children.Clear(); var need = all.Where(i => i.NeedsTool).ToList(); bool ready = Shrink.Tool.Ready; Box(tool).IsVisible = !looking && !Shrink.Running && (ready ? Shrink.Tool.Ours : need.Count > 0); if (!Box(tool).IsVisible) return; var (get, keep) = Shrink.Tool.Megabytes;
            var dp = new DockPanel(); tool.Children.Add(dp); var ch = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(20, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(ch, Dock.Right); dp.Children.Add(ch);
            var tx = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; dp.Children.Add(tx); var h = new TextBlock { FontSize = Ds.Label, FontWeight = Ds.Medium, Foreground = ShText, TextWrapping = TextWrapping.Wrap, Text = Tr("أداة تصغير الأقراص", "The tool for disc games") }; tx.Children.Add(h);
            var s = KSmall(ready ? Tr($"موجودة، وتاخذ {keep} ميجا.", $"It is here and takes {keep} MB.") : Tr($"{Games(need.Count)} تحتاجها، وتوفّر نحو {Shrink.Big(Win(need))}. تنزل {get} ميجا من موقعها الرسمي (chdman من MAME)، ويبقى منها {keep} ميجا، وتقدر تحذفها بعدين.",
                $"{Games(need.Count)} need it, and it frees about {Shrink.Big(Win(need))}. It is a {get} MB download from its official place (chdman, from MAME); {keep} MB stays, and you can remove it later.")); tx.Children.Add(s);
            if (ready) { Chip(ch, 0xf1f8, Tr("احذفها", "Remove it"), async () => { if (getting) return; getting = true; s.Text = Tr("نحذفها …", "Removing …"); try { await Task.Run(Shrink.Tool.Remove); } catch (Exception x) { Ui.Log("smaller: remove: " + x.Message); } getting = false; All(); }); return; }
            Chip(ch, 0xf019, Tr($"حمّلها ({get} ميجا)", $"Download it ({get} MB)"), async () =>
            {
                if (getting) return; getting = true; bool ok = false; s.Text = Tr("تنزل الحين …", "Downloading …");
                try { await Task.Run(() => Shrink.Tool.Install(v => Dispatcher.UIThread.Post(() => { if (getting) s.Text = v > 0.94 ? Tr("نجهّزها …", "Getting it ready …") : Tr($"تنزل الحين … {(int)(v * 100)}%", $"Downloading … {(int)(v * 100)}%"); }))); ok = true; }
                catch (Exception x) { Ui.Log("smaller: tool: " + x.Message); }
                getting = false; if (ok) { All(); Focus(); } else { s.Text = Tr("ما نزلت. تأكد إن الإنترنت شغّال وجرّب مرة ثانية.", "It did not download. Check that the internet works and try again."); s.Foreground = ShAccW; }
            }, true);
        }
        void Rows()
        {
            list.Children.Clear(); Box(list).IsVisible = all.Count > 0 && !looking && !Shrink.Running; if (!Box(list).IsVisible) return; bool one = true;
            foreach (var g in all.GroupBy(i => i.Sys).OrderByDescending(g => Win(g)))
            {
                if (!one) list.Children.Add(new Border { Height = 1, Background = ShLine }); one = false; var l = g.ToList(); bool can = Can(l[0]);
                var dp = new DockPanel { Margin = new Thickness(0, 14) }; list.Children.Add(dp); var end = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(20, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(end, Dock.Right); dp.Children.Add(end);
                var tx = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; dp.Children.Add(tx); tx.Children.Add(new TextBlock { Text = l[0].SysName, FontSize = Ds.Label, FontWeight = Ds.Medium, Foreground = ShText });
                tx.Children.Add(KSmall($"{Games(l.Count)} · {Shrink.Big(l.Sum(i => i.Size))} · " + (l.All(i => i.Est < 0) ? Tr("التوفير يبان بعد التصغير", "how much it frees shows after") : Tr($"توفّر نحو {Shrink.Big(Win(l))}", $"frees about {Shrink.Big(Win(l))}")) + (can ? "" : Tr(" · تحتاج الأداة", " · needs the tool"))));
                var more = KChip(open.Contains(g.Key) ? 0xf077 : 0xf078, Tr("الألعاب", "Games"), () => { if (!open.Remove(g.Key)) open.Add(g.Key); int at = list.Children.IndexOf(dp); bool on = TopLevel.GetTopLevel(dp)?.FocusManager?.GetFocusedElement() is Visual fv && fv.GetVisualAncestors().Contains(dp); Rows(); Dispatcher.UIThread.Post(() => { if (on && at >= 0 && at < list.Children.Count) list.Children[at].GetVisualDescendants().OfType<Border>().FirstOrDefault(b => b.Focusable)?.Focus(); }); }); more.Margin = new Thickness(0, 0, 14, 0); end.Children.Add(more);
                var st = new CheckBox { IsChecked = l.Any(i => !off.Contains(i)) }; st.IsCheckedChanged += (_, _) => { foreach (var i in l) if (st.IsChecked == true) off.Remove(i); else off.Add(i); asked = false; Top(); if (open.Contains(g.Key)) Rows(); }; var sw = KSwitch(st); if (Limited) Lock(sw); end.Children.Add(sw);
                if (!open.Contains(g.Key)) continue;
                foreach (var i in l.OrderByDescending(i => i.Size - i.Est))
                {
                    var tick = new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(2), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
                    void Paint() { bool on = !off.Contains(i); tick.Background = on ? ShAcc : Brushes.Transparent; tick.BorderBrush = on ? ShAcc : ShText3; tick.Child = on ? FaIcon(0xf00c, 13, ShAccT) : null; if (tick.Child != null) { tick.Child.HorizontalAlignment = HorizontalAlignment.Center; tick.Child.VerticalAlignment = VerticalAlignment.Center; } } Paint();
                    var rd = new DockPanel(); DockPanel.SetDock(tick, Dock.Left); rd.Children.Add(tick);
                    var sz = KSmall(i.Est < 0 ? Shrink.Big(i.Size) : Tr($"{Shrink.Big(i.Size)}، وتصير نحو {Shrink.Big(i.Est)}", $"{Shrink.Big(i.Size)}, about {Shrink.Big(i.Est)} after")); sz.VerticalAlignment = VerticalAlignment.Center; sz.Margin = new Thickness(16, 0, 0, 0); DockPanel.SetDock(sz, Dock.Right); rd.Children.Add(sz);
                    rd.Children.Add(new TextBlock { Text = i.Name, FontSize = Ds.Body, Foreground = ShText, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
                    var row = new Border { CornerRadius = new CornerRadius(12), Padding = new Thickness(14, 10), Margin = new Thickness(0, 0, 0, 4), Background = Brushes.Transparent, Child = rd }; if (Limited) Lock(row); else KPress(row, () => { if (!off.Remove(i)) off.Add(i); Paint(); asked = false; Top(); }); list.Children.Add(row);
                }
            }
            if (rest > 0) { list.Children.Add(new Border { Height = 1, Background = ShLine }); var n = KSmall(Tr($"{Games(rest)} غيرها ما تصغر: مصغّرة من قبل، أو حجمها صغير، أو من جهاز ملفاته مقفلة (سويتش وPS3 وPS Vita).", $"{Games(rest)} more do not get smaller: already packed, small, or from a system whose files are locked (Switch, PS3, PS Vita).")); n.Margin = new Thickness(0, 14); list.Children.Add(n); }
        }
        void All() { Top(); ToolBox(); Rows(); KitSizes(p); }
        async Task Look()
        {
            if (looking || Shrink.Running) return; looking = looked = true; All(); var keep = off.Select(i => i.File).ToHashSet();
            try { (all, rest) = await Task.Run(() => Shrink.Find()); } catch (Exception x) { Ui.Log("smaller: look: " + x.Message); all = new(); }
            off.Clear(); foreach (var i in all.Where(i => keep.Contains(i.File))) off.Add(i); looking = false; All();
            if (test is { Length: > 0 } t) { test = null; if (t == "open") foreach (var g in all.Take(1)) open.Add(g.Sys); else if (t == "ask") asked = true; else if (t == "go") { Shrink.Start(Picked()); return; } All(); }   // (a test: a picture of what comes after a press)
        }
        void Heard() => Dispatcher.UIThread.Post(() =>
        {
            if (Shrink.Running) { if (!was) { was = true; All(); Focus(); } else Now(); return; } if (!was) return; was = false; var j = Shrink.Jobs; long won = j.Where(i => i.State == "done").Sum(i => i.Size - i.After); int ok = j.Count(i => i.State == "done"), bad = j.Count(i => i.State == "failed");
            said = ok == 0 ? (bad == 0 ? Tr("توقّف، وما تغيّر شي", "Stopped; nothing changed") : Tr("ما ضبط، وألعابك باقية مثل ما كانت", "It did not work; your games stay as they were")) : Tr($"خلص: وفّرت {Shrink.Big(won)} من {Games(ok)}", $"Done: {Shrink.Big(won)} freed from {Games(ok)}");
            foreach (var i in j.Where(i => i.State == "failed").Take(3)) said += $"\n{i.Name}: {i.Error}"; if (j.Count(i => i.State == "same") is > 0 and var sm) said += "\n" + Tr($"{Games(sm)} ما صغرت، فخليناها مثل ما هي", $"{Games(sm)} did not get smaller and stay as they are");
            _ = Look();
        });
        p.AttachedToVisualTree += (_, _) => { Shrink.Changed = Heard; was = Shrink.Running; if (!looked && !Shrink.Running) _ = Look(); else All(); };
        Top(); return p;
    }
}
