using Godot;

namespace Imhotep.Game;

/// <summary>Éléments d'interface communs à la vallée et aux tombes (papyrus et encre, provisoires).</summary>
internal static class TombUi
{
    public static readonly Color Parchment = new("e6d5b8"), Ink = new("2b1f16"), Alert = new("8a2e12"), Soft = new("6a543f"), Border = new("4a3728");

    public static PanelContainer Panel()
    {
        var p = new PanelContainer();
        p.AddThemeStyleboxOverride("panel", Box(Parchment, 10));
        return p;
    }

    public static ProgressBar Progress(Control parent)
    {
        var p = new ProgressBar { MinValue = 0, MaxValue = 1, Step = 0.001, CustomMinimumSize = new Vector2(0, 20) };
        p.AddThemeStyleboxOverride("background", Box(new Color("cdbd9f"), 0));
        p.AddThemeStyleboxOverride("fill", Box(new Color("dba53a"), 0));
        p.AddThemeColorOverride("font_color", Ink);
        p.AddThemeFontSizeOverride("font_size", 13);
        parent.AddChild(p);
        return p;
    }

    private static StyleBoxFlat Box(Color bg, int margin)
    {
        var s = new StyleBoxFlat { BgColor = bg, BorderColor = Border };
        s.SetBorderWidthAll(2);
        s.SetContentMarginAll(margin);
        s.SetCornerRadiusAll(3);
        return s;
    }

    public static Label Label(Control parent, int size, string text = "", bool wrap = false, Color? color = null)
    {
        var l = new Label { Text = text };
        l.AddThemeColorOverride("font_color", color ?? Ink);
        l.AddThemeFontSizeOverride("font_size", size);
        if (wrap) { l.AutowrapMode = TextServer.AutowrapMode.WordSmart; l.CustomMinimumSize = new Vector2(340, 0); }
        parent.AddChild(l);
        return l;
    }

    public static Button Button(Control parent, string text, Action pressed, int size = 15)
    {
        var b = new Button { Text = text, FocusMode = Control.FocusModeEnum.None };
        b.AddThemeFontSizeOverride("font_size", size);
        foreach (var (state, c) in new[] { ("normal", "f0e3c8"), ("hover", "fff6e0"), ("pressed", "d6bf94"), ("disabled", "cdbd9f") }) b.AddThemeStyleboxOverride(state, Box(new Color(c), 6));
        foreach (var state in new[] { "font_color", "font_hover_color", "font_pressed_color" }) b.AddThemeColorOverride(state, Ink);
        b.AddThemeColorOverride("font_disabled_color", Soft);
        b.Pressed += pressed;
        parent.AddChild(b);
        return b;
    }
}
