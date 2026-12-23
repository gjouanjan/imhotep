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
        var stack = new VBoxContainer { Theme = WoodStyle.Theme, AnchorTop = 0.5f, AnchorBottom = 0.5f, GrowVertical = Control.GrowDirection.Both, OffsetTop = -14, OffsetBottom = -14, MouseFilter = Control.MouseFilterEnum.Ignore };
        stack.AddThemeConstantOverride("separation", -5);
        HudFrame.On(this).AddChild(stack);
        stack.AddChild(Cap());
        var body = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin };
        body.AddThemeStyleboxOverride("panel", WoodStyle.Piece("corps_gauche", 7, 0, new Vector4(0, 5, 7, 5)));
        stack.AddChild(body);
        stack.AddChild(Cap());
        _column = new VBoxContainer();
        _column.AddThemeConstantOverride("separation", 0);
        body.AddChild(_column);
        stack.MoveChild(body, 0); // les bandes passent devant le bois
        stack.MoveChild(body, 1);
    }

    /// <summary>Bande de frise terminée par un angle, qui dépasse un peu du bois.</summary>
    private static Control Cap()
    {
        var row = new HBoxContainer { ZIndex = 1 };
        row.AddThemeConstantOverride("separation", 0);
        row.AddChild(SiteDock.Band(86));
        row.AddChild(SiteDock.Corner());
        return row;
    }

    /// <summary>Colonne de cette scène, créée au premier onglet.</summary>
    public static SideTabs Of(Node scene)
    {
        if (scene.GetNodeOrNull<SideTabs>(NodeName) is { } tabs) return tabs;
        tabs = new SideTabs();
        scene.AddChild(tabs);
        return tabs;
    }

    /// <param name="icon">Icône de assets/habillage/icones, ou sprite du jeu.</param>
    public Button Add(int order, string icon, string text, string tip, Action pressed)
    {
        bool twoLines = text.Contains('\n');
        var b = new Button { CustomMinimumSize = new Vector2(101, twoLines ? 88 : 76), FocusMode = Control.FocusModeEnum.None, TooltipText = tip, ToggleMode = true, MouseDefaultCursorShape = Control.CursorShape.PointingHand };
        var quiet = new StyleBoxFlat { BgColor = Colors.Transparent, BorderColor = new Color("3f2212"), BorderWidthBottom = 1 };
        var hover = new StyleBoxFlat { BgColor = new Color("f0b860", 0.14f), BorderColor = new Color("3f2212"), BorderWidthBottom = 1 };
        var chosen = new StyleBoxTexture { Texture = WoodStyle.Art("onglet_actif") };
        b.AddThemeStyleboxOverride("normal", quiet);
        b.AddThemeStyleboxOverride("hover", hover);
        b.AddThemeStyleboxOverride("pressed", chosen);
        b.AddThemeStyleboxOverride("hover_pressed", chosen);
        var box = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
        box.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        box.AddThemeConstantOverride("separation", 2);
        b.AddChild(box);
        box.AddChild(WoodStyle.Picture(icon, new Vector2(60, 42)));
        var l = new Label { Text = WoodStyle.Caps(text), HorizontalAlignment = HorizontalAlignment.Center };
        l.AddThemeFontOverride("font", WoodStyle.Heading);
        l.AddThemeFontSizeOverride("font_size", 14);
        l.AddThemeConstantOverride("line_spacing", -3);
        l.AddThemeColorOverride("font_shadow_color", WoodStyle.Dark);
        box.AddChild(l);
        // L'onglet choisi est celui dont le contenu est affiché : c'est la scène qui le dit (voir Select).
        b.Pressed += () => { b.SetPressedNoSignal(false); pressed(); };
        _tabs.Add((order, b));
        Tutorial.Mark(b, "onglet:" + text.ToLowerInvariant().Replace('\n', ' '));
        _column.AddChild(b);
        int k = 0;
        foreach (var (_, tab) in _tabs.OrderBy(t => t.Order)) _column.MoveChild(tab, k++);
        return b;
    }

    /// <summary>Onglets du panneau du bas : une page chacun ; revenir sur la page affichée cache le panneau.</summary>
    public void AddPages(SiteDock dock, params (int Order, string Icon, string Text, string Tip, string Page)[] pages)
    {
        var tabs = new List<(Button Tab, string Page)>();
        foreach (var (order, icon, text, tip, page) in pages) tabs.Add((Add(order, icon, text, tip, () => dock.Toggle(page)), page));
        void Mark() { foreach (var (tab, page) in tabs) tab.SetPressedNoSignal(dock.Shown == page); }
        dock.Changed += Mark;
        // Une nouvelle partie chargée refait le panneau : ses onglets partent avec lui.
        dock.TreeExiting += () => { foreach (var (tab, _) in tabs) { _tabs.RemoveAll(t => t.Tab == tab); tab.QueueFree(); } };
        Mark();
    }
}
