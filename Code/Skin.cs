using Godot;

namespace SpireExtractor;

public static class Skin {
    public static readonly Color Bg = Hex("171c24");
    public static readonly Color BgSoft = Hex("1d2430");
    public static readonly Color BgSofter = Hex("242a35");
    public static readonly Color Border = Hex("2c313c");
    public static readonly Color Text = Hex("e8e3d6");
    public static readonly Color TextMuted = Hex("c8ccd5");
    public static readonly Color Accent = Hex("ffd34d");
    public static readonly Color AccentBright = Hex("ffe073");
    public static readonly Color AccentDim = Hex("d9ad33");
    public static readonly Color Field = Hex("0f1217");
    public static readonly Color Good = Hex("4ec977");
    public static readonly Color Danger = Hex("c74b4b");

    private static Font kreon, kreonBold;
    public static Font Kreon => kreon ??= LoadFont("res://fonts/kreon_regular.ttf");
    public static Font KreonBold => kreonBold ??= LoadFont("res://fonts/kreon_bold.ttf");
    private static Font LoadFont(string path) =>
        ResourceLoader.Exists(path) ? ResourceLoader.Load<Font>(path, null, ResourceLoader.CacheMode.Reuse) : null;
    public static void UseKreon(Control c, bool bold = false) {
        if ((bold ? KreonBold : Kreon) is { } f)
            c.AddThemeFontOverride("font", f);
    }

    public static void Primary(Button b) {
        b.AddThemeStyleboxOverride("normal", KitBox(Accent, Accent));
        b.AddThemeStyleboxOverride("hover", KitBox(AccentBright, AccentBright));
        b.AddThemeStyleboxOverride("pressed", KitBox(AccentDim, AccentDim));
        b.AddThemeStyleboxOverride("disabled", KitBox(Hex("59512e"), Hex("59512e")));
        b.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        foreach (var p in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color" })
            b.AddThemeColorOverride(p, Bg);
        b.AddThemeColorOverride("font_disabled_color", Hex("40393a"));
        b.AddThemeFontSizeOverride("font_size", 14);
        UseKreon(b, bold: true);
    }

    public static void Secondary(Button b) {
        b.AddThemeStyleboxOverride("normal", KitBox(BgSofter, Accent));
        b.AddThemeStyleboxOverride("hover", KitBox(Border, AccentBright));
        b.AddThemeStyleboxOverride("pressed", KitBox(Accent, Accent));
        b.AddThemeStyleboxOverride("disabled", KitBox(Bg, Hex("6b6144")));
        b.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        b.AddThemeColorOverride("font_color", Text);
        b.AddThemeColorOverride("font_hover_color", AccentBright);
        b.AddThemeColorOverride("font_pressed_color", Bg);
        b.AddThemeColorOverride("font_disabled_color", Hex("7a766c"));
        b.AddThemeFontSizeOverride("font_size", 13);
        UseKreon(b);
    }

    public static void Small(Button b) {
        b.AddThemeStyleboxOverride("normal", ButtonBox(BgSofter, Border));
        b.AddThemeStyleboxOverride("hover", ButtonBox(Border, Accent));
        b.AddThemeStyleboxOverride("pressed", ButtonBox(Accent, Accent));
        b.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        b.AddThemeColorOverride("font_color", TextMuted);
        b.AddThemeColorOverride("font_hover_color", AccentBright);
        b.AddThemeColorOverride("font_pressed_color", Bg);
        b.AddThemeFontSizeOverride("font_size", 12);
        UseKreon(b);
    }

    public static StyleBoxFlat CardBox() {
        var s = new StyleBoxFlat { BgColor = Bg with { A = 0.98f }, BorderColor = Border };
        s.SetBorderWidthAll(2);
        s.SetCornerRadiusAll(8);
        s.ContentMarginLeft = 22; s.ContentMarginRight = 22;
        s.ContentMarginTop = 16; s.ContentMarginBottom = 16;
        return s;
    }

    public static Label Head(string title) {
        var l = new Label { Text = title.ToUpperInvariant() };
        l.AddThemeColorOverride("font_color", Accent);
        l.AddThemeFontSizeOverride("font_size", 12);
        UseKreon(l, bold: true);
        return l;
    }

    public static HSeparator Rule() {
        var rule = new HSeparator();
        var style = new StyleBoxFlat { BgColor = Accent };
        style.ContentMarginTop = 1; style.ContentMarginBottom = 1;
        rule.AddThemeStyleboxOverride("separator", style);
        return rule;
    }

    public static StyleBoxFlat KitBox(Color bg, Color border) {
        var s = new StyleBoxFlat { BgColor = bg, BorderColor = border };
        s.SetBorderWidthAll(2);
        s.SetCornerRadiusAll(6);
        s.ContentMarginLeft = 16; s.ContentMarginRight = 16;
        s.ContentMarginTop = 7; s.ContentMarginBottom = 7;
        return s;
    }

    public static StyleBoxFlat ButtonBox(Color bg, Color border) {
        var s = new StyleBoxFlat { BgColor = bg, BorderColor = border };
        s.SetBorderWidthAll(1);
        s.SetCornerRadiusAll(4);
        s.ContentMarginLeft = 12; s.ContentMarginRight = 12;
        s.ContentMarginTop = 4; s.ContentMarginBottom = 4;
        return s;
    }

    public static Color Hex(string rgb) => new(
        System.Convert.ToInt32(rgb.Substring(0, 2), 16) / 255f,
        System.Convert.ToInt32(rgb.Substring(2, 2), 16) / 255f,
        System.Convert.ToInt32(rgb.Substring(4, 2), 16) / 255f);
}
