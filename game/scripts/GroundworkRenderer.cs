using Godot;
using Imhotep.Simulation.Construction;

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
    private int _seenGround = -1, _seenPlaced = -1, _seenUnderground = -1;
    private readonly List<(Sprite2D Sprite, Func<bool> On)> _props = new();

    public void Init(Simulation.Simulation sim, Node2D entities)
    {
        _sim = sim;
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
            Put("scaffold_1x1_ladder_full", _pit.X + 0.1f, _pit.Y - PitSide / 2, () => Open() && sim.PitProgress > 0.04f);
            Put("stock_rope_1x1_lvl2", _pit.X + 0.55f, _pit.Y - 0.35f, Open);
            Put("tool_basket", _pit.X - 0.1f, _pit.Y + 0.52f, Open);
            Put("contremaitre_order_s_0", _pit.X + 0.6f, _pit.Y + 0.1f, Open);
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

    public void Refresh()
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
            // La profondeur suit le creusement, pas la pose du caveau.
            float dug = Math.Min(1, _sim.PitProgress * (_sim.PitCells + _sim.VaultStones) / _sim.PitCells);
            Hole(_pit, PitSide, dug * PitMeters);
        }
        for (int g = 0; g < _sim.GroundSpots.Count; g++)
        {
            var s = _sim.GroundSpots[g];
            if (s.Shaft && s.Stage == stage && _sim.GroundBaskets[g] > 0)
                Hole(new Vector2(s.X, s.Y), ShaftSide, ShaftMeters * _sim.GroundBaskets[g] / s.Baskets);
        }
        DrawCord(ground.X0 / 2f, ground.Y0 / 2f, ground.X1 / 2f, ground.Y1 / 2f);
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
