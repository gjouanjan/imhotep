using Godot;
using Imhotep.Simulation.Skills;

namespace Imhotep.Game;

/// <summary>
/// Connaissances du chantier (§9) : quatre familles, une fiche de papyrus par savoir-faire. On n'y achète rien : on lance un essai,
/// ou l'on regarde le chantier apprendre en travaillant. Le chantier continue derrière.
/// </summary>
public partial class SkillsScreen : Control
{
    private Main _main = null!;
    private Action _close = null!;
    private readonly List<Card> _cards = new();
    private double _refresh;

    private static readonly Dictionary<string, (string Name, Color Color)> FamilyLooks = new()
    {
        ["architecture"] = ("Architecture", new Color("8a5f14")), ["construction"] = ("Construction", new Color("9a4a2c")),
        ["logistique"] = ("Logistique", new Color("2f6b5a")), ["arts"] = ("Arts et parures", new Color("24528a")),
    };

    private sealed record Card(int Skill, PanelContainer Panel, ProgressBar Bar, Label State, Button? Try, Label Why);

    public void Init(Main main, Action close) => (_main, _close) = (main, close);

    public static ProgressBar Bar(Color fill, int height)
    {
        var b = new ProgressBar { MinValue = 0, MaxValue = 1, Step = 0.001, ShowPercentage = false, CustomMinimumSize = new Vector2(0, height), MouseFilter = MouseFilterEnum.Ignore };
        b.AddThemeStyleboxOverride("background", KnowledgeTheme.Box(KnowledgeTheme.PapyrusDark, KnowledgeTheme.InkSoft, 1, 0, 4));
        b.AddThemeStyleboxOverride("fill", KnowledgeTheme.Box(fill, KnowledgeTheme.InkSoft, 1, 0, 4));
        return b;
    }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        var veil = new ColorRect { Color = new Color(KnowledgeTheme.Night, 0.86f), MouseFilter = MouseFilterEnum.Ignore };
        veil.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(veil);
        var head = new StarryPanel { CustomMinimumSize = new Vector2(0, 92), MouseFilter = MouseFilterEnum.Ignore };
        head.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide);
        head.OffsetBottom = 92;
        AddChild(head);
        var title = KnowledgeTheme.Label("Connaissances du chantier", 34, KnowledgeTheme.Gold, KnowledgeTheme.TitleFont);
        title.Position = new Vector2(36, 10);
        AddChild(title);
        var sub = KnowledgeTheme.Label("On apprend en regardant faire, ou en essayant. Un essai raté enseigne aussi quelque chose.", 18, KnowledgeTheme.PapyrusLight, KnowledgeTheme.ItalicFont);
        sub.Position = new Vector2(38, 54);
        AddChild(sub);
        var close = KnowledgeTheme.Button("Retour au chantier (K)");
        close.AnchorLeft = close.AnchorRight = 1;
        close.GrowHorizontal = GrowDirection.Begin;
        close.OffsetLeft = close.OffsetRight = -28; close.OffsetTop = 24;
        close.Pressed += () => _close();
        AddChild(close);

        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        scroll.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        scroll.OffsetTop = 104; scroll.OffsetLeft = 28; scroll.OffsetRight = -28; scroll.OffsetBottom = -12;
        AddChild(scroll);
        var columns = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        columns.AddThemeConstantOverride("separation", 16);
        scroll.AddChild(columns);

        var skills = _main.Sim.Skills!;
        foreach (var family in SkillCatalogue.Families)
        {
            var (name, color) = FamilyLooks[family];
            var column = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1 };
            column.AddThemeConstantOverride("separation", 10);
            columns.AddChild(column);
            var label = KnowledgeTheme.Label(name, 24, color.Lightened(0.5f), KnowledgeTheme.TitleFont);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            column.AddChild(label);
            for (int k = 0; k < skills.Progress.Length; k++) if (skills.Catalogue.Skills[k].Family == family) MakeCard(column, k, color);
        }
        Refresh();
    }

    private void MakeCard(Container column, int k, Color color)
    {
        var s = _main.Sim.Skills!.Catalogue.Skills[k];
        var panel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        column.AddChild(panel);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 5);
        panel.AddChild(box);
        var top = new HBoxContainer();
        top.AddThemeConstantOverride("separation", 10);
        box.AddChild(top);
        top.AddChild(new SkillEmblem { Skill = s.Id, Tint = color, CustomMinimumSize = new Vector2(64, 64) });
        var names = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        names.AddThemeConstantOverride("separation", 0);
        top.AddChild(names);
        names.AddChild(KnowledgeTheme.Label(s.Name, 21, KnowledgeTheme.Ink, KnowledgeTheme.TitleFont, true));
        names.AddChild(KnowledgeTheme.Label(s.Level switch { "obligatoire" => "Nécessaire au chantier", "maitrise" => "Maîtrise", _ => "Innovation" }, 15, color, KnowledgeTheme.BoldFont));
        box.AddChild(KnowledgeTheme.Label(s.Description, 16, KnowledgeTheme.Ink, wrap: true));
        var bar = Bar(color.Lightened(0.15f), 10);
        box.AddChild(bar);
        var state = KnowledgeTheme.Label("", 15, KnowledgeTheme.InkSoft, wrap: true);
        box.AddChild(state);
        Button? attempt = null;
        var why = KnowledgeTheme.Label("", 15, KnowledgeTheme.Alert, wrap: true);
        if (s.Trial is { } t)
        {
            box.AddChild(KnowledgeTheme.Label(t.Goal, 16, KnowledgeTheme.Ink, KnowledgeTheme.ItalicFont, true));
            attempt = KnowledgeTheme.Button("Lancer : " + t.Name, true, 16);
            attempt.TooltipText = $"{t.Workers} ouvriers de la réserve, {t.Rubble} paniers de gravats, {t.Seconds:F0} s ; {t.Risk * 100:F0} % de risque d'échec";
            attempt.Pressed += () => { _main.Sim.StartTrial(k); Refresh(); };
            box.AddChild(attempt);
            box.AddChild(why);
        }
        var history = KnowledgeTheme.RichText(15);
        history.Text = $"[color=#{KnowledgeTheme.CertaintyColor(s.Certainty).ToHtml(false)}][b]{KnowledgeTheme.CertaintyLabel(s.Certainty)}.[/b][/color] {KnowledgeTheme.Esc(s.History)}";
        history.MouseFilter = MouseFilterEnum.Ignore;
        box.AddChild(history);
        _cards.Add(new Card(k, panel, bar, state, attempt, why));
    }

    public override void _Process(double delta)
    {
        if ((_refresh -= delta) > 0) return;
        _refresh = 0.2;
        Refresh();
    }

    private void Refresh()
    {
        var sim = _main.Sim;
        if (sim.Skills is not { } skills) return;
        int blocking = sim.BlockingSkill;
        foreach (var c in _cards)
        {
            var s = skills.Catalogue.Skills[c.Skill];
            bool has = skills.Has(c.Skill), reach = skills.Reachable(c.Skill), trying = skills.Trial == c.Skill, urgent = blocking == c.Skill;
            var look = (has, urgent, reach) switch
            {
                (true, _, _) => (KnowledgeTheme.PapyrusLight, KnowledgeTheme.Gold, 3),
                (_, true, _) => (KnowledgeTheme.PapyrusLight, KnowledgeTheme.Alert, 3),
                (_, _, true) => (KnowledgeTheme.Papyrus, KnowledgeTheme.Border, 2),
                _ => (KnowledgeTheme.PapyrusDark, KnowledgeTheme.InkSoft, 1),
            };
            if (c.Panel.GetMeta("look", "").AsString() != look.ToString())
            {
                c.Panel.SetMeta("look", look.ToString());
                c.Panel.AddThemeStyleboxOverride("panel", KnowledgeTheme.Box(look.Item1, look.Item2, look.Item3, 14, 6));
            }
            c.Bar.Value = skills.Progress[c.Skill];
            c.Bar.Visible = !has;
            c.State.Text = has ? "Acquise" + Effects(s)
                : trying ? $"Essai en cours : encore {Math.Max(0, skills.TrialLeft):F0} s"
                : urgent ? "Le chantier attend ce savoir-faire ! Sans essai, les équipes tâtonnent."
                : s.Observation is { } o && reach ? $"Le chantier apprend aussi à force de {o.Text}." : "";
            c.State.Visible = c.State.Text.Length > 0;
            if (c.Try == null) continue;
            string? obstacle = sim.TrialObstacle(c.Skill);
            c.Try.Visible = !has;
            c.Try.Disabled = obstacle != null;
            c.Why.Visible = !has && !trying;
            c.Why.Text = obstacle ?? $"{s.Trial!.Workers} ouvriers" + (s.Trial.Rubble > 0 ? $", {s.Trial.Rubble} paniers de gravats" : "") + $", {s.Trial.Seconds:F0} s, risque d'échec {s.Trial.Risk * 100:F0} %";
            var ink = obstacle == null ? KnowledgeTheme.InkSoft : KnowledgeTheme.Alert;
            if (c.Why.GetThemeColor("font_color") != ink) c.Why.AddThemeColorOverride("font_color", ink);
        }
    }

    private static string Effects(SkillCatalogue.SkillDef s) => s.Effects.Count == 0 ? "." : " : " + string.Join(", ", s.Effects.Select(e => e.Key == "qualite" ? $"qualité +{e.Value:F0}"
        : (e.Key switch { "traineau" => "traîneaux", "montee" => "montée de la rampe", "remblai" => "remblai", "taille" => "taille", "pose" => "pose", "dressage" => "dressage", _ => "creusement" }) + $" +{(e.Value - 1) * 100:F0} %")) + ".";
}

/// <summary>Médaillon d'un savoir-faire : un sprite du jeu sur un fond rond cerclé.</summary>
public partial class SkillEmblem : Control
{
    public string Skill = "";
    public Color Tint = KnowledgeTheme.GoldDark;

    private static string SpriteOf(string id) => id switch
    {
        "trace_corde" => "tool_aframe_level", "lits_inclines" => "stock_limestone_1x1_lvl4", "rampe_gravats" => "stock_rubble_1x1_lvl4", "leviers" => "ouvrier_lever_e_1",
        "sable_mouille" => "tool_water_jar", "cordages" => "stock_rope_1x1_lvl3", "dressage_parement" => "block_dressed_0", "faience_bleue" => "tresor_vase",
        "assises_plates" => "stock_limestone_1x1_lvl3", "chambres_decharge" => "beams_lashed", "encorbellement" => "stock_limestone_1x1_lvl4", "rampe_enveloppante" => "stock_rubble_1x1_lvl4",
        "port_gizeh" => "boat_skiff_se", "poteaux_corde" => "rope_coils", "boules_dolerite" => "rock_medium", "face_en_biais" => "tool_aframe_level", _ => "block_dressed_0",
    };

    public override void _Ready() => (MouseFilter, TextureFilter) = (MouseFilterEnum.Ignore, TextureFilterEnum.LinearWithMipmaps);

    public override void _Draw()
    {
        float r = Math.Min(Size.X, Size.Y) / 2;
        var c = Size / 2;
        DrawCircle(c, r, KnowledgeTheme.Border, antialiased: true);
        DrawCircle(c, r - 2, KnowledgeTheme.Gold, antialiased: true);
        DrawCircle(c, r - 4, Tint.Lightened(0.55f), antialiased: true);
        SpriteCell cell;
        try { cell = SpriteBank.Get(SpriteOf(Skill)); } catch (KeyNotFoundException) { cell = SpriteBank.Get("block_dressed_0"); }
        float k = (r * 1.36f) / Math.Max(cell.Region.Size.X, cell.Region.Size.Y);
        var size = cell.Region.Size * k;
        DrawTextureRectRegion(SpriteBank.Atlas, new Rect2(c - size / 2, size), cell.Region, Skill == "faience_bleue" ? new Color("5fc4c0") : Colors.White);
    }
}
