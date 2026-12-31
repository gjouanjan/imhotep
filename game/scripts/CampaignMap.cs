using System.Globalization;
using System.Text.Json;
using Godot;
using Imhotep.Simulation.Campaign;

namespace Imhotep.Game;

/// <summary>
/// Carte d'Égypte et frise du temps : on y choisit la construction à découvrir. L'Égypte est d'abord une esquisse à l'encre ;
/// chaque monument raconté rend ses couleurs à sa région. Un bateau remonte ou descend le Nil jusqu'au site choisi.
/// Images et positions : outils/carte/generer_carte.py. Contenu : data/campagne/egypte.json.
///
/// Arguments (après « -- ») : --carte-capture image.png --carte-choix kheops --carte-zoom 2 --carte-ensemble
/// </summary>
public partial class CampaignMap : Node2D
{
    private const string Assets = "res://assets/carte/";
    private const int RevealSize = 200;          // carte d'éveil : 1 pixel pour 9 pixels de carte
    private const float RevealSeconds = 2.8f;

    /// <summary>Un lieu dessiné sur la carte : site de monuments, ou repère (carrière, port).</summary>
    public sealed class Place
    {
        public string Id = "", Name = "", Text = "";
        public bool IsSite;
        public Vector2 Position, Ground;
        public Sprite2D Sprite = null!;
        public Rect2 Bounds;
        public MonumentState State;
        public int Column;
    }

    /// <summary>Animal, navire ou boussole : encre et couleur superposées, la couleur apparaît avec l'éveil de la région.</summary>
    private sealed record Decor(string Id, Vector2 Position, Sprite2D Ink, Sprite2D Color);

    public CampaignDefinition Definition { get; private set; } = null!;
    /// <summary>Les monuments de la frise, du plus ancien au plus récent.</summary>
    public List<CampaignMonument> Told { get; private set; } = new();
    /// <summary>Monument à présenter à l'ouverture de la carte (celui dont on revient).</summary>
    public static string? Focus { get; set; }
    public string Chosen { get; private set; } = "";
    public List<Place> Places { get; } = new();
    public Place? Hovered { get; private set; }
    public Place? Selected { get; private set; }
    public MapCamera Camera { get; private set; } = null!;

    private readonly List<Vector2> _nile = new();
    private ShaderMaterial _mapMaterial = null!;
    private ImageTexture _revealTexture = null!;
    private readonly byte[] _reveal = new byte[RevealSize * RevealSize];
    private readonly Dictionary<string, float> _awake = new();   // site -> éveil de 0 à 1 (animé)
    private bool _revealDirty = true;
    private Vector2 _size;
    private Color _clearColor;
    private int _cell;
    private float _pixel;                        // taille d'un pixel de vignette sur la carte
    private Rect2 _boatRegion;
    private readonly List<Decor> _decors = new();
    private Node2D _marks = null!;
    private Sprite2D _boat = null!;
    private float _boatAt, _boatTarget, _boatSpeed;
    private double _time;
    private CampaignMapHud _hud = null!;
    private KnowledgeLayer _knowledge = null!;

    public void OpenPantheon(string monument = "") => _knowledge.OpenPantheon(monument);

    public override void _Ready()
    {
        try { Open(); }
        catch (Exception e)
        {
            // Une carte à moitié construite serait un écran mort : on prévient et on revient à l'accueil.
            GD.PushError($"Carte impossible à ouvrir : {e}");
            ProcessMode = ProcessModeEnum.Disabled;
            foreach (var child in GetChildren()) child.QueueFree();
            HomeScreen.Notice = "La carte n'a pas pu s'ouvrir. Il manque peut-être de la mémoire : ferme quelques programmes, puis réessaie. Ton carnet est conservé.";
            Callable.From(() => CampaignSession.ReturnHome(GetTree())).CallDeferred();
        }
    }

    private void Open()
    {
        var args = ParseArgs();
        Definition = CampaignSession.Definition;
        Told = Definition.Monuments.Where(m => CampaignSession.IsPlayable(m.Id)).OrderBy(m => CampaignSession.YearOf(m)).ThenBy(m => m.Year).ToList();

        _clearColor = RenderingServer.GetDefaultClearColor();
        RenderingServer.SetDefaultClearColor(new Color("241a14"));
        BuildMap();
        Loading.At(0.5f);
        Camera = new MapCamera { Name = "Camera", MapSize = _size };
        AddChild(Camera);
        Camera.MakeCurrent();
        _hud = new CampaignMapHud { Name = "Hud" };
        _hud.Init(this);
        AddChild(_hud);
        Loading.At(0.75f);

        _knowledge = new KnowledgeLayer { Name = "Savoir" };
        _knowledge.Init(new KnowledgeBrowser(on => { Camera.ProcessMode = on ? ProcessModeEnum.Inherit : ProcessModeEnum.Disabled; SetProcessUnhandledInput(on); }), args);
        AddChild(_knowledge);
        Loading.At(1);
        _knowledge.HideHud(); // la carte a son propre bouton
        RefreshStates();
        foreach (var p in Places.Where(p => p.IsSite)) _awake[p.Id] = Focus != null && Definition.Monument(Focus).Site == p.Id ? 0.6f : AwakeTarget(p);
        string start = args.GetValueOrDefault("carte-choix") ?? Focus ?? Told.FirstOrDefault(m => StorySession.Exists(m.Id))?.Id ?? Told[0].Id;
        Focus = null;
        Choose(start, travel: false);

        PlaceBoat(sailing: false);
        if (args.TryGetValue("carte-zoom", out var zoom))
        {
            Camera.TargetZoom = float.Parse(zoom, CultureInfo.InvariantCulture);
            if (Selected != null) Camera.Focus(Selected.Position);
        }
        if (args.ContainsKey("carte-ensemble")) Camera.Overview();
        Camera.Snap();
        if (args.TryGetValue("carte-capture", out var path)) Capture(path);
        GD.Print($"Carte ouverte : {Places.Count} lieux");
    }

    public override void _ExitTree() => RenderingServer.SetDefaultClearColor(_clearColor);

    public Place Site(string id) => Places.First(p => p.IsSite && p.Id == id);

    // ------------------------------------------------------------------ construction

    private void BuildMap()
    {
        using var doc = JsonDocument.Parse(Godot.FileAccess.GetFileAsString("res://data/campagne/carte.json"));
        var root = doc.RootElement;
        _size = new Vector2(root.GetProperty("largeur").GetInt32(), root.GetProperty("hauteur").GetInt32());
        _cell = root.GetProperty("case").GetInt32();
        _pixel = 1f / root.GetProperty("densite").GetInt32();
        _boatRegion = Region(root.GetProperty("bateau"));
        var landmark = Region(root.GetProperty("repere"));
        var anchor = new Vector2(root.GetProperty("ancre")[0].GetInt32(), root.GetProperty("ancre")[1].GetInt32());
        foreach (var p in root.GetProperty("nil").EnumerateArray()) _nile.Add(new Vector2(p[0].GetSingle(), p[1].GetSingle()));

        _revealTexture = ImageTexture.CreateFromImage(Image.CreateFromData(RevealSize, RevealSize, false, Image.Format.R8, _reveal));
        _mapMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/carte.gdshader") };
        var color = Picture("carte_couleur.png");
        _mapMaterial.SetShaderParameter("couleur", color);
        _mapMaterial.SetShaderParameter("papyrus", Picture("carte_papyrus.png"));
        _mapMaterial.SetShaderParameter("eau", Picture("carte_eau.png"));
        _mapMaterial.SetShaderParameter("eveil", _revealTexture);
        // Le papyrus est posé sur une table de bois : vue en entier, la carte ne flotte pas dans le noir.
        var under = new CanvasLayer { Name = "Table", Layer = -10 };
        var table = new TextureRect { Texture = WoodStyle.Art("corps"), StretchMode = TextureRect.StretchModeEnum.Tile, Modulate = new Color(0.5f, 0.47f, 0.45f), MouseFilter = Control.MouseFilterEnum.Ignore };
        table.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(under);
        HudFrame.On(under).AddChild(table);
        AddChild(new Sprite2D { Name = "Carte", Texture = color, Centered = false, Material = _mapMaterial });

        _marks = new Node2D { Name = "Traits" };
        _marks.Draw += DrawMarks;
        AddChild(_marks);

        var atlas = Picture("vignettes.png");
        var crisp = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/pixel_net.gdshader") };
        crisp.SetShaderParameter("atlas", atlas);
        var decors = new Node2D { Name = "Decors" };
        AddChild(decors);
        foreach (var d in root.GetProperty("decors").EnumerateArray())
        {
            var decor = new Decor(d.GetProperty("id").GetString()!, new Vector2(d.GetProperty("x").GetInt32(), d.GetProperty("y").GetInt32()), Part("encre"), Part("couleur"));
            decors.AddChild(decor.Ink);
            decors.AddChild(decor.Color);
            _decors.Add(decor);

            Sprite2D Part(string key) => new()
            {
                Texture = atlas, Material = crisp, Scale = new Vector2(_pixel, _pixel), RegionEnabled = true, RegionRect = Region(d.GetProperty(key)),
            };
        }

        var sprites = new Node2D { Name = "Lieux", YSortEnabled = true };
        AddChild(sprites);

        var columns = root.GetProperty("vignettes").EnumerateArray().Select(v => v.GetString()!).ToList();
        foreach (var s in Definition.Sites)
        {
            var at = root.GetProperty("sites").GetProperty(s.Id);
            AddPlace(new Place { Id = s.Id, Name = s.Name, IsSite = true, Column = columns.IndexOf(s.Vignette) }, at, new Rect2(columns.IndexOf(s.Vignette) * _cell, 0, _cell, _cell), anchor, new Rect2(-26, -34, 52, 44));
        }
        var kinds = root.GetProperty("genres_reperes").EnumerateArray().Select(v => v.GetString()!).ToList();
        foreach (var l in Definition.Landmarks)
        {
            var at = root.GetProperty("reperes").GetProperty(l.Id);
            var region = new Rect2(landmark.Position + new Vector2(kinds.IndexOf(l.Kind) * landmark.Size.X, 0), landmark.Size);
            AddPlace(new Place { Id = l.Id, Name = l.Name, Text = l.Text }, at, region, new Vector2(landmark.Size.X / 2, landmark.Size.Y - 16), new Rect2(-12, -18, 24, 25));
        }

        _boat = new Sprite2D { Name = "Bateau", Texture = atlas, Material = crisp, Scale = new Vector2(_pixel, _pixel), RegionEnabled = true, RegionRect = _boatRegion, ZIndex = 1 };
        AddChild(_boat);

        static Rect2 Region(JsonElement r) => new(r[0].GetInt32(), r[1].GetInt32(), r[2].GetInt32(), r[3].GetInt32());

        void AddPlace(Place p, JsonElement at, Rect2 region, Vector2 pivot, Rect2 bounds)
        {
            var ground = at.GetProperty("sol");
            p.Position = new Vector2(at.GetProperty("x").GetInt32(), at.GetProperty("y").GetInt32());
            p.Ground = new Vector2(ground[0].GetInt32(), ground[1].GetInt32());
            p.Bounds = new Rect2(p.Position + bounds.Position, bounds.Size);
            p.Sprite = new Sprite2D
            {
                Texture = atlas, Material = crisp, Centered = false, Offset = -pivot, Position = p.Position,
                Scale = new Vector2(_pixel, _pixel), RegionEnabled = true, RegionRect = region,
            };
            sprites.AddChild(p.Sprite);
            Places.Add(p);
        }
    }

    /// <summary>Image de la carte ; une image absente ou illisible arrête la construction au lieu de laisser un vide.</summary>
    private static Texture2D Picture(string file) =>
        GD.Load<Texture2D>(Assets + file) ?? throw new InvalidOperationException($"Image de la carte illisible : {file}");

    // ------------------------------------------------------------------ états et éveil

    private void RefreshStates()
    {
        foreach (var p in Places.Where(p => p.IsSite))
        {
            var here = Told.Where(m => m.Site == p.Id).ToList();
            p.State = here.Any(m => StorySession.Exists(m.Id) && StorySession.Of(m.Id).Finished) ? MonumentState.Completed : here.Any(m => StorySession.Exists(m.Id)) ? MonumentState.Available
                : here.Count > 0 ? MonumentState.ComingSoon : MonumentState.Locked;
            UpdateSprite(p);
        }
    }

    private void UpdateSprite(Place p)
    {
        if (p.IsSite)
        {
            bool inked = p.State is MonumentState.Locked or MonumentState.ComingSoon;
            p.Sprite.RegionRect = new Rect2(p.Column * _cell, inked ? _cell : 0, _cell, _cell);
        }
        p.Sprite.Modulate = p.State == MonumentState.Locked ? new Color(1, 1, 1, 0.4f) : Colors.White;
    }

    /// <summary>Une découverte menée au bout éveille largement sa région ; une découverte ouverte, déjà un peu.</summary>
    private float AwakeTarget(Place p) =>
        p.State == MonumentState.Completed ? 1f : p.State == MonumentState.Available ? 0.6f : 0f;

    private void UpdateReveal(double delta)
    {
        float step = (float)delta / RevealSeconds;
        foreach (var p in Places.Where(p => p.IsSite))
        {
            float now = _awake[p.Id], next = Mathf.MoveToward(now, AwakeTarget(p), step);
            if (next == now) continue;
            _awake[p.Id] = next;
            _revealDirty = true;
        }
        if (!_revealDirty) return;
        _revealDirty = false;

        float cell = _size.X / RevealSize;
        var sources = Places.Where(p => p.IsSite && _awake[p.Id] > 0).Select(p => (p.Position, Radius: 330f * _awake[p.Id])).ToList();
        for (int y = 0; y < RevealSize; y++)
            for (int x = 0; x < RevealSize; x++)
            {
                var at = new Vector2((x + 0.5f) * cell, (y + 0.5f) * cell);
                float v = 0;
                foreach (var (pos, radius) in sources)
                {
                    if (v >= 1) break;
                    v = Mathf.Max(v, Mathf.Clamp((radius - at.DistanceTo(pos)) / (radius * 0.45f), 0, 1));
                }
                _reveal[y * RevealSize + x] = (byte)(v * 255);
            }
        _revealTexture.Update(Image.CreateFromData(RevealSize, RevealSize, false, Image.Format.R8, _reveal));
    }

    // ------------------------------------------------------------------ interactions

    /// <summary>Choisit un monument, depuis la frise ou depuis la carte : l'une suit toujours l'autre.</summary>
    public void Choose(string monument, bool travel = true)
    {
        Chosen = monument;
        Select(Site(Definition.Monument(monument).Site), travel);
        _hud.Present(Definition.Monument(monument));
    }

    private void Select(Place place, bool travel)
    {
        Selected = place;
        {
            _boatTarget = NearestNile(place.Ground);
            _boatSpeed = Mathf.Max(18f, Mathf.Abs(_boatTarget - _boatAt) / 2.6f);
            if (!travel) _boatAt = _boatTarget;
            // La fiche tient la gauche de l'écran, la frise le bas : le site se place entre les deux.
            Camera.Focus(place.Position + new Vector2(-90, 60) * (2 / Camera.TargetZoom));
        }
    }

    public void Begin(int step = -1)
    {
        if (StorySession.Exists(Chosen)) StorySession.Open(GetTree(), Chosen, step);
    }

    /// <summary>Revient devant le monument achevé, une fois la visite faite.</summary>
    public void Return()
    {
        if (StorySession.Exists(Chosen)) StorySession.Open(GetTree(), Chosen, finished: true);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false } click)
        {
            if (Camera.WasDragged) return;
            var hit = PlaceAt(GetCanvasTransform().AffineInverse() * click.Position);
            if (hit is { IsSite: true } && Told.Where(m => m.Site == hit.Id).ToList() is { Count: > 0 } here) Choose(here[(here.FindIndex(m => m.Id == Chosen) + 1) % here.Count].Id);
            return;
        }
        if (@event is not InputEventKey { Pressed: true, Echo: false } key) return;
        switch (key.Keycode)
        {
            case Key.Escape: CampaignSession.ReturnHome(GetTree()); break;
            case Key.Home: Camera.Overview(); break;
            case Key.Right or Key.Pagedown: Step(1); break;
            case Key.Left or Key.Pageup: Step(-1); break;
            case Key.Enter or Key.Space: Begin(); break;
        }
    }

    /// <summary>Parcourt la frise au clavier.</summary>
    public void Step(int dir) => Choose(Told[(Told.FindIndex(m => m.Id == Chosen) + dir + Told.Count) % Told.Count].Id);

    private Place? PlaceAt(Vector2 world) =>
        Places.Where(p => p.Bounds.HasPoint(world)).OrderByDescending(p => p.Position.Y).FirstOrDefault();

    // ------------------------------------------------------------------ animation

    public override void _Process(double delta)
    {
        _time += delta;
        UpdateReveal(delta);
        Hovered = _hud.MouseOverPanel ? null : PlaceAt(GetGlobalMousePosition());

        _boatAt = Mathf.MoveToward(_boatAt, _boatTarget, _boatSpeed * (float)delta);
        PlaceBoat(_boatAt != _boatTarget);

        foreach (var p in Places)
        {
            bool lift = p == Hovered || p == Selected;
            p.Sprite.Position = p.Position - new Vector2(0, lift ? 2 : 0);
        }
        AnimateDecors();
        _marks.QueueRedraw();
    }

    private void AnimateDecors()
    {
        float t = (float)_time;
        foreach (var d in _decors)
        {
            var sway = d.Id switch
            {
                "navire" => new Vector2(0, Mathf.Sin(t * 1.4f)),
                "faucon" => new Vector2(Mathf.Sin(t * 0.35f) * 14, Mathf.Sin(t * 0.7f) * 5),
                _ => Vector2.Zero,
            };
            d.Ink.Position = d.Color.Position = ((d.Position + sway) / _pixel).Round() * _pixel;
            float cell = _size.X / RevealSize;
            float awake = _reveal[(int)(d.Position.Y / cell) * RevealSize + (int)(d.Position.X / cell)] / 255f;
            d.Color.Modulate = new Color(1, 1, 1, awake);
            d.Ink.Modulate = new Color(1, 1, 1, (1 - awake) * 0.8f);
        }
    }

    private void PlaceBoat(bool sailing)
    {
        var (pos, dir) = NileAt(_boatAt);
        if (sailing) _boat.FlipH = dir.X * Mathf.Sign(_boatTarget - _boatAt) < 0;
        int frame = sailing ? 1 + (int)(_time * 5) % 4 : 0;      // voile ferlée à quai, quatre images en navigation
        _boat.RegionRect = new Rect2(_boatRegion.Position + new Vector2(frame * _boatRegion.Size.X, 0), _boatRegion.Size);
        _boat.Position = (pos + new Vector2(0, -8 + (sailing ? Mathf.Round(Mathf.Sin((float)_time * 7)) : Mathf.Round(Mathf.Sin((float)_time * 2) * 0.6f)))).Round();
    }

    /// <summary>Traits vers l'emplacement réel, et anneau doré sous les chantiers ouverts ou le site choisi.</summary>
    private void DrawMarks()
    {
        foreach (var p in Places)
        {
            if (!p.IsSite || p.State == MonumentState.Locked) continue;
            bool strong = p == Hovered || p == Selected;
            var ink = new Color(MapStyle.Ink, p.Sprite.Modulate.A * (strong ? 1f : 0.5f));
            if (p.Ground.DistanceTo(p.Position) > 14)
            {
                _marks.DrawLine(p.Position, p.Ground, ink, strong ? 1.6f : 1f);
                _marks.DrawRect(new Rect2(p.Ground - new Vector2(2, 2), new Vector2(4, 4)), ink);
            }
            if (p.State != MonumentState.Available && p != Selected) continue;
            float pulse = 0.5f + 0.5f * Mathf.Sin((float)_time * 3f);
            var gold = p.State == MonumentState.Available ? new Color(MapStyle.Gold, 0.55f + 0.45f * pulse) : new Color(MapStyle.PapyrusLight, 0.9f);
            Ring(p.Position + new Vector2(0, -1), 33 + (p.State == MonumentState.Available ? 3 * pulse : 0), gold);
        }
    }

    private void Ring(Vector2 c, float rx, Color color)
    {
        var pts = new Vector2[41];
        for (int i = 0; i <= 40; i++) pts[i] = c + new Vector2(Mathf.Cos(i * Mathf.Tau / 40) * rx, Mathf.Sin(i * Mathf.Tau / 40) * rx / 2);
        _marks.DrawPolyline(pts, new Color(MapStyle.Ink, color.A * 0.7f), 4f);
        _marks.DrawPolyline(pts, color, 2f);
    }

    private float NearestNile(Vector2 p)
    {
        int best = 0;
        for (int i = 1; i < _nile.Count; i++)
            if (_nile[i].DistanceSquaredTo(p) < _nile[best].DistanceSquaredTo(p)) best = i;
        return best;
    }

    private (Vector2 Position, Vector2 Direction) NileAt(float t)
    {
        int i = Mathf.Clamp((int)t, 0, _nile.Count - 2);
        return (_nile[i].Lerp(_nile[i + 1], t - i), _nile[i + 1] - _nile[i]);
    }

    // ------------------------------------------------------------------ outils

    private static Dictionary<string, string> ParseArgs()
    {
        var d = new Dictionary<string, string>();
        var args = OS.GetCmdlineUserArgs();
        for (int i = 0; i < args.Length; i++)
            if (args[i].StartsWith("--"))
                d[args[i][2..]] = i + 1 < args.Length && !args[i + 1].StartsWith("--") ? args[++i] : "1";
        return d;
    }

    private async void Capture(string path)
    {
        await ToSignal(GetTree().CreateTimer(1.2), SceneTreeTimer.SignalName.Timeout);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        GetViewport().GetTexture().GetImage().SavePng(path);
        GD.Print($"Capture enregistrée : {path}");
        GetTree().Quit();
    }
}
