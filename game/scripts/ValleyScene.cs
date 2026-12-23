using System.Globalization;
using Godot;
using Imhotep.Simulation.Campaign;
using Imhotep.Simulation.Excavation;

namespace Imhotep.Game;

/// <summary>
/// La Vallée des Rois entière, sur son relief réel : toutes les tombes connues sont situées, dix se construisent.
/// Arguments : --libre (toutes les tombes ouvertes) --select kv62 --plans --zoom z --screenshot fichier
/// </summary>
public partial class ValleyScene : Node2D
{
    public const string ScenePath = "res://scenes/ValleeDesRois.tscn";
    private const float Pixel = 2f; // un pixel de l'image = deux unités du monde

    private ValleyMap _map = null!;
    private IsoCamera _camera = null!;
    private Entrances _entrances = null!;
    private Plans _plans = null!;
    private Markers _markers = null!;
    private readonly Dictionary<string, List<Vector2[]>> _outlines = new();
    private readonly Dictionary<string, TombDefinition> _defs = new();
    private int _selected = -1, _hover = -1;
    private PanelContainer _scroll = null!, _frame = null!;
    private TextureRect _picture = null!;
    private Label _title = null!, _sub = null!, _text = null!, _accuracy = null!, _status = null!;
    private Button _build = null!, _restart = null!, _history = null!;
    private readonly Dictionary<string, EraTile> _reigns = new();
    private KnowledgeLayer _knowledge = null!;

    public override void _Ready()
    {
        var args = Main.ParseArgs(OS.GetCmdlineUserArgs());
        _map = ValleyMap.FromJson(Godot.FileAccess.GetFileAsString("res://data/vallee_des_rois.json"));
        RenderingServer.SetDefaultClearColor(new Color("2a1f1c"));
        AddChild(new Sprite2D { Texture = GD.Load<Texture2D>(_map.Image), Centered = false, Scale = new Vector2(Pixel, Pixel), TextureFilter = TextureFilterEnum.Linear });

        foreach (var t in _map.Tombs.Where(t => t.Buildable))
        {
            var def = _defs[t.Id] = TombScene.LoadDefinition(t.Id);
            _outlines[t.Id] = TombOutline.Rooms(def, t.Azimuth)
                .Select(q => q.Select(p => { var (x, y) = _map.Project(p.North, p.East, p.Down); return EntrancePos(t) + new Vector2(x, y) * Pixel; }).ToArray()).ToList();
        }
        _plans = new Plans { Valley = this, Visible = args.ContainsKey("plans") };
        AddChild(_plans);
        _entrances = new Entrances { Valley = this };
        AddChild(_entrances);

        _camera = new IsoCamera { Name = "Camera", TargetZoom = 1.25f };
        AddChild(_camera);
        var kings = _map.Tombs.First(t => t.Id == "kv10");
        _camera.Position = EntrancePos(kings) + new Vector2(-60, 40);
        _camera.TargetZoom = _camera.Fitted(_camera.TargetZoom);
        _camera.MakeCurrent();

        var layer = new CanvasLayer();
        AddChild(layer);
        _markers = new Markers { Valley = this, MouseFilter = Control.MouseFilterEnum.Ignore };
        _markers.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        var frame = HudFrame.On(layer);
        frame.AddChild(_markers);
        BuildPanels(frame);
        _knowledge = new KnowledgeLayer { Name = "Savoir" };
        _knowledge.Init(new KnowledgeBrowser(on => { _camera.UserControl = on; SetProcessUnhandledInput(on); }), args);
        AddChild(_knowledge);
        _knowledge.HideHud(); // le menu a son propre bouton
        Tutorial.On(this, new TutorialScene { Tour = "vallee", Camera = _camera, Covered = () => _knowledge.Reading }, args);

        if (args.TryGetValue("select", out var id)) Select(_map.Tombs.FindIndex(t => t.Id == id), true);
        if (args.TryGetValue("zoom", out var z)) _camera.TargetZoom = float.Parse(z, CultureInfo.InvariantCulture);
        if (args.ContainsKey("ensemble")) Overview();
        _camera.Zoom = new Vector2(_camera.TargetZoom, _camera.TargetZoom);
        if (args.TryGetValue("screenshot", out var shot)) Capture(shot);
    }

    private static Vector2 EntrancePos(ValleyMap.Entry t) => new Vector2(t.Screen[0], t.Screen[1]) * Pixel;

    private const int ScrollWidth = 420, TextWidth = 340, PictureHeight = 132;

    /// <summary>Même habillage que la carte d'Égypte : rouleau de papyrus à gauche, mosaïque à droite, frise du temps en bas.</summary>
    private void BuildPanels(HudFrame layer)
    {
        _scroll = new PanelContainer { Theme = MapStyle.Theme, Position = new Vector2(10, 10), CustomMinimumSize = new Vector2(ScrollWidth, 0) };
        _scroll.AddThemeStyleboxOverride("panel", MapStyle.Framed("rouleau", 40, 44, (ScrollWidth - TextWidth) / 2, 46, 44));
        layer.AddChild(_scroll);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 6);
        _scroll.AddChild(box);
        _title = Text(box, 28);
        _title.AddThemeFontOverride("font", MapStyle.TitleFont);
        _title.HorizontalAlignment = HorizontalAlignment.Center;
        var frame = _frame = new PanelContainer();
        frame.AddThemeStyleboxOverride("panel", MapStyle.Box(MapStyle.Gold, MapStyle.Ink, 2, 4));
        box.AddChild(frame);
        _picture = new TextureRect { StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, CustomMinimumSize = new Vector2(0, PictureHeight) };
        frame.AddChild(_picture);
        _sub = Text(box, 18, MapStyle.Faded);
        _text = Text(box, 20);
        _accuracy = Text(box, 17, MapStyle.Faded);
        _status = Text(box, 18);
        _build = Button(box, "Ouvrir le chantier", () => Open(true), gold: true);
        _build.CustomMinimumSize = new Vector2(260, 44);
        _build.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        _build.AddThemeFontSizeOverride("font_size", 23);
        _restart = Button(box, "Recommencer depuis le début", () => Open(false));
        _history = Button(box, "Lire son histoire", () => _knowledge.OpenPantheon(_map.Tombs[_selected].Id));

        var tools = new PanelContainer { Theme = MapStyle.Theme, AnchorLeft = 1, AnchorRight = 1, GrowHorizontal = Control.GrowDirection.Begin, OffsetRight = -12, OffsetTop = 12 };
        tools.AddThemeStyleboxOverride("panel", MapStyle.Framed("mosaique", 24, 24, 28, 28, 28));
        layer.AddChild(tools);
        var menu = new VBoxContainer();
        menu.AddThemeConstantOverride("separation", 4);
        tools.AddChild(menu);
        Button(menu, "Carte d'Égypte (M)", () => CampaignSession.ReturnToMap(GetTree()));
        Button(menu, "Menu principal", () => CampaignSession.ReturnHome(GetTree()));
        Button(menu, "Panthéon du savoir (P)", () => _knowledge.OpenPantheon());
        Button(menu, "Guide du bâtisseur (H)", () => GuideScreen.Open(GetTree()));
        Button(menu, "Toute la vallée", Overview);
        Button(menu, "Plans souterrains (T)", () => _plans.Visible = !_plans.Visible);

        BuildReigns(layer);

        var credits = new Label { Text = string.Join("\n", _map.Sources) + "\nStrates, ravines et sentiers dessinés pour le jeu.", Theme = MapStyle.Theme, AutowrapMode = TextServer.AutowrapMode.WordSmart, MouseFilter = Control.MouseFilterEnum.Ignore };
        credits.AnchorLeft = credits.AnchorRight = 1;
        credits.OffsetLeft = -262; credits.OffsetRight = -14; credits.OffsetTop = 370;
        credits.AddThemeFontSizeOverride("font_size", 14);
        credits.AddThemeColorOverride("font_color", new Color("f3e3c2"));
        credits.AddThemeColorOverride("font_outline_color", MapStyle.Text);
        credits.AddThemeConstantOverride("outline_size", 5);
        layer.AddChild(credits);
        Select(-1, false);
    }

    /// <summary>Les dix tombes sur la ligne du temps, dans l'ordre et aux dates de la campagne.</summary>
    private void BuildReigns(HudFrame layer)
    {
        var stack = new VBoxContainer { Theme = MapStyle.Theme, MouseFilter = Control.MouseFilterEnum.Ignore, AnchorLeft = 0.5f, AnchorRight = 0.5f, AnchorTop = 1, AnchorBottom = 1, GrowHorizontal = Control.GrowDirection.Both, GrowVertical = Control.GrowDirection.Begin, OffsetBottom = -10 };
        stack.AddThemeConstantOverride("separation", -8);
        layer.AddChild(stack);
        var tab = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter };
        tab.AddThemeStyleboxOverride("panel", MapStyle.Framed("onglet", 22, 8, 36, 8, 4, tiled: false));
        stack.AddChild(tab);
        int done = _defs.Keys.Count(TombSession.IsCompleted);
        var title = new Label { Text = $"Les tombes royales au fil des règnes   {done} achevée{(done > 1 ? "s" : "")} sur {_defs.Count}" };
        title.AddThemeColorOverride("font_color", MapStyle.GoldLight);
        tab.AddChild(title);
        var bar = new PanelContainer { CustomMinimumSize = new Vector2(0, 104) };
        bar.AddThemeStyleboxOverride("panel", MapStyle.Framed("frise", 28, 16, 30, 16, 14, tiled: false));
        stack.AddChild(Tutorial.Mark(bar, "regnes"));
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 0);
        bar.AddChild(row);
        foreach (var m in CampaignSession.Definition.Monuments.Where(m => _defs.ContainsKey(m.Id)).OrderBy(m => m.Year))
        {
            int i = _map.Tombs.FindIndex(t => t.Id == m.Id);
            var tile = new EraTile(new CampaignDefinition.EraDef { Id = m.Id, Name = King(_map.Tombs[i]), Dates = $"{_map.Tombs[i].Number} · {CampaignSession.DateOf(m).Replace(" av. J.-C.", "")}" }) { ShowCount = false };
            tile.Pressed += () => Select(i, true);
            row.AddChild(tile);
            _reigns[m.Id] = tile;
        }
    }

    private static string King(ValleyMap.Entry t) => t.Occupant.Split(" et ")[^1];

    private static Label Text(Node parent, int size, Color? color = null)
    {
        var l = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(TextWidth, 0) };
        l.AddThemeFontSizeOverride("font_size", size);
        if (color is { } c) l.AddThemeColorOverride("font_color", c);
        parent.AddChild(l);
        return l;
    }

    private static Button Button(Node parent, string text, Action pressed, bool gold = false)
    {
        var b = new Button { Text = text, FocusMode = Control.FocusModeEnum.None };
        MapStyle.Carve(b, gold);
        b.Pressed += pressed;
        parent.AddChild(b);
        return b;
    }

    /// <summary>Plan le plus chargé, pour les mesures de fluidité.</summary>
    internal void BenchOverview() { _plans.Visible = true; Overview(); }

    private void Overview()
    {
        _camera.TargetZoom = _camera.Fitted(0.3f);
        _camera.Position = new Vector2(2210 - 40 / 0.3f, 1330 + 40 / 0.3f);
    }

    private void Select(int i, bool center)
    {
        _selected = i;
        bool any = i >= 0;
        var e = any ? _map.Tombs[i] : null;
        bool royal = any && e!.Buildable;
        var monument = royal ? CampaignSession.Definition.Monument(e!.Id) : null;
        var missing = royal ? TombSession.Missing(e!.Id) : Array.Empty<string>();
        bool done = royal && TombSession.IsCompleted(e!.Id), saved = royal && CampaignSession.HasSavedSite(e!.Id);

        _title.Text = monument?.Name ?? (any ? $"{e!.Number}, {e.Occupant}" : _map.Name);
        _picture.Texture = royal ? MapStyle.MonumentPicture(e!.Id) : null;
        _frame.Visible = _picture.Texture != null;
        _sub.Text = monument != null ? $"{CampaignSession.SpanOf(monument)} · {monument.Pharaoh}\n{e!.Dynasty} dynastie, entrée vers {e.Altitude:F0} m d'altitude"
            : any ? $"{(e!.Dynasty == "Inconnue" ? "Époque inconnue" : e.Dynasty + " dynastie")}, entrée vers {e.Altitude:F0} m d'altitude" : "Rive ouest de Thèbes, au pied de la Cime";
        _text.Text = monument?.Context ?? (any ? e!.Note : "Du XVIe au XIe siècle avant notre ère, les rois du Nouvel Empire y font creuser leurs tombes. Clique sur une entrée, ou sur un règne de la frise.");
        _text.Visible = _text.Text.Length > 0;
        _accuracy.Text = any ? e!.AccuracyLabel : "";
        _accuracy.Visible = _accuracy.Text.Length > 0;
        (_status.Text, var color) = !royal ? ("", MapStyle.Faded)
            : done ? ("Monument achevé.", MapStyle.Green)
            : missing.Count > 0 ? ("À achever avant : " + string.Join(", ", missing.Select(m => CampaignSession.Definition.Monument(m).Name)) + ".", MapStyle.Red)
            : ("Chantier ouvert.", MapStyle.Green);
        _status.AddThemeColorOverride("font_color", color);
        _status.Visible = royal;
        _build.Visible = royal && missing.Count == 0;
        _build.Text = done ? "Revoir le chantier" : saved ? "Reprendre le chantier" : "Ouvrir le chantier";
        _restart.Visible = _build.Visible && saved;
        _history.Visible = royal;
        foreach (var (id, tile) in _reigns)
        {
            bool built = TombSession.IsCompleted(id);
            tile.Show(built ? 1 : 0, 1, built || TombSession.Missing(id).Count == 0, any && id == e!.Id);
        }
        // Le rouleau et la frise prennent la gauche et le bas : la tombe vient au centre de l'espace libre.
        if (any && center)
        {
            _camera.TargetZoom = Math.Max(_camera.TargetZoom, _camera.Fitted(1.1f)); // depuis la vue d'ensemble, on s'approche
            _camera.Position = EntrancePos(e!) + new Vector2(-90, 60) * _camera.Fitted(1) / _camera.TargetZoom;
        }
        _scroll.ResetSize();
        _plans.QueueRedraw();
    }

    private void Open(bool resume)
    {
        var t = _map.Tombs[_selected];
        TombSession.Fresh = !resume;
        CampaignSession.OpenSite(GetTree(), t.Id);
    }

    private int Pick(Vector2 screen)
    {
        var xf = GetViewport().GetCanvasTransform();
        int best = -1; float bestD = Mathf.Pow(18 * _camera.Fitted(1), 2);
        for (int i = 0; i < _map.Tombs.Count; i++)
        {
            float d = (xf * EntrancePos(_map.Tombs[i])).DistanceSquaredTo(screen);
            if (d < bestD) { bestD = d; best = i; }
        }
        return best;
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventMouseMotion mm) _hover = Pick(mm.Position);
        else if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } mb) Select(Pick(mb.Position), false);
        else if (e is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }) Select(-1, false);
        else if (e is InputEventKey { Pressed: true, Echo: false, Keycode: Key.M }) CampaignSession.ReturnToMap(GetTree());
        else if (e is InputEventKey { Pressed: true, Echo: false, Keycode: Key.T }) _plans.Visible = !_plans.Visible;
    }

    public override void _Process(double delta) => _markers.QueueRedraw();

    private async void Capture(string path)
    {
        await ToSignal(GetTree().CreateTimer(1.0), SceneTreeTimer.SignalName.Timeout);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        GetViewport().GetTexture().GetImage().SavePng(path);
        GD.Print($"Capture : {path}");
        GetTree().Quit();
    }

    /// <summary>Petites portes taillées dans la roche, à l'échelle du relief.</summary>
    private partial class Entrances : Node2D
    {
        public ValleyScene Valley = null!;
        public override void _Draw()
        {
            foreach (var t in Valley._map.Tombs)
            {
                var p = EntrancePos(t);
                float s = t.Buildable ? 2f : 1.3f;
                DrawRect(new Rect2(p + new Vector2(-5, -9) * s, new Vector2(10, 10) * s), new Color("f6e6c0"));
                DrawRect(new Rect2(p + new Vector2(-6, -10) * s, new Vector2(12, 2) * s), new Color(!t.Buildable ? "c79b5e" : TombSession.IsCompleted(t.Id) ? "35b7b0" : "f2b11e"));
                DrawRect(new Rect2(p + new Vector2(-3, -7) * s, new Vector2(6, 8) * s), new Color("2a1a14"));
            }
        }
    }

    /// <summary>Plans des dix tombes à leur vraie place, leur vrai angle et leur vraie échelle, vus à travers la roche.</summary>
    private partial class Plans : Node2D
    {
        public ValleyScene Valley = null!;
        public override void _Draw()
        {
            foreach (var (id, rooms) in Valley._outlines)
            {
                bool sel = Valley._selected >= 0 && Valley._map.Tombs[Valley._selected].Id == id;
                foreach (var q in rooms)
                {
                    DrawColoredPolygon(q, sel ? new Color("ffd84a", 0.75f) : new Color("35c2c8", 0.5f));
                    DrawPolyline(q.Append(q[0]).ToArray(), sel ? new Color("7a3b10") : new Color("0c4c56"), 1.5f);
                }
            }
        }
    }

    /// <summary>Repères et noms, dessinés à taille d'écran constante et sans se chevaucher.</summary>
    private partial class Markers : Control
    {
        public ValleyScene Valley = null!;
        public override void _Draw()
        {
            var v = Valley;
            float scale = HudFrame.Factor(GetViewportRect().Size), zoom = v._camera.Zoom.X / scale;
            var xf = GetViewport().GetCanvasTransform().Scaled(Vector2.One / scale); // positions dans le cadre de l'interface, lui-même agrandi
            var font = MapStyle.Theme.DefaultFont;
            var taken = new List<Rect2>();
            // Flèche du nord : la vue est tournée, le nord n'est pas en haut.
            var (nx, ny) = v._map.Project(1, 0, 0);
            var north = new Vector2(nx, ny).Normalized();
            var foot = new Vector2(Size.X - 110, 322);
            var tip = foot + north * 26;
            var side0 = north.Orthogonal() * 8;
            DrawCircle(foot, 34, new Color(MapStyle.Text, 0.75f));
            DrawLine(foot - north * 22, tip, new Color("f3e3c2"), 3);
            DrawColoredPolygon(new[] { tip, tip - north * 14 + side0, tip - north * 14 - side0 }, new Color("f2c230"));
            DrawStringOutline(font, foot + new Vector2(38, 5), "Nord", HorizontalAlignment.Left, -1, 18, 6, MapStyle.Text);
            DrawString(font, foot + new Vector2(38, 5), "Nord", HorizontalAlignment.Left, -1, 18, new Color("f3e3c2"));
            // Une étiquette ne recouvre jamais une porte.
            foreach (var t in v._map.Tombs)
            {
                float s = zoom < 0.8f ? 5 : (t.Buildable ? 12 : 8) * zoom;
                taken.Add(new Rect2(xf * EntrancePos(t) + new Vector2(-s, zoom < 0.8f ? -s : -1.7f * s), new Vector2(2 * s, 2 * s)));
            }
            // Priorité : sélection, survol, constructibles, puis les autres.
            int Rank(int i) => i == v._selected ? 0 : i == v._hover ? 1 : v._map.Tombs[i].Buildable ? 2 : 3;
            foreach (int i in Enumerable.Range(0, v._map.Tombs.Count).OrderBy(Rank))
            {
                var t = v._map.Tombs[i];
                int rank = Rank(i);
                var p = xf * EntrancePos(t);
                if (!new Rect2(-50, -50, Size.X + 100, Size.Y + 100).HasPoint(p)) continue;
                bool done = TombSession.IsCompleted(t.Id);
                var color = done ? new Color("35b7b0") : t.Buildable ? new Color("f2c230") : new Color("f3e3c2");
                float r = t.Buildable ? 6 : 3.5f;
                // De près, la porte dessinée suffit ; de loin, une pastille la remplace.
                if (zoom < 0.8f) { DrawCircle(p, r + 2, MapStyle.Text); DrawCircle(p, r, color); }
                if (rank == 0) DrawArc(p, 13, 0, Mathf.Tau, 24, new Color("fff3d6"), 3);
                if (rank == 3 && zoom < 1.6f) continue;
                string text = rank < 2 ? $"{t.Number}  {t.Occupant}" : t.Buildable && zoom >= 0.9f ? $"{t.Number} {King(t)}" : t.Number;
                int size = rank < 3 ? 19 : 16;
                var ext = font.GetStringSize(text, HorizontalAlignment.Left, -1, size);
                float side = zoom < 0.8f ? 12 : (t.Buildable ? 14 : 10) * zoom + 4;
                var spots = new[] { new Vector2(side, 3), new Vector2(-side - ext.X, 3), new Vector2(-ext.X / 2, 24), new Vector2(-ext.X / 2, -side - 8), new Vector2(side, 20), new Vector2(-side - ext.X, 20), new Vector2(side, -14), new Vector2(-side - ext.X, -14) };
                Rect2 Box(Vector2 o) => new(p + o - new Vector2(2, size), ext + new Vector2(4, 0));
                int spot = rank < 2 ? 0 : Array.FindIndex(spots, o => !taken.Any(b => b.Intersects(Box(o))));
                if (spot < 0)
                {
                    if (rank == 3 || zoom < 0.8f) continue;
                    spot = 0; // de près, une tombe à construire garde toujours son nom
                }
                taken.Add(Box(spots[spot]));
                DrawStringOutline(font, p + spots[spot], text, HorizontalAlignment.Left, -1, size, 6, MapStyle.Text);
                DrawString(font, p + spots[spot], text, HorizontalAlignment.Left, -1, size, color);
            }
        }
    }
}
