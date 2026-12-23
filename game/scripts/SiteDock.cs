using Godot;
using Imhotep.Simulation.Agents;

namespace Imhotep.Game;

/// <summary>
/// Panneau du bas d'un chantier, d'après le rendu de référence : titre dans la frise, vignette du monument, puis une page
/// par onglet (construction, logistique, ouvriers) et le défi du moment à droite.
/// </summary>
public partial class SiteDock : VBoxContainer
{
    /// <summary>Hauteur prise en bas de l'écran, dans <see cref="HudFrame"/>.</summary>
    public const int Tall = 172;
    private const int PageHeight = 116;

    private readonly Label _title;
    private readonly HBoxContainer _body;
    private readonly Control _stack;
    private readonly Dictionary<string, HBoxContainer> _pages = new();
    private readonly Label _challenge, _challengeText;

    /// <summary>Page affichée, vide si le panneau est caché.</summary>
    public string Shown { get; private set; } = "";
    private string _last = "";
    public event Action? Changed;

    public SiteDock()
    {
        Theme = WoodStyle.Theme;
        (AnchorLeft, AnchorRight, AnchorTop, AnchorBottom) = (0.5f, 0.5f, 1, 1);
        (GrowHorizontal, GrowVertical) = (GrowDirection.Both, GrowDirection.Begin);
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeConstantOverride("separation", -4);
        Tutorial.Mark(this, "panneau");

        var head = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, ZIndex = 1 };
        head.AddThemeConstantOverride("separation", 0);
        AddChild(head);
        head.AddChild(Corner());
        head.AddChild(Band());
        head.AddChild(End(false));
        var plate = new PanelContainer();
        plate.AddThemeStyleboxOverride("panel", WoodStyle.Piece("titre", 0, 5, new Vector4(12, 4, 12, 4)));
        head.AddChild(plate);
        _title = WoodStyle.Caption(plate, "", 20);
        _title.AddThemeColorOverride("font_color", WoodStyle.Text);
        _title.VerticalAlignment = VerticalAlignment.Center;
        head.AddChild(End(true));
        head.AddChild(Band());
        head.AddChild(Corner());

        var margin = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        margin.AddThemeConstantOverride("margin_left", 7);
        margin.AddThemeConstantOverride("margin_right", 7);
        AddChild(margin);
        var wood = new PanelContainer();
        wood.AddThemeStyleboxOverride("panel", WoodStyle.Piece("corps", 7, 0, new Vector4(16, 11, 16, 10)));
        margin.AddChild(wood);
        _body = new HBoxContainer();
        _body.AddThemeConstantOverride("separation", 14);
        wood.AddChild(_body);

        _stack = new HBoxContainer { CustomMinimumSize = new Vector2(612, PageHeight), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _body.AddChild(_stack);
        _body.AddChild(new VSeparator());
        var box = new PanelContainer { CustomMinimumSize = new Vector2(220, 0), MouseFilter = MouseFilterEnum.Stop };
        box.AddThemeStyleboxOverride("panel", WoodStyle.Pill(12, 6));
        _body.AddChild(box);
        Tutorial.Mark(box, "defi");
        var lines = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        lines.AddThemeConstantOverride("separation", 4);
        box.AddChild(lines);
        _challenge = TombUi.Label(lines, 18, "", true);
        _challenge.AddThemeFontOverride("font", WoodStyle.Heading);
        _challenge.AddThemeConstantOverride("line_spacing", -2);
        _challenge.HorizontalAlignment = HorizontalAlignment.Center;
        lines.AddChild(new HSeparator());
        _challengeText = TombUi.Label(lines, 15, "", true, TombUi.Soft);
        _challengeText.AddThemeConstantOverride("line_spacing", -1);
        _challengeText.HorizontalAlignment = HorizontalAlignment.Center;
        _challengeText.SizeFlagsVertical = SizeFlags.ExpandFill;
        _challengeText.MaxLinesVisible = 4;
        _challengeText.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
    }

    /// <summary>Bande de frise turquoise ; sans largeur, elle prend la place libre.</summary>
    public static Control Band(int width = 0) => new TextureRect
    {
        Texture = WoodStyle.Art("bande"), StretchMode = TextureRect.StretchModeEnum.Tile, CustomMinimumSize = new Vector2(width, 25), SizeFlagsVertical = SizeFlags.ShrinkEnd,
        SizeFlagsHorizontal = width == 0 ? SizeFlags.ExpandFill : SizeFlags.Fill, MouseFilter = MouseFilterEnum.Ignore,
    };

    public static Control Corner() => new TextureRect { Texture = WoodStyle.Art("coin"), SizeFlagsVertical = SizeFlags.ShrinkEnd, MouseFilter = MouseFilterEnum.Ignore };
    private static Control End(bool right) => new TextureRect { Texture = WoodStyle.Art("embout"), FlipH = right, SizeFlagsVertical = SizeFlags.ShrinkEnd, MouseFilter = MouseFilterEnum.Ignore };

    /// <summary>Vignette du monument, sur papyrus.</summary>
    public void SetPicture(string monumentId)
    {
        string own = $"res://assets/habillage/tableaux/{monumentId}.png";
        var frame = new PanelContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        frame.AddThemeStyleboxOverride("panel", MapStyle.Box(new Color("dcc08c"), new Color("3a2012"), 2, 2));
        frame.AddChild(new TextureRect
        {
            Texture = ResourceLoader.Exists(own) ? GD.Load<Texture2D>(own) : MapStyle.MonumentPicture(monumentId) ?? WoodStyle.Art("papyrus"), CustomMinimumSize = new Vector2(122, 108),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, TextureFilter = TextureFilterEnum.LinearWithMipmaps, MouseFilter = MouseFilterEnum.Ignore,
        });
        _body.AddChild(frame);
        _body.MoveChild(frame, 0);
    }

    /// <summary>Page d'un onglet ; la première créée est affichée.</summary>
    public HBoxContainer Page(string name)
    {
        var page = new HBoxContainer { Visible = _pages.Count == 0, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        page.AddThemeConstantOverride("separation", 14);
        _stack.AddChild(page);
        _pages[name] = page;
        if (_pages.Count == 1) Shown = _last = name;
        return page;
    }

    public void Toggle(string page) => Show(Shown == page ? "" : page);

    /// <summary>Affiche une page, ou cache le panneau si le nom est vide.</summary>
    public void Show(string page)
    {
        Shown = page;
        Visible = page.Length > 0;
        if (Visible) { _last = page; foreach (var (name, box) in _pages) box.Visible = name == page; }
        Changed?.Invoke();
    }

    /// <summary>Cache le panneau, ou rouvre la dernière page vue.</summary>
    public void ToggleLast() => Show(Shown.Length > 0 ? "" : _last);

    public void SetTitle(string text) { text = WoodStyle.Caps(text); if (_title.Text != text) _title.Text = text; }

    /// <summary>Premier blocage du chantier, « titre : explication » ; sans blocage, l'étape en cours.</summary>
    public void SetChallenge(IReadOnlyList<string> problems, string calmTitle, string calmText)
    {
        string title = calmTitle, text = calmText;
        if (problems.Count > 0)
        {
            var parts = problems[0].TrimEnd('.').Split(" : ", 2);
            title = parts.Length > 1 ? $"Défi : {parts[0]}" : "Défi";
            text = parts.Length > 1 ? $"{char.ToUpper(parts[1][0])}{parts[1][1..]}." : problems[0];
            if (problems.Count > 1) text += $"\n(+{problems.Count - 1} autre{(problems.Count > 2 ? "s" : "")})";
        }
        if (_challenge.Text == title && _challengeText.Text == text) return;
        (_challenge.Text, _challengeText.Text) = (title, text);
        _challengeText.AddThemeColorOverride("font_color", problems.Count > 0 ? TombUi.Alert : TombUi.Soft);
        _challenge.GetParent().GetParent<Control>().TooltipText = problems.Count > 0 ? string.Join("\n", problems) : "";
    }

    // ------------------------------------------------------------------ pièces des pages

    public static VBoxContainer Column(HBoxContainer page, string title, int width = 0)
    {
        if (page.GetChildCount() > 0) page.AddChild(new VSeparator());
        var box = new VBoxContainer { CustomMinimumSize = new Vector2(width, 0), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        box.AddThemeConstantOverride("separation", 5);
        page.AddChild(box);
        WoodStyle.Caption(box, title, 17);
        return box;
    }

    /// <summary>Jauge à icône ; la valeur s'écrit à droite, dans un creux.</summary>
    public static (ProgressBar Bar, Label Value) Gauge(Control parent, string icon, string color, string tip)
    {
        var row = new HBoxContainer { TooltipText = tip, MouseFilter = MouseFilterEnum.Stop };
        row.AddThemeConstantOverride("separation", 7);
        parent.AddChild(row);
        row.AddChild(WoodStyle.Picture(icon, new Vector2(24, 24)));
        var p = new ProgressBar { MinValue = 0, MaxValue = 1, Step = 0.001, ShowPercentage = false, CustomMinimumSize = new Vector2(104, 18), SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
        p.AddThemeStyleboxOverride("background", MapStyle.Box(new Color("38200f"), WoodStyle.Border, 2, 0));
        var fill = new StyleBoxTexture { Texture = WoodStyle.Art($"jauge_{color}") };
        fill.SetExpandMarginAll(-3);
        p.AddThemeStyleboxOverride("fill", fill);
        row.AddChild(p);
        var value = TopBar.Value(row, "", 76, 16);
        value.TooltipText = tip;
        return (p, value);
    }

    /// <summary>Ligne « icône, nom, valeur ».</summary>
    public static Label Entry(Control parent, string icon, string name, int width = 96)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 7);
        parent.AddChild(row);
        if (icon.Length > 0) row.AddChild(WoodStyle.Picture(icon, new Vector2(26, 24)));
        var l = TombUi.Label(row, 16, name);
        l.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        l.ClipText = true;
        l.TooltipText = name;
        l.MouseFilter = MouseFilterEnum.Stop;
        return TopBar.Value(row, "", width, 16);
    }

    /// <summary>Réglage d'un métier : visage, moins, curseur, plus et effectif.</summary>
    public sealed class Crew
    {
        private readonly HSlider _slider;
        private readonly Label _count;
        private bool _dragging;
        private int _shown = -1;

        /// <param name="set">Reçoit l'effectif voulu.</param>
        public Crew(Control parent, Role role, string name, bool named, Action<int> set)
        {
            var row = new HBoxContainer { TooltipText = name, MouseFilter = MouseFilterEnum.Stop };
            row.AddThemeConstantOverride("separation", 6);
            parent.AddChild(row);
            // Survol : à quoi sert ce métier. Clic : sa fiche, dans le guide.
            var face = TombUi.Face(row, role, 28, 23).GetParent<Control>();
            bool tomb = parent.GetTree()?.CurrentScene is TombScene;
            var trade = Tutorial.Book.Trades[Tutorial.TradeOf(role, tomb)];
            (face.TooltipText, face.MouseDefaultCursorShape) = ($"{trade.Name}\n{trade.Purpose}\n{trade.When}\nClic : tous les métiers", CursorShape.PointingHand);
            face.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) GuideScreen.Open(face.GetTree(), tomb ? "metiers_tombe" : "metiers"); };
            if (named) { var l = TombUi.Label(row, 15, name); l.CustomMinimumSize = new Vector2(96, 0); l.ClipText = true; }
            TombUi.Step(row, "−", $"{name} : un de moins", () => set(_shown - 1));
            _slider = new HSlider { MinValue = 0, Step = 1, CustomMinimumSize = new Vector2(named ? 56 : 84, 24), SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter, FocusMode = FocusModeEnum.None, TooltipText = name, Scrollable = false };
            _slider.DragStarted += () => _dragging = true;
            _slider.DragEnded += _ => { _dragging = false; set((int)_slider.Value); };
            _slider.ValueChanged += v => _count!.Text = ((int)v).ToString();
            row.AddChild(_slider);
            TombUi.Step(row, "+", $"{name} : un de plus", () => set(_shown + 1));
            _count = TopBar.Value(row, "", 40, 16);
            _count.TooltipText = name;
        }

        public void Update(int count, int max, string tip)
        {
            _count.TooltipText = tip;
            _shown = count;
            if (_dragging) return;
            _slider.MaxValue = Math.Max(1, max);
            _slider.SetValueNoSignal(count);
            _count.Text = count.ToString();
        }
    }
}
