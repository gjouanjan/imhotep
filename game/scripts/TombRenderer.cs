using Godot;
using Imhotep.Simulation.Excavation;

namespace Imhotep.Game;

/// <summary>
/// Vue en coupe d'une tombe : la roche est ouverte, on voit sols et parois du fond de chaque salle à sa vraie
/// profondeur (24 px par mètre, comme une assise). Un nœud par salle, redessiné seulement quand elle change.
/// </summary>
public partial class TombRenderer : Node2D
{
    private const float DepthPx = Iso.BlockLayerH;
    private const float WallPx = 28f;
    private const float WallMax = 128f;

    private TombSimulation _sim = null!;
    private Texture2D _floor = null!;
    private static readonly Vector2[] FloorUv = { new(0.5f, 0), new(1, 0.5f), new(0.5f, 1), new(0, 0.5f) };
    private float[] _corner = Array.Empty<float>(); // profondeur de chaque coin de case
    private Room[] _rooms = Array.Empty<Room>();
    private readonly List<int> _dirty = new();
    private readonly Dictionary<(CellStage, int), Texture2D> _walls = new();
    private readonly List<Sprite2D> _glows = new();
    private readonly List<(Sprite2D sprite, int cell)> _lamps = new();
    private Surface _surface = null!;
    private int _shownDump = -1;
    private Sarcophagus _coffin = null!;
    private double _redraw;
    private float _time;

    public int SelectedRoom { get; private set; } = -1;

    public void Init(TombSimulation sim, Node2D entities)
    {
        _sim = sim;
        TextureFilter = TextureFilterEnum.NearestWithMipmaps;
        var plan = sim.Plan;
        _floor = TombArt.Floor();
        ComputeCorners();
        var palette = sim.Config.Tomb.Palette;
        var bg = new Color(palette.Background);
        foreach (CellStage s in Enum.GetValues<CellStage>())
            for (int v = 0; v < TombArt.Variants; v++) _walls[(s, v)] = TombArt.Wall(s, v, palette.Style, bg);

        var bounds = WorldBounds().Grow(3000);
        AddChild(new Polygon2D
        {
            Texture = TombArt.RockMass(), TextureRepeat = TextureRepeatEnum.Enabled, ZIndex = -30, TextureScale = new Vector2(0.5f, 0.5f),
            Polygon = new[] { bounds.Position, new Vector2(bounds.End.X, bounds.Position.Y), bounds.End, new Vector2(bounds.Position.X, bounds.End.Y) },
        });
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
            var p = new Pillar { Owner2 = this, RoomIndex = room, Cell = cell, TextureFilter = TextureFilterEnum.NearestWithMipmaps };
            float d = PillarDepth(cell, room);
            p.Position = Iso.ToScreen(cell % plan.Width + 0.5f, cell / plan.Width + 0.5f) - new Vector2(0, d * WorkerRenderer.SortPerLayer);
            p.DrawLift = d * (DepthPx + WorkerRenderer.SortPerLayer);
            entities.AddChild(p);
            _rooms[room].Pillars.Add(p);
        }
        PlaceLamps();
        _coffin = new Sarcophagus();
        entities.AddChild(_coffin);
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
        var r = new Rect2(CellCenter(_sim.Plan.Apron[0]), Vector2.Zero);
        foreach (int c in _sim.Plan.Apron) r = r.Expand(CellCenter(c));
        foreach (var c in _sim.Plan.Cells) r = r.Expand(CellCenter(c.Cell));
        return r;
    }

    public int RoomAt(Vector2 world)
    {
        int best = -1; float bestD = 60f * 60f;
        foreach (var c in _sim.Plan.Cells)
        {
            var d = (CellCenter(c.Cell) - world) * new Vector2(1, 2);
            if (d.LengthSquared() < bestD) { bestD = d.LengthSquared(); best = c.Room; }
        }
        return best;
    }

    public void Select(int room)
    {
        int old = SelectedRoom;
        SelectedRoom = room;
        if (old >= 0) _rooms[old].QueueRedraw();
        if (room >= 0) _rooms[room].QueueRedraw();
    }

    private void PlaceLamps()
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
                var s = new Sprite2D { Texture = glow, Material = add, Position = CellCenter(c.Cell) - new Vector2(0, 14), Scale = new Vector2(3.4f, 3.4f), ZIndex = 5, Visible = false };
                AddChild(s);
                _lamps.Add((s, k));
            }
        }
    }

    public void Refresh(double delta, float alpha)
    {
        _time += (float)delta;
        _redraw -= delta;
        if (_redraw <= 0)
        {
            _redraw = 0.12; // plusieurs cases changent par seconde : on regroupe
            if (_sim.TakeDirtyRooms(_dirty))
                foreach (int r in _dirty) { _rooms[r].QueueRedraw(); foreach (var p in _rooms[r].Pillars) p.QueueRedraw(); }
            if (_shownDump != _sim.DumpedBaskets / 4) { _shownDump = _sim.DumpedBaskets / 4; _surface.QueueRedraw(); }
        }
        float strength = _sim.Oil > 0 ? 1f : 0.25f;
        for (int i = 0; i < _lamps.Count; i++)
        {
            var (s, k) = _lamps[i];
            s.Visible = _sim.Stage[k] != CellStage.Rock;
            if (s.Visible) s.Modulate = new Color(1, 1, 1, strength * (0.86f + 0.14f * Mathf.Sin(_time * 7f + i * 2.1f) * Mathf.Sin(_time * 3.1f + i)));
        }
        UpdateCoffin(alpha);
    }

    private void UpdateCoffin(float alpha)
    {
        _coffin.Visible = _sim.ProcessionActive || _sim.IsComplete;
        if (!_coffin.Visible) return;
        float pos = Mathf.Lerp(_sim.PrevProcessionPos, _sim.ProcessionPos, alpha);
        var (x, y) = _sim.ProcessionPoint(pos);
        float d = _sim.DepthAt(x, y);
        _coffin.Position = Iso.ToScreen(x, y) - new Vector2(0, d * WorkerRenderer.SortPerLayer);
        _coffin.DrawLift = d * (DepthPx + WorkerRenderer.SortPerLayer);
        _coffin.QueueRedraw();
    }

    // ------------------------------------------------------------------ dessin d'une salle

    private static readonly Color PlanLine = new("d9694a", 0.75f), RockEdge = new("6b5140"), RockLip = new("54402f");

    private bool Open(int x, int y)
    {
        int c = y * _sim.Plan.Width + x;
        return _sim.Plan.CellAt[c] is var k and >= 0 ? _sim.Stage[k] != CellStage.Rock : _sim.Grid.Cells[c] != 0;
    }

    private static Color FloorColor(CellStage s, int seed)
    {
        var c = s switch { CellStage.Cut => new Color("8d6d4b"), CellStage.Dressed => new Color("b39670"), _ => new Color("c2a67e") };
        float n = (((uint)seed * 2654435761u) >> 24) / 255f * 0.05f - 0.025f;
        return new Color(c.R + n, c.G + n, c.B + n);
    }

    private void DrawRoom(Room node)
    {
        var plan = _sim.Plan;
        var def = _sim.Config.Tomb.Rooms[node.Index];
        bool selected = node.Index == SelectedRoom;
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
            float h = Math.Min(WallMax, c.Height * WallPx);
            if (!Open(c.X - 1, c.Y)) Wall(node, a, e, h, k, !Outside(c, -1, 0), 0.86f, def);
            if (!Open(c.X, c.Y - 1)) Wall(node, a, b, h, k, !Outside(c, 0, -1), 1f, def);

            var floor = FloorColor(_sim.Stage[k], k);
            if (selected) floor = floor.Lerp(new Color("ffd84a"), 0.22f);
            Tile(node, a, b, d, e, floor);
            if (c.Stepped) Steps(node, a, b, d, e, floor);
            // Bord de la coupe, côté spectateur.
            if (!Open(c.X + 1, c.Y)) Lip(node, b, d);
            if (!Open(c.X, c.Y + 1)) Lip(node, e, d);
            for (int n = 0; n < _sim.Rubble[k]; n++) Pile(node, (a + d) / 2 + new Vector2((n % 3 - 1) * 24, (n / 3) * 10 - 4), k * 5 + n);
        }
    }

    private void Tile(Node2D node, Vector2 a, Vector2 b, Vector2 d, Vector2 e, Color c) =>
        node.DrawPolygon(new[] { a, b, d, e }, new[] { c, c, c, c }, FloorUv, _floor);

    private bool Outside(RockCell c, int dx, int dy) => _sim.Plan.CellAt[(c.Y + dy) * _sim.Plan.Width + c.X + dx] < 0;

    private void Wall(Node2D node, Vector2 p, Vector2 q, float h, int k, bool front, float light, TombDefinition.RoomDef def)
    {
        var c = _sim.Plan.Cells[k];
        // Une case voisine encore pleine est le front de taille : roche brute, quel que soit l'état de la salle.
        var stage = front ? CellStage.Cut : _sim.Stage[k];
        int variant = (c.X * 3 + c.Y * 5 + c.Room) % TombArt.Variants;
        var up = new Vector2(0, -h);
        if (def.OpenAir) up *= Mathf.Clamp(c.Depth / 3f, 0.1f, 1f);
        // La texture se lit de gauche à droite à l'écran.
        var (l, r) = p.X < q.X ? (p, q) : (q, p);
        var tint = new Color(light, light, light * 0.98f);
        node.DrawPolygon(new[] { l + up, r + up, r, l }, new[] { tint, tint, tint, tint },
            new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) }, _walls[(stage, variant)]);
        node.DrawLine(l + up, r + up, RockEdge, 3);
    }

    private static void Steps(Node2D node, Vector2 a, Vector2 b, Vector2 d, Vector2 e, Color floor)
    {
        // Marches perpendiculaires à la descente : on compare les deux directions de la case.
        bool alongX = Mathf.Abs((b - a).Y - Iso.TileH / 2f) > Mathf.Abs((e - a).Y - Iso.TileH / 2f);
        for (int s = 1; s <= 3; s++)
        {
            float t = s / 4f;
            var (p, q) = alongX ? (a.Lerp(b, t), e.Lerp(d, t)) : (a.Lerp(e, t), b.Lerp(d, t));
            node.DrawLine(p, q, floor.Darkened(0.35f), 2);
            node.DrawLine(p + new Vector2(0, 2), q + new Vector2(0, 2), floor.Lightened(0.15f), 1);
        }
    }

    private static void Lip(Node2D node, Vector2 p, Vector2 q)
    {
        var down = new Vector2(0, 12);
        node.DrawColoredPolygon(new[] { p, q, q + down, p + down }, RockLip);
        node.DrawLine(p, q, RockEdge, 2);
    }

    private static void Pile(Node2D node, Vector2 at, int seed)
    {
        for (int i = 0; i < 7; i++)
        {
            uint h = (uint)(seed * 31 + i) * 2654435761u;
            float x = (h >> 8 & 31) - 15.5f, y = (h >> 16 & 7) - Math.Max(0, 9 - Math.Abs(x)) * 0.6f;
            var o = at + new Vector2(x, y);
            var col = (h >> 24 & 3) switch { 0 => new Color("cdb68e"), 1 => new Color("b79c72"), 2 => new Color("dcc8a2"), _ => new Color("a08660") };
            node.DrawRect(new Rect2(o, new Vector2(6, 4)), col);
            node.DrawRect(new Rect2(o + new Vector2(0, 4), new Vector2(6, 2)), new Color("6b523a"));
        }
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
            float h = Math.Min(WallMax, sim.Config.Tomb.Rooms[RoomIndex].Height * WallPx);
            var o = new Vector2(0, DrawLift);
            const float w = 0.78f; // un peu plus étroit que la case
            Vector2 left = o + new Vector2(-64 * w, 0), right = o + new Vector2(64 * w, 0), front = o + new Vector2(0, 32 * w), back = o - new Vector2(0, 32 * w), up = new(0, -h);
            var uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            Color l = new(0.92f, 0.92f, 0.9f), r = new(0.68f, 0.66f, 0.66f);
            DrawPolygon(new[] { left + up, front + up, front, left }, new[] { l, l, l, l }, uv, Owner2._walls[(s2, (x + y * 4) % TombArt.Variants)]);
            DrawPolygon(new[] { front + up, right + up, right, front }, new[] { r, r, r, r }, uv, Owner2._walls[(s1, (x + y * 4 + 1) % TombArt.Variants)]);
            DrawColoredPolygon(new[] { left + up, back + up, right + up, front + up }, new Color("7a5e48"));
            DrawPolyline(new[] { left + up, front + up, right + up }, RockEdge, 2);
        }
    }

    private partial class Sarcophagus : Node2D
    {
        public float DrawLift;

        public override void _Draw()
        {
            var o = new Vector2(0, DrawLift);
            Box(o, 58, 26, 22, new Color("c98a5a"), new Color("a8683f"), new Color("8a5232"));               // cuve de quartzite
            Box(o - new Vector2(0, 22), 50, 22, 7, new Color("f0c44c"), new Color("d49a2c"), new Color("a87420")); // cercueil doré
            for (int i = -2; i <= 2; i++) DrawLine(o + new Vector2(i * 9 - 5, -30 + i * 4), o + new Vector2(i * 9 + 5, -34 + i * 4), new Color("2f6b8f"), 3);
        }

        private void Box(Vector2 o, float w, float d, float h, Color top, Color left, Color right)
        {
            // Plus long que large : on étire l'axe gauche-droite descendant.
            Vector2 a = o + new Vector2(-w * 0.35f, -d * 0.75f), b = o + new Vector2(w * 0.75f, d * 0.35f), c = o + new Vector2(w * 0.35f, d * 0.75f), e = o + new Vector2(-w * 0.75f, -d * 0.35f), u = new(0, -h);
            DrawColoredPolygon(new[] { e + u, c + u, c, e }, left);
            DrawColoredPolygon(new[] { c + u, b + u, b, c }, right);
            DrawColoredPolygon(new[] { a + u, b + u, c + u, e + u }, top);
            DrawPolyline(new[] { e + u, c + u, b + u }, new Color("4a3728"), 2);
        }
    }

    private partial class Surface : Node2D
    {
        public TombRenderer Owner2 = null!;

        public override void _Draw()
        {
            var plan = Owner2._sim.Plan;
            var apron = new HashSet<int>(plan.Apron);
            foreach (int c in plan.Apron.OrderBy(c => c % plan.Width + c / plan.Width))
            {
                int x = c % plan.Width, y = c / plan.Width;
                Vector2 a = Owner2.Corner(x, y), b = Owner2.Corner(x + 1, y), d = Owner2.Corner(x + 1, y + 1), e = Owner2.Corner(x, y + 1);
                // Mêmes teintes que les chantiers de pierre : sable, aire de déblais, dépôt en terre battue.
                int Far(int cell) => Math.Max(Math.Abs(cell % plan.Width - x), Math.Abs(cell / plan.Width - y));
                Owner2.Tile(this, a, b, d, e, Far(plan.DumpCell) <= 2 ? new Color("c3ac83") : Far(plan.StoreCell) <= 1 ? new Color("d0b685") : new Color("e6cd95"));
                // Tranche du terrain, côté spectateur : sable puis bancs de calcaire.
                if (!apron.Contains(c + 1) && plan.CellAt[c + 1] < 0) Cliff(b, d, 0.62f);
                if (!apron.Contains(c + plan.Width) && plan.CellAt[c + plan.Width] < 0) Cliff(e, d, 0.8f);
            }
            var dump = Owner2.CellCenter(plan.DumpCell);
            int baskets = Owner2._sim.DumpedBaskets;
            for (int i = 0; i < Math.Min(110, baskets / 4); i++)
            {
                uint h = (uint)(i + 1) * 2654435761u;
                float ang = (h >> 8 & 255) / 255f * Mathf.Tau, rad = Mathf.Sqrt(i) * 11f;
                Pile(this, dump + new Vector2(Mathf.Cos(ang) * rad, Mathf.Sin(ang) * rad * 0.42f - 70f / (1 + rad / 30f) * Math.Min(1, i / 40f)), i * 7);
            }
            Depot(Owner2.CellCenter(plan.StoreCell));
        }

        private void Cliff(Vector2 p, Vector2 q, float light)
        {
            var bands = new[] { new Color("d9bd86"), new Color("c4a06c"), new Color("a98357"), new Color("c09a68"), new Color("8f6c49") };
            for (int i = 0; i < bands.Length; i++)
            {
                var u = new Vector2(0, i * 13); var v = new Vector2(0, (i + 1) * 13);
                DrawColoredPolygon(new[] { p + u, q + u, q + v, p + v }, bands[i].Darkened(1 - light));
            }
        }

        /// <summary>Abri de toile, jarres d'huile, couffins de plâtre et pots de pigments.</summary>
        private void Depot(Vector2 o)
        {
            Color pole = new("6f4c27"), cloth = new("efe2c2"), stripe = new("b5533a");
            var t = o + new Vector2(0, -20);
            foreach (var p in new[] { new Vector2(-70, 0), new Vector2(0, 35), new Vector2(70, 0), new Vector2(0, -35) }) DrawLine(t + p, t + p + new Vector2(0, -70), pole, 4);
            for (int i = 0; i < 6; i++)
            {
                DrawRect(new Rect2(o + new Vector2(-46 + i * 15, -14 + Math.Abs(i - 2.5f) * -4), new Vector2(10, 16)), new Color("a5653c"));
                DrawRect(new Rect2(o + new Vector2(-44 + i * 15, -18 + Math.Abs(i - 2.5f) * -4), new Vector2(6, 4)), new Color("7d4527"));
            }
            var pots = new[] { "2f6b8f", "a83a22", "e0ab3a", "4c8a5b" };
            for (int i = 0; i < 4; i++) { DrawRect(new Rect2(o + new Vector2(-24 + i * 13, 6), new Vector2(9, 7)), new Color("8b5e34")); DrawRect(new Rect2(o + new Vector2(-23 + i * 13, 4), new Vector2(7, 3)), new Color(pots[i])); }
            var roof = new[] { t + new Vector2(-76, -70), t + new Vector2(0, -108), t + new Vector2(76, -70), t + new Vector2(0, -32) };
            DrawColoredPolygon(roof, cloth);
            for (int i = 1; i < 6; i += 2) { float a = i / 6f, b = (i + 1) / 6f; DrawColoredPolygon(new[] { roof[0].Lerp(roof[1], a), roof[0].Lerp(roof[1], b), roof[3].Lerp(roof[2], b), roof[3].Lerp(roof[2], a) }, stripe); }
        }
    }
}
