using Godot;
using Imhotep.Simulation.Agents;

namespace Imhotep.Game;

/// <summary>Éléments d'interface communs aux chantiers de pierre et aux tombes, au style de la carte (papyrus, encre et or).</summary>
internal static class TombUi
{
    public static readonly Color Ink = MapStyle.Text, Alert = new("8a2e12"), Soft = MapStyle.Faded;
    /// <summary>Largeur utile d'un panneau latéral.</summary>
    public const int Inner = 320;

    public static PanelContainer Panel()
    {
        var p = new PanelContainer { Theme = MapStyle.Theme };
        p.AddThemeStyleboxOverride("panel", MapStyle.Box(MapStyle.Papyrus, MapStyle.Ink, 2, 12));
        return p;
    }

    /// <summary>Panneau latéral en rouleau de papyrus.</summary>
    public static PanelContainer Scroll()
    {
        var p = new PanelContainer { Theme = MapStyle.Theme };
        p.AddThemeStyleboxOverride("panel", MapStyle.Framed("rouleau", 40, 44, 40, 46, 44));
        return p;
    }

    public static Label Title(Control parent, string text)
    {
        var l = Label(parent, 28, text, true);
        l.AddThemeColorOverride("font_color", new Color("7a2d14"));
        return l;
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
        frame.AddThemeStyleboxOverride("panel", MapStyle.Box(new Color("d2b98c"), MapStyle.Ink, 2, 2));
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
        var p = new ProgressBar { MinValue = 0, MaxValue = 1, Step = 0.001, CustomMinimumSize = new Vector2(0, 20) };
        p.AddThemeStyleboxOverride("background", MapStyle.Box(new Color("cdbd9f"), MapStyle.Ink, 2, 0));
        p.AddThemeStyleboxOverride("fill", MapStyle.Box(MapStyle.Gold, MapStyle.Ink, 2, 0));
        p.AddThemeColorOverride("font_color", Ink);
        p.AddThemeFontSizeOverride("font_size", 18);
        parent.AddChild(p);
        return p;
    }

    public static Label Label(Control parent, int size, string text = "", bool wrap = false, Color? color = null)
    {
        var l = new Label { Text = text };
        l.AddThemeColorOverride("font_color", color ?? Ink);
        l.AddThemeFontSizeOverride("font_size", size);
        if (wrap) { l.AutowrapMode = TextServer.AutowrapMode.WordSmart; l.CustomMinimumSize = new Vector2(Inner, 0); }
        parent.AddChild(l);
        return l;
    }

    public static Button Button(Control parent, string text, Action pressed, int size = 18)
    {
        var b = new Button { Text = text, FocusMode = Control.FocusModeEnum.None };
        b.AddThemeFontSizeOverride("font_size", size);
        b.Pressed += pressed;
        parent.AddChild(b);
        return b;
    }
}
