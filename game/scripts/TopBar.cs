using Godot;

namespace Imhotep.Game;

/// <summary>
/// Bandeau du haut d'un chantier, d'après le rendu de référence : stocks en pastilles à gauche, plaque « IMHOTEP » au centre,
/// boutons de temps, durée, frise du temps et menu à droite.
/// </summary>
public partial class TopBar : CanvasLayer
{
    public const int Height = 46;

    private readonly List<(Label Label, string Tip, Func<string> More)> _tips = new();
    private readonly List<(Label Label, Func<string> Value)> _stocks = new();
    private readonly HBoxContainer _left, _right;
    private readonly Label _reign, _time;
    private readonly Button _slower, _play, _faster, _fastest;
    private int[] _speeds = { 1 };
    private Func<string> _clock = () => "";
    private Func<int> _speed = () => 1;
    private Action<int> _setSpeed = _ => { };
    private int _resume = 1;
    private double _refresh;

    /// <summary>Boutons « frise du temps » et « menu », branchés par la scène.</summary>
    public Action? Timeline, Menu;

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
        _left.AddThemeConstantOverride("separation", 5);
        row.AddChild(_left);
        Tutorial.Mark(_left, "stocks");
        row.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore });
        _right = new HBoxContainer();
        _right.AddThemeConstantOverride("separation", 5);
        row.AddChild(_right);

        _slower = WoodStyle.Sign("lent", "Ralentir", () => Step(-1), 32, "");
        _play = WoodStyle.Sign("pause", "", () => Set(_speed() == 0 ? _resume : 0), 34);
        _faster = WoodStyle.Sign("vite", "Accélérer", () => Step(1), 32, "");
        _fastest = WoodStyle.Sign("tres_vite", "", () => Set(_speeds[^1]), 34, "");
        foreach (var b in new[] { _slower, _play, _faster, _fastest }) _right.AddChild(Tutorial.Mark(b, "vitesses"));
        _time = Tutorial.Mark(Value(_right, "", 150), "vitesses");
        _time.TooltipText = "Vitesse et durée du chantier";
        _right.AddChild(new VSeparator { CustomMinimumSize = new Vector2(12, 0) });
        _right.AddChild(WoodStyle.Sign("calendrier", "Frise du temps", () => Timeline?.Invoke(), 36, "turquoise"));
        _right.AddChild(WoodStyle.Sign("rouage", "Menu", () => Menu?.Invoke(), 36));

        var plaque = new TextureRect
        {
            Theme = WoodStyle.Theme, Texture = WoodStyle.Art("plaque"), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, AnchorLeft = 0.5f, AnchorRight = 0.5f,
            OffsetLeft = -176, OffsetRight = 176, OffsetBottom = 64, TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps, MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        frame.AddChild(plaque);
        var name = Centered(plaque, "IMHOTEP", 2, 34, 29, new Color("f3dba6"));
        name.AddThemeFontOverride("font", new FontVariation { BaseFont = WoodStyle.Serif, VariationEmbolden = 0.9f });
        _reign = Centered(plaque, "", 34, 24, 17, WoodStyle.Text);
    }

    private static Label Centered(Control parent, string text, float y, float h, int size, Color color)
    {
        var l = new Label { Text = text, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, AnchorRight = 1, OffsetTop = y, OffsetBottom = y + h };
        l.AddThemeFontOverride("font", WoodStyle.Heading);
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", color);
        l.AddThemeColorOverride("font_shadow_color", WoodStyle.Dark);
        l.AddThemeConstantOverride("shadow_offset_x", 0);
        l.AddThemeConstantOverride("shadow_offset_y", 2);
        parent.AddChild(l);
        return l;
    }

    /// <summary>Valeur dans un creux sombre.</summary>
    public static Label Value(Control parent, string icon, int width = 0, int size = 18)
    {
        var pill = new PanelContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, CustomMinimumSize = new Vector2(width, 0) };
        pill.AddThemeStyleboxOverride("panel", WoodStyle.Pill());
        parent.AddChild(pill);
        var box = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        box.AddThemeConstantOverride("separation", 7);
        pill.AddChild(box);
        if (icon.Length > 0) box.AddChild(WoodStyle.Picture(icon, new Vector2(26, 25)));
        var l = new Label { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Stop };
        l.AddThemeFontOverride("font", WoodStyle.Heading);
        l.AddThemeFontSizeOverride("font_size", size);
        box.AddChild(l);
        return l;
    }

    /// <summary>« Vers 2560 av. J.-C. - Règne de Khéops ».</summary>
    public void SetReign(string text, string tip = "")
    {
        _reign.TooltipText = tip;
        _reign.MouseFilter = tip.Length > 0 ? Control.MouseFilterEnum.Stop : Control.MouseFilterEnum.Ignore;
        text = WoodStyle.Caps(text);
        if (_reign.Text == text) return;
        _reign.Text = text;
        // La plaque se resserre vers le bas : un long nom de règne s'écrit plus petit.
        int size = 17;
        while (size > 12 && WoodStyle.Heading.GetStringSize(_reign.Text, HorizontalAlignment.Left, -1, size).X > 272) size--;
        _reign.AddThemeFontSizeOverride("font_size", size);
    }

    /// <summary>Date et pharaon d'un monument, d'après la campagne.</summary>
    public static string Reign(string monumentId)
    {
        if (!CampaignSession.Definition.Has(monumentId)) return "";
        var m = CampaignSession.Definition.Monument(monumentId);
        return m.Pharaoh.Length == 0 ? CampaignSession.DateOf(m) : $"{CampaignSession.DateOf(m)} - {ReignOf(m.Pharaoh)}";
    }

    /// <param name="more">Suite de l'info-bulle, relue pendant la partie.</param>
    public void AddStock(string icon, string tip, Func<string> value, Func<string>? more = null)
    {
        var l = Value(_left, icon);
        l.TooltipText = tip;
        l.GetParent().GetParent<Control>().TooltipText = tip;
        _stocks.Add((l, value));
        if (more != null) _tips.Add((l, tip, more));
    }

    /// <param name="speeds">Vitesses proposées, dans l'ordre des touches 1, 2, 3...</param>
    public void SetClock(Func<string> clock, int[] speeds, Func<int> get, Action<int> set)
    {
        (_clock, _speeds, _speed, _setSpeed) = (clock, speeds, get, set);
        _fastest.TooltipText = $"Vitesse la plus rapide (×{speeds[^1]})";
    }

    /// <summary>Aide de la date (saison, durée du chantier), relue à chaque rafraîchissement.</summary>
    public Func<string>? ClockTip;

    /// <summary>« Djéser » donne « Règne de Djéser », « Aménophis » donne « Règne d'Aménophis ».</summary>
    private static string ReignOf(string pharaoh) => $"Règne {(pharaoh[0] is 'A' or 'E' or 'I' or 'O' or 'U' or 'H' or 'Â' ? "d'" : "de ")}{pharaoh}";

    /// <summary>« An 14 - Règne de Djéser », pour un chantier qui suit le calendrier.</summary>
    /// <param name="ruler">Roi dont on compte les années, si la carte en nomme plusieurs.</param>
    /// <param name="reign">Règne du chantier : passé sa dernière année, c'est le successeur que l'on compte.</param>
    public static string Reign(string monumentId, int year, Simulation.Monuments.MonumentDefinition.ReignDef? reign)
    {
        if (reign?.Judgement is not { } j) return Reign(monumentId, year, reign?.Ruler ?? "");
        var (successor, own) = reign.RulerIn(year);
        return successor.Length > 0 ? Reign(monumentId, own, successor) : Reign(monumentId, year, reign.Ruler).Replace($"An {year} -", year <= j.Expected ? $"An {year} sur {j.Expected} -" : $"An {year} -");
    }

    /// <summary>Ce que le roi attend, pour l'aide de la plaque.</summary>
    public static string Promise(int year, Simulation.Monuments.MonumentDefinition.ReignDef? reign) =>
        reign?.Judgement is not { } j ? "" : reign.RulerIn(year).Successor.Length > 0 ? $"\nLe monument était attendu pour l'an {j.Expected} du règne précédent." : $"\nLe roi attend le monument pour l'an {j.Expected}.";

    public static string Reign(string monumentId, int year, string ruler = "") =>
        ruler.Length > 0 ? $"An {year} - {ReignOf(ruler)}" : CampaignSession.Definition.Has(monumentId) && CampaignSession.Definition.Monument(monumentId).Pharaoh is { Length: > 0 } p ? $"An {year} - {ReignOf(p)}" : $"An {year}";

    /// <summary>« 4 400 », puis « 22 k » au-delà de dix mille : la pastille garde sa largeur.</summary>
    public static string Count(float n) => n >= 10000 ? $"{n / 1000:0} k" : n >= 1000 ? $"{(int)n / 1000} {(int)n % 1000:000}" : $"{(int)n}";

    private void Set(int speed) { _setSpeed(speed); Mark(); }

    private void Step(int way)
    {
        int now = _speed() == 0 ? _resume : _speed(), k = Array.FindLastIndex(_speeds, s => s <= now);
        Set(_speeds[Math.Clamp(k + way, 0, _speeds.Length - 1)]);
    }

    private void Mark()
    {
        int now = _speed();
        if (now > 0) _resume = now;
        WoodStyle.SetSign(_play, now == 0 ? "lecture" : "pause");
        _play.TooltipText = now == 0 ? "Reprendre (Espace)" : "Pause (Espace)";
        static void Dim(Button b, bool dim) { b.Disabled = dim; b.Modulate = new Color(1, 1, 1, dim ? 0.4f : 1); }
        Dim(_slower, now <= _speeds[0]);
        Dim(_faster, now >= _speeds[^1]);
        Dim(_fastest, now >= _speeds[^1]);
        _time.Text = $"{(now == 0 ? "Pause" : $"×{now}")}  /  {_clock()}";
        if (ClockTip != null) _time.TooltipText = ClockTip();
    }

    public override void _Process(double delta)
    {
        if ((_refresh -= delta) > 0) return;
        _refresh = 0.2;
        Mark();
        foreach (var (l, v) in _stocks) l.Text = v();
        foreach (var (l, tip, more) in _tips) l.TooltipText = l.GetParent().GetParent<Control>().TooltipText = tip + more();
    }

    /// <summary>Temps de jeu, « 12 min 40 s » ou « 1 h 05 min ».</summary>
    public static string Duration(double seconds)
    {
        int s = (int)seconds;
        return s >= 3600 ? $"{s / 3600} h {s / 60 % 60:00} min" : $"{s / 60} min {s % 60:00} s";
    }
}
