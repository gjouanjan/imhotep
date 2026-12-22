using System.Globalization;
using Godot;

namespace Imhotep.Game;

/// <summary>
/// Habillage des chantiers, d'après le rendu de référence : panneaux de bois cerclés d'or, frise turquoise, texte crème.
/// Images dessinées par outils/habillage/generer.py.
/// </summary>
public static class WoodStyle
{
    public static readonly Color Text = new("f6e6c4"), Soft = new("dcbf90"), Title = new("ffdf9a"), Alert = new("ffb27c"), Dark = new("2b1709"), Border = new("a8743a");
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    // Copies des polices du jeu : tracées à la taille réelle de l'écran quand l'interface est agrandie, sans toucher aux autres écrans.
    private static readonly Dictionary<string, Font> Fonts = new();
    private static readonly List<FontFile> Files = new();
    private static float _sharpness = 1;

    /// <summary>Police telle quelle (« Texte », « Titre », « Gras », « Italique »), pour un écran qui n'est pas dans un <see cref="HudFrame"/>.</summary>
    public static Font Plain(string name) => GD.Load<Font>($"res://fonts/{name}.tres");

    public static Font Body => Sharp("Texte");
    public static Font Heading => Sharp("Titre");

    private static Font Sharp(string name)
    {
        if (Fonts.TryGetValue(name, out var known)) return known;
        var font = (FontVariation)GD.Load<FontVariation>($"res://fonts/{name}.tres").Duplicate();
        var file = (FontFile)font.BaseFont.Duplicate();
        file.Oversampling = _sharpness;
        font.BaseFont = file;
        Files.Add(file);
        return Fonts[name] = font;
    }

    /// <summary>Agrandissement de l'interface, voir <see cref="HudFrame"/>.</summary>
    public static float Sharpness
    {
        set
        {
            if (Mathf.IsEqualApprox(value, _sharpness)) return;
            _sharpness = value;
            foreach (var f in Files) f.Oversampling = value;
        }
    }

    public static string Caps(string s) => s.ToUpper(French);

    public static Texture2D Art(string name) => GD.Load<Texture2D>($"res://assets/habillage/{name}.png");

    private static StyleBoxTexture Nine(string name, int side, int top, int bottom, bool tiled, Vector4 margins)
    {
        var mode = tiled ? StyleBoxTexture.AxisStretchMode.Tile : StyleBoxTexture.AxisStretchMode.Stretch;
        return new StyleBoxTexture
        {
            Texture = Art(name), AxisStretchHorizontal = mode, AxisStretchVertical = mode,
            TextureMarginLeft = side, TextureMarginRight = side, TextureMarginTop = top, TextureMarginBottom = bottom,
            ContentMarginLeft = margins.X, ContentMarginTop = margins.Y, ContentMarginRight = margins.Z, ContentMarginBottom = margins.W,
        };
    }

    /// <summary>Bois à coins cloutés ; avec la frise en haut pour les grands panneaux.</summary>
    public static StyleBox Panel(bool frieze = false, int margin = 18) =>
        Nine(frieze ? "bois_frise" : "bois", 16, frieze ? 28 : 16, 16, true, new Vector4(margin, frieze ? margin + 10 : margin, margin, margin));
    public static StyleBox Plaque() => Nine("plaque", 16, 16, 25, true, new Vector4(30, 11, 30, 20));
    public static StyleBox Bar() => Nine("barre", 0, 0, 8, true, new Vector4(16, 0, 16, 6));
    public static StyleBox Plate(string name, int mx = 12, int my = 5) => Nine(name, 8, 8, 8, false, new Vector4(mx, my, mx, my));

    private static Theme? _theme;
    public static Theme Theme => _theme ??= Create();

    private static Theme Create()
    {
        var t = new Theme { DefaultFont = Body, DefaultFontSize = 18 };
        t.SetColor("font_color", "Label", Text);
        t.SetStylebox("panel", "PanelContainer", Panel());
        Dress((state, box) => t.SetStylebox(state, "Button", box), (state, c) => t.SetColor(state, "Button", c), false, 12, 5);
        t.SetFont("font", "Button", Heading);
        var line = new StyleBoxLine { Color = new Color(Border, 0.6f), Thickness = 1 };
        t.SetStylebox("separator", "HSeparator", line);
        t.SetStylebox("separator", "VSeparator", new StyleBoxLine { Color = new Color(Border, 0.6f), Thickness = 1, Vertical = true });
        foreach (var c in new[] { "font_color", "font_pressed_color", "font_hover_color", "font_hover_pressed_color", "font_focus_color" }) t.SetColor(c, "CheckBox", Text);
        foreach (var s in new[] { "normal", "hover", "pressed", "hover_pressed", "focus" }) t.SetStylebox(s, "CheckBox", new StyleBoxEmpty());
        t.SetFont("font", "CheckBox", Body);
        foreach (var s in new[] { "checked", "unchecked" }) t.SetIcon(s, "CheckBox", Art(s == "checked" ? "case_cochee" : "case"));
        return t;
    }

    private static void Dress(Action<string, StyleBox> box, Action<string, Color> color, bool primary, int mx, int my)
    {
        string n = primary ? "turquoise" : "bouton";
        box("normal", Plate(n, mx, my)); box("hover", Plate(n + "_survol", mx, my));
        // Un bouton à deux états reste turquoise tant qu'il est enfoncé.
        box("pressed", Plate(primary ? "turquoise_appuye" : "turquoise", mx, my)); box("hover_pressed", Plate("turquoise_survol", mx, my));
        box("disabled", Plate("bouton_inactif", mx, my));
        var focus = new StyleBoxFlat { DrawCenter = false, BorderColor = Title };
        focus.SetBorderWidthAll(2); focus.SetCornerRadiusAll(5);
        box("focus", focus);
        foreach (var c in new[] { "font_color", "font_focus_color" }) color(c, Text);
        foreach (var c in new[] { "font_hover_color", "font_pressed_color", "font_hover_pressed_color" }) color(c, new Color("fff6df"));
        color("font_disabled_color", new Color("a08a68"));
    }

    /// <summary>Habille un bouton posé hors d'un panneau de bois ; turquoise pour l'action principale.</summary>
    public static Button Carve(Button b, bool primary = false, int mx = 14, int my = 7)
    {
        Dress((s, x) => b.AddThemeStyleboxOverride(s, x), (s, c) => b.AddThemeColorOverride(s, c), primary, mx, my);
        b.AddThemeFontOverride("font", Heading);
        b.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
        return b;
    }

    public static Label Caption(Control parent, string text, int size = 20)
    {
        var l = new Label { Text = Caps(text) };
        l.AddThemeFontOverride("font", Heading);
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", Title);
        l.AddThemeColorOverride("font_shadow_color", Dark);
        l.AddThemeConstantOverride("shadow_offset_x", 0);
        l.AddThemeConstantOverride("shadow_offset_y", 2);
        parent.AddChild(l);
        return l;
    }

    /// <summary>Un sprite du jeu en guise d'icône.</summary>
    public static TextureRect Icon(string sprite, Vector2 size) => new()
    {
        Texture = new AtlasTexture { Atlas = SpriteBank.Atlas, Region = SpriteBank.Get(sprite).Region }, CustomMinimumSize = size,
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps, MouseFilter = Control.MouseFilterEnum.Ignore,
    };
}
