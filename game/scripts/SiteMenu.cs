using Godot;

namespace Imhotep.Game;

/// <summary>Menu d'un chantier, ouvert par la roue dentée ou Échap ; le chantier s'arrête tant qu'il est ouvert. Chaque partie du jeu y ajoute ses actions.</summary>
public partial class SiteMenu : CanvasLayer
{
    private const string NodeName = "Menu";
    private readonly List<(int Order, string Text, Action Pressed)> _entries = new();
    private Control? _panel;

    public SiteMenu() => (Name, Layer, ProcessMode) = (NodeName, 60, ProcessModeEnum.Always);

    public static SiteMenu Of(Node scene)
    {
        if (scene.GetNodeOrNull<SiteMenu>(NodeName) is { } menu) return menu;
        menu = new SiteMenu();
        scene.AddChild(menu);
        return menu;
    }

    public void Add(int order, string text, Action pressed) => _entries.Add((order, text, pressed));

    public void Toggle()
    {
        if (_panel != null) { Close(); return; }
        var box = Open("Menu", 300);
        Entry(box, "Reprendre", Close, true).GrabFocus();
        foreach (var (_, text, pressed) in _entries.OrderBy(e => e.Order)) Entry(box, text, () => { Close(); pressed(); });
        Entry(box, "Réglages", () =>
        {
            var settings = Open("Réglages", 620);
            GameSettings.Fill(settings);
            Entry(settings, "Retour", () => { Close(); Toggle(); }, true).GrabFocus();
        });
    }

    private VBoxContainer Open(string title, int width)
    {
        Close();
        _panel = new Control { Theme = WoodStyle.Theme, MouseFilter = Control.MouseFilterEnum.Stop };
        _panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_panel);
        GetTree().Paused = true;
        var veil = new ColorRect { Color = new Color("140a04", 0.45f), MouseFilter = Control.MouseFilterEnum.Ignore };
        veil.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _panel.AddChild(veil);
        var hud = new HudFrame();
        _panel.AddChild(hud);
        var center = new CenterContainer();
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        hud.AddChild(center);
        var frame = new PanelContainer();
        frame.AddThemeStyleboxOverride("panel", WoodStyle.Panel(true, 28));
        center.AddChild(frame);
        var box = new VBoxContainer { CustomMinimumSize = new Vector2(width, 0) };
        box.AddThemeConstantOverride("separation", 10);
        frame.AddChild(box);
        WoodStyle.Caption(box, title, 28).HorizontalAlignment = HorizontalAlignment.Center;
        return box;
    }

    private static Button Entry(Control parent, string text, Action pressed, bool primary = false)
    {
        var b = WoodStyle.Carve(new Button { Text = text }, primary, 18, 8);
        b.AddThemeFontSizeOverride("font_size", 20);
        b.Pressed += pressed;
        parent.AddChild(b);
        return b;
    }

    private void Close()
    {
        if (_panel == null) return;
        _panel.QueueFree();
        _panel = null;
        GetTree().Paused = false;
    }

    public override void _Input(InputEvent e)
    {
        if (_panel == null || e is not InputEventKey { Pressed: true, Echo: false } key) return;
        if (key.Keycode == Key.Escape) Close();
        // Les touches du chantier dorment tant que le menu est ouvert ; Entrée, Tab et les flèches y servent.
        else if (key.Keycode is Key.Enter or Key.KpEnter or Key.Tab or Key.Up or Key.Down or Key.Left or Key.Right or Key.Space) return;
        GetViewport().SetInputAsHandled();
    }
}
