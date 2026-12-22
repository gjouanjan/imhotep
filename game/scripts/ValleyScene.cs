using System.Globalization;
using Godot;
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
    private Label _title = null!, _sub = null!, _text = null!, _accuracy = null!, _count = null!;
    private Button _build = null!, _restart = null!;
    private Label _sheet = null!;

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
        _camera.Position = EntrancePos(kings) + new Vector2(120, -20);
        _camera.MakeCurrent();

        var layer = new CanvasLayer();
        AddChild(layer);
        _markers = new Markers { Valley = this, MouseFilter = Control.MouseFilterEnum.Ignore };
        _markers.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(_markers);
        BuildPanels(layer);

        if (args.TryGetValue("select", out var id)) Select(_map.Tombs.FindIndex(t => t.Id == id), true);
        if (args.TryGetValue("zoom", out var z)) _camera.TargetZoom = float.Parse(z, CultureInfo.InvariantCulture);
        if (args.ContainsKey("ensemble")) { _camera.Position = new Vector2(2210, 1330); _camera.TargetZoom = 0.34f; }
        _camera.Zoom = new Vector2(_camera.TargetZoom, _camera.TargetZoom);
        if (args.TryGetValue("screenshot", out var shot)) Capture(shot);
    }

    private static Vector2 EntrancePos(ValleyMap.Entry t) => new Vector2(t.Screen[0], t.Screen[1]) * Pixel;

    private void BuildPanels(CanvasLayer layer)
    {
        var panel = TombUi.Panel();
        panel.AnchorLeft = panel.AnchorRight = 1;
        panel.OffsetLeft = -388; panel.OffsetRight = -8; panel.OffsetTop = 8;
        layer.AddChild(panel);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 6);
        panel.AddChild(box);
        _title = TombUi.Label(box, 20, _map.Name, true);
        _sub = TombUi.Label(box, 14, "", true, TombUi.Soft);
        _text = TombUi.Label(box, 14, "", true);
        _accuracy = TombUi.Label(box, 12, "", true, TombUi.Alert);
        _build = TombUi.Button(box, "Ouvrir le chantier", () => Open(true), 17);
        _restart = TombUi.Button(box, "Recommencer depuis le début", () => Open(false), 13);
        box.AddChild(new HSeparator());
        _count = TombUi.Label(box, 14, "", true);
        var order = new[] { "kv20", "kv34", "kv35", "wv22", "kv62", "kv57", "kv17", "kv7", "kv11", "kv9" };
        foreach (var id in order)
        {
            int i = _map.Tombs.FindIndex(t => t.Id == id);
            var t = _map.Tombs[i];
            string state = TombSession.IsCompleted(id) ? "  (achevée)" : CampaignSession.HasSavedSite(id) ? "  (en chantier)" : TombSession.Missing(id).Count > 0 ? "  (à venir)" : "";
            var b = TombUi.Button(box, $"{t.Number}  {t.Occupant}{state}", () => Select(i, true), 13);
            b.Alignment = HorizontalAlignment.Left;
        }
        box.AddChild(new HSeparator());
        TombUi.Button(box, "Carte d'Égypte (M)", () => CampaignSession.ReturnToMap(GetTree()), 14);
        TombUi.Button(box, "Voir les plans souterrains (T)", () => _plans.Visible = !_plans.Visible, 14);

        _sheet = new Label { Text = string.Join("\n", _map.Sources) + "\nStrates, ravines et sentiers dessinés pour le jeu.", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _sheet.AnchorTop = _sheet.AnchorBottom = 1;
        _sheet.OffsetLeft = 12; _sheet.OffsetTop = -96; _sheet.OffsetRight = 760; _sheet.OffsetBottom = -6;
        _sheet.GrowVertical = Control.GrowDirection.Begin;
        _sheet.VerticalAlignment = VerticalAlignment.Bottom;
        _sheet.AddThemeFontSizeOverride("font_size", 11);
        _sheet.AddThemeColorOverride("font_color", new Color("f3e3c2"));
        _sheet.AddThemeColorOverride("font_outline_color", TombUi.Ink);
        _sheet.AddThemeConstantOverride("outline_size", 5);
        layer.AddChild(_sheet);
        Select(-1, false);
    }

    private void Select(int i, bool center)
    {
        _selected = i;
        int done = _map.Tombs.Count(t => t.Buildable && TombSession.IsCompleted(t.Id));
        _count.Text = $"Tombes à construire, par ordre de règne : {done} achevée{(done > 1 ? "s" : "")} sur {_defs.Count}";
        bool any = i >= 0;
        var e = any ? _map.Tombs[i] : null;
        _title.Text = any ? $"{e!.Number}, {e.Occupant}" : _map.Name;
        _sub.Text = any ? $"{(e!.Dynasty == "Inconnue" ? "Époque inconnue" : e.Dynasty + " dynastie")}, entrée vers {e.Altitude:F0} m d'altitude" : "Rive ouest de Thèbes, au pied de la Cime";
        _text.Text = !any ? "Du XVIe au XIe siècle avant notre ère, les rois du Nouvel Empire y font creuser leurs tombes. Cliquez sur une entrée pour voir sa fiche."
            : e!.Buildable ? _defs[e.Id].Context : e.Note;
        _text.Visible = _text.Text.Length > 0;
        _accuracy.Text = any ? e!.AccuracyLabel : "";
        _accuracy.Visible = _accuracy.Text.Length > 0;
        var missing = any && e!.Buildable ? TombSession.Missing(e.Id) : Array.Empty<string>();
        if (missing.Count > 0)
        {
            _accuracy.Text = "À achever d'abord : " + string.Join(", ", missing.Select(m => CampaignSession.Definition.Monument(m).Name)) + ".";
            _accuracy.Visible = true;
        }
        _build.Visible = any && e!.Buildable;
        _build.Disabled = missing.Count > 0;
        bool save = any && CampaignSession.HasSavedSite(e!.Id);
        _build.Text = save ? "Reprendre le chantier" : "Ouvrir le chantier";
        _restart.Visible = _build.Visible && save;
        if (any && center) _camera.Position = EntrancePos(e!) + new Vector2(190 / _camera.TargetZoom, 0);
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
        int best = -1; float bestD = 18 * 18;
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
            var xf = GetViewport().GetCanvasTransform();
            float zoom = v._camera.Zoom.X;
            var font = ThemeDB.FallbackFont;
            var taken = new List<Rect2>();
            // Flèche du nord : la vue est tournée, le nord n'est pas en haut.
            var (nx, ny) = v._map.Project(1, 0, 0);
            var north = new Vector2(nx, ny).Normalized();
            var foot = new Vector2(50, 60);
            var tip = foot + north * 26;
            var side0 = north.Orthogonal() * 8;
            DrawCircle(foot, 34, new Color(TombUi.Ink, 0.75f));
            DrawLine(foot - north * 22, tip, new Color("f3e3c2"), 3);
            DrawColoredPolygon(new[] { tip, tip - north * 14 + side0, tip - north * 14 - side0 }, new Color("f2c230"));
            DrawString(font, foot + new Vector2(38, 5), "Nord", HorizontalAlignment.Left, -1, 14, new Color("f3e3c2"));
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
                if (zoom < 0.8f) { DrawCircle(p, r + 2, TombUi.Ink); DrawCircle(p, r, color); }
                if (rank == 0) DrawArc(p, 13, 0, Mathf.Tau, 24, new Color("fff3d6"), 3);
                if (rank == 3 && zoom < 1.6f) continue;
                string text = rank < 2 ? $"{t.Number}  {t.Occupant}" : t.Buildable && zoom >= 0.9f ? $"{t.Number} {t.Occupant.Split(" et ")[^1]}" : t.Number;
                int size = rank < 3 ? 15 : 12;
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
                DrawStringOutline(font, p + spots[spot], text, HorizontalAlignment.Left, -1, size, 6, TombUi.Ink);
                DrawString(font, p + spots[spot], text, HorizontalAlignment.Left, -1, size, color);
            }
        }
    }
}
