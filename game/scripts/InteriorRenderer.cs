using Godot;
using Imhotep.Simulation.Monuments;
using Imhotep.Simulation.World;

namespace Imhotep.Game;

/// <summary>
/// Appartements souterrains d'un monument : sols, parois, caveau, mobilier, lampes et terrassiers, dessinés aux
/// coordonnées du chantier. Le nœud entier est réduit et abaissé dans la vue en coupe, à sa vraie taille dans la vue intérieure.
/// Les parois changent quand une case est creusée puis parée ; un seul nœud les porte toutes.
/// </summary>
public partial class InteriorRenderer : Node2D
{
    private const float WallH = 96, PitWallH = 128, RampRise = 150;
    private const int MaxLamps = 48;
    private static readonly Color Edge = new("5d4634"), Plan = new("d9694a", 0.7f);

    private Simulation.Simulation _sim = null!;
    private SubstructureDef _def = null!;
    private Node2D _entities = null!;
    private Walls _walls = null!;
    private WorkerRenderer _workers = null!;
    private Vault _vault = null!;
    private ShaderMaterial _dark = null!;
    private Texture2D _rockFloor = null!, _smoothFloor = null!;
    private readonly Dictionary<string, Texture2D> _art = new();
    private readonly Dictionary<int, int> _room = new();       // case → salle
    private readonly List<(Sprite2D sprite, SpriteCell[] frames, float lift, bool flip, int cell)> _flames = new();
    private readonly List<(Sprite2D sprite, int cell, bool done)> _things = new();
    private Sprite2D _ladder = null!;
    private int _version = -1;
    private float _time;
    private int _selected = -1;

    /// <summary>Centre du monument, en pixels du chantier : le point autour duquel la vue se réduit.</summary>
    public Vector2 Center { get; private set; }
    /// <summary>Pénombre : 1 dans la vue intérieure, plus légère dans la vue en coupe.</summary>
    public float Darkness { get; set; } = 1;

    public int SelectedRoom
    {
        get => _selected;
        set { if (_selected != value) { _selected = value; _walls.QueueRedraw(); } }
    }

    public void Init(Simulation.Simulation sim)
    {
        _sim = sim;
        _def = sim.Config.Monument.Substructure!;
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        Center = Iso.ToScreen(sim.Plan.TileX0 + sim.Plan.TileW / 2, sim.Plan.TileY0 + sim.Plan.TileD / 2);
        _rockFloor = TombArt.Ground(3); _smoothFloor = TombArt.Ground(3, 0.42f);
        foreach (var n in new[] { "roche_0", "roche_1", "roche_2", "calcaire_0", "calcaire_1", "faience_0", "faience_1", "stele_0", "stele_1", "granit" })
        {
            var img = GD.Load<Texture2D>($"res://assets/interieur/{n}.png").GetImage();
            img.GenerateMipmaps();
            _art[n] = ImageTexture.CreateFromImage(img);
        }
        for (int r = 0; r < sim.RoomCells.Count; r++) foreach (int c in sim.RoomCells[r]) _room[c] = r;
        foreach (int c in sim.VaultCells) _room[c] = 0;

        _walls = new Walls { Of = this, TextureRepeat = TextureRepeatEnum.Enabled };
        AddChild(_walls);
        _entities = new Node2D { YSortEnabled = true };
        AddChild(_entities);
        if (sim.VaultCells.Count > 0)
        {
            var (vx, vy, _) = sim.Grid.Coords(sim.VaultCells[0]);
            _vault = new Vault { Of = this, Position = Iso.ToScreen(vx + 1, vy + 1) };
            _entities.AddChild(_vault);
        }
        Furnish();
        Lamps();
        _workers = new WorkerRenderer { Underground = true };
        AddChild(_workers);
        _workers.Init(sim.Workers, _entities, spread: 0.3f);
        _workers.LayerPx = 1;
        _workers.Slope = (x, y) => Rise((int)Mathf.Floor(x)) is var on && on ? RiseAt(y) / 17f : 0f;

        // La pénombre se multiplie à tout ce qui précède.
        _dark = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/lampes.gdshader") };
        var b = Bounds().Grow(6000);
        AddChild(new Polygon2D { Material = _dark, Polygon = new[] { b.Position, new Vector2(b.End.X, b.Position.Y), b.End, new Vector2(b.Position.X, b.End.Y) } });
        Refresh(0, 1, new Rect2(), 1, Vector2.Zero);
    }

    // ------------------------------------------------------------------ géométrie

    private bool Rise(int x) => x == _sim.ShaftX;
    private int PitTop => _sim.Plan.TileY0 + _sim.Plan.TileD / 2 + _def.Rooms[0].Y;

    /// <summary>Hauteur de la descenderie au-dessus du sol des salles, en pixels.</summary>
    private float RiseAt(float y) => Mathf.Clamp((PitTop - y) / Math.Max(1, PitTop - _sim.ShaftY - 1), 0, 1.2f) * RampRise;

    private Vector2 Corner(int x, int y, bool ramp) => Iso.ToScreen(x, y) - new Vector2(0, ramp ? RiseAt(y) : 0);
    private bool Open(int x, int y) => _sim.Grid.Get(x, y, Grid.Underground) != Terrain.Rock;
    private bool Dug(int c) => _sim.Grid.Cells[c] is Terrain.Gallery or Terrain.Adorned;

    /// <summary>Emprise de toutes les salles, en pixels du chantier.</summary>
    public Rect2 Bounds()
    {
        Rect2? r = null;
        foreach (int c in _room.Keys)
        {
            var (x, y, _) = _sim.Grid.Coords(c);
            var p = Iso.ToScreen(x + 0.5f, y + 0.5f);
            r = r?.Expand(p) ?? new Rect2(p, Vector2.Zero);
        }
        return r!.Value.GrowIndividual(64, WallH + 32, 64, 32);
    }

    /// <summary>Salle sous un point du chantier ; -1 si c'est de la roche.</summary>
    public int RoomAt(Vector2 at)
    {
        var g = Iso.ToGrid(at);
        int x = Mathf.FloorToInt(g.X), y = Mathf.FloorToInt(g.Y);
        return _sim.Grid.InBounds(x, y) && _room.TryGetValue(_sim.Grid.Index(x, y, Grid.Underground), out int r) ? r : -1;
    }

    public Vector2 RoomCenter(int room)
    {
        var sum = Vector2.Zero;
        foreach (int c in _sim.RoomCells[room]) { var (x, y, _) = _sim.Grid.Coords(c); sum += Iso.ToScreen(x + 0.5f, y + 0.5f); }
        return sum / Math.Max(1, _sim.RoomCells[room].Count);
    }

    // ------------------------------------------------------------------ parois et sols

    private void DrawWalls(Node2D node)
    {
        var g = _sim.Grid;
        foreach (var (cell, room) in _room.OrderBy(p => { var (x, y, _) = g.Coords(p.Key); return x + y; }))
        {
            var (x, y, l) = g.Coords(cell);
            bool ramp = room == _sim.RoomCells.Count - 1, vault = g.Cells[cell] == Terrain.Building;
            Vector2 a = Corner(x, y, ramp), b = Corner(x + 1, y, ramp), d = Corner(x + 1, y + 1, ramp), e = Corner(x, y + 1, ramp);
            bool Same(int i, int j) => _room.ContainsKey(g.Index(i, j, l));
            if (!Dug(cell) && !vault)
            {
                // Plan de l'architecte, à l'ocre rouge sur la roche.
                if (!Same(x - 1, y)) node.DrawLine(a, e, Plan, 3);
                if (!Same(x, y - 1)) node.DrawLine(a, b, Plan, 3);
                if (!Same(x + 1, y)) node.DrawLine(b, d, Plan, 3);
                if (!Same(x, y + 1)) node.DrawLine(e, d, Plan, 3);
                if (room == _selected) node.DrawColoredPolygon(new[] { a, b, d, e }, new Color("d9694a", 0.2f));
                continue;
            }
            if (vault && !Around(cell)) continue;
            string kind = ramp ? "couloir" : _def.Rooms[room].Kind;
            bool done = g.Cells[cell] == Terrain.Adorned;
            float h = kind == "puits" ? PitWallH : WallH;
            bool west = !Open(x - 1, y), north = !Open(x, y - 1);
            if (west) Wall(node, e, a, h, Skin(kind, done && !Same(x - 1, y), y, false), 0.80f);
            if (north) Wall(node, a, b, h, Skin(kind, done && !Same(x, y - 1), x, true), 1f);

            bool fine = done && kind is not "couloir";
            var floor = fine ? new Color("e2cba2") : new Color("b89468");
            if (room == _selected) floor = floor.Lerp(new Color("ffd84a"), 0.25f);
            var dim = new Color(0.6f, 0.55f, 0.55f);
            TombRenderer.Tile(node, fine ? _smoothFloor : _rockFloor, x, y, a, b, d, e, west || north ? floor * dim : floor, north ? floor * dim : floor, floor, west ? floor * dim : floor);
            if (ramp)
                for (int s = 0; s < 4; s++)
                {
                    Vector2 p = a.Lerp(e, s / 4f), q = b.Lerp(d, s / 4f);
                    node.DrawLine(p, q, new Color(0.38f, 0.26f, 0.17f), 3);
                    node.DrawLine(p + new Vector2(0, 3), q + new Vector2(0, 3), new Color(0.86f, 0.7f, 0.5f), 2);
                }
            if (kind == "faience" && done) node.DrawPolyline(new[] { a.Lerp(d, 0.03f), b.Lerp(e, 0.03f), d.Lerp(a, 0.03f), e.Lerp(b, 0.03f), a.Lerp(d, 0.03f) }, new Color("8f7a58", 0.5f), 2);
            if (!Open(x + 1, y)) TombRenderer.Lip(node, b, d);
            if (!Open(x, y + 1)) TombRenderer.Lip(node, e, d);
        }
    }

    /// <summary>Le caveau n'apparaît qu'une fois dégagé tout autour ; avant, c'est un massif de roche.</summary>
    private bool Around(int cell)
    {
        var (x, y, _) = _sim.Grid.Coords(cell);
        return Dug(_sim.Grid.Index(x - 1, y, Grid.Underground)) || Dug(_sim.Grid.Index(x, y - 1, Grid.Underground)) || Dug(_sim.Grid.Index(x + 1, y, Grid.Underground)) || Dug(_sim.Grid.Index(x, y + 1, Grid.Underground));
    }

    private Texture2D Skin(string kind, bool done, int along, bool north)
    {
        int k = Mathf.PosMod(along, 2);
        if (!done) return _art[$"roche_{Mathf.PosMod(along * 7, 3)}"];
        return kind switch
        {
            "faience" => _art[north ? "faience_1" : "faience_0"],
            // Trois fausses portes, comme sous la vraie pyramide.
            "steles" => _art[north && k == 0 ? $"stele_{Mathf.PosMod(along / 2, 2)}" : "faience_0"],
            _ => _art[$"calcaire_{k}"],
        };
    }

    private static void Wall(Node2D node, Vector2 l, Vector2 r, float h, Texture2D art, float light)
    {
        var up = new Vector2(0, -h);
        var t = new Color(light, light, light);
        node.DrawPolygon(new[] { l + up, r + up, r, l }, new[] { t, t, t, t }, new[] { new Vector2(0, 0.004f), new Vector2(1, 0.004f), new Vector2(1, 0.996f), new Vector2(0, 0.996f) }, art);
        // Tranche de la roche au-dessus de la paroi.
        var top = new Vector2(0, -9);
        node.DrawColoredPolygon(new[] { l + up, r + up, r + up + top, l + up + top }, new Color("8a6a4a") * t);
        node.DrawLine(l + up, r + up, Edge, 2);
    }

    private partial class Walls : Node2D
    {
        public InteriorRenderer Of = null!;
        public override void _Draw() => Of.DrawWalls(this);
    }

    /// <summary>Caveau de granit au fond du puits, et le bouchon qui le scelle quand la pyramide est achevée.</summary>
    private partial class Vault : Node2D
    {
        public InteriorRenderer Of = null!;

        public override void _Draw()
        {
            var sim = Of._sim;
            var (dug, adorned) = sim.RoomState(0);
            // Le caveau monte pierre après pierre ; sur les chantiers plus anciens, il apparaît quand le puits est paré.
            float raised = sim.VaultStones > 0 ? sim.VaultBuilt / (float)sim.VaultStones : dug >= 1f && adorned > 0.3f ? 1 : 0;
            if (sim.VaultStones > 0 && raised == 0 && sim.PitDug) return; // le massif est enlevé, rien n'est encore posé
            bool built = raised > 0;
            const float w = 0.86f;
            float h = built ? 74 * raised : 108;
            Vector2 left = new(-128 * w, 0), right = new(128 * w, 0), front = new(0, 64 * w), back = new(0, -64 * w), up = new(0, -h);
            var art = Of._art[built ? "granit" : "roche_1"];
            float v = built ? 0.77f * raised : 1f;
            Vector2[] Uv(float u0) => new[] { new Vector2(u0, 0), new Vector2(u0 + 2, 0), new Vector2(u0 + 2, v), new Vector2(u0, v) };
            Color l = new(0.98f, 0.98f, 0.98f), r = new(0.68f, 0.66f, 0.68f), t = built ? new Color("c78a78") : new Color("9a7a55");
            TextureRepeat = TextureRepeatEnum.Enabled;
            if (built) DrawColoredPolygon(new[] { left + new Vector2(-10, 4), front + new Vector2(0, 12), right + new Vector2(10, 4), back }, new Color(0, 0, 0, 0.28f));
            DrawPolygon(new[] { left + up, front + up, front, left }, new[] { l, l, l, l }, Uv(0), art);
            DrawPolygon(new[] { front + up, right + up, right, front }, new[] { r, r, r, r }, Uv(1), art);
            DrawPolygon(new[] { left + up, back + up, right + up, front + up }, new[] { t, t, t, t }, new[] { new Vector2(0, 0.7f), Vector2.Zero, new Vector2(2, 0), new Vector2(2, 0.7f) }, art);
            DrawPolyline(new[] { left + up, front + up, right + up }, new Color("f0c3b0", built ? 0.8f : 0.3f), 2);
            DrawLine(front + up, front, new Color("f0c3b0", built ? 0.45f : 0.2f), 2);
            if (!built) return;
            if (raised < 1)
            {
                // Chambre encore ouverte : on en voit l'intérieur, dans l'ombre.
                Vector2 In(Vector2 p) => p * 0.72f + up;
                Vector2[] rim = { In(left), In(back), In(right), In(front) };
                void Inside(Color c, params Vector2[] shape)
                {
                    foreach (var part in Geometry2D.IntersectPolygons(shape, rim))
                        if (part.Length >= 3 && Geometry2D.TriangulatePolygon(part).Length > 0) DrawColoredPolygon(part, c);
                }
                var deep = new Vector2(0, h);
                DrawColoredPolygon(rim, new Color("4a2f2a"));
                Inside(new Color("a56a5c"), In(left), In(back), In(back) + deep, In(left) + deep);
                Inside(new Color("83524a"), In(back), In(right), In(right) + deep, In(back) + deep);
                DrawPolyline(new[] { In(left), In(back), In(right), In(front), In(left) }, new Color("6d4138"), 2);
                return;
            }
            // Dalles du plafond et ouverture ronde, au nord.
            for (int k = 1; k < 4; k++) DrawLine(left.Lerp(back, k / 4f) + up, front.Lerp(right, k / 4f) + up, new Color("6d4138", 0.6f), 2);
            var hole = new Vector2[25];
            var mouth = up + new Vector2(28, -14);
            for (int k = 0; k < 25; k++) hole[k] = mouth + new Vector2(Mathf.Cos(k * Mathf.Tau / 24) * 24, Mathf.Sin(k * Mathf.Tau / 24) * 12);
            if (sim.IsComplete)
            {
                var cap = hole.Take(24).Select(p => p + new Vector2(0, -12)).ToArray();
                DrawColoredPolygon(hole.Take(24).ToArray(), new Color("7d4c42"));
                DrawColoredPolygon(new[] { hole[12], hole[0], cap[0], cap[12] }, new Color("8d584c"));
                DrawColoredPolygon(cap, new Color("cf9382"));
            }
            else DrawColoredPolygon(hole.Take(24).ToArray(), new Color("1d1312"));
            DrawPolyline(hole, new Color("5a332c"), 2);
        }
    }

    // ------------------------------------------------------------------ mobilier et lampes

    private static uint Hash(int x, int y) => (uint)(x * 668265263 + y * 374761393) * 2246822519u >> 7;

    private void Put(string name, float x, float y, int cell, bool done, bool flip = false)
    {
        var s = SpriteBank.NewSprite(name, Iso.ToScreen(x, y), flip);
        s.Visible = false;
        _entities.AddChild(s);
        _things.Add((s, cell, done));
    }

    private void Furnish()
    {
        for (int r = 0; r < _def.Rooms.Count; r++)
        {
            var def = _def.Rooms[r];
            foreach (int c in _sim.RoomCells[r])
            {
                var (x, y, _) = _sim.Grid.Coords(c);
                bool west = !_room.ContainsKey(c - 1), north = !_room.ContainsKey(c - _sim.Grid.Width), south = !_room.ContainsKey(c + _sim.Grid.Width), east = !_room.ContainsKey(c + 1);
                // Une case voisine d'un couloir reste libre pour le passage.
                bool door = new[] { c - 1, c + 1, c - _sim.Grid.Width, c + _sim.Grid.Width }.Any(o => _room.TryGetValue(o, out int q) && q != r);
                uint h = Hash(x, y);
                if (door) continue;
                switch (def.Kind)
                {
                    case "vases" when north || south || h % 3 == 0:
                        // Un tapis de vases : quatre par case, jamais alignés.
                        for (int k = 0; k < 4; k++)
                        {
                            uint n = Hash(x * 5 + k, y * 3 + k);
                            Put(n % 5 == 0 ? "tresor_jarre" : "tresor_vase", x + 0.22f + k % 2 * 0.5f + n % 9 / 60f, y + 0.24f + k / 2 * 0.48f + n / 16 % 9 / 60f, c, true, n % 2 == 0);
                        }
                        break;
                    case "magasin" when north || west || south && h % 2 == 0:
                        Put(((x + y * 2) % 4) switch { 0 => "stock_grain_1x1_lvl4", 1 => "stock_beer_1x1_lvl4", 2 => "stock_grain_1x1_lvl3", _ => "stock_beer_1x1_lvl3" }, x + 0.5f, y + 0.5f, c, true);
                        break;
                    case "steles" when south && (x & 1) == 0:
                        Put("tresor_vase", x + 0.5f, y + 0.6f, c, true);
                        break;
                    case "faience" when (east || west) && (south || north):
                        Put("tresor_vase", x + 0.4f, y + 0.4f, c, true); Put("tresor_jarre", x + 0.72f, y + 0.62f, c, true, true);
                        break;
                }
            }
        }
        // Le puits pendant les travaux : échelle, cordes et paniers.
        var (px, py, _) = _sim.Grid.Coords(_sim.RoomCells[0][0]);
        _ladder = SpriteBank.NewSprite("scaffold_1x1_ladder_full", Iso.ToScreen(px + 4.5f, py + 0.6f));
        _entities.AddChild(_ladder);
        Put("stock_rope_1x1_lvl2", px + 0.7f, py + 4.4f, _sim.RoomCells[0][^1], false);
        Put("tool_basket", px + 5.3f, py + 4.7f, _sim.RoomCells[0][^1], false);
    }

    private void Lamps()
    {
        var g = _sim.Grid;
        for (int r = 0; r < _sim.RoomCells.Count; r++)
        {
            bool ramp = r == _sim.RoomCells.Count - 1;
            var placed = new List<(int x, int y)>();
            string kind = ramp ? "couloir" : _def.Rooms[r].Kind;
            foreach (int c in _sim.RoomCells[r])
            {
                var (x, y, _) = g.Coords(c);
                bool north = !_room.ContainsKey(c - g.Width), west = !_room.ContainsKey(c - 1);
                if (!north && !west || kind == "steles" && north && (x & 1) == 0 || placed.Any(p => Math.Abs(p.x - x) + Math.Abs(p.y - y) < 3)) continue;
                placed.Add((x, y));
                var at = north ? new Vector2(x + 0.5f, y + 0.1f) : new Vector2(x + 0.1f, y + 0.5f);
                Flame("fx_torch_stand", at, 34 + (ramp ? RiseAt(y + 0.5f) : 0), !north, c);
            }
            // Un brasero au milieu des grandes salles.
            if (kind is "puits" or "faience" or "vases" or "magasin" && !ramp)
            {
                var d = _def.Rooms[r];
                var (x0, y0, _) = g.Coords(_sim.RoomCells[r][0]);
                Flame("fx_brazier", new Vector2(x0 + d.Width - 1.5f, y0 + d.Depth - 0.6f), 0, false, _sim.RoomCells[r][^1]);
            }
        }
    }

    private void Flame(string name, Vector2 at, float lift, bool flip, int cell)
    {
        if (_flames.Count >= MaxLamps) return;
        var s = SpriteBank.NewSprite();
        s.Position = Iso.ToScreen(at.X, at.Y);
        _entities.AddChild(s);
        _flames.Add((s, SpriteBank.Frames(name), lift, flip, cell));
    }

    // ------------------------------------------------------------------ à chaque image

    /// <param name="view">Partie visible, en pixels du chantier.</param>
    /// <param name="mouse">Souris, en pixels du chantier.</param>
    public void Refresh(double delta, float alpha, Rect2 view, int gameSpeed, Vector2 mouse)
    {
        _time += (float)delta;
        int version = _sim.Grid.LevelVersion[Grid.Underground];
        if (version != _version)
        {
            _version = version;
            _walls.QueueRedraw();
            _vault?.QueueRedraw();
            foreach (var (s, cell, done) in _things) s.Visible = done ? _sim.Grid.Cells[cell] == Terrain.Adorned : _sim.Grid.Cells[cell] == Terrain.Gallery;
            _ladder.Visible = Dug(_sim.RoomCells[0][4]) && !_sim.SubstructureComplete;
        }
        var lit = new List<Vector3>();
        for (int k = 0; k < _flames.Count; k++)
        {
            var (s, frames, lift, flip, cell) = _flames[k];
            s.Visible = Dug(cell);
            if (!s.Visible) continue;
            SpriteBank.Show(s, frames[(int)(_time * 8f + k * 2) % frames.Length], flip, lift);
            lit.Add(new Vector3(s.Position.X, s.Position.Y - lift + 8, lift > 0 ? 300 : 340));
        }
        int count = lit.Count;
        while (lit.Count < MaxLamps) lit.Add(Vector3.Zero);
        _dark.SetShaderParameter("lampes", lit.ToArray());
        _dark.SetShaderParameter("nombre", count);
        _dark.SetShaderParameter("temps", _time);
        _dark.SetShaderParameter("penombre", Darkness);
        _dark.SetShaderParameter("souris", new Vector3(mouse.X, mouse.Y, 330));
        _workers.UpdateSprites(alpha, delta, view, 1f, gameSpeed);
    }
}
