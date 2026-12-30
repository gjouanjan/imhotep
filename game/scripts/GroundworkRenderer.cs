using Godot;
using Imhotep.Simulation.Agents;

namespace Imhotep.Game;

/// <summary>
/// Préparation du terrain avant la première pierre : cordeau et piquets du tracé, bouche du grand puits et puits de l'est,
/// dont on voit le fond s'éloigner, et ce qui les entoure (architecte, niveau, scribe, granit du caveau, déblais).
/// Les blocs du monument, dessinés par-dessus, recouvrent le tout comme sur le vrai chantier.
/// </summary>
public partial class GroundworkRenderer : Node2D
{
    /// <summary>Côté du grand puits (7 m) et d'un puits de l'est, agrandi pour rester lisible ; en tuiles de 10 m.</summary>
    private const float PitSide = 0.7f, ShaftSide = 0.26f;
    private const float PitMeters = 28, ShaftMeters = 33;
    private static readonly Color Cord = new("efe0b8"), CordShadow = new(0.25f, 0.16f, 0.1f, 0.45f), Stake = new("6b4527");

    private Simulation.Simulation _sim = null!;
    private Vector2 _pit;
    private WorkerRenderer _men = null!;
    private float _alpha, _time;
    // Ce qui se voit par la bouche du puits, coupé par le bord de devant : échelle, cordes, paniers et piqueurs.
    private Polygon2D? _mouth;
    private Gear _deep = null!, _frame = null!;
    private readonly Node2D _bottom = new() { YSortEnabled = true };
    private readonly List<Sprite2D> _crew = new(), _rim = new();
    private int _seenGround = -1, _seenPlaced = -1, _seenUnderground = -1;
    private readonly List<(Sprite2D Sprite, Func<bool> On)> _props = new();

    public void Init(Simulation.Simulation sim, Node2D entities, WorkerRenderer men)
    {
        _sim = sim;
        _men = men;
        var c = sim.Plan.Stages[0][0];
        _pit = new Vector2((c.X0 + c.X1) / 4f, (c.Y0 + c.Y1) / 4f);

        void Put(string name, float x, float y, Func<bool> on, Color? tint = null, bool flip = false)
        {
            var s = SpriteBank.NewSprite(name, Iso.ToScreen(x, y), flip);
            s.SelfModulate = tint ?? Colors.White;
            entities.AddChild(s);
            _props.Add((s, on));
        }

        for (int k = 0; k < sim.Plan.Stages.Count; k++)
        {
            int stage = k;
            var o = sim.Plan.Stages[k][0];
            bool Preparing() => sim.Site.CurrentStage == stage && !sim.Site.AllPlaced && !sim.GroundReady(stage);
            // L'architecte et son plan à l'angle sud-est, le scribe qui compte les paniers, le niveau sur la roche.
            float ex = o.X1 / 2f, sy = o.Y1 / 2f;
            Put("architecte_plan_s_0", ex + 0.35f, sy + 0.15f, Preparing);
            Put("scribe_write_s_0", ex + 0.55f, sy - 0.25f, Preparing);
            Put("tool_aframe_level", ex - 0.3f, sy + 0.25f, Preparing);
            Put("stock_rope_1x1_lvl2", ex + 0.25f, sy + 0.45f, Preparing);
        }
        if (sim.VaultStones > 0)
        {
            bool Open() => sim.GroundReady(0) && !sim.PitReady;
            Put("stock_rope_1x1_lvl2", _pit.X + 0.55f, _pit.Y - 0.35f, Open);
            Put("tool_basket", _pit.X + 0.42f, _pit.Y + 0.45f, Open);
            Put("tool_basket", _pit.X + 0.5f, _pit.Y + 0.41f, Open);
            Put("tool_water_jar", _pit.X - 0.52f, _pit.Y + 0.42f, Open);
            Put("contremaitre_order_s_0", _pit.X + 0.62f, _pit.Y - 0.14f, Open);
            if (sim.HasPitGang) EquipPit(entities);
            // Le granit d'Assouan attend près du puits : une pierre dessinée pour une part des pierres du caveau.
            const int shown = 8;
            for (int k = 0; k < shown; k++)
            {
                int left = shown - k;
                Put($"block_dressed_{k % Math.Max(1, SpriteBank.Frames("block_dressed").Length)}", _pit.X + 0.85f + k % 2 * 0.24f, _pit.Y - 0.5f + k / 2 * 0.24f,
                    () => Open() && sim.VaultStones - sim.VaultNext >= left * sim.VaultStones / shown, new Color(1f, 0.74f, 0.66f));
            }
        }
        for (int g = 0; g < sim.GroundSpots.Count; g++)
        {
            var spot = sim.GroundSpots[g];
            if (!spot.Shaft) continue;
            int at = g;
            Put($"stock_rubble_1x1_lvl{1 + g % 3}", spot.X + 0.3f, spot.Y + 0.05f, () => sim.GroundBaskets[at] > 3 && !sim.GroundReady(spot.Stage), null, g % 2 == 0);
        }
        Refresh();
    }

    public void Refresh(double delta, float alpha, float zoom)
    {
        _alpha = alpha;
        _time += (float)delta * Math.Min(_sim.Speed, 3);
        TextureFilter = SpriteBank.FilterFor(zoom * Iso.Figure);
        Refresh();
        if (_mouth != null) ShowPit();
        else if (_sim.GroundSpots.Count > 0 && !_sim.GroundReady(_sim.Site.CurrentStage) && _sim.GroundProgress(_sim.Site.CurrentStage) >= 1) QueueRedraw(); // les paniers des petits puits
    }

    private void Refresh()
    {
        int under = _sim.Grid.LevelVersion[Simulation.World.Grid.Underground];
        if (_seenGround == _sim.GroundVersion && _seenPlaced == _sim.Blocks.PlacedCount && _seenUnderground == under) return;
        (_seenGround, _seenPlaced, _seenUnderground) = (_sim.GroundVersion, _sim.Blocks.PlacedCount, under);
        foreach (var (s, on) in _props) s.Visible = on();
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_sim.Site.AllPlaced) return;
        int stage = _sim.Site.CurrentStage;
        var ground = _sim.Plan.Stages[stage][0];
        int first = _sim.Plan.Stages.Take(stage).Sum(s => s.Count); // rang de pose de l'assise au sol
        // Une fois l'assise au sol complète, tout est recouvert.
        if (_sim.Site.PlacedPerCourse[first] >= ground.Count) return;

        if (stage == 0 && _sim.PitCells > 0 && _sim.PitProgress > 0)
        {
            Hole(_pit, PitSide, _sim.HasPitGang ? _sim.PitDepth * PitMeters : Math.Min(1, _sim.PitProgress * (_sim.PitCells + _sim.VaultStones) / _sim.PitCells) * PitMeters);
        }
        for (int g = 0; g < _sim.GroundSpots.Count; g++)
        {
            var s = _sim.GroundSpots[g];
            if (s.Shaft && s.Stage == stage && _sim.GroundBaskets[g] > 0)
                Hole(new Vector2(s.X, s.Y), ShaftSide, ShaftMeters * _sim.GroundBaskets[g] / s.Baskets);
        }
        // Un trépied et son panier sur chaque puits de l'est en cours.
        for (int g = 0; g < _sim.GroundSpots.Count; g++)
        {
            var s = _sim.GroundSpots[g];
            if (!s.Shaft || s.Stage != stage || _sim.GroundBaskets[g] == 0 || _sim.GroundBaskets[g] >= s.Baskets) continue;
            float swing = Mathf.PosMod(_time * 0.35f + g * 0.37f, 2);
            PitGear.Tripod(this, Iso.ToScreen(s.X, s.Y), Meter, Mathf.Lerp(-1.6f, 0.6f, Mathf.Abs(1 - swing)));
        }
        if (!_sim.Told || _sim.StoryNow.Ground > 0) DrawCord(ground.X0 / 2f, ground.Y0 / 2f, ground.X1 / 2f, ground.Y1 / 2f);
    }

    // ------------------------------------------------------------------ grand puits : chevalet, cordes et hommes

    private static float Meter => Iso.PxPerMeter ?? 8f;
    /// <summary>Un point du puits à l'écran : tuiles depuis son milieu, mètres au-dessus du bord.</summary>
    private Vector2 PitAt(float x, float y, float h) => Iso.ToScreen(_pit.X + x, _pit.Y + y) - new Vector2(0, h * Meter);

    private void EquipPit(Node2D entities)
    {
        const float r = PitSide / 2;
        var up = new Vector2(0, -90);
        Vector2 w = PitAt(-r, r, 0), n = PitAt(-r, -r, 0), e = PitAt(r, -r, 0), s = PitAt(r, r, 0);
        _mouth = new Polygon2D { Polygon = new[] { w, w + up, n + up, e + up, e, s }, ClipChildren = ClipChildrenMode.Only, Visible = false };
        AddChild(_mouth);
        _deep = new Gear { Paint = DrawDeep };
        _mouth.AddChild(_deep);
        _mouth.AddChild(_bottom);
        _frame = new Gear { Paint = DrawFrame, Position = PitAt(0, 0.05f, 0), UseParentMaterial = true, Visible = false };
        entities.AddChild(_frame);
        for (int k = 0; k < 6; k++)
        {
            var b = SpriteBank.NewSprite("tool_basket", PitAt(r + 0.1f + k % 2 * 0.08f, -0.02f + k / 2 * 0.09f, 0));
            b.Visible = false;
            entities.AddChild(b);
            _rim.Add(b);
        }
        _men.Pulling = i => Pulls(_sim, i);
    }

    /// <summary>Cet homme remonte un panier plein.</summary>
    internal static bool Pulls(Simulation.Simulation sim, int i) => sim.Workers.State[i] == WorkerState.Hoisting && sim.Speed > 0 && sim.PitBasket(RopeOf(sim, i)).Loaded;
    private static int RopeOf(Simulation.Simulation sim, int i) => sim.Workers.X[i] < sim.PitCenter.X ? 0 : 1;

    private void ShowPit()
    {
        bool on = _sim.PitSinking;
        if (_mouth!.Visible != on) _mouth.Visible = _frame.Visible = on;
        for (int k = 0; k < _rim.Count; k++) _rim[k].Visible = on && k < _sim.PitAtRim;
        if (!on) return;
        var w = _sim.Workers;
        float depth = _sim.PitDepth * PitMeters;
        int used = 0;
        for (int i = 0; i < w.Count; i++)
        {
            if (w.State[i] is not (WorkerState.Sinking or WorkerState.OnLadder)) continue;
            if (used == _crew.Count) { _crew.Add(SpriteBank.NewSprite()); _crew[^1].UseParentMaterial = false; _bottom.AddChild(_crew[^1]); }
            var s = _crew[used++];
            // Les cases du fond, d'un peu plus d'un mètre, tiennent dans la bouche de 7 m.
            var (px, py, _) = _sim.Grid.Coords(_sim.RoomCells[0][0]);
            float side = _sim.Config.Monument.Substructure!.Rooms[0].Width;
            float x = ((Mathf.Lerp(w.PrevX[i], w.X[i], _alpha) - px) / side - 0.5f) * PitSide * 0.88f, y = ((Mathf.Lerp(w.PrevY[i], w.Y[i], _alpha) - py) / side - 0.5f) * PitSide * 0.88f;
            float height = Mathf.Lerp(w.PrevZ[i], w.Z[i], _alpha) * PitMeters - depth;
            s.Position = PitAt(x, y, 0); // le tri se fait d'après le plan, comme en surface
            float gone = Mathf.Clamp(-height / (PitSide * 10 * 0.9f), 0, 1);
            s.Modulate = Colors.White.Lerp(new Color("2a1a14"), gone);
            var (clip, fps, dir) = PitGear.Pose(w, i, false);
            if (dir < 0) dir = Clip.Direction(w.X[i] - w.PrevX[i], w.Y[i] - w.PrevY[i]);
            SpriteBank.Show(s, clip.Frame(dir, (int)(_time * fps + i * 2) % clip.Length), Clip.Mirrored(dir), height * Meter);
            s.Visible = true;
        }
        for (int k = used; k < _crew.Count; k++) _crew[k].Visible = false;
        _deep.QueueRedraw();
        _frame.QueueRedraw();
    }

    /// <summary>Ce qui plonge dans le puits : l'échelle, les cordes et leurs paniers.</summary>
    private void DrawDeep(Gear on)
    {
        float depth = _sim.PitDepth * PitMeters;
        PitGear.Ladder(on, PitAt, Meter, depth);
        for (int r = 0; r < Simulation.Simulation.PitRopes; r++)
        {
            var (height, loaded) = _sim.PitBasket(r);
            float h = Mathf.Lerp(-depth, 1f, height), x = PitGear.RopeX(r);
            PitGear.Line(on, PitAt(x, 0, PitGear.BeamHeight), PitAt(x, 0, h + 0.7f), Meter);
            Basket(on, PitAt(x, 0, h), Meter, loaded);
        }
    }

    internal static void Basket(CanvasItem on, Vector2 at, float m, bool loaded)
    {
        var cell = SpriteBank.Get("tool_basket");
        float k = SpriteBank.ScaleOf("tool_basket") * m / Meter * 1.25f;
        if (loaded) for (int s = 0; s < 3; s++) on.DrawCircle(at + new Vector2((s - 1) * 0.2f, -0.72f - (s == 1 ? 0.14f : 0)) * m, 0.19f * m, new Color(s == 1 ? "e6d2a8" : "c9ad7c"));
        on.DrawTextureRectRegion(SpriteBank.Atlas, new Rect2(at - cell.Anchor * k, cell.Region.Size * k), cell.Region);
    }

    /// <summary>Le chevalet, et chaque corde de la traverse à l'épaule de ceux qui la tirent.</summary>
    private void DrawFrame(Gear on)
    {
        var o = _frame.Position;
        PitGear.Frame(on, (x, y, h) => PitAt(x, y, h) - o, Meter);
        var w = _sim.Workers;
        for (int r = 0; r < Simulation.Simulation.PitRopes; r++)
        {
            var men = Enumerable.Range(0, w.Count).Where(i => w.State[i] == WorkerState.Hoisting && RopeOf(_sim, i) == r).OrderBy(i => w.Y[i]).ToList();
            var from = PitAt(PitGear.RopeX(r), 0, PitGear.BeamHeight) - o;
            bool taut = _sim.PitBasket(r).Loaded;
            foreach (int i in men) { var to = _men.RopeShoulder(i, _alpha) - o; PitGear.Line(on, from, to, Meter, taut ? 0 : 0.5f * Meter); from = to; }
            var end = PitAt(PitGear.RopeX(r), men.Count == 0 ? 0.5f : w.Y[men[^1]] - _pit.Y + 0.16f, 0) - o;
            PitGear.Line(on, from, end, Meter, 0.3f * Meter);
        }
    }

    private sealed partial class Gear : Node2D
    {
        public Action<Gear> Paint = _ => { };
        public override void _Draw() => Paint(this);
    }

    /// <summary>Puits carré vu d'en haut : les parois nord et ouest, puis le fond, plus sombre à mesure qu'il descend.</summary>
    private void Hole(Vector2 center, float side, float meters)
    {
        float r = side / 2, depth = meters * (Iso.PxPerMeter ?? 8f);
        Vector2 At(float x, float y) => Iso.ToScreen(center.X + x, center.Y + y);
        Vector2 n = At(-r, -r), e = At(r, -r), s = At(r, r), w = At(-r, r);
        float rim = r * 1.16f;
        DrawColoredPolygon(new[] { At(-rim, -rim), At(rim, -rim), At(rim, rim), At(-rim, rim) }, new Color("d9bd8c", 0.75f)); // bord dressé
        var mouth = new[] { n, e, s, w };
        float down = s.Y - n.Y;
        Color Lit(float at, Color c) => c.Lerp(new Color("120b0a"), Mathf.Clamp(at / (down * 1.5f), 0, 1));
        // Les parois descendent plus bas que la bouche : on ne dessine que ce qui se voit à travers elle.
        const int bands = 8;
        DrawColoredPolygon(mouth, new Color("120b0a"));
        float seen = Math.Min(depth, down * 1.5f);
        for (int k = 0; k < bands; k++)
        {
            Vector2 a = new(0, seen * k / bands), b = new(0, seen * (k + 1) / bands);
            Clipped(new[] { w + a, n + a, n + b, w + b }, mouth, Lit(a.Y, new Color("b08b5c")));
            Clipped(new[] { n + a, e + a, e + b, n + b }, mouth, Lit(a.Y, new Color("8f6c46")));
        }
        var floor = new Vector2(0, depth);
        if (depth < down) Clipped(new[] { n + floor, e + floor, s + floor, w + floor }, mouth, Lit(depth, new Color("c9a672")));
        DrawPolyline(new[] { w, n, e }, new Color("5d4634"), 1.5f);
        DrawPolyline(new[] { w, s, e }, new Color("f3dfb4"), 1.5f);
    }

    private void Clipped(Vector2[] shape, Vector2[] mouth, Color color)
    {
        foreach (var part in Geometry2D.IntersectPolygons(shape, mouth))
            if (part.Length >= 3 && Geometry2D.TriangulatePolygon(part).Length > 0) DrawColoredPolygon(part, color);
    }

    /// <summary>Tracé du projet : cordeau tendu entre des piquets.</summary>
    private void DrawCord(float x0, float y0, float x1, float y1)
    {
        float tall = 1.1f * (Iso.PxPerMeter ?? 8f);
        var up = new Vector2(0, -tall * 0.8f);
        Vector2[] corners = { new(x0, y0), new(x1, y0), new(x1, y1), new(x0, y1) };
        for (int k = 0; k < 4; k++)
        {
            Vector2 a = corners[k], b = corners[(k + 1) % 4];
            int posts = Math.Max(1, Mathf.RoundToInt(a.DistanceTo(b) / 1.5f));
            Vector2 P(int i) { var p = a.Lerp(b, i / (float)posts); return Iso.ToScreen(p.X, p.Y); }
            DrawLine(P(0), P(posts), CordShadow, 1.5f, true);
            DrawLine(P(0) + up, P(posts) + up, Cord, 1.3f, true);
            for (int i = 0; i < posts; i++) DrawLine(P(i), P(i) + new Vector2(0, i == 0 ? -tall * 1.5f : -tall), Stake, i == 0 ? 3f : 2f);
        }
    }
}
