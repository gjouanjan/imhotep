using Godot;
using Imhotep.Simulation;
using Imhotep.Simulation.Campaign;
using Imhotep.Simulation.Monuments;

namespace Imhotep.Game;

/// <summary>
/// Le jugement du roi : à l'achèvement, ce que dit le souverain qui reçoit le monument, le registre du scribe (que le roi ne lit pas)
/// et ce que l'on sait vraiment de ces dates. Se rouvre avec J ; le même bilan reste sur la carte.
/// </summary>
public partial class JudgementScreen : CanvasLayer
{
    private const int Wide = 1010, Left = 540, Right = 440;
    private static readonly Color Better = new("3f6b2a");
    /// <summary>Contremaître devant qui les serments ont été prêtés, ou null.</summary>
    public Func<Simulation.Campaign.Foreman?> Oaths = () => null;
    /// <summary>Rejoue la scène de fin du chantier ; null : pas de bouton.</summary>
    public Action? Replay;
    /// <summary>Compare l'ouvrage achevé et ce qu'il est de nos jours ; null si le monument n'a pas cette vue.</summary>
    public Action? Today;
    private string _monument = "", _name = "";
    private Func<MonumentDefinition.ReignDef?> _reign = () => null;
    private Func<Judgement?> _judge = () => null;
    private Func<bool> _covered = () => false;
    private PanelContainer? _panel;
    private bool _seen;
    private double _timer;

    /// <param name="reign">Règne du chantier : dates et noms viennent du fichier du monument.</param>
    /// <param name="covered">Un autre écran occupe la place : le jugement attend.</param>
    public void Init(string monument, string name, Func<MonumentDefinition.ReignDef?> reign, Func<Judgement?> judge, Func<bool> covered) =>
        (_monument, _name, _reign, _judge, _covered) = (monument, name, reign, judge, covered);

    /// <summary>Un chantier rouvert déjà fini ne rejoue pas son jugement.</summary>
    public void Skip() => _seen = true;

    public bool Shown => _panel != null;
    /// <summary>Le jugement est rendu mais pas encore refermé : les autres annonces attendent.</summary>
    public bool Pending { get; private set; }

    public override void _Ready() => Layer = 12;

    public override void _Process(double delta)
    {
        if ((_timer -= delta) > 0) return;
        _timer = 0.25;
        if (_judge() is not { } j) { _seen = false; if (Shown) Close(); return; } // partie plus ancienne rechargée
        if (_seen) return;
        Pending = true;
        if (_covered()) return;
        _seen = true;
        Open(j);
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true, Echo: false } key || _covered()) return;
        if (key.Keycode == Key.J && !Shown && _judge() is { } j) { _seen = true; Open(j); }
        else if (Shown && key.Keycode is Key.J or Key.Escape or Key.Enter or Key.KpEnter) Close();
        else return;
        GetViewport().SetInputAsHandled();
    }

    public void Close()
    {
        _panel?.GetParent().QueueFree();
        _panel = null;
        Pending = false;
    }

    private void Open(Judgement j)
    {
        var frame = HudFrame.On(this);
        _panel = KnowledgeTheme.Panel(KnowledgeTheme.PapyrusLight, 26);
        (_panel.AnchorLeft, _panel.AnchorRight, _panel.OffsetTop, _panel.GrowHorizontal) = (0.5f, 0.5f, TopBar.Height + 14, Control.GrowDirection.Both);
        frame.AddChild(Tutorial.Mark(_panel, "jugement"));
        var box = new VBoxContainer { CustomMinimumSize = new Vector2(Wide, 0) };
        box.AddThemeConstantOverride("separation", 6);
        _panel.AddChild(box);

        string king = j.Successor.Length > 0 ? j.Successor : _reign()?.Ruler is { Length: > 0 } r ? r : CampaignSession.Definition.Has(_monument) ? CampaignSession.Definition.Monument(_monument).Pharaoh : "Le roi";
        box.AddChild(KnowledgeTheme.Label("Le jugement du roi", 30, KnowledgeTheme.GoldDark, KnowledgeTheme.TitleFont));
        box.AddChild(KnowledgeTheme.Label(_name, 18, KnowledgeTheme.InkSoft));
        box.AddChild(Wrapped($"« {j.Speech()} »", 22, KnowledgeTheme.Ink, KnowledgeTheme.ItalicFont));
        var signed = KnowledgeTheme.Label(king, 19, KnowledgeTheme.GoldDark, KnowledgeTheme.BoldFont);
        signed.HorizontalAlignment = HorizontalAlignment.Right;
        box.AddChild(signed);
        box.AddChild(new HSeparator());

        // Côte à côte : une pyramide a jusqu'à onze lignes de registre, qui ne laisseraient pas de place au reste.
        var columns = new HBoxContainer();
        columns.AddThemeConstantOverride("separation", Wide - Left - Right);
        box.AddChild(columns);
        var register = Column(columns, Left);
        register.AddChild(KnowledgeTheme.Label("Registre du scribe", 21, KnowledgeTheme.GoldDark, KnowledgeTheme.TitleFont));
        var sworn = CampaignSession.Oaths.SwornWith(Oaths()).Select(o => (o, broken: Simulation.Campaign.OathBook.Broken(o, _monument, j, true)))
            .Select(p => ($"Serment : {p.o.Name}", !p.broken ? "tenu" : j.Promise == Promise.Kept ? "rompu" : "rompu par le retard", !p.broken));
        foreach (var (name, value, good) in j.Lines().Concat(sworn))
        {
            var row = new HBoxContainer();
            register.AddChild(row);
            var left = KnowledgeTheme.Label(name, 18, KnowledgeTheme.InkSoft);
            left.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            row.AddChild(left);
            row.AddChild(KnowledgeTheme.Label(value, 18, good ? KnowledgeTheme.Ink : KnowledgeTheme.Alert, KnowledgeTheme.BoldFont));
        }
        if (j.Hidden > 0) register.AddChild(Wrapped("Le roi ne sait rien des défauts tus. Toi, si.", 17, KnowledgeTheme.Alert, KnowledgeTheme.ItalicFont, Left));

        if (CampaignSession.Definition.Has(_monument) && CampaignSession.Progress.StateOf(_monument) != Simulation.Campaign.MonumentState.Locked) ShowRenown(Column(columns, Right), j);

        if (_reign()?.Judgement is { Known.Count: > 0 } def && j.Promise != Promise.None)
        {
            box.AddChild(new HSeparator());
            foreach (var k in def.Known)
            {
                var line = KnowledgeTheme.RichText(16);
                line.CustomMinimumSize = new Vector2(Wide, 0);
                line.MouseFilter = Control.MouseFilterEnum.Ignore;
                line.Text = $"[color=#{KnowledgeTheme.CertaintyColor(k.Certainty).ToHtml(false)}][b]{KnowledgeTheme.CertaintyLabel(k.Certainty)}.[/b][/color] {KnowledgeTheme.Esc(k.Text)}";
                box.AddChild(line);
            }
        }
        var close = KnowledgeTheme.Button("Contempler l'ouvrage", true, 19);
        close.Pressed += Close;
        var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
        buttons.AddThemeConstantOverride("separation", 12);
        if (Replay != null)
        {
            var again = KnowledgeTheme.Button("Revoir la fin du chantier", false, 19);
            again.Pressed += () => { Close(); _seen = false; Replay(); }; // le jugement revient après la scène
            buttons.AddChild(again);
        }
        if (Today != null)
        {
            var now = KnowledgeTheme.Button("Voir le monument aujourd'hui", false, 19);
            now.Pressed += () => { Close(); Today(); };
            buttons.AddChild(now);
        }
        buttons.AddChild(close);
        box.AddChild(buttons);
        _panel.Modulate = Colors.Transparent;
        _panel.CreateTween().TweenProperty(_panel, "modulate", Colors.White, 0.5);
    }

    /// <summary>Ce que ce monument ajoute au renom ou lui ôte, raison à l'appui, et le titre qui en vient.</summary>
    private void ShowRenown(VBoxContainer box, Judgement j)
    {
        int renown = Renown.Of(CampaignSession.Progress, (_monument, j));
        var titles = CampaignSession.Foremen;
        box.AddChild(KnowledgeTheme.Label("Ton renom", 21, KnowledgeTheme.GoldDark, KnowledgeTheme.TitleFont));
        foreach (var m in Renown.Marks(j))
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 10);
            box.AddChild(row);
            var color = m.Value > 0 ? Better : m.Value < 0 ? KnowledgeTheme.Alert : KnowledgeTheme.InkSoft;
            var sign = KnowledgeTheme.Label(m.Sign, 18, color, KnowledgeTheme.BoldFont);
            sign.CustomMinimumSize = new Vector2(26, 0);
            row.AddChild(sign);
            row.AddChild(KnowledgeTheme.Label(m.Name, 18, KnowledgeTheme.Ink, KnowledgeTheme.BoldFont));
            var why = KnowledgeTheme.Label(m.Why, 18, KnowledgeTheme.InkSoft);
            why.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            why.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            row.AddChild(why);
        }
        box.AddChild(Wrapped($"Avec tes autres monuments : renom {renown}.", 18, KnowledgeTheme.Ink, KnowledgeTheme.BoldFont, Right));
        box.AddChild(Wrapped($"Ton titre : {titles.Titles[titles.TitleAt(renown)].Name}", 21, KnowledgeTheme.GoldDark, KnowledgeTheme.TitleFont, Right));
        if (titles.TitleAfter(renown) is { } next) box.AddChild(Wrapped($"À {next.Renown} de renom : {next.Name}.", 17, KnowledgeTheme.InkSoft, KnowledgeTheme.ItalicFont, Right));
    }

    private static VBoxContainer Column(Node parent, int width)
    {
        var c = new VBoxContainer { CustomMinimumSize = new Vector2(width, 0) };
        c.AddThemeConstantOverride("separation", 6);
        parent.AddChild(c);
        return c;
    }

    private static Label Wrapped(string text, int size, Color color, Font font, int width = Wide)
    {
        var l = KnowledgeTheme.Label(text, size, color, font, true);
        l.CustomMinimumSize = new Vector2(width, 0);
        return l;
    }
}
