using Godot;
using Imhotep.Simulation.Agents;

namespace Imhotep.Game;

/// <summary>Éléments d'interface communs aux chantiers de pierre et aux tombes : bois, or et turquoise.</summary>
internal static class TombUi
{
    public static readonly Color Ink = WoodStyle.Text, Alert = WoodStyle.Alert, Soft = WoodStyle.Soft;
    /// <summary>Écart entre le bord de l'écran et les panneaux.</summary>
    public const int Edge = 10;

    public static PanelContainer Panel()
    {
        var p = new PanelContainer { Theme = WoodStyle.Theme };
        p.AddThemeStyleboxOverride("panel", WoodStyle.Panel());
        return p;
    }

    /// <summary>Grand panneau du bas, à frise turquoise ; ses colonnes sont séparées par un filet.</summary>
    public static PanelContainer Dock(Control layer, out HBoxContainer columns)
    {
        var p = new PanelContainer { Theme = WoodStyle.Theme, AnchorLeft = 0.5f, AnchorRight = 0.5f, AnchorTop = 1, AnchorBottom = 1, GrowHorizontal = Control.GrowDirection.Both, GrowVertical = Control.GrowDirection.Begin };
        p.OffsetBottom = 9; // le bord bas sort de l'écran
        p.AddThemeStyleboxOverride("panel", WoodStyle.Panel(true, 20));
        layer.AddChild(p);
        columns = new HBoxContainer();
        columns.AddThemeConstantOverride("separation", 18);
        p.AddChild(columns);
        return p;
    }

    public static VBoxContainer Column(HBoxContainer columns, string title, int width)
    {
        if (columns.GetChildCount() > 0) columns.AddChild(new VSeparator());
        var box = new VBoxContainer { CustomMinimumSize = new Vector2(width, 0) };
        box.AddThemeConstantOverride("separation", 5);
        columns.AddChild(box);
        WoodStyle.Caption(box, title);
        return box;
    }

    public static PanelContainer Banner(Control layer, out Label text)
    {
        var p = new PanelContainer { Theme = WoodStyle.Theme, AnchorLeft = 0.5f, AnchorRight = 0.5f, OffsetTop = 100, OffsetBottom = 100, GrowHorizontal = Control.GrowDirection.Both, Visible = false };
        p.AddThemeStyleboxOverride("panel", WoodStyle.Panel(true, 24));
        text = Label(p, 25);
        text.HorizontalAlignment = HorizontalAlignment.Center;
        text.CustomMinimumSize = new Vector2(620, 0);
        text.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        layer.AddChild(p);
        return p;
    }

    /// <summary>Range une fiche à droite, juste au-dessus du panneau du bas.</summary>
    public static void AboveDock(Control card, float dockTop)
    {
        card.AnchorLeft = card.AnchorRight = 1;
        card.AnchorTop = card.AnchorBottom = 0;
        card.GrowHorizontal = Control.GrowDirection.Begin;
        card.GrowVertical = Control.GrowDirection.Begin;
        card.OffsetLeft = card.OffsetRight = -Edge;
        if (card.OffsetTop != dockTop - Edge) card.OffsetTop = card.OffsetBottom = dockTop - Edge;
    }

    /// <summary>Visage du métier, repris de la planche des personnages.</summary>
    public static TextureRect Face(Control parent, Role role)
    {
        var c = SpriteBank.Get("buste_" + role switch
        {
            Role.Quarryman or Role.WallDresser => "tailleur", Role.Hauler => "tireur", Role.Mason => "sculpteur", Role.RampBuilder or Role.RubblePorter => "porteur",
            Role.Digger => "excavateur", Role.Plasterer => "artisan_deir", Role.Painter => "peintre", _ => "ouvrier",
        });
        const int w = 40, h = 32;
        float scale = role == Role.Plasterer ? 2 : 1; // buste dessiné deux fois plus grand
        var region = new Rect2(c.Region.Position + new Vector2(Mathf.Floor(c.Region.Size.X / 2 - w * scale / 2), 0), new Vector2(w, h) * scale).Intersection(c.Region);
        var frame = new PanelContainer { CustomMinimumSize = new Vector2(w + 4, h + 4) };
        frame.AddThemeStyleboxOverride("panel", MapStyle.Box(new Color("d2b98c"), WoodStyle.Border, 2, 2));
        parent.AddChild(frame);
        var face = new TextureRect
        {
            Texture = new AtlasTexture { Atlas = SpriteBank.Atlas, Region = region }, CustomMinimumSize = new Vector2(w, h), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps, MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        frame.AddChild(face);
        return face;
    }

    public static ProgressBar Progress(Control parent)
    {
        var p = new ProgressBar { MinValue = 0, MaxValue = 1, Step = 0.001, CustomMinimumSize = new Vector2(0, 22) };
        p.AddThemeStyleboxOverride("background", MapStyle.Box(new Color("2a170b"), WoodStyle.Border, 2, 0));
        var fill = MapStyle.Box(new Color("d79a34"), new Color("f4c65a"), 0, 0);
        fill.BorderWidthTop = 4;
        fill.SetExpandMarginAll(-2);
        p.AddThemeStyleboxOverride("fill", fill);
        p.AddThemeFontOverride("font", WoodStyle.Heading);
        p.AddThemeColorOverride("font_color", new Color("fff6df"));
        p.AddThemeColorOverride("font_outline_color", WoodStyle.Dark);
        p.AddThemeConstantOverride("outline_size", 5);
        p.AddThemeFontSizeOverride("font_size", 16);
        parent.AddChild(p);
        return p;
    }

    public static Label Label(Control parent, int size, string text = "", bool wrap = false, Color? color = null)
    {
        var l = new Label { Text = text };
        l.AddThemeColorOverride("font_color", color ?? Ink);
        l.AddThemeFontSizeOverride("font_size", size);
        if (wrap) { l.AutowrapMode = TextServer.AutowrapMode.WordSmart; }
        parent.AddChild(l);
        return l;
    }

    public static Button Button(Control parent, string text, Action pressed, int size = 18)
    {
        var b = new Button { Text = text, FocusMode = Control.FocusModeEnum.None };
        b.AddThemeFontSizeOverride("font_size", size);
        b.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
        b.Pressed += pressed;
        parent.AddChild(b);
        return b;
    }

    /// <summary>Petit bouton carré « − » ou « + » d'une ligne de métier.</summary>
    public static Button Step(Control parent, string sign, string tip, Action pressed)
    {
        var b = Button(parent, sign, pressed, 17);
        foreach (var s in new[] { "normal", "hover", "pressed" }) b.AddThemeStyleboxOverride(s, WoodStyle.Plate(s switch { "normal" => "bouton", "hover" => "bouton_survol", _ => "bouton_appuye" }, 0, 0));
        b.CustomMinimumSize = new Vector2(28, 28);
        b.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        b.TooltipText = tip;
        return b;
    }
}
