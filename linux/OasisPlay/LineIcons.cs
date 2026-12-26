// The redesign mockups' line icons (Lucide's look: drawn on 24 units with 2-unit round lines) in place of Font Awesome's solid marks,
// by the Font Awesome code the screens already use: the games screen draws them (LibraryTop.cs LineIcon), Settings puts them in its
// side list, top tabs and chips (SettingsView.Ico). A code with no drawing here stays Font Awesome's.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;

namespace OasisPlay;

public static class LineIcons
{
    static readonly Dictionary<int, Geometry?> made = new();

    static string? Data(int code) => code switch
    {
        0xf002 => "M3 11A8 8 0 1 0 19 11A8 8 0 1 0 3 11Z M21 21L16.7 16.7",   // search
        0xf013 or 0xf085 => "M12.22 2h-0.44a2 2 0 0 0 -2 2v0.18a2 2 0 0 1 -1 1.73l-0.43 0.25a2 2 0 0 1 -2 0l-0.15 -0.08a2 2 0 0 0 -2.73 0.73l-0.22 0.38a2 2 0 0 0 0.73 2.73l0.15 0.1a2 2 0 0 1 1 1.72v0.51a2 2 0 0 1 -1 1.74l-0.15 0.09a2 2 0 0 0 -0.73 2.73l0.22 0.38a2 2 0 0 0 2.73 0.73l0.15 -0.08a2 2 0 0 1 2 0l0.43 0.25a2 2 0 0 1 1 1.73V20a2 2 0 0 0 2 2h0.44a2 2 0 0 0 2 -2v-0.18a2 2 0 0 1 1 -1.73l0.43 -0.25a2 2 0 0 1 2 0l0.15 0.08a2 2 0 0 0 2.73 -0.73l0.22 -0.39a2 2 0 0 0 -0.73 -2.73l-0.15 -0.08a2 2 0 0 1 -1 -1.74v-0.5a2 2 0 0 1 1 -1.74l0.15 -0.09a2 2 0 0 0 0.73 -2.73l-0.22 -0.38a2 2 0 0 0 -2.73 -0.73l-0.15 0.08a2 2 0 0 1 -2 0l-0.43 -0.25a2 2 0 0 1 -1 -1.73V4a2 2 0 0 0 -2 -2Z M9 12A3 3 0 1 0 15 12A3 3 0 1 0 9 12Z",   // settings
        0xf11b => "M6 11h4 M8 9v4 M15 12h0.01 M18 10h0.01 M17.32 5H6.68a4 4 0 0 0 -3.978 3.59C2.6 9.4 2 14.46 2 16a3 3 0 0 0 3 3c1 0 1.5 -0.5 2 -1l1.414 -1.414A2 2 0 0 1 9.828 16h4.344a2 2 0 0 1 1.414 0.586L17 18c0.5 0.5 1 1 2 1a3 3 0 0 0 3 -3c0 -1.545 -0.604 -6.584 -0.685 -7.258A4 4 0 0 0 17.32 5Z",   // gamepad
        0xf2f1 => "M3 12a9 9 0 0 1 9 -9a9.75 9.75 0 0 1 6.74 2.74L21 8 M21 3v5h-5 M21 12a9 9 0 0 1 -9 9a9.75 9.75 0 0 1 -6.74 -2.74L3 16 M8 16H3v5",   // refresh
        0xf007 => "M19 21v-2a4 4 0 0 0 -4 -4H9a4 4 0 0 0 -4 4v2 M8 7A4 4 0 1 0 16 7A4 4 0 1 0 8 7Z",   // user
        0xf005 => "M12 2L15.09 8.26L22 9.27L17 14.14L18.18 21.02L12 17.77L5.82 21.02L7 14.14L2 9.27L8.91 8.26Z",   // star
        0xf0ac => "M2 12A10 10 0 1 0 22 12A10 10 0 1 0 2 12Z M2 12H22 M12 2a15.3 15.3 0 0 1 4 10a15.3 15.3 0 0 1 -4 10a15.3 15.3 0 0 1 -4 -10a15.3 15.3 0 0 1 4 -10Z",   // globe
        0xf108 => "M4 3H20a2 2 0 0 1 2 2V15a2 2 0 0 1 -2 2H4a2 2 0 0 1 -2 -2V5a2 2 0 0 1 2 -2Z M8 21H16 M12 17V21",   // monitor
        0xf1eb => "M5 12.55a11 11 0 0 1 14.08 0 M1.42 9a16 16 0 0 1 21.16 0 M8.53 16.11a6 6 0 0 1 6.95 0 M12 20h0.01",   // wifi
        0xf017 => "M2 12A10 10 0 1 0 22 12A10 10 0 1 0 2 12Z M12 6v6l4 2",   // clock
        0xf0c0 => "M16 21v-2a4 4 0 0 0 -4 -4H6a4 4 0 0 0 -4 4v2 M5 7A4 4 0 1 0 13 7A4 4 0 1 0 5 7Z M22 21v-2a4 4 0 0 0 -3 -3.87 M16 3.13a4 4 0 0 1 0 7.75",   // users
        0xf129 => "M2 12A10 10 0 1 0 22 12A10 10 0 1 0 2 12Z M12 16v-4 M12 8h0.01",   // info
        0xf1de => "M21 4h-7 M10 4H3 M21 12h-9 M8 12H3 M21 20h-5 M12 20H3 M14 2v4 M8 10v4 M16 18v4",   // sliders
        0xe2ca or 0xf12e => "M15 4V2 M15 16v-2 M8 9h2 M20 9h2 M17.8 11.8L19 13 M15 9h0.01 M17.8 6.2L19 5 M3 21l9 -9 M12.2 6.2L11 5",   // wand (cheats, extras)
        0xf02d => "M4 19.5v-15A2.5 2.5 0 0 1 6.5 2H20v20H6.5a2.5 2.5 0 0 1 0 -5H20",   // book
        0xf065 => "M8 3H5a2 2 0 0 0 -2 2v3 M21 8V5a2 2 0 0 0 -2 -2h-3 M3 16v3a2 2 0 0 0 2 2h3 M16 21h3a2 2 0 0 0 2 -2v-3",   // maximize
        0xf066 => "M8 3v3a2 2 0 0 1 -2 2H3 M21 8h-3a2 2 0 0 1 -2 -2V3 M3 16h3a2 2 0 0 1 2 2v3 M16 21v-3a2 2 0 0 1 2 -2h3",   // minimize
        0xf04b => "M6 3L20 12L6 21Z",   // play
        0xf5fd => "M12.83 2.18a2 2 0 0 0 -1.66 0L2.6 6.08a1 1 0 0 0 0 1.83l8.58 3.91a2 2 0 0 0 1.66 0l8.58 -3.9a1 1 0 0 0 0 -1.83Z M2 12a1 1 0 0 0 0.58 0.91l8.6 3.91a2 2 0 0 0 1.65 0l8.58 -3.9A1 1 0 0 0 22 12 M2 17a1 1 0 0 0 0.58 0.91l8.6 3.91a2 2 0 0 0 1.65 0l8.58 -3.9A1 1 0 0 0 22 17",   // layers (systems)
        0xf53f => "M12 22a10 10 0 1 1 10 -10c0 2.76 -2.24 4 -5 4h-1.5a2 2 0 0 0 -1.5 3.3c0.5 0.6 0.2 1.7 -1 1.7Z M13.5 6.5h0.01 M17.5 10.5h0.01 M8.5 7.5h0.01 M6.5 12.5h0.01",   // palette
        0xf0c7 => "M15.2 3a2 2 0 0 1 1.4 0.6l3.8 3.8a2 2 0 0 1 0.6 1.4V19a2 2 0 0 1 -2 2H5a2 2 0 0 1 -2 -2V5a2 2 0 0 1 2 -2Z M17 21v-7a1 1 0 0 0 -1 -1H8a1 1 0 0 0 -1 1v7 M7 3v4a1 1 0 0 0 1 1h7",   // save
        0xf7d9 or 0xf0ad => "M14.7 6.3a1 1 0 0 0 0 1.4l1.6 1.6a1 1 0 0 0 1.4 0l3.77 -3.77a6 6 0 0 1 -7.94 7.94l-6.91 6.91a2.12 2.12 0 0 1 -3 -3l6.91 -6.91a6 6 0 0 1 7.94 -7.94l-3.76 3.76Z",   // wrench (check and fix)
        0xf07c or 0xf07b => "M20 20a2 2 0 0 0 2 -2V8a2 2 0 0 0 -2 -2h-7.9a2 2 0 0 1 -1.69 -0.9L9.6 3.9A2 2 0 0 0 7.93 3H4a2 2 0 0 0 -2 2v13a2 2 0 0 0 2 2Z",   // folder
        0xf067 => "M5 12h14 M12 5v14",   // plus
        0xf522 => "M5 3h14a2 2 0 0 1 2 2v14a2 2 0 0 1 -2 2H5a2 2 0 0 1 -2 -2V5a2 2 0 0 1 2 -2Z M16 8h0.01 M8 8h0.01 M8 16h0.01 M16 16h0.01 M12 12h0.01",   // dice (pick a game for me)
        0xf185 => "M8 12A4 4 0 1 0 16 12A4 4 0 1 0 8 12Z M12 2v2 M12 20v2 M4.93 4.93l1.41 1.41 M17.66 17.66l1.41 1.41 M2 12h2 M20 12h2 M6.34 17.66l-1.41 1.41 M19.07 4.93l-1.41 1.41",   // sun (the light look)
        0xf186 => "M12 3a6 6 0 0 0 9 9a9 9 0 1 1 -9 -9Z",   // moon (the dark look)
        0xf0a0 => "M22 12H2 M5.45 5.11L2 12v6a2 2 0 0 0 2 2h16a2 2 0 0 0 2 -2v-6l-3.45 -6.89A2 2 0 0 0 16.76 4H7.24a2 2 0 0 0 -1.79 1.11Z M6 16h0.01 M10 16h0.01",   // hard drive (storage)
        _ => null,
    };

    /// the drawing for this Font Awesome code (24 units), or null
    public static Geometry? Get(int code)
    {
        if (made.TryGetValue(code, out var g)) return g;
        try { g = Data(code) is { } d ? Geometry.Parse(d) : null; } catch (Exception e) { Ui.Log($"line icon {code:x}: {e.Message}"); g = null; }
        return made[code] = g;
    }

    /// a control of size x size with the line icon in that colour, or null when there is none for the code
    public static Control? Make(int code, double size, IBrush color)
    {
        if (Get(code) is not { } g) return null;
        var p = new Avalonia.Controls.Shapes.Path { Data = g, Stroke = color, StrokeThickness = 2, StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round, Stretch = Stretch.None };
        return new Viewbox { Width = size, Height = size, Stretch = Stretch.Uniform, Child = new Canvas { Width = 24, Height = 24, Children = { p } }, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center, IsHitTestVisible = false, FlowDirection = Avalonia.Media.FlowDirection.LeftToRight };
    }
}
