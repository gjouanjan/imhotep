using Godot;

namespace Imhotep.Game;

/// <summary>Couleurs, polices et cadres communs aux écrans du savoir (palette de la couche UI de la bible graphique).</summary>
public static class KnowledgeTheme
{
    public static readonly Color Papyrus = new("e6d5b8");
    public static readonly Color PapyrusLight = new("f3e8d0");
    public static readonly Color PapyrusDark = new("d2bd96");
    public static readonly Color Ink = new("2b1f16");
    public static readonly Color InkSoft = new("6b5644");
    public static readonly Color Border = new("4a3728");
    public static readonly Color Gold = new("e5b54d");
    public static readonly Color GoldDark = new("8a5f14");
    public static readonly Color Night = new("16243a");
    public static readonly Color NightLight = new("24395a");
    public static readonly Color Alert = new("a63322");

    private static FontFile? _title, _body, _italic;
    public static FontFile TitleFont => _title ??= GD.Load<FontFile>("res://fonts/Marcellus-Regular.ttf");
    public static FontFile BodyFont => _body ??= GD.Load<FontFile>("res://fonts/Alegreya.ttf");
    public static FontFile ItalicFont => _italic ??= GD.Load<FontFile>("res://fonts/Alegreya-Italic.ttf");
    private static FontVariation? _bold;
    /// <summary>Alegreya est une police variable : le gras est un réglage, pas un fichier de plus.</summary>
    public static FontVariation BoldFont => _bold ??= new FontVariation
    {
        BaseFont = BodyFont,
        VariationOpentype = new Godot.Collections.Dictionary { { TextServerManager.GetPrimaryInterface().NameToTag("wght"), 700 } },
    };

    public static Color CertaintyColor(string certainty) => certainty switch
    {
        "atteste" => new Color("2f6b3a"),
        "hypothese" => GoldDark,
        "discute" => Alert,
        _ => new Color("3d5f86"),
    };

    public static string CertaintyLabel(string certainty) => certainty switch
    {
        "atteste" => "Attesté",
        "hypothese" => "Hypothèse",
        "discute" => "Discuté",
        _ => "Simplifié pour le jeu",
    };

    public static Color RoleColor(string role) => role switch
    {
        "pharaon" => new Color("c08a1e"),
        "reine" => new Color("a8443a"),
        "prince" => new Color("8a6a3a"),
        "batisseur" => new Color("3f7a55"),
        _ => new Color("3d5f86"),
    };

    public static StyleBoxFlat Box(Color bg, Color border, int width = 2, int margin = 12, int radius = 3)
    {
        var s = new StyleBoxFlat { BgColor = bg, BorderColor = border };
        s.SetBorderWidthAll(width);
        s.SetContentMarginAll(margin);
        s.SetCornerRadiusAll(radius);
        return s;
    }

    public static PanelContainer Panel(Color bg, int margin = 12)
    {
        var p = new PanelContainer();
        p.AddThemeStyleboxOverride("panel", Box(bg, Border, 2, margin));
        return p;
    }

    public static Label Label(string text, int size, Color color, Font? font = null, bool wrap = false)
    {
        var l = new Label { Text = text };
        l.AddThemeFontOverride("font", font ?? BodyFont);
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", color);
        if (wrap) l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        return l;
    }

    public static Button Button(string text, bool primary = false, int size = 18)
    {
        var b = new Button { Text = text, FocusMode = Control.FocusModeEnum.None, MouseDefaultCursorShape = Control.CursorShape.PointingHand };
        b.AddThemeFontOverride("font", BodyFont);
        b.AddThemeFontSizeOverride("font_size", size);
        var bg = primary ? Gold : PapyrusLight;
        b.AddThemeStyleboxOverride("normal", Box(bg, Border, 2, 8));
        b.AddThemeStyleboxOverride("hover", Box(bg.Lightened(0.25f), Border, 2, 8));
        b.AddThemeStyleboxOverride("pressed", Box(primary ? bg.Darkened(0.12f) : Gold, Border, 2, 8));
        b.AddThemeStyleboxOverride("hover_pressed", Box(Gold.Lightened(0.15f), Border, 2, 8));
        b.AddThemeStyleboxOverride("disabled", Box(PapyrusDark, InkSoft, 1, 8));
        foreach (var st in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled" })
        {
            var box = (StyleBoxFlat)b.GetThemeStylebox(st);
            box.ContentMarginLeft = box.ContentMarginRight = 14;
        }
        foreach (var c in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color" }) b.AddThemeColorOverride(c, Ink);
        b.AddThemeColorOverride("font_disabled_color", InkSoft);
        return b;
    }

    public static RichTextLabel RichText(int size = 18)
    {
        var r = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, MetaUnderlined = false, FocusMode = Control.FocusModeEnum.None };
        r.AddThemeFontOverride("normal_font", BodyFont);
        r.AddThemeFontOverride("bold_font", BoldFont);
        r.AddThemeFontOverride("italics_font", ItalicFont);
        foreach (var s in new[] { "normal_font_size", "bold_font_size", "italics_font_size" }) r.AddThemeFontSizeOverride(s, size);
        r.AddThemeColorOverride("default_color", Ink);
        r.AddThemeConstantOverride("line_separation", 2);
        return r;
    }

    public static string Esc(string s) => s.Replace("[", "[lb]");
    public static string Heading(string s) => $"[font=res://fonts/Marcellus-Regular.ttf][font_size=26][color=#{GoldDark.ToHtml(false)}]{Esc(s)}[/color][/font_size][/font]";
}

/// <summary>Bandeau bleu nuit semé d'étoiles à cinq branches, comme les plafonds des tombes royales.</summary>
public partial class StarryPanel : Control
{
    public override void _Ready()
    {
        ClipContents = true;
        Resized += QueueRedraw;
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), KnowledgeTheme.Night);
        const float step = 34;
        for (int row = 0; row * step < Size.Y + step; row++)
            for (int col = 0; col * step < Size.X + step; col++)
            {
                var c = new Vector2(col * step + (row % 2) * step / 2, row * step + step / 2);
                for (int k = 0; k < 5; k++)
                    DrawLine(c, c + Vector2.Up.Rotated(k * Mathf.Tau / 5) * 6.5f, new Color(KnowledgeTheme.Gold, 0.28f), 2f);
            }
        DrawRect(new Rect2(0, Size.Y - 3, Size.X, 3), KnowledgeTheme.Gold);
    }
}
