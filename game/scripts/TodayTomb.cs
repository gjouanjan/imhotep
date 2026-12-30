using Godot;
using Imhotep.Simulation.Excavation;
using Imhotep.Simulation.Today;

namespace Imhotep.Game;

/// <summary>
/// Une tombe de nos jours : les salles creusées par le joueur, vidées de leur trésor, l'enduit tombé par plaques, l'éclairage électrique,
/// le plancher et ses garde-corps. Les tombes fermées au public gardent leurs gravats, leurs étais et une grille à l'entrée.
/// </summary>
public partial class TodayTomb : TodayWorld
{
    private TombSimulation _sim = null!;
    private TombRenderer _view = null!;
    private Node2D _entities = null!;
    private Visitors _visitors = null!, _outside = null!;
    private TombWear _wear = null!;
    private Vector2 _gate, _way, _side;

    public void Init(TombSimulation built)
    {
        string id = built.Config.Tomb.Id;
        _wear = Book.Of(id)?.Tomb ?? new();
        _sim = Weathering.Of(built, Book.Of(id));
        _entities = new Node2D { Name = "Entites", YSortEnabled = true };
        _view = new TombRenderer { Name = "Coupe" };
        AddChild(_view);
        AddChild(_entities);
        _view.Init(_sim, _entities);
        var inside = Volumes();
        _entities.AddChild(_visitors = new Visitors { Name = "Visiteurs", Deep = p => _sim.DepthAt(p.X, p.Y) - (_view.OnDeck(Cell(p)) ? 0.13f : 0) });
        Coffin();
        if (_wear.Open) Rails(inside);
        if (id == "kv62") Mummy(inside);
        inside.Build();
        var outside = new Solids { Name = "Parvis" };
        _entities.AddChild(outside);
        _entities.AddChild(_outside = new Visitors { Name = "Dehors" });
        Apron(outside);
        outside.Build();
    }

    private Solids Volumes()
    {
        var s = new Solids
        {
            Name = "Volumes",
            Ground = (x, y) => Iso.ToScreen(x, y) + new Vector2(0, _sim.DepthAt(x, y) * TombRenderer.DepthPx),
            Rank = (x, y) => Iso.ToScreen(x, y).Y - _sim.DepthAt(x, y) * WorkerRenderer.SortPerLayer,
        };
        _entities.AddChild(s);
        return s;
    }

    private int Cell(Vector2 p) => (int)p.Y * _sim.Plan.Width + (int)p.X;
    private Vector2 Center(int cell) => new(cell % _sim.Plan.Width + 0.5f, cell / _sim.Plan.Width + 0.5f);
    private bool Dug(int x, int y) => _sim.Plan.CellAt[y * _sim.Plan.Width + x] >= 0;

    // ------------------------------------------------------------------ dedans

    /// <summary>Garde-corps le long du plancher, là où il longe un sol et non une paroi ; visiteurs dessus.</summary>
    private void Rails(Solids s)
    {
        int w = _sim.Plan.Width;
        Color post = new("7a5a3a"), bar = new("c9a877");
        var way = _sim.Procession.Where(c => _sim.Plan.CellAt[c] >= 0 && _view.OnDeck(c)).ToList();
        foreach (int c in _sim.Plan.Cells.Select(k => k.Cell).Where(_view.OnDeck))
        {
            int x = c % w, y = c / w;
            foreach (var (dx, dy) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1) })
            {
                if (_view.OnDeck(c + dx + dy * w) || !Dug(x + dx, y + dy) || c == way[^1]) continue;
                // Du poteau « a » au poteau « b », au bord de la case.
                float ax = x + (dx > 0 ? 0.97f : 0.03f), ay = y + (dy > 0 ? 0.97f : 0.03f), bx = dx != 0 ? ax : x + 0.97f, by = dy != 0 ? ay : y + 0.97f;
                s.At(x + 0.5f + dx * 0.47f, y + 0.5f + dy * 0.47f);
                s.Post(ax, ay, 0, 1.12f, 0.07f, post);
                s.Post(bx, by, 0, 1.12f, 0.07f, post);
                foreach (float z in new[] { 1.06f, 0.6f }) s.Quad(s.Point(ax, ay, z + 0.06f), s.Point(bx, by, z + 0.06f), s.Point(bx, by, z), s.Point(ax, ay, z), bar);
            }
        }
        if (way.Count < 3) return;
        var path = way.Select(Center).ToArray();
        // On descend jusqu'à la chambre, et l'on remonte par le même chemin.
        var tour = path.Where((_, k) => k % 3 == 0 || k == path.Length - 1).ToArray();
        _visitors.Stroll(tour.Concat(tour.Reverse().Skip(1)).ToArray(), Math.Clamp(way.Count / 2, 8, 34), 0.16f, 3);
        var end = path[^1];
        for (int k = 0; k < 3; k++) _visitors.Stand(end.X + (k - 1) * 0.3f, end.Y + (k % 2) * 0.3f, 2 + k * 2);
        _visitors.Stand(path[^2].X, path[^2].Y, 1, true);
    }

    /// <summary>La cuve de pierre, sans son traîneau : en place, brisée, ou partie au musée (son empreinte reste au sol).</summary>
    private void Coffin()
    {
        var (x, y) = _sim.ProcessionPoint(_sim.ProcessionPos);
        // Tout d'un bloc, au niveau du sol de la chambre : un coin peut toucher la case d'un pilier.
        float floor = _sim.DepthAt(x, y);
        var s = new Solids { Name = "Sarcophage", Ground = (a, b) => Iso.ToScreen(a, b) + new Vector2(0, floor * TombRenderer.DepthPx), Rank = (a, b) => Iso.ToScreen(a, b).Y - floor * WorkerRenderer.SortPerLayer };
        _entities.AddChild(s);
        Pose(s, x, y);
        s.Build();
    }

    private void Pose(Solids s, float x, float y)
    {
        var (px, py) = _sim.ProcessionPoint(_sim.ProcessionPos - 2);
        bool alongX = Math.Abs(x - px) >= Math.Abs(y - py);
        float wide = alongX ? 2.6f : 1.35f, deep = alongX ? 1.35f : 2.6f, x0 = x - wide / 2, y0 = y - deep / 2;
        Color stone = new("a5654a"), dark = new("3c241b");
        s.At(x, y);
        if (_wear.Coffin == "absent")
        {
            s.Box(x0 - 0.1f, y0 - 0.1f, wide + 0.2f, deep + 0.2f, 0, 0.05f, new Color("8f7350"), new Color("7c6242"));
            _visitors.Stand(x + wide / 2 + 0.7f, y + deep / 2 + 0.6f, 4);
            return;
        }
        float high = 1.2f, t = 0.16f;
        s.Box(x0, y0, wide, deep, 0, high, stone);
        s.Quad(s.Point(x0 + t, y0 + t, high), s.Point(x0 + wide - t, y0 + t, high), s.Point(x0 + wide - t, y0 + deep - t, high), s.Point(x0 + t, y0 + deep - t, high), dark);
        // Bandeau gravé au haut de la cuve.
        s.South(x0 + 0.06f, x0 + wide - 0.06f, y0 + deep, high - 0.34f, high - 0.14f, stone.Darkened(0.16f));
        s.East(x0 + wide, y0 + 0.06f, y0 + deep - 0.06f, high - 0.34f, high - 0.14f, stone.Darkened(0.46f));
        if (_sim.Config.Tomb.Id == "kv62")
        {
            // Le cercueil doré, sous sa plaque de verre.
            float cx = x0 + 0.34f, cy = y0 + 0.34f;
            s.Quad(s.Point(cx, cy, high), s.Point(x0 + wide - 0.34f, cy, high), s.Point(x0 + wide - 0.34f, y0 + deep - 0.34f, high), s.Point(cx, y0 + deep - 0.34f, high), new Color("f0c65a"), new Color("c9912f"));
            s.Quad(s.Point(x0, y0, high + 0.05f), s.Point(x0 + wide, y0, high + 0.05f), s.Point(x0 + wide, y0 + deep, high + 0.05f), s.Point(x0, y0 + deep, high + 0.05f), new Color("cfe6ea", 0.3f));
        }
        else if (_wear.Coffin == "brise")
        {
            // Un angle arraché, les morceaux au pied.
            s.Quad(s.Point(x0 + wide * 0.62f, y0 + deep + 0.01f, high), s.Point(x0 + wide, y0 + deep + 0.01f, high), s.Point(x0 + wide, y0 + deep + 0.01f, high * 0.35f), s.Point(x0 + wide * 0.8f, y0 + deep + 0.01f, high * 0.5f), dark);
            foreach (var (dx, dy, a, b, h) in new[] { (0.2f, 0.45f, 0.7f, 0.4f, 0.3f), (1.1f, 0.6f, 0.45f, 0.5f, 0.22f), (-0.5f, 0.35f, 0.4f, 0.3f, 0.25f) })
            {
                float ox = x0 + wide * 0.5f + dx, oy = y0 + deep + dy;
                if (!Dug((int)(ox + a), (int)(oy + b))) continue;
                s.At(ox, oy);
                s.Box(ox, oy, a, b, 0, h, stone.Lightened(0.05f));
            }
        }
        else
        {
            // Le couvercle, repoussé de travers par les pilleurs.
            float sx = alongX ? 0.45f : 0.2f, sy = alongX ? 0.2f : 0.45f;
            s.Box(x0 + sx, y0 + sy, wide * 0.96f, deep * 0.96f, high, high + 0.32f, stone.Lightened(0.06f));
        }
    }

    /// <summary>Le roi, dans sa vitrine climatisée de l'antichambre.</summary>
    private void Mummy(Solids s)
    {
        int room = _sim.Config.Tomb.Rooms.FindIndex(r => r.Id == "I");
        // Contre une paroi du fond, le plus loin du plancher.
        var found = _sim.Plan.RoomCells[room].Select(k => _sim.Plan.Cells[k]).Where(c => !c.Gate && !_view.OnDeck(c.Cell) && Dug(c.X + 1, c.Y) && Dug(c.X, c.Y + 1) && Dug(c.X, c.Y + 2) && !_view.OnDeck(c.Cell + _sim.Plan.Width))
            .OrderByDescending(c => _sim.Procession.Min(p => Center(p).DistanceTo(new Vector2(c.X + 0.5f, c.Y + 0.9f)))).Cast<RockCell?>().FirstOrDefault();
        if (found is not { } spot) return;
        float x = spot.X + 0.15f, y = spot.Y + 0.05f;
        s.At(x + 0.4f, y + 1);
        s.Box(x, y, 0.8f, 1.95f, 0, 0.62f, new Color("3a3f45"));
        s.Box(x + 0.22f, y + 0.18f, 0.36f, 1.55f, 0.66f, 0.84f, new Color("efe6d2"));
        s.Box(x + 0.27f, y + 0.12f, 0.26f, 0.3f, 0.84f, 0.95f, new Color("4a3021"));
        var glass = new Color("cfe6ea", 0.22f);
        s.South(x, x + 0.8f, y + 1.95f, 0.62f, 1.3f, glass); s.East(x + 0.8f, y, y + 1.95f, 0.62f, 1.3f, glass);
        s.Quad(s.Point(x, y, 1.3f), s.Point(x + 0.8f, y, 1.3f), s.Point(x + 0.8f, y + 1.95f, 1.3f), s.Point(x, y + 1.95f, 1.3f), glass);
        _visitors.Stand(x + 1.25f, y + 0.6f, 6); _visitors.Stand(x + 1.2f, y + 1.5f, 6);
    }

    // ------------------------------------------------------------------ dehors

    /// <summary>L'entrée : allée dallée, guérite, panneau, auvent ; une grille si la tombe est fermée.</summary>
    private void Apron(Solids s)
    {
        var plan = _sim.Plan;
        var apron = plan.Apron.Select(Center).ToList();
        var middle = apron.Aggregate((a, b) => a + b) / apron.Count;
        // Le seuil : les cases de l'escalier qui touchent le parvis.
        var stair = plan.RoomCells[0].Select(k => Center(plan.Cells[k].Cell)).ToList();
        float near = stair.Min(p => apron.Min(q => q.DistanceTo(p)));
        var sill = stair.Where(p => apron.Min(q => q.DistanceTo(p)) < near + 0.05f).ToList();
        _gate = sill.Aggregate((a, b) => a + b) / sill.Count;
        var out_ = middle - _gate;
        _way = Math.Abs(out_.X) > Math.Abs(out_.Y) ? new Vector2(Math.Sign(out_.X), 0) : new Vector2(0, Math.Sign(out_.Y));
        _side = new Vector2(-_way.Y, _way.X);
        Vector2 At(float ahead, float aside) => _gate + _way * ahead + _side * aside;
        bool Free(Vector2 p) => apron.Any(q => Math.Abs(q.X - p.X) < 0.51f && Math.Abs(q.Y - p.Y) < 0.51f);
        float far = 1;
        while (Free(At(far + 1, 0))) far++;

        var paving = new Color("b29a74");
        Road(this, new[] { At(1.6f, 0), At(far - 0.9f, 0) }, 2.2f, paving, false);
        Road(this, new[] { At(far * 0.55f, 0), At(far * 0.55f, -5.5f) }, 1.8f, paving, false);
        // Muret autour de l'escalier, comme sur les vraies tombes.
        float half = sill.Max(p => Math.Abs((p - _gate).Dot(_side))) + 0.75f;
        foreach (float k in new[] { -1f, 1f })
        {
            var (a, b) = (At(0.55f, k * half), At(1.5f, k * (half + 0.35f)));
            Block(s, a, b, 0.75f, new Color("d3b98c"));
            var (c, d) = (At(0.55f, k * (half + 0.05f)), At(0.9f, k * (half + 2.4f)));
            Block(s, c, d, 0.75f, new Color("d3b98c"));
        }
        void Hut(float ahead, float aside, float wide, float deep) { var p = At(ahead, aside); if (Free(p) && Free(p + new Vector2(wide, deep))) s.Booth(p.X, p.Y, wide, deep, 2.6f, new Color("dccfae"), new Color("a98a5c")); }
        Hut(4.2f, 4.6f, 1.6f, 1.6f);
        foreach (float k in new[] { 0f, 2.9f }) if (At(far * 0.55f + k - 1, -6.6f) is var p && Free(p) && Free(p + new Vector2(2.4f, 2.4f))) s.Awning(p.X, p.Y, 2.4f, 2.4f, 2.5f, new Color(k == 0 ? "efe3c6" : "c98b52"));
        if (At(3.2f, -2.3f) is var board && Free(board)) s.Panel(board.X, board.Y);
        if (At(3.2f, 2.3f) is var other && Free(other)) s.Panel(other.X, other.Y);
        foreach (float k in new[] { -1f, 1f }) { var (a, b) = (At(4.2f, k * 1.35f), At(far - 1, k * 1.35f)); s.Rope(a.X, a.Y, b.X, b.Y, 1.8f, new Color("6b5a48"), new Color("e8dcc0")); }

        if (_wear.Open)
        {
            _outside.Stroll(new[] { At(far - 1.2f, 0), At(1.4f, 0) }, 7, 0.6f, 4);
            _outside.Stroll(new[] { At(far * 0.55f, -1), At(far * 0.55f, -5), At(far * 0.55f, -1), At(1.8f, 0) }, 6, 0.7f, 2);
            for (int k = 0; k < 4; k++) if (At(3 + k * 0.5f, -3.1f - k % 2 * 0.6f) is var p && Free(p)) _outside.Stand(p.X, p.Y, k * 2);
            var guard = At(1.7f, half + 0.7f);
            _outside.Stand(guard.X, guard.Y, 0, true);
        }
        else
        {
            // Fermée : une grille en travers de l'escalier, un gardien.
            var (a, b) = (At(0.45f, -half), At(0.45f, half));
            int bars = Mathf.CeilToInt(half * 2 / 0.22f);
            s.At((a.X + b.X) / 2, (a.Y + b.Y) / 2);
            for (int k = 0; k <= bars; k++) { var p = a.Lerp(b, k / (float)bars); s.Post(p.X, p.Y, 0, 2.1f, 0.06f, new Color("3d4a45")); }
            foreach (float z in new[] { 0.15f, 1.1f, 2.05f }) s.Quad(s.Point(a.X, a.Y, z + 0.08f), s.Point(b.X, b.Y, z + 0.08f), s.Point(b.X, b.Y, z), s.Point(a.X, a.Y, z), new Color("56665f"));
            var guard = At(2.2f, 1.2f);
            _outside.Stand(guard.X, guard.Y, 0, true);
            _outside.Stroll(new[] { At(far - 1.5f, 0), At(far * 0.55f, 0), At(far * 0.55f, -4) }, 4, 0.6f, 4);
        }
        // Le désert de la vallée : ni arbre ni herbe.
        var still = new ScenicBatch { Name = "Cailloux" };
        _entities.AddChild(still);
        foreach (int c in plan.Apron)
        {
            float r = Roll(c, 3);
            var p = Center(c);
            float along = (p - _gate).Dot(_way), aside = (p - _gate).Dot(_side);
            if (r > 0.13f || Math.Abs(aside) < 2.6f || aside < 0 && Math.Abs(along - far * 0.55f) < 3.6f || along < 7 && aside > 3) continue;
            string name = r < 0.05f ? "rock_medium" : "rock_small";
            still.Add(name, Iso.ToScreen(p.X, p.Y), r < 0.05f ? 0.5f : 0.4f, r * 100 % 1 < 0.5f);
        }
        still.Build();
    }

    /// <summary>Muret posé sur le sol, entre deux coins.</summary>
    private static void Block(Solids s, Vector2 a, Vector2 b, float high, Color c)
    {
        var (x, y) = (Math.Min(a.X, b.X), Math.Min(a.Y, b.Y));
        s.At((a.X + b.X) / 2, (a.Y + b.Y) / 2);
        s.Box(x, y, Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y), 0, high, c);
    }

    public override void Refresh(float delta, Rect2 view, float zoom)
    {
        _view.TextureFilter = _entities.TextureFilter = SpriteBank.FilterFor(zoom * Iso.Figure);
        _view.Refresh(delta, 1);
        _visitors.Refresh(delta, view);
        _outside.Refresh(delta, view);
    }
}
