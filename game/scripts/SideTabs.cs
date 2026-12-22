using Godot;

namespace Imhotep.Game;

/// <summary>Colonne d'onglets à gauche d'un chantier. Chaque partie du jeu y ajoute le sien : elles n'ont pas à se connaître.</summary>
public partial class SideTabs : CanvasLayer
{
    private const string NodeName = "Onglets";
    private readonly VBoxContainer _column;
    private readonly List<(int Order, Button Tab)> _tabs = new();

    public SideTabs()
    {
        Name = NodeName;
        var panel = new PanelContainer { Theme = WoodStyle.Theme, AnchorTop = 0.5f, AnchorBottom = 0.5f, GrowVertical = Control.GrowDirection.Both, OffsetLeft = -9 };
        panel.OffsetTop = panel.OffsetBottom = -72; // centré entre la barre du haut et le panneau du bas
        panel.AddThemeStyleboxOverride("panel", WoodStyle.Panel(margin: 11));
        HudFrame.On(this).AddChild(panel);
        _column = new VBoxContainer();
        _column.AddThemeConstantOverride("separation", 3);
        panel.AddChild(_column);
    }

    /// <summary>Colonne de cette scène, créée au premier onglet.</summary>
    public static SideTabs Of(Node scene)
    {
        if (scene.GetNodeOrNull<SideTabs>(NodeName) is { } tabs) return tabs;
        tabs = new SideTabs();
        scene.AddChild(tabs);
        return tabs;
    }

    public Button Add(int order, string sprite, string text, string tip, Action pressed)
    {
        var b = new Button { CustomMinimumSize = new Vector2(98, 72), FocusMode = Control.FocusModeEnum.None, TooltipText = tip };
        var quiet = new StyleBoxFlat { BgColor = new Color(WoodStyle.Dark, 0.32f) };
        quiet.SetCornerRadiusAll(4);
        b.AddThemeStyleboxOverride("normal", quiet);
        var box = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
        box.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        box.AddThemeConstantOverride("separation", 1);
        b.AddChild(box);
        box.AddChild(WoodStyle.Icon(sprite, new Vector2(60, 42)));
        var l = new Label { Text = WoodStyle.Caps(text), HorizontalAlignment = HorizontalAlignment.Center };
        l.AddThemeFontOverride("font", WoodStyle.Heading);
        l.AddThemeFontSizeOverride("font_size", 14);
        box.AddChild(l);
        b.Pressed += pressed;
        _tabs.Add((order, b));
        _column.AddChild(b);
        int k = 0;
        foreach (var (_, tab) in _tabs.OrderBy(t => t.Order)) _column.MoveChild(tab, k++);
        return b;
    }
}
