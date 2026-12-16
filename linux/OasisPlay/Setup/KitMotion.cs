// The redesign's pill button and its light motion, as the PowerShell Settings of the redesign had them (installer/Kit.ps1: $kPill,
// Start-KPageIn): round ends, the accent for the main one and glass for the others, the controller's own button inside it at the start of
// its words once the controller is known, a shine that sweeps across once when the mouse comes on it or the controller's highlight does,
// and a page that comes in from the reading side, its boxes one after another. No motion with Tools/motion-off.txt (the games screen's
// own switch, LibraryView.Motion).
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace OasisPlay.Setup;

public partial class SettingsView
{
    /// light motion on (the games screen's switch: Tools/motion-off.txt)
    internal static bool Motion => Library.LibraryView.Motion;

    sealed class PillParts { public Border? Face, Pad, Shine; public ContentPresenter? Words; public bool Main; public string? PadSet, PadName; public IBrush? Ring; }
    static readonly ConditionalWeakTable<Button, PillParts> pills = new();

    /// a button as the redesign's pill (main: the accent; else glass with a thin line). Its words stay its Content, so what sets them
    /// (UpdateHubBar, a page) still does
    internal static void Pill(Button b, bool? main = null)
    {
        var parts = new PillParts { Main = main ?? b.Classes.Contains("main") };
        if (pills.TryGetValue(b, out var old)) { parts.PadSet = old.PadSet; parts.PadName = old.PadName; parts.Ring = old.Ring; }
        pills.AddOrUpdate(b, parts);
        b.Template = new FuncControlTemplate<Button>((p, _) =>
        {
            var face = new Border { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(999) };
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var pad = new Border { Width = 26, Height = 26, VerticalAlignment = VerticalAlignment.Center, IsVisible = false };
            var words = new ContentPresenter
            {
                VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center,
                [!ContentPresenter.ContentProperty] = p[!ContentControl.ContentProperty],
                [!ContentPresenter.ContentTemplateProperty] = p[!ContentControl.ContentTemplateProperty],
            };
            row.Children.Add(pad); row.Children.Add(words);
            var inner = new Decorator { Child = row, [!Decorator.PaddingProperty] = p[!TemplatedControl.PaddingProperty] };
            var shine = new Border { CornerRadius = new CornerRadius(999), IsHitTestVisible = false };
            face.Child = new Panel { Children = { inner, shine } };
            parts.Face = face; parts.Pad = pad; parts.Shine = shine; parts.Words = words;
            PaintPill(parts);
            return face;
        });
        if (old != null) return;   // (made a pill again: its handlers are there already)
        b.PointerEntered += (_, _) => { if (pills.TryGetValue(b, out var pp) && pp.Shine != null && b.IsEffectivelyEnabled) Sweep(pp.Shine); };
        b.GotFocus += (_, _) => { if (pills.TryGetValue(b, out var pp) && pp.Shine != null) Sweep(pp.Shine); };
        // one that can't be pressed now: faded (the template has no look of its own for it)
        void Dim() => b.Opacity = b.IsEffectivelyEnabled ? 1 : 0.45;
        b.PropertyChanged += (_, e) => { if (e.Property == InputElement.IsEffectivelyEnabledProperty) Dim(); };
        Dim();
    }
    /// a window's own highlight on a pill (the controller check draws its own, not PadNav's): its line in that colour; null: none
    internal static void SetPillRing(Button b, IBrush? ring)
    {
        if (!pills.TryGetValue(b, out var pp) || pp.Ring == ring) return;
        pp.Ring = ring; PaintPill(pp);
        if (ring != null && pp.Shine != null) Sweep(pp.Shine);
    }
    /// already a pill
    internal static bool IsPill(Button b) => pills.TryGetValue(b, out _);
    static void PaintPill(PillParts pp)
    {
        if (pp.Face == null || pp.Words == null || pp.Pad == null) return;
        pp.Face.Background = pp.Main ? Ds.AccGrad : ShGlassPill;   // (the one sand gradient of every main button: Design.cs)
        pp.Face.BorderBrush = pp.Ring ?? (pp.Main ? Brushes.Transparent : ShLine);
        pp.Face.BorderThickness = new Thickness(pp.Ring != null ? 2.5 : 1);
        pp.Words.Foreground = pp.Main ? Ds.AccInk : ShText;
        Bitmap? bmp = null;
        if (pp.PadSet != null && pp.PadName != null) { var was = Prompts.Set; Prompts.Set = pp.PadSet; bmp = Prompts.Get(pp.PadName); Prompts.Set = was; }
        pp.Pad.IsVisible = bmp != null;
        if (bmp != null) { pp.Pad.Background = null; pp.Pad.OpacityMask = null; pp.Pad.Child = new Image { Source = Ds.Tint(bmp, Ds.ColorOf(pp.Main ? Ds.AccInk : ShText)) ?? bmp, Stretch = Stretch.Uniform }; }   // (a copy in the colour: an opacity mask drew nothing on some graphics cards)
    }
    /// the controller's button inside a pill, at the start of its words (set: ps4 / ps5 / xbox; null: none, the keyboard or no controller)
    internal static void SetPillPad(Button b, string? set, string? name)
    {
        if (!pills.TryGetValue(b, out var pp)) return;
        pp.PadSet = set; pp.PadName = name; PaintPill(pp);
    }
    /// the glass of a pill: a little more than the boxes' glass, so it reads over the desert too
    internal static IBrush ShGlassPill => P("#1AFFFFFF", "#14000000");

    /// a rounded part with the shine in it (a chip, a tab): its child under a layer the shine sweeps across
    internal static void AddShine(Border b)
    {
        var child = b.Child; b.Child = null;
        var pad = b.Padding;
        var shine = new Border { CornerRadius = b.CornerRadius, IsHitTestVisible = false, Margin = new Thickness(-pad.Left, -pad.Top, -pad.Right, -pad.Bottom) };
        var g = new Panel(); if (child != null) g.Children.Add(child); g.Children.Add(shine);
        b.Child = g;
        b.PointerEntered += (_, _) => Sweep(shine);
        b.GotFocus += (_, _) => Sweep(shine);
    }

    /// the shine: a soft band of light across the part, from one end to the other, once (Ds.MsPage, eased as every motion: Design.cs)
    internal static void Sweep(Border shine)
    {
        if (!Motion || !Ds.MotionNow || TopLevel.GetTopLevel(shine) is not { } top) return;
        var token = new object(); shine.Tag = token; var start = TimeSpan.MinValue;
        var glow = Color.Parse(Ui.Day ? "#8CFFFFFF" : "#59FFFFFF"); var none = Color.FromArgb(0, 255, 255, 255);
        void Frame(TimeSpan t)
        {
            if (shine.Tag != token) return;
            if (start == TimeSpan.MinValue) start = t;
            double k = Math.Clamp((t - start).TotalMilliseconds / Ds.MsPage, 0, 1), e = Ds.Ease(k), c = -0.8 + 2.6 * e;
            if (k >= 1) { shine.Background = null; shine.Tag = null; return; }
            shine.Background = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(c - 0.5, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(c + 0.5, 0.35, RelativeUnit.Relative),
                GradientStops = { new GradientStop(none, 0.36), new GradientStop(glow, 0.5), new GradientStop(none, 0.64) },
            };
            top.RequestAnimationFrame(Frame);
        }
        top.RequestAnimationFrame(Frame);
    }

    static object? pageInToken;
    /// a page coming in: from the reading side, its first ten parts one after another (Ds.MsPage, eased; the parts Ds.MsUi each, 30 ms apart)
    internal static void PageIn(Control? pg)
    {
        if (pg == null) return;
        pageInToken = null;
        if (!Motion || !Ds.MotionNow || TopLevel.GetTopLevel(pg) is not { } top) { pg.RenderTransform = null; return; }
        var kids = (pg as Panel)?.Children.Where(c => c.IsVisible).Take(10).Select(c => (c, was: c.Opacity)).ToList() ?? new();
        var token = new object(); pageInToken = token; var start = TimeSpan.MinValue;
        void Set(double ms)
        {
            double k = Math.Clamp(ms / Ds.MsPage, 0, 1); pg.RenderTransform = k >= 1 ? null : new TranslateTransform(46 * (1 - Ds.Ease(k)), 0);
            for (int i = 0; i < kids.Count; i++) { double o = Math.Clamp((ms - 30 * i) / Ds.MsUi, 0, 1); kids[i].c.Opacity = kids[i].was * Ds.Ease(o); }
        }
        Set(0);
        void Frame(TimeSpan t)
        {
            if (pageInToken != token) { Set(10000); return; }
            if (start == TimeSpan.MinValue) start = t;
            double ms = (t - start).TotalMilliseconds; Set(ms);
            if (ms < Ds.MsPage + 30 * kids.Count + Ds.MsUi) top.RequestAnimationFrame(Frame); else { Set(10000); pageInToken = null; }
        }
        top.RequestAnimationFrame(Frame);
    }

    /// a key of the keyboard, as the games screen's bar draws it (a small keycap)
    internal static Border KeyCap(string key, double h = 28) => new()
    {
        MinWidth = h, Height = h, CornerRadius = new CornerRadius(h * 0.26), Padding = new Thickness(8, 0), VerticalAlignment = VerticalAlignment.Center,
        Background = P("#0FF4F1EC", "#0F1A1D25"), BorderBrush = P("#47F4F1EC", "#471A1D25"), BorderThickness = new Thickness(1),
        Child = new TextBlock { Text = key, FontSize = h * 0.52, FontWeight = FontWeight.Medium, Foreground = ShText, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, FlowDirection = FlowDirection.LeftToRight },
    };

    /// the keyboard was used last in Settings (its keys in the bar), else the controller (its buttons); the games window and PadNav set it
    public static bool KeysLast;
    /// the controller's buttons' pictures for the bar and the pills: ps4 / ps5 / xbox, or null (no controller known, or the keyboard used
    /// last). --test-pad ps5 | xbox: as if that controller were plugged in (pictures)
    static string? PadSetNow()
    {
        var t = App.Args.SkipWhile(a => a != "--test-pad").Skip(1).FirstOrDefault();
        if (t is "ps4" or "ps5" or "xbox") return t;
        if (KeysLast) return null;
        try { if (Pads.Ok && Pads.List.Count > 0) return Pads.PromptSet(Pads.LeaderPad()); } catch { }
        return null;
    }
}
