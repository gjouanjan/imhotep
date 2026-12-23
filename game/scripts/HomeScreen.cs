using Godot;
using Imhotep.Simulation.Campaign;
using Imhotep.Simulation.Save;

namespace Imhotep.Game;

/// <summary>
/// Écran d'accueil : le rendu de référence, avec un vrai menu sur la stèle. Souris ou clavier (flèches, Entrée).
/// Arguments (après « -- ») : --accueil image.png [--accueil-vue nouvelle|charger|reglages|guide:PAGE]
/// --accueil-jouer (essai automatique : clique sur « Nouvelle partie », puis « Commencer » si la question est posée)
/// --accueil-ouvrir kheops (essai automatique : « Continuer » sur ce chantier)
/// </summary>
public partial class HomeScreen : Control
{
    public const string ScenePath = "res://scenes/Accueil.tscn";
    // Le dessin est décrit sur une feuille de 1600 x 900.
    private static readonly Vector2 Sheet = new(1600, 900);
    private static readonly float[] Rows = { 491, 546, 600, 655, 709, 764 };
    private const float RowLeft = 184, RowWidth = 298, RowHeight = 46, Halo = 16;

    /// <summary>Message à montrer à la prochaine ouverture de l'accueil (écran qui n'a pas pu s'ouvrir).</summary>
    public static string? Notice { get; set; }

    private Texture2D _art = null!, _edge = null!, _chosen = null!;
    private readonly List<(Button Button, string Hint)> _entries = new();
    private Label _hint = null!;
    private Button _guide = null!;
    private Control? _panel;
    private KnowledgeLayer _knowledge = null!;
    private float _scale = 1;
    private Vector2 _origin;
    private readonly List<(Sprite2D Sprite, SpriteCell[] Frames, Vector2 From, float Speed, float Phase)> _birds = new();
    private double _time;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        _art = GD.Load<Texture2D>("res://assets/habillage/accueil.jpg");
        _edge = GD.Load<Texture2D>("res://assets/habillage/accueil_bord.jpg");
        _chosen = GD.Load<Texture2D>("res://assets/habillage/accueil_choix.png");
        var slots = CampaignSession.Slots;
        var current = slots.Current;
        string? last = current?.Sites.FirstOrDefault(CampaignSession.IsPlayable);
        string resume = current == null ? "Aucune partie commencée." : last != null ? CampaignSession.NameOf(last) : "La carte d'Égypte";

        Entry("Continuer", resume, () => Continue(last), current != null);
        Entry("Nouvelle partie", "Commencer la campagne au temps de Djéser.", () => NewGame(current != null));
        Entry("Charger une partie", slots.Shelved.Count == 0 ? "Aucune partie rangée pour le moment." : "Reprendre une partie rangée.", LoadGame, slots.Shelved.Count > 0);
        Entry("Puits de savoir", "Les monuments, les rois et les bâtisseurs que tu as découverts.", () => _knowledge.OpenPantheon());
        Entry("Réglages", "Affichage, caméra et commandes.", ShowSettings);
        Entry("Quitter", "Revenir au bureau.", () => GetTree().Quit());

        _hint = new Label { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore };
        _hint.AddThemeFontOverride("font", WoodStyle.Plain("Titre"));
        _hint.AddThemeColorOverride("font_color", new Color("fff1d0"));
        _hint.AddThemeColorOverride("font_outline_color", new Color("3a2210"));
        AddChild(_hint);
        _guide = WoodStyle.Carve(new Button { Text = "Comment jouer ? (H)", FocusMode = FocusModeEnum.None }, true, 18, 9);
        _guide.AddThemeFontOverride("font", WoodStyle.Plain("Titre"));
        _guide.Pressed += () => GuideScreen.Open(GetTree());
        AddChild(_guide);

        MakeBirds();
        _knowledge = new KnowledgeLayer { Name = "Savoir" };
        _knowledge.Init(new KnowledgeBrowser(on => { if (on) FocusFirst(); }), new Dictionary<string, string>());
        AddChild(_knowledge);
        _knowledge.HideHud();

        Resized += Place;
        Place();
        FocusFirst();

        var args = Main.ParseArgs(OS.GetCmdlineUserArgs());
        if (args.TryGetValue("accueil-vue", out var view))
            Callable.From(() => { if (view == "nouvelle") NewGame(true); else if (view == "charger") LoadGame(); else if (view.StartsWith("guide:")) GuideScreen.Open(GetTree(), view[6..]); else ShowSettings(); }).CallDeferred();
        if (args.ContainsKey("accueil-jouer") && Notice == null) Callable.From(PressNewGame).CallDeferred();
        if (args.TryGetValue("accueil-ouvrir", out var site) && Notice == null) Callable.From(() => Continue(site)).CallDeferred();
        if (Notice is { } notice)
        {
            Notice = null;
            Callable.From(() => ShowNotice(notice)).CallDeferred();
        }
        if (args.TryGetValue("accueil", out var shot) && shot != "1") Capture(shot);
    }

    private void FocusFirst() => _entries.First(e => !e.Button.Disabled).Button.CallDeferred(Control.MethodName.GrabFocus);

    private void Entry(string text, string hint, Action pressed, bool enabled = true)
    {
        var b = new Button { Text = WoodStyle.Caps(text), Disabled = !enabled, FocusMode = enabled ? FocusModeEnum.All : FocusModeEnum.None, MouseDefaultCursorShape = enabled ? CursorShape.PointingHand : CursorShape.Arrow };
        b.AddThemeFontOverride("font", WoodStyle.Plain("Titre"));
        foreach (var s in new[] { "normal", "hover", "pressed", "disabled", "focus", "hover_pressed" }) b.AddThemeStyleboxOverride(s, new StyleBoxEmpty());
        foreach (var c in new[] { "font_color", "font_hover_color", "font_focus_color", "font_hover_pressed_color" }) b.AddThemeColorOverride(c, new Color("442610"));
        b.AddThemeColorOverride("font_pressed_color", new Color("7a3f12"));
        b.AddThemeColorOverride("font_disabled_color", new Color("442610", 0.42f));
        // Le même repère suit la souris et le clavier.
        b.MouseEntered += () => { if (_panel == null && !b.Disabled) b.GrabFocus(); };
        b.FocusEntered += () => { _hint.Text = hint; QueueRedraw(); };
        b.FocusExited += QueueRedraw;
        b.Pressed += pressed;
        AddChild(b);
        _entries.Add((b, hint));
    }

    /// <summary>Couvre la fenêtre sans jamais couper le logo ni la stèle ; sur un écran très large, le décor est prolongé derrière.</summary>
    private void Place()
    {
        float cover = Math.Max(Size.X / Sheet.X, Size.Y / Sheet.Y);
        _scale = Math.Min(cover, Size.Y / (Sheet.Y * 0.97f));
        var spare = Size - Sheet * _scale;
        _origin = new Vector2(spare.X < 0 ? Math.Max(spare.X * 0.3f, -24 * _scale) : spare.X / 2, spare.Y * 0.75f);
        for (int k = 0; k < _entries.Count; k++)
        {
            var b = _entries[k].Button;
            b.AddThemeFontSizeOverride("font_size", Mathf.RoundToInt(28 * _scale));
            b.Position = At(RowLeft, Rows[k]);
            b.Size = new Vector2(RowWidth, RowHeight) * _scale;
        }
        _hint.Position = At(RowLeft - 130, 866);
        _hint.Size = new Vector2(RowWidth + 260, 32) * _scale;
        _hint.AddThemeFontSizeOverride("font_size", Mathf.RoundToInt(19 * _scale));
        _hint.AddThemeConstantOverride("outline_size", Mathf.RoundToInt(7 * _scale));
        _guide.AddThemeFontSizeOverride("font_size", Mathf.RoundToInt(21 * _scale));
        _guide.Size = new Vector2(236, 46) * _scale;
        _guide.Position = new Vector2(Math.Min(At(1600, 0).X, Size.X) - 262 * _scale, 24 * _scale); // jamais hors de la fenêtre
        QueueRedraw();
    }

    private Vector2 At(float x, float y) => _origin + new Vector2(x, y) * _scale;

    public override void _Draw()
    {
        if (_origin.X > 0)
        {
            // Écran très large : le décor se prolonge en miroir de chaque côté, en s'assombrissant.
            var shown = Sheet * _scale;
            float edgeWidth = shown.Y * _edge.GetWidth() / _edge.GetHeight(); // à gauche, le paysage seul : ni logo ni stèle dans le reflet
            DrawTextureRect(_edge, new Rect2(_origin.X - edgeWidth, _origin.Y, -edgeWidth, shown.Y), false);
            DrawTextureRect(_art, new Rect2(_origin.X + shown.X, _origin.Y, -shown.X, shown.Y), false);
            Color clear = new("140a04", 0), dark = new("140a04");
            float fade = 150 * _scale; // un peu moins que la largeur de accueil_bord.jpg
            foreach (var (edge, way) in new[] { (_origin.X, -1), (_origin.X + shown.X, 1) })
            {
                float end = edge + way * fade, far = edge + way * Math.Max(fade, _origin.X);
                DrawPolygon(new Vector2[] { new(end, 0), new(edge, 0), new(edge, Size.Y), new(end, Size.Y) }, new[] { dark, clear, clear, dark });
                DrawRect(new Rect2(Math.Min(end, far), 0, Math.Abs(far - end), Size.Y), dark);
            }
        }
        DrawTextureRect(_art, new Rect2(_origin, Sheet * _scale), false);
        for (int k = 0; k < _entries.Count; k++)
            if (_entries[k].Button.HasFocus())
                DrawTextureRect(_chosen, new Rect2(At(RowLeft - Halo, Rows[k] - Halo), new Vector2(RowWidth + 2 * Halo, RowHeight + 2 * Halo) * _scale), false);
    }

    /// <summary>Quelques oiseaux du jeu traversent le ciel.</summary>
    private void MakeBirds()
    {
        var frames = SpriteBank.Frames("fx_bird_ibis");
        foreach (var (x, y, speed, phase) in new[] { (900f, 150f, 26f, 0f), (846f, 176f, 26f, 0.35f), (870f, 118f, 26f, 0.7f), (1500f, 330f, 17f, 0.2f) })
        {
            var s = SpriteBank.NewSprite();
            s.TextureFilter = TextureFilterEnum.LinearWithMipmaps;
            AddChild(s);
            _birds.Add((s, frames, new Vector2(x, y), speed, phase));
        }
    }

    public override void _Process(double delta)
    {
        _time += delta;
        foreach (var (s, frames, from, speed, phase) in _birds)
        {
            float x = Mathf.PosMod(from.X + (float)_time * speed, Sheet.X + 160) - 80;
            s.RegionRect = frames[(int)((_time + phase) * 8) % frames.Length].Region;
            s.Scale = Vector2.One * 0.32f * _scale;
            s.Position = At(x, from.Y + 7 * Mathf.Sin((float)_time * 0.6f + phase * 6));
            s.Visible = x is < 130 or > 830; // jamais devant le logo
        }
    }

    // ------------------------------------------------------------------ actions

    private void Continue(string? site)
    {
        if (site == null) { CampaignSession.ReturnToMap(GetTree()); return; }
        TombSession.Fresh = false;
        CampaignSession.OpenSite(GetTree(), site);
    }

    private const string NewGameCaption = "Une nouvelle partie commence";

    private void NewGame(bool ask)
    {
        if (!ask) { CampaignSession.ReturnToMap(GetTree(), NewGameCaption); return; }
        var box = OpenPanel("Nouvelle partie", 520);
        Paragraph(box, "Ta partie actuelle sera rangée dans « Charger une partie ». Rien n'est effacé, tu pourras la reprendre quand tu veux.");
        var row = Row(box);
        Action(row, "Commencer", () => Try(() => { CampaignSession.Slots.Shelve(); CampaignSession.Forget(); CampaignSession.ReturnToMap(GetTree(), NewGameCaption); }), true).GrabFocus();
        Action(row, "Annuler", ClosePanel);
    }

    /// <summary>Le même chemin que le joueur : le bouton du menu, puis celui du panneau.</summary>
    private void PressNewGame()
    {
        _entries[1].Button.EmitSignal(BaseButton.SignalName.Pressed);
        _panel?.FindChildren("*", nameof(Button), true, false).OfType<Button>().First().EmitSignal(BaseButton.SignalName.Pressed);
    }

    private void ShowNotice(string text)
    {
        var box = OpenPanel("Un souci est survenu", 520);
        Paragraph(box, text);
        Action(Row(box), "Compris", ClosePanel, true).GrabFocus();
    }

    private void LoadGame()
    {
        var box = OpenPanel("Charger une partie", 620);
        Paragraph(box, "La partie en cours, s'il y en a une, sera rangée à son tour.");
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, CustomMinimumSize = new Vector2(0, Math.Min(4, Math.Max(1, CampaignSession.Slots.Shelved.Count)) * 62) };
        box.AddChild(scroll);
        var list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        scroll.AddChild(list);
        bool first = true;
        foreach (var slot in CampaignSession.Slots.Shelved)
        {
            int done = CampaignSession.CompletedIn(slot);
            string sites = slot.Sites.Count == 0 ? "" : $", dernier chantier : {CampaignSession.NameOf(slot.Sites[0])}";
            var b = Action(list, $"{slot.LastPlayed:dd/MM/yyyy à HH:mm}\n{done} monument{(done > 1 ? "s" : "")} achevé{(done > 1 ? "s" : "")}{sites}",
                () => Try(() => { CampaignSession.Slots.Open(slot); CampaignSession.Forget(); CampaignSession.ReturnToMap(GetTree(), "Ta partie reprend"); }));
            b.Alignment = HorizontalAlignment.Left;
            b.AddThemeFontSizeOverride("font_size", 18);
            if (first) b.GrabFocus();
            first = false;
        }
        var back = Action(Row(box), "Retour", ClosePanel);
        if (first) back.GrabFocus();
    }

    private void ShowSettings()
    {
        var box = OpenPanel("Réglages", 620);
        GameSettings.Fill(box).GrabFocus();
        Action(Row(box), "Retour", ClosePanel);
    }

    // ------------------------------------------------------------------ panneaux

    private VBoxContainer OpenPanel(string title, int width)
    {
        ClosePanel();
        _panel = new Control { Theme = WoodStyle.Theme, MouseFilter = MouseFilterEnum.Stop };
        _panel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_panel);
        var veil = new ColorRect { Color = new Color("140a04", 0.5f), MouseFilter = MouseFilterEnum.Ignore };
        veil.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _panel.AddChild(veil);
        var center = new CenterContainer();
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var hud = new HudFrame();
        _panel.AddChild(hud);
        hud.AddChild(center);
        var frame = new PanelContainer();
        frame.AddThemeStyleboxOverride("panel", WoodStyle.Panel(true, 32));
        center.AddChild(frame);
        var box = new VBoxContainer { CustomMinimumSize = new Vector2(width, 0) };
        box.AddThemeConstantOverride("separation", 14);
        frame.AddChild(box);
        WoodStyle.Caption(box, title, 30);
        foreach (var (b, _) in _entries) b.FocusMode = FocusModeEnum.None; // le clavier reste dans le panneau
        return box;
    }

    private void ClosePanel()
    {
        if (_panel == null) return;
        _panel.QueueFree();
        _panel = null;
        foreach (var (b, _) in _entries) if (!b.Disabled) b.FocusMode = FocusModeEnum.All;
        FocusFirst();
    }

    private static HBoxContainer Row(Control parent)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        parent.AddChild(row);
        return row;
    }

    private static Label Paragraph(Control parent, string text)
    {
        var l = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        l.AddThemeFontSizeOverride("font_size", 20);
        parent.AddChild(l);
        return l;
    }

    private static Button Action(Control parent, string text, Action pressed, bool primary = false)
    {
        var b = WoodStyle.Carve(new Button { Text = text }, primary, 18, 8);
        b.AddThemeFontSizeOverride("font_size", 20);
        b.Pressed += pressed;
        parent.AddChild(b);
        return b;
    }

    /// <summary>Un fichier verrouillé ou un disque plein ne doit pas faire planter le menu.</summary>
    private void Try(Action action)
    {
        try { action(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"Parties : {e.Message}");
            var box = OpenPanel("Impossible de déplacer la partie", 560);
            Paragraph(box, "Windows a refusé l'accès aux fichiers de sauvegarde. Ferme les programmes qui les utilisent, puis recommence.");
            Action(Row(box), "Retour", ClosePanel).GrabFocus();
        }
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true, Echo: false, Keycode: Key.H } && _panel == null) { GuideScreen.Open(GetTree()); return; }
        if (e is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape } || _panel == null) return;
        ClosePanel();
        GetViewport().SetInputAsHandled();
    }

    private async void Capture(string path)
    {
        await ToSignal(GetTree().CreateTimer(1.0), SceneTreeTimer.SignalName.Timeout);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        GetViewport().GetTexture().GetImage().SavePng(path);
        GD.Print($"Capture : {path}");
        GetTree().Quit();
    }
}
