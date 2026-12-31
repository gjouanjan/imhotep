using Godot;
using Imhotep.Simulation.Excavation;

namespace Imhotep.Game;

/// <summary>
/// Vue en coupe d'une tombe : la roche est ouverte, on voit sols et parois du fond de chaque salle à sa vraie
/// profondeur, dans la même échelle qu'un ouvrier de 1,70 m. Un nœud par salle, redessiné seulement quand elle change.
/// </summary>
public partial class TombRenderer : Node2D
{
    /// <summary>
    /// Hauteur d'un mètre à l'écran. Une case mesure 1 m, soit 128 px pour une diagonale de √2 m, et la projection 2:1
    /// regarde le sol sous 30° : 128 / √2 × cos 30° = 78,4 px.
    /// </summary>
    public const float DepthPx = 78.4f;
    /// <summary>Hauteur d'accrochage des torches, en mètres.</summary>
    private const float TorchHeight = 1.35f;
    /// <summary>Bas d'une paroi qui reste plein quand le haut devient transparent pour laisser voir la salle de derrière.</summary>
    private const float GhostBase = 0.35f * DepthPx;

    private TombSimulation _sim = null!;
    /// <summary>Ce que les siècles ont fait de cette tombe ; null sur le chantier.</summary>
    private Simulation.Today.TombWear? _wear;
    private readonly HashSet<int> _deck = new();
    private Texture2D _gone = null!;
    private Texture2D _rock = null!, _floor = null!, _sand = null!, _gravel = null!, _earth = null!;
    private float[] _corner = Array.Empty<float>(); // profondeur de chaque coin de case
    private Room[] _rooms = Array.Empty<Room>();
    private readonly List<int> _dirty = new();
    private readonly Dictionary<(CellStage, int, int), Texture2D> _walls = new();
    private readonly List<(Sprite2D glow, Sprite2D flame, SpriteCell[] frames, float lift, bool flip, int cell)> _lamps = new();
    private readonly Dictionary<(int cell, int side), List<int>> _hides = new();
    private readonly Dictionary<int, HashSet<int>> _watchers = new(); // salle → salles dont une paroi la recouvre
    private Surface _surface = null!;
    private TombWalls? _decorated;
    private (int Left, int Bottom)[] _origins = Array.Empty<(int, int)>(); // coin ouest et bord sud de chaque salle, d'où se lisent ses parois
    private TombDecor _decor = null!;
    private double _redraw;
    private (bool, bool, bool, bool) _floors;
    private float _time;

    public int SelectedRoom { get; private set; } = -1;

    /// <summary>La falaise d'un temple ; null pour une tombe.</summary>
    public FacadeView? Facade { get; private set; }
    /// <summary>La statue dégagée d'une butte, avec son temple à ciel ouvert ; null ailleurs.</summary>
    public SphinxView? Statue { get; private set; }
    /// <summary>La salle à colonnes, sa terre et sa rampe ; null ailleurs.</summary>
    public HallView? Hall { get; private set; }
    public GateView? Gate { get; private set; }
    /// <summary>La salle de Karnak ou l'entrée de Louxor : ce qui se bâtit pierre à pierre.</summary>
    public BuiltView? Built => (BuiltView?)Hall ?? Gate;
    /// <summary>On voit l'intérieur : toujours dans une tombe, en coupe seulement dans un temple.</summary>
    public bool Inside => Built is { Outside: true } ? false : Facade is not { } f || f.Slice > 0.6f;
    internal bool HideBarque;
    private Node2D _inside = null!;

    public void Init(TombSimulation sim, Node2D entities)
    {
        _sim = sim;
        if (sim.Today && !sim.IsTemple) { _wear = TodayWorld.Book.Of(sim.Config.Tomb.Id)?.Tomb ?? new(); _gone = TombArt.Gone(_wear.Lost); if (_wear.Open) Deck(); }
        TextureRepeat = TextureRepeatEnum.Enabled;
        var plan = sim.Plan;
        _rock = TombArt.Ground(3); _floor = TombArt.Ground(3, 0.42f); _sand = TombArt.Ground(0); _gravel = TombArt.Ground(4); _earth = TombArt.Ground(2);
        ComputeCorners();
        _decorated = TombWalls.Of(sim.Config.Tomb.Id);
        _origins = plan.RoomCells.Select(cells => (cells.Min(k => plan.Cells[k].X), cells.Max(k => plan.Cells[k].Y))).ToArray();

        var bounds = WorldBounds().Grow(24000);
        var frame = new[] { bounds.Position, new Vector2(bounds.End.X, bounds.Position.Y), bounds.End, new Vector2(bounds.Position.X, bounds.End.Y) };
        // Ce qui se dresse dans les salles : trié avec les ouvriers, mais caché tant que l'on regarde un temple du dehors.
        entities.AddChild(_inside = new Node2D { Name = "Dedans", YSortEnabled = true });
        if (sim.IsRockTemple)
        {
            AddChild(Facade = new FacadeView { Name = "Falaise" });
            Facade.Init(sim, entities);
        }
        else if (sim.IsStatue)
        {
            AddChild(Statue = new SphinxView { Name = "Sphinx" });
            Statue.Init(sim, entities);
        }
        else if (sim.IsHall)
        {
            AddChild(Hall = new HallView { Name = "Salle" });
            Hall.Init(sim, entities);
        }
        else if (sim.IsGate)
        {
            AddChild(Gate = new GateView { Name = "Porte" });
            Gate.Init(sim, entities);
        }
        else AddChild(new Polygon2D { Texture = _rock, ZIndex = -30, Color = new Color(0.36f, 0.28f, 0.24f), Polygon = frame });
        if (!sim.IsTemple) AddChild(new Polygon2D { Texture = TombArt.Clouds(), ZIndex = -29, TextureScale = new Vector2(0.08f, 0.14f), Polygon = frame, TextureFilter = TextureFilterEnum.Linear });
        _surface = new Surface { Owner2 = this, ZIndex = -20 };
        AddChild(_surface);

        _rooms = new Room[plan.RoomCells.Length];
        // D'arrière en avant : une salle plus proche recouvre celles qui sont derrière elle.
        foreach (int r in Enumerable.Range(0, _rooms.Length).OrderBy(r => plan.RoomCells[r].Average(k => plan.Cells[k].X + plan.Cells[k].Y)))
        {
            _rooms[r] = new Room { Owner2 = this, Index = r, ZIndex = -10 };
            AddChild(_rooms[r]);
        }
        foreach (var (cell, room) in plan.Pillars)
        {
            if (sim.IsStatue || sim.IsBuilt) break; // SphinxView dresse ceux de la cour
            if (sim.Config.Tomb.Rooms[room].PillarCells == 2)
            {
                // Un seul dessin pour les quatre cases d'un pilier osiriaque : on le pose quand on rencontre la plus proche du spectateur.
                if (plan.Pillars.ContainsKey(cell + 1) || plan.Pillars.ContainsKey(cell + plan.Width)) continue;
                var king = new KingPillar { Sprite = SpriteBank.NewSprite(), Room = room, Cell = cell, East = cell % plan.Width < plan.FacadeAt.X };
                king.Sprite.Position = Iso.ToScreen(cell % plan.Width, cell / plan.Width);
                king.Sprite.TextureFilter = TextureFilterEnum.LinearWithMipmaps;
                _inside.AddChild(king.Sprite);
                _kings.Add(king);
                continue;
            }
            var p = new Pillar { Owner2 = this, RoomIndex = room, Cell = cell };
            float d = PillarDepth(cell, room);
            p.Position = Iso.ToScreen(cell % plan.Width + 0.5f, cell / plan.Width + 0.5f) - new Vector2(0, d * WorkerRenderer.SortPerLayer);
            p.DrawLift = d * (DepthPx + WorkerRenderer.SortPerLayer);
            if (_wear != null) p.TextureRepeat = TextureRepeatEnum.Enabled;
            _inside.AddChild(p);
            _rooms[room].Pillars.Add(p);
        }
        if (sim.IsRockTemple)
        {
            // Les quatre dieux sont taillés dans le mur du fond du sanctuaire.
            var back = plan.RoomCells[plan.BurialRoom].Select(k => plan.Cells[k]).Where(c => !c.Gate).ToList();
            _gods = SpriteBank.NewSprite();
            _gods.TextureFilter = TextureFilterEnum.LinearWithMipmaps;
            _gods.Position = Iso.ToScreen(plan.FacadeAt.X, back.Min(c => c.Y) + 0.05f);
            _inside.AddChild(_gods);
        }
        _nearFirst = plan.Cells.Select((c, k) => (Near: c.X + c.Y, Item: (k, (Pillar?)null)))
            .Concat(_rooms.SelectMany(r => r.Pillars).Select(p => (Near: p.Cell % plan.Width + p.Cell / plan.Width, Item: (-1, (Pillar?)p)))).OrderByDescending(e => e.Near).Select(e => e.Item).ToList();
        FindHidden();
        PlaceLamps(_inside);
        _decor = new TombDecor(sim, entities, _inside, () => !HideBarque && Built is not { Outside: true });
    }

    /// <summary>Paroi à une étape, dessinée à la hauteur de la salle (arrondie à 8 px) la première fois qu'on la voit.</summary>
    private Texture2D WallTexture(CellStage stage, int variant, float h)
    {
        var key = (stage, variant, Math.Max(12, Mathf.RoundToInt(h / 8f)) * 8);
        if (_walls.TryGetValue(key, out var t)) return t;
        var palette = _sim.Config.Tomb.Palette;
        return _walls[key] = TombArt.Wall(stage, variant, palette.Style, new Color(palette.Background), key.Item3);
    }

    /// <summary>
    /// À l'échelle réelle, la paroi d'une salle proche peut cacher la salle de derrière. On note, pour chaque pan de paroi,
    /// les cases qu'il recouvre : dès que l'une d'elles est creusée, le haut du pan devient transparent.
    /// </summary>
    private void FindHidden()
    {
        var plan = _sim.Plan;
        var centers = plan.Cells.Select(c => CellCenter(c.Cell)).ToArray();
        for (int k = 0; k < plan.Cells.Count; k++)
        {
            var c = plan.Cells[k];
            float h = c.Height * DepthPx;
            for (int side = 0; side < 2; side++)
            {
                var a = Corner(c.X, c.Y);
                var q = side == 0 ? Corner(c.X, c.Y + 1) : Corner(c.X + 1, c.Y);
                var mid = (a + q) / 2f;
                List<int>? hidden = null;
                for (int j = 0; j < plan.Cells.Count; j++)
                {
                    var o = plan.Cells[j];
                    if (o.Room == c.Room || o.X + o.Y >= c.X + c.Y || Mathf.Abs(centers[j].X - mid.X) > 60) continue;
                    if (centers[j].Y > mid.Y - GhostBase || centers[j].Y < mid.Y - h) continue;
                    (hidden ??= new()).Add(j);
                    if (!_watchers.TryGetValue(o.Room, out var w)) _watchers[o.Room] = w = new();
                    w.Add(c.Room);
                }
                if (hidden != null) _hides[(k, side)] = hidden;
            }
        }
    }

    private bool Ghost(int k, int side) => _hides.TryGetValue((k, side), out var cells) && cells.Any(j => _sim.Stage[j] != CellStage.Rock);

    private sealed class KingPillar { public Sprite2D Sprite = null!; public int Room, Cell; public bool East; public string Shown = ""; }
    private readonly List<KingPillar> _kings = new();
    private Sprite2D? _gods;
    private string _godsShown = "";

    /// <summary>Piliers et dieux suivent l'état des cases qui les entourent : dégagés, sculptés, peints.</summary>
    private void ShowStatues()
    {
        var plan = _sim.Plan;
        string State(CellStage s) => s >= CellStage.Painted && !_sim.Today ? "peint" : s >= CellStage.Dressed ? "taille" : "brut";
        foreach (var k in _kings)
        {
            var near = new[] { k.Cell + 1, k.Cell + plan.Width, k.Cell + 1 - plan.Width, k.Cell - 1 + plan.Width }.Select(c => plan.CellAt[c]).Where(c => c >= 0).Select(c => _sim.Stage[c]).ToList();
            k.Sprite.Visible = near.Any(s => s != CellStage.Rock);
            string name = $"pilier_{(k.East ? "vers" : "dos")}_{State(near.Min())}";
            if (k.Sprite.Visible && k.Shown != name) FacadeView.Show(k.Sprite, k.Shown = name);
        }
        if (_gods == null) return;
        var room = plan.RoomCells[plan.BurialRoom].Where(k => !plan.Cells[k].Gate).ToList();
        int back = room.Min(k => plan.Cells[k].Y);
        var last = room.Where(k => plan.Cells[k].Y <= back + 1).Select(k => _sim.Stage[k]).ToList();
        _gods.Visible = last.All(s => s != CellStage.Rock);
        string gods = "dieux_" + State(last.Min());
        if (_gods.Visible && _godsShown != gods) FacadeView.Show(_gods, _godsShown = gods);
    }

    private float PillarDepth(int cell, int room)
    {
        var plan = _sim.Plan;
        int x = cell % plan.Width, y = cell / plan.Width;
        return plan.RoomCells[room].Select(k => plan.Cells[k]).OrderBy(c => Math.Abs(c.X - x) + Math.Abs(c.Y - y)).First().Depth;
    }

    private void ComputeCorners()
    {
        var plan = _sim.Plan;
        int w = plan.Width + 1, h = plan.Height + 1;
        _corner = new float[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float sum = 0; int n = 0;
                for (int j = -1; j <= 0; j++)
                    for (int i = -1; i <= 0; i++)
                    {
                        int cx = x + i, cy = y + j;
                        if (cx < 0 || cy < 0 || cx >= plan.Width || cy >= plan.Height) continue;
                        if (plan.CellAt[cy * plan.Width + cx] is var k and >= 0) { sum += plan.Cells[k].Depth; n++; }
                    }
                _corner[y * w + x] = n > 0 ? sum / n : 0;
            }
        // Le parvis reste au niveau zéro.
        foreach (int c in plan.Apron)
        {
            int x = c % plan.Width, y = c / plan.Width;
            foreach (var (i, j) in new[] { (0, 0), (1, 0), (0, 1), (1, 1) }) _corner[(y + j) * w + x + i] = 0;
        }
    }

    private Vector2 Corner(int x, int y) => Iso.ToScreen(x, y) + new Vector2(0, _corner[y * (_sim.Plan.Width + 1) + x] * DepthPx);

    public Vector2 CellCenter(int cell)
    {
        int x = cell % _sim.Plan.Width, y = cell / _sim.Plan.Width;
        return (Corner(x, y) + Corner(x + 1, y) + Corner(x + 1, y + 1) + Corner(x, y + 1)) / 4f;
    }

    public Vector2 RoomCenter(int room)
    {
        var sum = Vector2.Zero;
        foreach (int k in _sim.Plan.RoomCells[room]) sum += CellCenter(_sim.Plan.Cells[k].Cell);
        return sum / _sim.Plan.RoomCells[room].Count;
    }

    public Rect2 WorldBounds()
    {
        // Du dehors, un temple tient dans sa façade et le parvis devant elle.
        if (Facade is { } front && !front.Cut)
        {
            var seen = new Rect2(front.At(0, 0, 0), Vector2.Zero);
            foreach (var (x, y, z) in new[] { (-21f, 4f, 36f), (21f, 4f, 36f), (-21f, 20f, 0f), (24f, 20f, 0f), (32f, 6f, 0f) }) seen = seen.Expand(front.At(x, y, z));
            return seen;
        }
        if (Statue is { } statue) return statue.Site();
        if (Built is { } built) return built.Site();
        var r = new Rect2(CellCenter(_sim.Plan.Apron[0]), Vector2.Zero);
        if (Facade is { } cliff) r = new Rect2(CellCenter(_sim.Plan.Cells[0].Cell), Vector2.Zero).Expand(cliff.At(0, 15, 0)).Expand(cliff.At(0, -20, 9)); // les salles d'abord ; le parvis se voit du dehors
        else foreach (int c in _sim.Plan.Apron) r = r.Expand(CellCenter(c));
        foreach (var c in _sim.Plan.Cells) r = r.Expand(CellCenter(c.Cell));
        return r;
    }

    public int RoomAt(Vector2 world)
    {
        int best = -1; float bestD = 60f * 60f;
        if (!Inside) return best;
        foreach (var c in _sim.Plan.Cells)
        {
            var d = (CellCenter(c.Cell) - world) * new Vector2(1, 2);
            if (d.LengthSquared() < bestD) { bestD = d.LengthSquared(); best = c.Room; }
        }
        return best;
    }

    /// <summary>Le nom du roi que l'on touche du doigt à cet endroit de l'écran, dessiné ou peint ; null hors d'un cartouche.</summary>
    public string? CartoucheAt(Vector2 world)
    {
        if (Built is { } built) return built.CartoucheAt(world);
        if (_decorated == null || !Inside) return null;
        string? behind = null; // vu à travers une paroi transparente
        // Du plus proche au plus lointain : la première pierre opaque arrête le regard.
        foreach (var (k, pillar) in _nearFirst)
        {
            if (pillar != null)
            {
                if (pillar.NameAt(world, out bool solid) is { } name) return name;
                if (solid) return behind;
                continue;
            }
            var c = _sim.Plan.Cells[k];
            if (_sim.Stage[k] == CellStage.Rock) continue;
            for (int side = 1; side >= 0; side--)
            {
                var (nx, ny) = side == 0 ? (c.X - 1, c.Y) : (c.X, c.Y - 1);
                Vector2 a = Corner(c.X, c.Y), q = side == 0 ? Corner(c.X, c.Y + 1) : Corner(c.X + 1, c.Y);
                var (l, r) = a.X < q.X ? (a, q) : (q, a);
                float t = (world.X - l.X) / (r.X - l.X);
                if (t is < 0 or >= 1) continue;
                float z = (Mathf.Lerp(l.Y, r.Y, t) - world.Y) / DepthPx, from = 0;
                if (z < 0 || z > c.Height) continue;
                if (Open(nx, ny))
                {
                    if (_sim.Plan.CellAt[ny * _sim.Plan.Width + nx] is not (var n and >= 0) || _sim.Plan.Cells[n] is var o && o.Room == c.Room && o.Gate == c.Gate) continue;
                    from = o.Height;
                }
                if (z < from) continue;
                string? name = null;
                if (_sim.Stage[k] >= CellStage.Drafted && (from > 0 || Outside(c, nx - c.X, ny - c.Y)))
                    name = _decorated.NameAt(_sim.Config.Tomb.Rooms[c.Room].Id, side == 0 ? "g" : "d", (side == 0 ? _origins[c.Room].Bottom - c.Y : c.X - _origins[c.Room].Left) + t, z);
                if (z * DepthPx > GhostBase && Ghost(k, side)) { behind ??= name; continue; }
                return name ?? behind;
            }
        }
        return behind;
    }

    /// <summary>Au moins un nom de roi est peint quelque part.</summary>
    public bool NamesShown => Built != null ? Built.NamesShown : _decorated is { HasNames: true } && Inside && _sim.Stage.Any(s => s == CellStage.Painted);

    /// <summary>Cases et piliers, du plus proche du spectateur au plus lointain.</summary>
    private List<(int Cell, Pillar? Pillar)> _nearFirst = new();

    /// <summary>Redessine les sols : la vue de la salle a changé, ou la terre l'a découverte.</summary>
    public void FloorsChanged() { foreach (var r in _rooms) r.QueueRedraw(); }

    public void Select(int room)
    {
        int old = SelectedRoom;
        SelectedRoom = room;
        if (old >= 0) _rooms[old].QueueRedraw();
        if (room >= 0) _rooms[room].QueueRedraw();
    }

    private void PlaceLamps(Node2D entities)
    {
        var glow = TombArt.Glow();
        var add = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        foreach (var cells in _sim.Plan.RoomCells)
        {
            var placed = new List<RockCell>();
            foreach (int k in cells)
            {
                var c = _sim.Plan.Cells[k];
                if (!c.Edge || c.Gate || _sim.Config.Tomb.Rooms[c.Room].OpenAir) continue;
                if (placed.Any(p => Math.Abs(p.X - c.X) + Math.Abs(p.Y - c.Y) < 6)) continue;
                placed.Add(c);
                // Torche fichée dans la paroi du fond ; du côté ouvert de la coupe, un brasero posé au sol.
                bool right = Outside(c, 0, -1), left = Outside(c, -1, 0), onWall = right || left;
                var flame = SpriteBank.NewSprite();
                flame.Scale = Vector2.One * (onWall ? 1.1f : 1.3f);
                var at = onWall ? right ? new Vector2(c.X + 0.5f, c.Y) : new Vector2(c.X, c.Y + 0.5f) : new Vector2(c.X + 0.5f, c.Y + 0.5f);
                flame.Position = Iso.ToScreen(at.X, at.Y) + (onWall ? SpriteBank.TorchOffset(right, flame.Scale.X) : Vector2.Zero) - new Vector2(0, c.Depth * WorkerRenderer.SortPerLayer);
                flame.Visible = false;
                entities.AddChild(flame);
                float lift = (onWall ? Math.Min(TorchHeight, c.Height * 0.6f) * DepthPx : 0) - c.Depth * (DepthPx + WorkerRenderer.SortPerLayer);
                var s = new Sprite2D { Texture = glow, Material = add, Position = CellCenter(c.Cell) - new Vector2(0, onWall ? 60 : 20), Scale = new Vector2(3.4f, 3.4f), ZIndex = 5, Visible = false };
                AddChild(s);
                _lamps.Add((s, flame, SpriteBank.Frames(onWall ? "fx_torch_stand" : "fx_brazier"), lift, right, k));
            }
        }
    }

    /// <summary>Part de lumière d'une salle, de 0 à 1 ; null hors de la scène de fin.</summary>
    public Func<int, float>? Lit;
    /// <summary>Les lampes allumées : place à l'écran et salle.</summary>
    public IEnumerable<(Vector2 At, int Room)> Lamps => _lamps.Where(l => _sim.Stage[l.cell] != CellStage.Rock).Select(l => (l.glow.Position, _sim.Plan.Cells[l.cell].Room));

    public void Refresh(double delta, float alpha)
    {
        _time += (float)delta;
        _redraw -= delta;
        if (_redraw <= 0)
        {
            _redraw = 0.12; // plusieurs cases changent par seconde : on regroupe
            bool changed = _sim.TakeDirtyRooms(_dirty);
            if (changed && _sim.IsRockTemple) ShowStatues();
            if (changed) Statue?.RoomChanged();
            if (Built != null && _floors != (_sim.StonesLaid > 0, _sim.Raised, _sim.HallEmptied, Built.Outside)) { _floors = (_sim.StonesLaid > 0, _sim.Raised, _sim.HallEmptied, Built.Outside); FloorsChanged(); }
            if (changed)
                foreach (int r in _dirty)
                {
                    _rooms[r].QueueRedraw();
                    foreach (var p in _rooms[r].Pillars) p.QueueRedraw();
                    if (_watchers.TryGetValue(r, out var front)) foreach (int f in front) _rooms[f].QueueRedraw();
                }
        }
        if (Facade is { } cliff)
        {
            cliff.Refresh(delta);
            float seen = Mathf.Clamp((cliff.Slice - 0.6f) / 0.4f, 0, 1);
            _inside.Visible = seen > 0;
            _inside.Modulate = new Color(1, 1, 1, seen);
            foreach (var r in _rooms) { r.Visible = seen > 0; r.Modulate = _inside.Modulate; }
        }
        Statue?.Refresh(delta);
        Built?.Refresh(delta);
        float strength = _sim.Oil > 0 ? 1f : 0.25f;
        for (int i = 0; i < _lamps.Count; i++)
        {
            var (s, flame, frames, lift, flip, k) = _lamps[i];
            float lit = Lit?.Invoke(_sim.Plan.Cells[k].Room) ?? 1;
            s.Visible = flame.Visible = Inside && _sim.Stage[k] != CellStage.Rock && lit > 0.05f;
            if (_sim.Today)
            {
                // L'électricité : une lumière blanche qui ne vacille pas ; rien là où l'on ne va plus.
                flame.Visible = false;
                s.Visible &= _wear is not { Open: false };
                s.Modulate = new Color(0.95f, 1.22f, 2.5f, 0.8f);
                continue;
            }
            if (!s.Visible) continue;
            SpriteBank.Show(flame, frames[(int)(_time * 8f + i * 2) % frames.Length], flip, lift);
            s.Modulate = new Color(1, 1, 1, lit * strength * (0.86f + 0.14f * Mathf.Sin(_time * 7f + i * 2.1f) * Mathf.Sin(_time * 3.1f + i)));
        }
        _decor.Refresh(delta, alpha);
    }

    // ------------------------------------------------------------------ dessin d'une salle

    private static readonly Color PlanLine = new("d9694a", 0.75f), RockEdge = new("6b5140"), RockLip = new("54402f");

    private bool Open(int x, int y)
    {
        int c = y * _sim.Plan.Width + x;
        if (_sim.IsStatue && _sim.Plan.Pillars.ContainsKey(c)) return true; // SphinxView dresse ces piliers
        return _sim.Plan.CellAt[c] is var k and >= 0 ? _sim.Stage[k] != CellStage.Rock : _sim.Grid.Cells[c] != 0;
    }

    private static Color FloorColor(CellStage s, int seed)
    {
        var c = s switch { CellStage.Cut => new Color("b08a63"), CellStage.Dressed => new Color("d2b48c"), _ => new Color("ddc19a") };
        float n = (((uint)seed * 2654435761u) >> 24) / 255f * 0.05f - 0.025f;
        return new Color(c.R + n, c.G + n, c.B + n);
    }

    /// <summary>L'allée de la nef : le tracé des fondations, la tranchée, puis plus rien sous la terre, et le dallage à la fin.</summary>
    private void DrawHallRoom(Room node)
    {
        var plan = _sim.Plan;
        bool buried = _sim.StonesLaid > 0 && !_sim.HallEmptied, selected = node.Index == SelectedRoom;
        if (buried || Built!.Outside) return;
        foreach (int k in plan.RoomCells[node.Index].OrderBy(k => plan.Cells[k].X + plan.Cells[k].Y))
        {
            var c = plan.Cells[k];
            float deep = _sim.HallEmptied ? 0 : _sim.DepthAt(c.X + 0.5f, c.Y + 0.5f);
            Vector2 a = Iso.ToScreen(c.X, c.Y), b = Iso.ToScreen(c.X + 1, c.Y), d = Iso.ToScreen(c.X + 1, c.Y + 1), e = Iso.ToScreen(c.X, c.Y + 1), down = new(0, deep * DepthPx);
            if (_sim.Stage[k] == CellStage.Rock)
            {
                if (Outside(c, -1, 0)) node.DrawLine(a, e, PlanLine, 3);
                if (Outside(c, 0, -1)) node.DrawLine(a, b, PlanLine, 3);
                if (Outside(c, 1, 0)) node.DrawLine(b, d, PlanLine, 3);
                if (Outside(c, 0, 1)) node.DrawLine(e, d, PlanLine, 3);
                if (selected) node.DrawColoredPolygon(new[] { a, b, d, e }, new Color("d9694a", 0.18f));
                continue;
            }
            var floor = _sim.HallEmptied ? new Color("f1ddb0").Darkened(0.05f * ((c.X / 2 + c.Y / 2) % 2)) : new Color("8f693f");
            if (selected) floor = floor.Lerp(new Color("ffd84a"), 0.22f);
            node.DrawColoredPolygon(new[] { a + down, b + down, d + down, e + down }, floor);
            if (deep < 0.2f) { if (_sim.HallEmptied && _sim.Stage[k] >= CellStage.Dressed) node.DrawPolyline(new[] { a, b, d }, new Color("9a7c50", 0.45f), 3); continue; }
            if (!Open(c.X - 1, c.Y)) node.DrawColoredPolygon(new[] { a, e, e + down, a + down }, new Color("6f4f30"));
            if (!Open(c.X, c.Y - 1)) node.DrawColoredPolygon(new[] { a, b, b + down, a + down }, new Color("7d5a37"));
        }
    }

    private void DrawRoom(Room node)
    {
        if (_sim.IsBuilt) { DrawHallRoom(node); return; }
        var plan = _sim.Plan;
        var def = _sim.Config.Tomb.Rooms[node.Index];
        bool selected = node.Index == SelectedRoom, propped = _wear is { } worn ? worn.Rubble > 0 && node.Index % 2 == 1 : _sim.Propped(node.Index);
        foreach (int k in plan.RoomCells[node.Index].OrderBy(k => plan.Cells[k].X + plan.Cells[k].Y))
        {
            var c = plan.Cells[k];
            Vector2 a = Corner(c.X, c.Y), b = Corner(c.X + 1, c.Y), d = Corner(c.X + 1, c.Y + 1), e = Corner(c.X, c.Y + 1);
            if (_sim.Stage[k] == CellStage.Rock)
            {
                // Plan de l'architecte, tracé à l'ocre rouge sur la roche.
                if (Outside(c, -1, 0)) node.DrawLine(a, e, PlanLine, 2);
                if (Outside(c, 0, -1)) node.DrawLine(a, b, PlanLine, 2);
                if (Outside(c, 1, 0)) node.DrawLine(b, d, PlanLine, 2);
                if (Outside(c, 0, 1)) node.DrawLine(e, d, PlanLine, 2);
                if (selected) node.DrawColoredPolygon(new[] { a, b, d, e }, new Color("d9694a", 0.18f));
                continue;
            }
            // À ciel ouvert, la tranchée monte jusqu'au sol du désert ; ailleurs, jusqu'au plafond.
            float ha = def.OpenAir ? _corner[c.Y * (plan.Width + 1) + c.X] * DepthPx : c.Height * DepthPx;
            float hb = def.OpenAir ? _corner[c.Y * (plan.Width + 1) + c.X + 1] * DepthPx : ha, he = def.OpenAir ? _corner[(c.Y + 1) * (plan.Width + 1) + c.X] * DepthPx : ha;
            if (!Open(c.X - 1, c.Y)) Wall(node, a, e, ha, he, 0, k, 0, !Outside(c, -1, 0), 0.86f);
            else if (!def.OpenAir) Lintel(node, a, e, ha, k, 0, c.X - 1, c.Y, 0.86f);
            if (!Open(c.X, c.Y - 1)) Wall(node, a, b, ha, hb, 0, k, 1, !Outside(c, 0, -1), 1f);
            else if (!def.OpenAir) Lintel(node, a, b, ha, k, 1, c.X, c.Y - 1, 1f);

            var floor = FloorColor(_sim.Stage[k], k);
            if (selected) floor = floor.Lerp(new Color("ffd84a"), 0.22f);
            // L'ombre s'amasse au pied des parois du fond.
            bool wl = !Open(c.X - 1, c.Y), wr = !Open(c.X, c.Y - 1);
            var dim = new Color(0.66f, 0.6f, 0.6f);
            Tile(node, _sim.Stage[k] == CellStage.Cut ? _rock : _floor, c.X, c.Y, a, b, d, e, wl || wr ? floor * dim : floor, wr ? floor * dim : floor, floor, wl ? floor * dim : floor);
            if (c.Stepped) Steps(node, a, b, d, e, floor);
            // Bord de la coupe, côté spectateur.
            if (!Open(c.X + 1, c.Y)) Lip(node, b, d);
            if (!Open(c.X, c.Y + 1)) Lip(node, e, d);
            if (propped && !Open(c.X, c.Y - 1) && c.X % 2 == 0) Prop(node, (a + b) / 2 + new Vector2(0, 6), ha);
            if (propped && !Open(c.X - 1, c.Y) && c.Y % 2 == 0) Prop(node, (a + e) / 2 + new Vector2(0, 6), ha);
            if (_deck.Contains(c.Cell)) Planks(node, c, a, b, d, e);
            if (_sim.Rubble[k] > 0)
            {
                var pile = SpriteBank.Get($"stock_rubble_1x1_lvl{Math.Min(4, (int)_sim.Rubble[k])}");
                node.DrawTextureRectRegion(SpriteBank.Atlas, new Rect2(((a + d) / 2 - pile.Anchor).Round(), pile.Region.Size), pile.Region);
            }
        }
    }

    /// <summary>Étai : un tronc équarri du sol au plafond, avec son chapeau.</summary>
    private static void Prop(Node2D node, Vector2 foot, float high)
    {
        Color dark = new("4a2f1a"), wood = new("8a5c33"), light = new("b98a55");
        var top = foot - new Vector2(0, high - 6);
        node.DrawLine(foot, top, dark, 11);
        node.DrawLine(foot, top, wood, 7);
        node.DrawLine(foot - new Vector2(2, 0), top - new Vector2(2, 0), light, 2);
        node.DrawRect(new Rect2(top - new Vector2(17, 6), new Vector2(34, 11)), dark);
        node.DrawRect(new Rect2(top - new Vector2(15, 4), new Vector2(30, 7)), wood);
        node.DrawRect(new Rect2(foot - new Vector2(9, 3), new Vector2(18, 6)), dark);
    }

    /// <summary>Case de sol : la texture suit le plan horizontal, elle continue donc d'une case à l'autre même en pente.</summary>
    internal static void Tile(Node2D node, Texture2D ground, int x, int y, Vector2 a, Vector2 b, Vector2 d, Vector2 e, Color ca, Color cb, Color cd, Color ce)
    {
        static Vector2 Uv(int x, int y) => Iso.ToScreen(x, y) / new Vector2(512, 256);
        node.DrawPolygon(new[] { a, b, d, e }, new[] { ca, cb, cd, ce }, new[] { Uv(x, y), Uv(x + 1, y), Uv(x + 1, y + 1), Uv(x, y + 1) }, ground);
    }

    private bool Outside(RockCell c, int dx, int dy) => _sim.Plan.CellAt[(c.Y + dy) * _sim.Plan.Width + c.X + dx] < 0;

    /// <summary>Au-dessus d'une porte plus basse que la salle, la paroi continue.</summary>
    private void Lintel(Node2D node, Vector2 p, Vector2 q, float h, int k, int side, int nx, int ny, float light)
    {
        if (_sim.Plan.CellAt[ny * _sim.Plan.Width + nx] is not (var n and >= 0)) return;
        var c = _sim.Plan.Cells[k];
        var o = _sim.Plan.Cells[n];
        if (o.Room == c.Room && o.Gate == c.Gate) return;
        float door = o.Height * DepthPx;
        if (h - door > 0.15f * DepthPx) Wall(node, p, q, h, h, door, k, side, false, light);
    }

    /// <summary>Pan de paroi d'un mètre entre les coins p et q, de la hauteur « from » jusqu'à hp et hq.</summary>
    private void Wall(Node2D node, Vector2 p, Vector2 q, float hp, float hq, float from, int k, int side, bool front, float light)
    {
        float h = Math.Max(hp, hq);
        if (h < 2) return;
        var c = _sim.Plan.Cells[k];
        // Une case voisine encore pleine est le front de taille : roche brute, quel que soit l'état de la salle.
        // La texture se lit de gauche à droite à l'écran.
        var (l, r, hl, hr) = p.X < q.X ? (p, q, hp, hq) : (q, p, hq, hp);
        var stage = front ? CellStage.Cut : _sim.Stage[k];
        var (west, south) = _origins[c.Room];
        int along = side == 0 ? south - c.Y : c.X - west;
        void Strip(float low, float highL, float highR, float alpha)
        {
            var tint = new Color(light, light, light * 0.98f, alpha);
            Vector2 Up(float y) => new(0, -y);
            if (stage >= CellStage.Drafted && _decorated?.Metre(_sim.Config.Tomb.Rooms[c.Room].Id, side == 0 ? "g" : "d", along, low / DepthPx, Math.Max(highL, highR) / DepthPx) is var (top, bottom))
            {
                node.DrawPolygon(new[] { l + Up(highL), r + Up(highR), r + Up(low), l + Up(low) }, new[] { tint, tint, tint, tint },
                    new[] { top, new Vector2(bottom.X, top.Y), bottom, new Vector2(top.X, bottom.Y) }, _decorated.Sheet(stage == CellStage.Painted));
                return;
            }
            node.DrawPolygon(new[] { l + Up(highL), r + Up(highR), r + Up(low), l + Up(low) }, new[] { tint, tint, tint, tint },
                new[] { new Vector2(0, 1 - highL / h), new Vector2(1, 1 - highR / h), new Vector2(1, 1 - low / h), new Vector2(0, 1 - low / h) }, WallTexture(stage, (c.X * 3 + c.Y * 5 + c.Room) % TombArt.Variants, h));
        }
        if (Ghost(k, side) && Math.Min(hl, hr) > GhostBase)
        {
            if (from < GhostBase) Strip(from, GhostBase, GhostBase, 1f);
            Strip(Math.Max(from, GhostBase), hl, hr, 0.4f);
            if (_wear != null) Worn(node, l, r, from, hl, hr, along + side * 7.3f + c.Room * 2.1f, light, 0.4f);
            node.DrawLine(l - new Vector2(0, hl), r - new Vector2(0, hr), new Color(RockEdge, 0.6f), 3);
            return;
        }
        Strip(Math.Min(from, Math.Min(hl, hr)), hl, hr, 1f);
        if (_wear != null) Worn(node, l, r, Math.Min(from, Math.Min(hl, hr)), hl, hr, along + side * 7.3f + c.Room * 2.1f, light, 1);
        node.DrawLine(l - new Vector2(0, hl), r - new Vector2(0, hr), RockEdge, 4);
    }

    /// <summary>Ce que le temps a pris à une paroi : enduit tombé, couleurs pâlies, boue des crues au pied.</summary>
    private void Worn(Node2D node, Vector2 l, Vector2 r, float low, float hl, float hr, float at, float light, float alpha)
    {
        const float span = 4; // mètres couverts par l'image
        Vector2 Up(float y) => new(0, -y);
        Vector2 Uv(float x, float z) => new(x / span, -z / DepthPx / span);
        var tint = new Color(light, light, light, alpha);
        node.DrawPolygon(new[] { l + Up(hl), r + Up(hr), r + Up(low), l + Up(low) }, new[] { tint, tint, tint, tint }, new[] { Uv(at, hl), Uv(at + 1, hr), Uv(at + 1, low), Uv(at, low) }, _gone);
        float mud = Math.Min(0.9f * DepthPx, Math.Min(hl, hr));
        if (low > 0 || mud < 4) return;
        Color foot = new Color("a98a62", alpha * Math.Min(0.85f, 0.15f + _wear!.Lost)) * new Color(light, light, light), none = new(foot, 0);
        node.DrawPolygon(new[] { l + Up(mud), r + Up(mud), r, l }, new[] { none, none, foot, foot });
    }

    /// <summary>Le plancher de bois des visiteurs, de l'entrée au bord de la chambre funéraire.</summary>
    private void Deck()
    {
        var way = _sim.Procession.Where(c => _sim.Plan.CellAt[c] >= 0).ToList();
        int stop = Math.Max(1, way.Count - 3);
        for (int k = 0; k < stop; k++)
        {
            _deck.Add(way[k]);
            if (k + 1 >= stop) break;
            int a = way[k], b = way[k + 1], w = _sim.Plan.Width, corner = a / w * w + b % w;
            if (corner != a && corner != b && _sim.Plan.CellAt[corner] >= 0) _deck.Add(corner);
        }
    }

    public bool OnDeck(int cell) => _deck.Contains(cell);

    private void Planks(Node2D node, RockCell c, Vector2 a, Vector2 b, Vector2 d, Vector2 e)
    {
        const float high = 0.13f * DepthPx;
        Vector2 up = new(0, -high);
        int w = _sim.Plan.Width;
        Color wood = new("a77f52"), dark = new("5d4128"), line = new("7d5b38");
        node.DrawColoredPolygon(new[] { a + up, b + up, d + up, e + up }, wood);
        if (!_deck.Contains(c.Cell + 1)) node.DrawColoredPolygon(new[] { b + up, d + up, d, b }, dark.Darkened(0.2f));
        if (!_deck.Contains(c.Cell + w)) node.DrawColoredPolygon(new[] { e + up, d + up, d, e }, dark);
        // Les planches sont en travers de la marche.
        bool alongX = _deck.Contains(c.Cell + 1) || _deck.Contains(c.Cell - 1) && !_deck.Contains(c.Cell + w);
        for (int k = 0; k < 5; k++)
        {
            float t = k / 5f;
            var (p, q) = alongX ? (a.Lerp(b, t), e.Lerp(d, t)) : (a.Lerp(e, t), b.Lerp(d, t));
            node.DrawLine(p + up, q + up, c.Stepped ? dark : line, c.Stepped ? 4 : 2);
        }
    }

    private static void Steps(Node2D node, Vector2 a, Vector2 b, Vector2 d, Vector2 e, Color floor)
    {
        // Marches perpendiculaires à la descente : on compare les deux directions de la case.
        bool alongX = Mathf.Abs((b - a).Y - Iso.TileH / 2f) > Mathf.Abs((e - a).Y - Iso.TileH / 2f);
        for (int s = 1; s <= 3; s++)
        {
            float t = s / 4f;
            var (p, q) = alongX ? (a.Lerp(b, t), e.Lerp(d, t)) : (a.Lerp(e, t), b.Lerp(d, t));
            node.DrawLine(p, q, new Color(0.4f, 0.27f, 0.17f), 3);
            node.DrawLine(p + new Vector2(0, 3), q + new Vector2(0, 3), new Color(0.84f, 0.67f, 0.46f), 3);
        }
    }

    internal static void Lip(Node2D node, Vector2 p, Vector2 q)
    {
        var down = new Vector2(0, 12);
        node.DrawColoredPolygon(new[] { p, q, q + down, p + down }, RockLip);
        node.DrawLine(p, q, RockEdge, 2);
    }

    private partial class Room : Node2D
    {
        public TombRenderer Owner2 = null!;
        public int Index;
        public readonly List<Pillar> Pillars = new();
        public override void _Draw() => Owner2.DrawRoom(this);
    }

    // ------------------------------------------------------------------ piliers, sarcophage, parvis

    private partial class Pillar : Node2D
    {
        public TombRenderer Owner2 = null!;
        public int RoomIndex, Cell;
        public float DrawLift;
        private const float Width = 0.78f; // un peu plus étroit que la case

        /// <summary>Le nom écrit sur la face que l'on touche ; « solid » : le pilier est bien là, et cache ce qui est derrière.</summary>
        public string? NameAt(Vector2 world, out bool solid)
        {
            solid = false;
            var sim = Owner2._sim;
            var p = world - Position - new Vector2(0, DrawLift);
            float t = p.X / (64 * Width);
            if (Mathf.Abs(t) >= 1) return null;
            float z = (32 * Width * (1 - Mathf.Abs(t)) - p.Y) / DepthPx;
            int k = sim.Plan.CellAt[t < 0 ? Cell + sim.Plan.Width : Cell + 1];
            var stage = k >= 0 ? sim.Stage[k] : CellStage.Cut;
            if (z < 0 || z > sim.Config.Tomb.Rooms[RoomIndex].Height || stage == CellStage.Rock) return null;
            solid = true;
            int x = Cell % sim.Plan.Width, y = Cell / sim.Plan.Width;
            return stage < CellStage.Drafted ? null : Owner2._decorated!.NameAt(sim.Config.Tomb.Rooms[RoomIndex].Id, $"p{(x / 2 + y / 2 + (t < 0 ? 0 : 1)) % 4}", t < 0 ? t + 1 : t, z);
        }

        public override void _Draw()
        {
            var sim = Owner2._sim;
            var plan = sim.Plan;
            int x = Cell % plan.Width, y = Cell / plan.Width;
            // Le pilier apparaît quand une case devant lui est creusée.
            int k1 = plan.CellAt[Cell + 1], k2 = plan.CellAt[Cell + plan.Width];
            var s1 = k1 >= 0 ? sim.Stage[k1] : CellStage.Cut;
            var s2 = k2 >= 0 ? sim.Stage[k2] : CellStage.Cut;
            if (s1 == CellStage.Rock && s2 == CellStage.Rock) return;
            float h = sim.Config.Tomb.Rooms[RoomIndex].Height * DepthPx;
            var o = new Vector2(0, DrawLift);
            const float w = Width;
            Vector2 left = o + new Vector2(-64 * w, 0), right = o + new Vector2(64 * w, 0), front = o + new Vector2(0, 32 * w), back = o - new Vector2(0, 32 * w), up = new(0, -h);
            Color l = new(0.92f, 0.92f, 0.9f), r = new(0.68f, 0.66f, 0.66f);
            void Face(Vector2 p, Vector2 q, Color light, CellStage stage, int variant)
            {
                Vector2 top = Vector2.Zero, bottom = Vector2.One;
                Texture2D texture;
                if (stage >= CellStage.Drafted && Owner2._decorated?.Metre(sim.Config.Tomb.Rooms[RoomIndex].Id, $"p{(x / 2 + y / 2 + variant) % 4}", 0, 0, h / DepthPx) is var (t, b))
                    (top, bottom, texture) = (t, b, Owner2._decorated.Sheet(stage == CellStage.Painted));
                else texture = Owner2.WallTexture(stage, (x + y * 4 + variant) % TombArt.Variants, h);
                DrawPolygon(new[] { p + up, q + up, q, p }, new[] { light, light, light, light }, new[] { top, new Vector2(bottom.X, top.Y), bottom, new Vector2(top.X, bottom.Y) }, texture);
                if (Owner2._wear != null) Owner2.Worn(this, p, q, 0, h, h, x * 1.7f + y * 0.9f + variant * 0.8f, light.R, 1);
            }
            Face(left, front, l, s2, 0);
            Face(front, right, r, s1, 1);
            DrawColoredPolygon(new[] { left + up, back + up, right + up, front + up }, new Color("7a5e48"));
            DrawPolyline(new[] { left + up, front + up, right + up }, RockEdge, 2);
        }
    }

    private partial class Surface : Node2D
    {
        public TombRenderer Owner2 = null!;

        public override void _Draw()
        {
            var plan = Owner2._sim.Plan;
            bool temple = Owner2._sim.IsTemple; // le parvis d'un temple continue jusqu'au Nil : ni bord ni tranche
            var apron = new HashSet<int>(plan.Apron);
            // Le sable cède peu à peu la place au gravier des déblais et à la terre battue du dépôt.
            Color Near(int cell, int x, int y, float radius) => new(1, 1, 1, Mathf.Clamp(1.35f - new Vector2(cell % plan.Width + 0.5f - x, cell / plan.Width + 0.5f - y).Length() / radius, 0, 1));
            foreach (int c in plan.Apron.OrderBy(c => c % plan.Width + c / plan.Width))
            {
                int x = c % plan.Width, y = c / plan.Width;
                Vector2 a = Owner2.Corner(x, y), b = Owner2.Corner(x + 1, y), d = Owner2.Corner(x + 1, y + 1), e = Owner2.Corner(x, y + 1);
                if (!temple) Tile(this, Owner2._sand, x, y, a, b, d, e, Colors.White, Colors.White, Colors.White, Colors.White);
                if (!Owner2._sim.Today) foreach (var (ground, cell, radius) in new[] { (Owner2._earth, plan.StoreCell, 3f), (Owner2._gravel, plan.DumpCell, 3.4f) })
                {
                    Color ca = Near(cell, x, y, radius), cb = Near(cell, x + 1, y, radius), cd = Near(cell, x + 1, y + 1, radius), ce = Near(cell, x, y + 1, radius);
                    if (ca.A + cb.A + cd.A + ce.A > 0) Tile(this, ground, x, y, a, b, d, e, ca, cb, cd, ce);
                }
                if (temple) continue;
                // Tranche du terrain, côté spectateur : sable puis bancs de calcaire.
                if (!apron.Contains(c + 1) && plan.CellAt[c + 1] < 0) Cliff(b, d, 0.62f);
                if (!apron.Contains(c + plan.Width) && plan.CellAt[c + plan.Width] < 0) Cliff(e, d, 0.8f);
            }
        }

        private void Cliff(Vector2 p, Vector2 q, float light)
        {
            const float h = 84;
            var u = new Vector2(0, h);
            Color top = new(light, light * 0.95f, light * 0.88f), low = new(light * 0.4f, light * 0.32f, light * 0.28f);
            Vector2 Uv(Vector2 v) => v / new Vector2(512, 256);
            DrawPolygon(new[] { p, q, q + u, p + u }, new[] { top, top, low, low }, new[] { Uv(p), Uv(q), Uv(q + u), Uv(p + u) }, Owner2._rock);
            var lip = new Vector2(0, 7);
            DrawColoredPolygon(new[] { p, q, q + lip, p + lip }, new Color("dcb878").Darkened(1 - light));
            DrawLine(p + lip, q + lip, new Color("6b4a30"), 2);
        }
    }
}
