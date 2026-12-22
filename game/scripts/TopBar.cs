using Godot;

namespace Imhotep.Game;

/// <summary>Bandeau du haut d'un chantier : stocks à gauche, nom du monument au centre, temps et vitesses à droite.</summary>
public partial class TopBar : CanvasLayer
{
    public const int Height = 52;

    private readonly List<(Label Label, Func<string> Value)> _stocks = new();
    private readonly List<(Button Button, int Speed)> _speeds = new();
    private HBoxContainer _left = null!, _right = null!;
    private Label _title = null!, _place = null!, _time = null!;
    private Func<string> _clock = () => "";
    private Func<int> _speed = () => 1;
    private Action<int> _setSpeed = _ => { };
    private double _refresh;

    public TopBar()
    {
        var frame = HudFrame.On(this);
        var bar = new PanelContainer { Theme = WoodStyle.Theme, CustomMinimumSize = new Vector2(0, Height) };
        bar.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
        bar.AddThemeStyleboxOverride("panel", WoodStyle.Bar());
        frame.AddChild(bar);
        var row = new HBoxContainer();
        bar.AddChild(row);
        _left = new HBoxContainer();
        _left.AddThemeConstantOverride("separation", 22);
        row.AddChild(_left);
        row.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore });
        _right = new HBoxContainer();
        _right.AddThemeConstantOverride("separation", 4);
        row.AddChild(_right);
        _time = new Label { VerticalAlignment = VerticalAlignment.Center };
        _time.AddThemeFontOverride("font", WoodStyle.Heading);
        _time.AddThemeFontSizeOverride("font_size", 20);
        _right.AddChild(_time);
        _right.AddChild(new Control { CustomMinimumSize = new Vector2(10, 0) });

        var plaque = new PanelContainer { Theme = WoodStyle.Theme, AnchorLeft = 0.5f, AnchorRight = 0.5f, GrowHorizontal = Control.GrowDirection.Both };
        plaque.AddThemeStyleboxOverride("panel", WoodStyle.Plaque());
        frame.AddChild(plaque);
        var names = new VBoxContainer();
        names.AddThemeConstantOverride("separation", 0);
        plaque.AddChild(names);
        _title = WoodStyle.Caption(names, "", 25);
        _title.HorizontalAlignment = HorizontalAlignment.Center;
        _place = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        _place.AddThemeColorOverride("font_color", WoodStyle.Soft);
        _place.AddThemeFontSizeOverride("font_size", 16);
        names.AddChild(_place);
    }

    public void SetTitle(string name, string place) => (_title.Text, _place.Text) = (WoodStyle.Caps(name), place);

    public void AddStock(string sprite, string tip, Func<string> value)
    {
        var box = new HBoxContainer { TooltipText = tip, MouseFilter = Control.MouseFilterEnum.Stop };
        box.AddThemeConstantOverride("separation", 7);
        box.AddChild(WoodStyle.Icon(sprite, new Vector2(38, 34)));
        var l = new Label { VerticalAlignment = VerticalAlignment.Center };
        l.AddThemeFontOverride("font", WoodStyle.Heading);
        l.AddThemeFontSizeOverride("font_size", 20);
        box.AddChild(l);
        _left.AddChild(box);
        _stocks.Add((l, value));
    }

    /// <param name="speeds">Vitesses proposées, dans l'ordre des touches 1, 2, 3... La pause est ajoutée d'office.</param>
    public void SetClock(Func<string> clock, int[] speeds, Func<int> get, Action<int> set)
    {
        (_clock, _speed, _setSpeed) = (clock, get, set);
        foreach (int s in speeds.Prepend(0))
        {
            int speed = s;
            var b = new Button { Text = s == 0 ? "II" : $"×{s}", FocusMode = Control.FocusModeEnum.None, ToggleMode = true, CustomMinimumSize = new Vector2(44, 34), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
            b.AddThemeFontSizeOverride("font_size", 18);
            b.TooltipText = s == 0 ? "Pause (Espace)" : $"Vitesse ×{s} (touche {Array.IndexOf(speeds, s) + 1})";
            b.Pressed += () => { _setSpeed(speed); Mark(); };
            _right.AddChild(b);
            _speeds.Add((b, s));
        }
    }

    private void Mark()
    {
        int now = _speed();
        foreach (var (b, s) in _speeds) b.SetPressedNoSignal(s == now);
    }

    public override void _Process(double delta)
    {
        if ((_refresh -= delta) > 0) return;
        _refresh = 0.2;
        Mark();
        _time.Text = _clock();
        foreach (var (l, v) in _stocks) l.Text = v();
    }

    /// <summary>Temps de jeu, « 12 min 40 s » ou « 1 h 05 min ».</summary>
    public static string Duration(float seconds)
    {
        int s = (int)seconds;
        return s >= 3600 ? $"{s / 3600} h {s / 60 % 60:00} min" : $"{s / 60} min {s % 60:00} s";
    }
}
