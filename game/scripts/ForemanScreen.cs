using Godot;
using Imhotep.Simulation.Campaign;

namespace Imhotep.Game;

/// <summary>
/// Au début d'un chantier de la campagne, le joueur choisit la maison qui le mènera. Le temps attend : le premier coup de
/// ciseau vient après. Chaque carte dit ce que la maison apporte et les monuments qu'elle a déjà bâtis avec le joueur.
/// </summary>
public partial class ForemanScreen : CanvasLayer
{
    private const int CardWidth = 292;
    private string _monument = "";
    private int _expected;
    private readonly List<string> _sworn = new();
    private bool _tomb;
    private Action<int> _setSpeed = _ => { };
    private Action<Foreman> _lead = _ => { };
    private Func<bool> _covered = () => false;
    private string _carried = "";

    /// <param name="expected">Année promise au roi, ou 0.</param>
    /// <param name="carried">Savoir-faire que les hommes apportent d'un chantier précédent, ou vide.</param>
    /// <param name="covered">Une fiche du panthéon est ouverte : le choix attend derrière.</param>
    public void Init(string monument, int expected, bool tomb, string carried, Func<bool> covered, Action<int> setSpeed, Action<Foreman> lead) => (_monument, _expected, _tomb, _carried, _covered, _setSpeed, _lead) = (monument, expected, tomb, carried, covered, setSpeed, lead);

    public override void _Ready()
    {
        Layer = 13;
        _setSpeed(0);
        var frame = HudFrame.On(this);
        var dim = new ColorRect { Color = new Color(0, 0, 0, 0.45f), AnchorRight = 1, AnchorBottom = 1, OffsetLeft = -4000, OffsetTop = -4000, OffsetRight = 4000, OffsetBottom = 4000 };
        frame.AddChild(dim);
        var panel = new PanelContainer { Theme = WoodStyle.Theme, AnchorLeft = 0.5f, AnchorRight = 0.5f, AnchorTop = 0.5f, AnchorBottom = 0.5f, GrowHorizontal = Control.GrowDirection.Both, GrowVertical = Control.GrowDirection.Both };
        panel.AddThemeStyleboxOverride("panel", WoodStyle.Panel(true, 22));
        frame.AddChild(Tutorial.Mark(panel, "contremaitre"));
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 12);
        panel.AddChild(box);
        WoodStyle.Caption(box, "Quelle maison mènera ce chantier ?", 28);
        int wide = CardWidth * CampaignSession.Foremen.Houses.Count + 14 * (CampaignSession.Foremen.Houses.Count - 1);
        Line(box, "Le métier passe de père en fils. Une maison grandit avec chaque monument que vous achevez ensemble.", TombUi.Soft, wide, 18);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 14);
        box.AddChild(row);
        foreach (var house in CampaignSession.Foremen.Houses) Card(row, house);
        Oaths(box, wide);
        if (_carried.Length > 0) Line(box, _carried, TombUi.Ink, wide, 17);
        foreach (var k in CampaignSession.Foremen.Known) Line(box, $"{KnowledgeTheme.CertaintyLabel(k.Certainty)} : {k.Text}", TombUi.Soft, wide, 14);
        Sounds.Announce("decision");
    }

    /// <summary>Serments facultatifs, à cocher avant de choisir la maison. Sans date promise, il n'y a rien à jurer.</summary>
    private void Oaths(Control box, int wide)
    {
        var offered = CampaignSession.Oaths.On(_monument, _tomb);
        if (_expected <= 0 || offered.Count == 0) return;
        Line(box, $"Un serment devant le roi, si tu le veux. Il ne vaut que pour un monument rendu au plus tard en l'an {_expected}. Tenu, il reste sur la carte ; rompu, il ne te coûte rien.", TombUi.Soft, wide, 16);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 14);
        box.AddChild(row);
        var kept = CampaignSession.Progress.OathsKept(_monument);
        foreach (var o in offered)
        {
            var column = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            column.AddThemeConstantOverride("separation", 0);
            row.AddChild(column);
            var tick = new CheckBox { Text = o.Name, FocusMode = Control.FocusModeEnum.None };
            tick.AddThemeFontSizeOverride("font_size", 18);
            tick.Toggled += on => { if (on) _sworn.Add(o.Id); else _sworn.Remove(o.Id); };
            column.AddChild(tick);
            Line(column, o.Describe(_monument, _expected) + (kept.Contains(o.Id) ? " Déjà tenu ici." : ""), TombUi.Soft, wide / offered.Count - 14, 15);
        }
    }

    private void Card(Control row, ForemanBook.HouseDef house)
    {
        var man = CampaignSession.Foremen.Send(house, _tomb, CampaignSession.Progress);
        var card = new PanelContainer { CustomMinimumSize = new Vector2(CardWidth, 0) };
        card.AddThemeStyleboxOverride("panel", MapStyle.Box(new Color("2e1b0f", 0.75f), WoodStyle.Border, 2, 14));
        row.AddChild(card);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 6);
        card.AddChild(box);
        box.AddChild(new TextureRect
        {
            Texture = Tutorial.Picture("metier_" + house.Trade), CustomMinimumSize = new Vector2(0, 130), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps, MouseFilter = Control.MouseFilterEnum.Ignore,
        });
        WoodStyle.Caption(box, man.Name, 24);
        Line(box, $"{house.Name}, {man.Rank}", TombUi.Ink, CardWidth - 28, 17);
        Line(box, house.Text, TombUi.Soft, CardWidth - 28, 16).CustomMinimumSize = new Vector2(CardWidth - 28, 72);
        box.AddChild(new HSeparator());
        foreach (var (effect, factor) in man.Effects) Line(box, Sentence(ForemanBook.Describe(effect, factor)), TombUi.Ink, CardWidth - 28, 17);
        var sites = ForemanBook.SitesOf(house, CampaignSession.Progress);
        var done = Line(box, sites.Count == 0 ? "N'a encore rien bâti avec toi." : "Avec toi : " + string.Join(", ", sites.Select(CampaignSession.NameOf)) + ".", TombUi.Soft, CardWidth - 28, 15);
        done.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        TombUi.Button(box, $"Prendre {man.Name}", () => { _lead(man with { Oaths = _sworn.ToList() }); _setSpeed(1); QueueFree(); });
    }

    private static string Sentence(string s) => char.ToUpper(s[0]) + s[1..];

    private static Label Line(Control parent, string text, Color color, int width, int size)
    {
        var l = TombUi.Label(parent, size, text, true, color);
        l.CustomMinimumSize = new Vector2(width, 0);
        return l;
    }

    /// <summary>Tant que le choix n'est pas fait, rien n'avance, même si une touche relance le temps.</summary>
    public override void _Process(double delta)
    {
        _setSpeed(0);
        Visible = !_covered();
    }

    /// <summary>Le choix d'abord : aucune touche ne traverse cet écran, sauf le menu.</summary>
    public override void _UnhandledInput(InputEvent e)
    {
        if (!Visible) return;
        if (e is InputEventKey { Pressed: true, Keycode: not (Key.Escape or Key.F10 or Key.F11) } or InputEventMouseButton { Pressed: true }) GetViewport().SetInputAsHandled();
    }

    /// <summary>« Contremaître : Ihy, Maison de la Corde (reconnue) », pour l'info-bulle des ouvriers.</summary>
    public static string Tip(Foreman? man) => man == null ? "" : $"\nContremaître : {man.Name}, {man.HouseName} ({man.Rank}).\n" + string.Join("\n", man.Effects.Select(p => Sentence(ForemanBook.Describe(p.Key, p.Value)) + "."))
        + string.Concat(CampaignSession.Oaths.SwornWith(man).Select(o => $"\nSerment : {o.Name}."));
}
