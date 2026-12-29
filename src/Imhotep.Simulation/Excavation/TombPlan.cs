using Imhotep.Simulation.World;

namespace Imhotep.Simulation.Excavation;

/// <summary>Une case de roche à creuser : 1 m² au sol, sur toute la hauteur de la salle.</summary>
public readonly record struct RockCell(int Cell, int X, int Y, int Room, float Depth, float Height, bool Gate, bool Edge, bool Stepped);

/// <summary>
/// Géométrie d'une tombe sur la grille : chaque salle est tracée à partir de la porte de son parent.
/// Aucune tombe de la vallée retenue ne passe sous elle-même : un seul niveau de grille suffit,
/// et la profondeur est portée par chaque case.
/// </summary>
public sealed class TombPlan
{
    /// <summary>Longueur du parvis devant l'entrée, en cases (dépôts, abris, tas de déblais).</summary>
    public int ApronLength { get; }
    public int ApronHalfWidth { get; }
    /// <summary>Roche gardée autour du plan ; un temple y ajoute la place du sentier qui monte au nord de la façade.</summary>
    private int Margin { get; }
    /// <summary>Point de la grille au pied du mur de façade, dans l'axe du temple.</summary>
    public (float X, float Y) FacadeAt { get; private set; }

    public TombDefinition Definition { get; }
    public int Width { get; private set; }
    public int Height { get; private set; }
    public IReadOnlyList<RockCell> Cells => _cells;
    /// <summary>Case de grille → index dans <see cref="Cells"/> ; -1 = roche laissée en place ou parvis.</summary>
    public int[] CellAt { get; private set; } = Array.Empty<int>();
    /// <summary>Salle dont fait partie un pilier, par case de grille.</summary>
    public IReadOnlyDictionary<int, int> Pillars => _pillars;
    public IReadOnlyList<int> Apron => _apron;
    /// <summary>Sol d'une salle à colonnes et sa rampe : on y marche, mais ce n'est pas le parvis.</summary>
    public IReadOnlyList<int> HallFloor => _floor;
    /// <summary>Cases de chaque salle (index dans <see cref="Cells"/>).</summary>
    public List<int>[] RoomCells { get; }
    public int[] ParentRoom { get; }
    public int DumpCell { get; private set; }
    public int StoreCell { get; private set; }
    /// <summary>Emplacement du sarcophage (index de case de grille).</summary>
    public int SarcophagusCell { get; private set; }
    public int BurialRoom { get; }
    public IReadOnlyList<string> Errors => _errors;
    public float MaxDepth { get; private set; }

    private readonly List<RockCell> _cells = new();
    private readonly Dictionary<int, int> _pillars = new();
    private readonly List<int> _apron = new();
    private readonly List<int> _floor = new();
    private readonly List<string> _errors = new();

    /// <summary>Repère d'une salle : origine au milieu de sa paroi d'entrée, direction (Dx, Dy), profondeurs.</summary>
    private readonly record struct Frame(double Ox, double Oy, double Dx, double Dy, int W, int L, double Z0, double Z1)
    {
        public (double x, double y) At(double u, double v) => (Ox + Dx * u - Dy * v, Oy + Dy * u + Dx * v);
        public (double u, double v) Local(double x, double y) => ((x - Ox) * Dx + (y - Oy) * Dy, -(x - Ox) * Dy + (y - Oy) * Dx);
        public double Z(double u) => Z0 + (Z1 - Z0) * Math.Clamp(u / L, 0, 1);
    }

    private sealed record Raw(int Room, double Z, bool Gate);

    public TombPlan(TombDefinition def)
    {
        Definition = def;
        (ApronLength, ApronHalfWidth, Margin) = def.Facade is { } front ? (front.ApronLength, front.ApronHalfWidth, 14) : (14, 9, 3);
        var rooms = def.Rooms;
        RoomCells = new List<int>[rooms.Count];
        ParentRoom = new int[rooms.Count];
        for (int i = 0; i < rooms.Count; i++) RoomCells[i] = new List<int>();
        BurialRoom = rooms.FindIndex(r => r.Type is "chambre_funeraire" or "sanctuaire");

        var raw = new Dictionary<(int x, int y), Raw>();
        var pillars = new Dictionary<(int x, int y), int>();
        var frames = new Frame[rooms.Count];
        for (int i = 0; i < rooms.Count; i++) Trace(i, raw, pillars, frames);
        Finish(raw, pillars, frames);
    }

    private static int Cells1(float metres) => Math.Max(1, (int)Math.Round(metres, MidpointRounding.AwayFromZero));

    private void Trace(int i, Dictionary<(int, int), Raw> raw, Dictionary<(int, int), int> pillars, Frame[] frames)
    {
        var def = Definition;
        var r = def.Rooms[i];
        int w = Cells1(r.Width), l = Cells1(r.Length);
        if (def.TrueAngles) w = Math.Max(2, w); // un couloir en biais d'une seule case serait discontinu
        double angle;
        double ox, oy, z0 = 0;
        if (i == 0)
        {
            ParentRoom[i] = -1;
            angle = def.StartHeading;
            ox = oy = 0;
            if (!def.TrueAngles) (ox, oy) = Align(0, 0, angle, w);
        }
        else
        {
            int p = def.Rooms.FindIndex(q => q.Id == r.Parent);
            ParentRoom[i] = p;
            var pf = frames[p];
            double baseAngle = Math.Atan2(pf.Dy, pf.Dx) * 180 / Math.PI;
            double u, v, gateAngle = baseAngle;
            if (r.Side == "avant") { u = pf.L; v = r.DoorOffset; }
            else
            {
                double sign = r.Side == "droite" ? 1 : -1;
                u = Math.Clamp(r.DoorPosition ?? pf.L / 2.0, 0.5, pf.L - 0.5);
                v = sign * pf.W / 2.0;
                gateAngle += sign * 90;
            }
            if (def.TrueAngles) gateAngle += r.Angle;
            var (dx, dy) = pf.At(u, v);
            z0 = pf.Z(u);

            // Porte : 1 m d'épaisseur de roche, de même parité que la salle pour rester dans l'axe.
            int gateW = r.GateWidth > 0 ? r.GateWidth : r.EnterBy == "flanc" ? 1 : w % 2 == 1 ? 1 : 2;
            if (def.TrueAngles) gateW = 2;
            else (dx, dy) = Align(dx, dy, gateAngle, gateW);
            var gate = MakeFrame(dx, dy, gateAngle, gateW, def.TrueAngles ? 2 : 1, z0, z0);
            // Le tracé à angles réels part un peu à l'intérieur du parent, pour ne jamais laisser de cloison.
            if (def.TrueAngles) gate = MakeFrame(dx - gate.Dx, dy - gate.Dy, gateAngle, 2, 3, z0, z0);
            Fill(i, gate, raw, null, null, true, "", 1);
            var (ex, ey) = def.TrueAngles ? gate.At(2, 0) : gate.At(1, 0);

            angle = gateAngle;
            if (r.EnterBy == "flanc")
            {
                double sign = r.Turn == "droite" ? 1 : -1;
                angle = gateAngle + sign * 90;
                var side = MakeFrame(ex, ey, angle, w, l, 0, 0);
                // La porte débouche au milieu du flanc, à « entree_a » mètres du début de la salle.
                ox = ex - side.Dx * r.EnterAt + gate.Dx * w / 2.0;
                oy = ey - side.Dy * r.EnterAt + gate.Dy * w / 2.0;
            }
            else
            {
                (ox, oy) = gate.At(def.TrueAngles ? 2 : 1, r.AxisOffset);
            }
            if (!def.TrueAngles) (ox, oy) = Align(ox, oy, angle, w);
        }
        var f = MakeFrame(ox, oy, angle, w, l, z0, z0 + r.Drop);
        frames[i] = f;
        Fill(i, f, raw, pillars, r.Pillars, false, r.Shape, Math.Max(1, r.PillarCells));
    }

    private static Frame MakeFrame(double x, double y, double angleDeg, int w, int l, double z0, double z1)
    {
        double a = angleDeg * Math.PI / 180;
        return new Frame(x, y, Math.Round(Math.Cos(a), 9), Math.Round(Math.Sin(a), 9), w, l, z0, z1);
    }

    /// <summary>Cale l'axe d'une salle orthogonale sur la grille : au centre d'une case si elle est impaire, entre deux cases sinon.</summary>
    private static (double, double) Align(double x, double y, double angleDeg, int w)
    {
        bool alongX = Math.Abs(Math.Cos(angleDeg * Math.PI / 180)) > 0.5;
        double Along(double c) => Math.Round(c, MidpointRounding.AwayFromZero);
        double Across(double c) => w % 2 == 1 ? Math.Floor(c + 1e-6) + 0.5 : Math.Round(c, MidpointRounding.AwayFromZero);
        return alongX ? (Along(x), Across(y)) : (Across(x), Along(y));
    }

    private void Fill(int room, Frame f, Dictionary<(int, int), Raw> raw, Dictionary<(int, int), int>? pillars, int[]? grid, bool gate, string shape, int thick)
    {
        int reach = f.W + f.L + 2;
        int cx = (int)Math.Floor(f.Ox), cy = (int)Math.Floor(f.Oy);
        var pillarLocal = new List<(double u, double v)>();
        if (grid is { Length: 2 })
            for (int a = 1; a <= grid[0]; a++)
                for (int b = 1; b <= grid[1]; b++)
                    pillarLocal.Add((Math.Floor(f.L * b / (grid[1] + 1.0)) + 0.5, Math.Floor(f.W * a / (grid[0] + 1.0)) + 0.5 - f.W / 2.0));

        // Un pilier de deux cases se cale entre elles, à la même distance de l'axe de chaque côté.
        if (thick == 2)
            for (int p = 0; p < pillarLocal.Count; p++)
            {
                var (pu, pv) = pillarLocal[p];
                pillarLocal[p] = (Math.Round(pu + 0.1), Math.Sign(pv) * (Math.Floor(Math.Abs(pv)) + (f.W % 2 == 1 ? 0.5 : 0)));
            }
        double half = thick / 2.0;

        for (int y = cy - reach; y <= cy + reach; y++)
            for (int x = cx - reach; x <= cx + reach; x++)
            {
                var (u, v) = f.Local(x + 0.5, y + 0.5);
                if (u < 0 || u >= f.L || v < -f.W / 2.0 || v >= f.W / 2.0) continue;
                if (shape == "cartouche")
                {
                    double eu = Math.Min(u, f.L - u), ev = f.W / 2.0 - Math.Abs(v);
                    if (eu + ev < 2.2) continue; // angles arrondis
                }
                if (pillarLocal.Any(p => Math.Abs(p.u - u) < half && Math.Abs(p.v - v) < half))
                {
                    pillars![(x, y)] = room;
                    continue;
                }
                if (raw.TryGetValue((x, y), out var other))
                {
                    if (!Definition.TrueAngles && other.Room != room) _errors.Add($"les salles « {Name(other.Room)} » et « {Name(room)} » se chevauchent.");
                    continue;
                }
                raw[(x, y)] = new Raw(room, f.Z(u), gate);
            }
    }

    private string Name(int room) => Definition.Rooms[room].Id;

    private void Finish(Dictionary<(int x, int y), Raw> raw, Dictionary<(int x, int y), int> pillars, Frame[] frames)
    {
        // Parvis : rectangle de désert devant l'entrée, dans l'axe.
        var e = frames[0];
        var apron = new HashSet<(int x, int y)>();
        int reach = ApronLength + ApronHalfWidth + 2;
        for (int y = -reach; y <= reach; y++)
            for (int x = -reach; x <= reach; x++)
            {
                var (u, v) = e.Local(x + 0.5, y + 0.5);
                if (u < 0.01 && u >= -ApronLength && Math.Abs(v) <= ApronHalfWidth && !raw.ContainsKey((x, y))) apron.Add((x, y));
            }

        var floor = new HashSet<(int x, int y)>();
        if (Definition.Facade?.Yard is { } statue)
        {
            // Autour d'une statue, l'esplanade est donnée en rectangles depuis son pied.
            apron.Clear();
            var (ox, oy) = StatueFoot(e, statue);
            foreach (var g in statue.Ground)
                for (int y = g[1]; y < g[3]; y++)
                    for (int x = g[0]; x < g[2]; x++)
                        if (!raw.ContainsKey((ox + x, oy + y)) && !pillars.ContainsKey((ox + x, oy + y))) apron.Add((ox + x, oy + y));
            if (Definition.Facade.Hall != null)
            {
                apron.RemoveWhere(c => HallShape.Ramp(c.x - ox + 0.5f, c.y - oy + 0.5f) || HallShape.Barred(c.x - ox + 0.5f, c.y - oy + 0.5f));
                for (int y = -(int)HallShape.Deep; y < 0; y++)
                    for (int x = -(int)HallShape.HalfWidth; x < HallShape.RampFoot; x++)
                        if ((HallShape.Floor(x + 0.5f, y + 0.5f) || HallShape.Ramp(x + 0.5f, y + 0.5f)) && !raw.ContainsKey((ox + x, oy + y))) floor.Add((ox + x, oy + y));
            }
            if (Definition.Facade.Gate is { Shape: var plan })
            {
                apron.RemoveWhere(c => plan.Pylon(c.x - ox + 0.5f, c.y - oy + 0.5f) || plan.Ramp(c.x - ox + 0.5f, c.y - oy + 0.5f) || plan.Barred(c.x - ox + 0.5f, c.y - oy + 0.5f) || plan.InMagazine(c.x - ox + 0.5f, c.y - oy + 0.5f));
                for (int y = -(int)GateShape.Deep; y < 0; y++)
                    for (int x = (int)plan.RampFoot; x < plan.Half; x++)
                        if (!raw.ContainsKey((ox + x, oy + y))) floor.Add((ox + x, oy + y));
            }
        }

        var paced = apron.Concat(floor).ToList();
        int minX = Math.Min(raw.Keys.Min(k => k.x), paced.Min(k => k.x)) - Margin, minY = Math.Min(raw.Keys.Min(k => k.y), paced.Min(k => k.y)) - Margin;
        int maxX = Math.Max(raw.Keys.Max(k => k.x), paced.Max(k => k.x)) + Margin, maxY = Math.Max(raw.Keys.Max(k => k.y), paced.Max(k => k.y)) + Margin;
        Width = maxX - minX + 1;
        Height = maxY - minY + 1;
        int Index(int x, int y) => (y - minY) * Width + (x - minX);
        CellAt = new int[Width * Height];
        Array.Fill(CellAt, -1);

        (int dx, int dy)[] sides = { (1, 0), (-1, 0), (0, 1), (0, -1) };
        foreach (var ((x, y), c) in raw.OrderBy(k => k.Value.Room).ThenBy(k => k.Key.y).ThenBy(k => k.Key.x))
        {
            var r = Definition.Rooms[c.Room];
            bool edge = false;
            foreach (var (dx, dy) in sides)
            {
                if (!raw.TryGetValue((x + dx, y + dy), out var n)) { edge |= !apron.Contains((x + dx, y + dy)) && !floor.Contains((x + dx, y + dy)); continue; }
                // Deux salles ne se touchent que par une porte.
                if (!Definition.TrueAngles && n.Room != c.Room && !n.Gate && !c.Gate && n.Room > c.Room)
                    _errors.Add($"les salles « {Name(c.Room)} » et « {Name(n.Room)} » se touchent sans porte.");
            }
            CellAt[Index(x, y)] = _cells.Count;
            RoomCells[c.Room].Add(_cells.Count);
            float height = c.Gate ? Math.Min(r.Height, r.GateHeight > 0 ? r.GateHeight : 2.2f) : r.Height;
            _cells.Add(new RockCell(Index(x, y), x - minX, y - minY, c.Room, (float)c.Z, height, c.Gate, edge, r.Stepped && !c.Gate));
            MaxDepth = Math.Max(MaxDepth, (float)c.Z);
        }
        foreach (var ((x, y), room) in pillars) if (!raw.ContainsKey((x, y))) _pillars[Index(x, y)] = room;
        foreach (var (x, y) in apron) _apron.Add(Index(x, y));
        foreach (var (x, y) in floor.OrderBy(c => c.y).ThenBy(c => c.x)) _floor.Add(Index(x, y));

        int ApronAt(double u, double v)
        {
            var (x, y) = e.At(u, v);
            return _apron.OrderBy(c => Math.Pow(c % Width + minX + 0.5 - x, 2) + Math.Pow(c / Width + minY + 0.5 - y, 2)).ThenBy(c => c).First();
        }
        if (Definition.Facade != null)
        {
            var (fx, fy) = e.At(e.L, 0);
            FacadeAt = ((float)fx - minX, (float)fy - minY);
        }
        if (Definition.Facade?.Yard is { } s)
        {
            var (ox, oy) = StatueFoot(e, s);
            FacadeAt = (ox - minX, oy - minY);
            int Near(int[] p) => _apron.MinBy(c => Math.Pow(c % Width + minX - ox - p[0], 2) + Math.Pow(c / Width + minY - oy - p[1], 2));
            (DumpCell, StoreCell) = (Near(s.Dump), Near(s.Store));
        }
        else
        (DumpCell, StoreCell) = Definition.Facade == null ? (ApronAt(-9, -5.5), ApronAt(-5, 5.5)) : (ApronAt(-ApronLength * 0.55, -ApronHalfWidth * 0.62), ApronAt(-ApronLength * 0.4, ApronHalfWidth * 0.55));

        if (BurialRoom >= 0 && RoomCells[BurialRoom].Count > 0)
        {
            var b = frames[BurialRoom];
            var (sx, sy) = b.At(b.L * (Definition.Facade == null ? 0.72 : 0.5), 0);
            SarcophagusCell = RoomCells[BurialRoom].Select(k => _cells[k]).Where(c => !c.Gate)
                .OrderBy(c => Math.Pow(c.X + minX + 0.5 - sx, 2) + Math.Pow(c.Y + minY + 0.5 - sy, 2)).ThenBy(c => c.Cell).First().Cell;
        }
        CheckConnected(sides);
        var distinct = _errors.Distinct().ToList();
        _errors.Clear();
        _errors.AddRange(distinct);
    }

    /// <summary>Le pied de la statue, d'après la place de la rampe.</summary>
    private static (int X, int Y) StatueFoot(Frame entrance, TombDefinition.StatueDef statue) => ((int)Math.Round(entrance.Ox) - statue.Ramp[0], (int)Math.Round(entrance.Oy) - statue.Ramp[1]);

    /// <summary>Toute case doit être accessible depuis le parvis, sinon le chantier ne finirait jamais.</summary>
    private void CheckConnected((int dx, int dy)[] sides)
    {
        var seen = new HashSet<int>(_apron);
        var queue = new Queue<int>(_apron);
        while (queue.Count > 0)
        {
            int c = queue.Dequeue();
            foreach (var (dx, dy) in sides)
            {
                int n = c + dx + dy * Width;
                if (n < 0 || n >= CellAt.Length || CellAt[n] < 0 || !seen.Add(n)) continue;
                queue.Enqueue(n);
            }
        }
        foreach (var g in _cells.Where(c => !seen.Contains(c.Cell)).GroupBy(c => c.Room))
            _errors.Add($"salle « {Name(g.Key)} » : {g.Count()} cases sans accès.");
    }

    public Grid CreateGrid()
    {
        var g = new Grid(Width, Height, 1);
        foreach (int c in _apron) g.Cells[c] = Terrain.Sand;
        foreach (int c in _floor) g.Cells[c] = Terrain.Sand;
        g.Cells[DumpCell] = Terrain.Dump;
        return g;
    }
}
