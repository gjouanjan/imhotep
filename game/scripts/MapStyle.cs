using Godot;

namespace Imhotep.Game;

/// <summary>Couleurs et thème de la carte, d'après couche_ui_hud.md (papyrus #E6D5B8, encre #4A3728, or #E5B54D).</summary>
public static class MapStyle
{
    public static readonly Color Papyrus = new("e6d5b8"), PapyrusLight = new("f3e7cd"), Ink = new("4a3728"), Text = new("2b1f16");
    public static readonly Color Gold = new("e5b54d"), Green = new("3f7a3b"), Red = new("b83227"), Lapis = new("1f3f6d"), Faded = new("6b543c");

    /// <summary>Police des titres ; ses chiffres se lisent mal, le reste de l'interface utilise Jersey 15.</summary>
    public static Font TitleFont => GD.Load<Font>("res://assets/polices/PixelifySans.ttf");

    private static Theme? _theme;
    public static Theme Theme => _theme ??= Create();

    public static StyleBoxFlat Box(Color bg, Color border, int width = 2, int margin = 8)
    {
        var s = new StyleBoxFlat { BgColor = bg, BorderColor = border, AntiAliasing = false };
        s.SetBorderWidthAll(width);
        s.SetContentMarginAll(margin);
        return s;
    }

    private static Theme Create()
    {
        var t = new Theme { DefaultFont = GD.Load<Font>("res://assets/polices/Jersey15.ttf"), DefaultFontSize = 20 };
        t.SetColor("font_color", "Label", Text);
        t.SetStylebox("panel", "PanelContainer", Box(new Color(Papyrus, 0.95f), Ink, 2, 12));
        t.SetStylebox("normal", "Button", Box(PapyrusLight, Ink, 2, 6));
        t.SetStylebox("hover", "Button", Box(new Color("fbf3df"), new Color("a95b3d"), 2, 6));
        t.SetStylebox("pressed", "Button", Box(Gold, Ink, 2, 6));
        t.SetStylebox("disabled", "Button", Box(new Color("d3c2a2"), new Color("8c7350"), 2, 6));
        t.SetStylebox("focus", "Button", Box(Colors.Transparent, Lapis, 2, 6));
        foreach (var state in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color", "font_hover_pressed_color" }) t.SetColor(state, "Button", Text);
        t.SetColor("font_disabled_color", "Button", Faded);
        return t;
    }
}
