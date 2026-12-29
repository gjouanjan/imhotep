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
    public static Font Bold => Sharp("Gras");
    public static Font Italic => Sharp("Italique");

    /// <summary>Capitales gravées du titre « IMHOTEP » de la barre du haut.</summary>
    public static Font Serif => _serif ??= SharpFile(GD.Load<FontFile>("res://fonts/Marcellus-Regular.ttf"));
    private static FontFile? _serif;

    private static FontFile SharpFile(FontFile source)
    {
        var file = (FontFile)source.Duplicate();
        file.Oversampling = _sharpness;
        Files.Add(file);
        return file;
    }

    /// <summary>Chemin d'une police nette dans une balise [font=…] ; elle existe dès que <see cref="Heading"/> ou une autre a servi.</summary>
    public static string SharpPath(string name) => $"res://fonts/nette/{name}.tres";

    private static Font Sharp(string name)
    {
        if (Fonts.TryGetValue(name, out var known)) return known;
        var font = (FontVariation)GD.Load<FontVariation>($"res://fonts/{name}.tres").Duplicate();
        font.BaseFont = SharpFile((FontFile)font.BaseFont);
        font.TakeOverPath(SharpPath(name)); // les textes enrichis demandent leurs polices par un chemin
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
        Nine(frieze ? "bois_frise" : "bois", 16, frieze ? 26 : 16, 16, true, new Vector4(margin, frieze ? margin + 10 : margin, margin, margin));
    public static StyleBox Bar() => Nine("barre", 0, 0, 6, true, new Vector4(14, 0, 14, 4));
    /// <summary>Pièce de bois à filets : côtés de 7, haut et bas de 5 au besoin.</summary>
    public static StyleBox Piece(string name, int side, int cap, Vector4 margins) => Nine(name, side, cap, cap, true, margins);
    /// <summary>Creux sombre où se lit une valeur.</summary>
    public static StyleBoxFlat Pill(int mx = 8, int my = 1)
    {
        var s = new StyleBoxFlat { BgColor = new Color("452919"), BorderColor = new Color("3a2012") };
        s.SetBorderWidthAll(1); s.SetCornerRadiusAll(4);
        (s.ContentMarginLeft, s.ContentMarginRight, s.ContentMarginTop, s.ContentMarginBottom) = (mx, mx, my, my);
        return s;
    }

    /// <summary>Icône de assets/habillage/icones, ou à défaut sprite du jeu.</summary>
    public static TextureRect Picture(string name, Vector2 size)
    {
        Loading.Pulse(); // les panneaux se remplissent d'icônes et de titres à l'ouverture d'un chantier
        string path = $"res://assets/habillage/icones/{name}.png";
        if (!ResourceLoader.Exists(path)) return Icon(name, size);
        return new TextureRect
        {
            Texture = GD.Load<Texture2D>(path), CustomMinimumSize = size, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps, MouseFilter = Control.MouseFilterEnum.Ignore,
        };
    }

    /// <summary>Bouton carré portant un signe crème.</summary>
    public static Button Sign(string icon, string tip, Action pressed, int size = 34, string plate = "bouton")
    {
        var b = new Button { CustomMinimumSize = new Vector2(size, size), FocusMode = Control.FocusModeEnum.None, TooltipText = tip, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, MouseDefaultCursorShape = Control.CursorShape.PointingHand };
        if (plate.Length == 0) foreach (var s in new[] { "normal", "hover", "pressed", "disabled" }) b.AddThemeStyleboxOverride(s, new StyleBoxEmpty());
        else { b.AddThemeStyleboxOverride("normal", Plate(plate)); b.AddThemeStyleboxOverride("hover", Plate(plate + "_survol")); }
        var icone = Picture(icon, Vector2.Zero);
        icone.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect, margin: size / 5);
        b.AddChild(icone);
        b.Pressed += pressed;
        return b;
    }

    /// <summary>Change le signe d'un bouton fait par <see cref="Sign"/>.</summary>
    public static void SetSign(Button b, string icon) => b.GetChild<TextureRect>(0).Texture = GD.Load<Texture2D>($"res://assets/habillage/icones/{icon}.png");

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
        // Bulles d'aide : même bois sombre que les pastilles, bordé d'or.
        t.SetStylebox("panel", "TooltipPanel", MapStyle.Box(new Color("3a2415", 0.97f), Border, 2, 9));
        t.SetColor("font_color", "TooltipLabel", Text);
        t.SetFont("font", "TooltipLabel", Body);
        t.SetFontSize("font_size", "TooltipLabel", 16);
        var line = new StyleBoxLine { Color = new Color(Border, 0.6f), Thickness = 1 };
        t.SetStylebox("separator", "HSeparator", line);
        t.SetStylebox("separator", "VSeparator", new StyleBoxLine { Color = new Color(Border, 0.6f), Thickness = 1, Vertical = true });
        foreach (var c in new[] { "font_color", "font_pressed_color", "font_hover_color", "font_hover_pressed_color", "font_focus_color" }) t.SetColor(c, "CheckBox", Text);
        foreach (var s in new[] { "normal", "hover", "pressed", "hover_pressed", "focus" }) t.SetStylebox(s, "CheckBox", new StyleBoxEmpty());
        t.SetFont("font", "CheckBox", Body);
        var groove = new StyleBoxFlat { BgColor = new Color("38200f"), BorderColor = Border, ContentMarginTop = 5, ContentMarginBottom = 5 };
        groove.SetBorderWidthAll(2); groove.SetCornerRadiusAll(5);
        t.SetStylebox("slider", "HSlider", groove);
        foreach (var s in new[] { "grabber_area", "grabber_area_highlight" }) t.SetStylebox(s, "HSlider", new StyleBoxEmpty());
        foreach (var s in new[] { "grabber", "grabber_highlight", "grabber_disabled" }) t.SetIcon(s, "HSlider", Art("curseur"));
        // Ascenseur : gorge sombre et poignée dorée, assez larges pour se voir et s'attraper à la souris.
        var rail = new StyleBoxFlat { BgColor = new Color("38200f"), ContentMarginLeft = 7, ContentMarginRight = 7 };
        rail.SetCornerRadiusAll(7);
        foreach (var s in new[] { "scroll", "scroll_focus" }) t.SetStylebox(s, "VScrollBar", rail);
        foreach (var (s, c) in new[] { ("grabber", Border), ("grabber_highlight", Border.Lightened(0.25f)), ("grabber_pressed", Border.Lightened(0.4f)) })
        {
            var grip = new StyleBoxFlat { BgColor = c, BorderColor = new Color("38200f") };
            grip.SetBorderWidthAll(2); grip.SetCornerRadiusAll(7);
            t.SetStylebox(s, "VScrollBar", grip);
        }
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
        Loading.Pulse();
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
