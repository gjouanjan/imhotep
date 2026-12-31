using Godot;

namespace Imhotep.Game;

/// <summary>
/// Port de Dahchour : murs de brique crue du bassin, chaussée à ciel ouvert et enclos du jardin (docs/conception/nil.md).
/// Chaque mur est coupé en tronçons d'une dizaine de mètres, triés en profondeur avec les hommes et les bateaux.
/// </summary>
public partial class HarbourBasin : Node2D
{
    // En mètres. Hauteurs du bassin et de la chaussée, passage et porte : relevés de fouille. Épaisseurs et hauteur de l'enclos : supposées.
    private const float WallHigh = 3f, WallThick = 4f, PostHigh = 3.6f, WayHigh = 2.1f, WayWide = 2.6f, WayThick = 1.4f, EncloseHigh = 2.5f, EncloseThick = 2f, DoorWide = 1.4f, DoorHigh = 1.9f;
    private const float Cell = 10f, Course = 0.42f;
    private static float PxPerMeter => Iso.PxPerMeter ?? 7.84f;

    /// <summary>Tronçon de mur, en cases, sur un plan aligné sur la grille.</summary>
    private float _x0, _y0, _x1, _y1, _high, _door = float.NaN;
    private uint _seed;
    /// <summary>Dernier tronçon du mur : le seul dont on voie le bout.</summary>
    private bool _last;

    /// <returns>Les tronçons de l'enclos que le temple bas recouvrira.</returns>
    public static List<Node2D> Add(Simulation.Simulation sim, Node2D entities)
    {
        var covered = new List<Node2D>();
        var site = sim.Site;
        if (site.BasinTiles is not { } b || site.Causeway is not { } c || site.LowerEnclosure is not { } e || site.Forecourt is not { } f) return covered;
        float thick = WallThick / Cell, west = site.BasinWallX + 0.95f - thick, north = b.Y0, south = b.Y1 + 1, shore = b.X1 + 1;
        float axis = c.Y + 0.5f, gate0 = site.BasinGate.First + 0.1f, gate1 = site.BasinGate.Last + 0.9f;
        void Wall(float x0, float y0, float x1, float y1, float high, bool hidden = false)
        {
            bool along = x1 - x0 > y1 - y0;
            float length = along ? x1 - x0 : y1 - y0;
            int parts = Math.Max(1, Mathf.RoundToInt(length));
            for (int k = 0; k < parts; k++)
            {
                float a = length * k / parts, z = Math.Min(length, length * (k + 1) / parts + 0.01f); // un rien de recouvrement, pour ne pas voir les joints
                var part = along ? (x0 + a, y0, x0 + z, y1) : (x0, y0 + a, x1, y0 + z);
                var wall = new HarbourBasin
                {
                    _x0 = part.Item1, _y0 = part.Item2, _x1 = part.Item3, _y1 = part.Item4, _high = high, _last = k == parts - 1, _seed = (uint)entities.GetChildCount(), UseParentMaterial = true,
                    _door = !along && high == WallHigh && part.Item2 <= axis && part.Item4 > axis ? axis : float.NaN,
                    Position = Iso.ToScreen((part.Item1 + part.Item3) / 2, (part.Item2 + part.Item4) / 2),
                };
                entities.AddChild(wall);
                if (hidden) covered.Add(wall);
            }
        }
        // Le bassin : trois murs, rien du côté du fleuve.
        Wall(west, north - thick, shore, north, WallHigh);
        Wall(west, north, west + thick, gate0 - 0.25f, WallHigh);
        Wall(west - 0.04f, gate0 - 0.25f, west + thick + 0.04f, gate0, PostHigh);
        Wall(west - 0.04f, gate1, west + thick + 0.04f, gate1 + 0.25f, PostHigh);
        Wall(west, gate1 + 0.25f, west + thick, south, WallHigh);
        Wall(west, south, shore, south + thick, WallHigh);
        // La chaussée : deux murs, sans toit.
        float half = WayWide / 2 / Cell, side = WayThick / Cell, from = e.X1 + 1;
        Wall(from, axis - half - side, west, axis - half, WayHigh);
        Wall(from, axis + half, west, axis + half + side, WayHigh);
        // L'enclos, plus ancien que le temple : celui-ci recouvre son angle sud-est.
        float t = EncloseThick / Cell, x0 = from - 5.6f, y0 = e.Y0, y1 = y0 + 8.05f, cut = f.Y0 - 4.76f;
        Wall(x0, y0, from, y0 + t, EncloseHigh);
        Wall(x0, y0 + t, x0 + t, y1 - t, EncloseHigh);
        Wall(from - t, y0 + t, from, cut, EncloseHigh);
        Wall(from - t, cut, from, y1 - t, EncloseHigh, true);
        Wall(x0, y1 - t, f.X0, y1, EncloseHigh);
        Wall(f.X0, y1 - t, from, y1, EncloseHigh, true);
        entities.AddChild(new Floor { ZIndex = -6, UseParentMaterial = true, Way = (from, axis - half, west, axis + half), Shades = new[]
        {
            // Le soleil vient du sud-ouest : l'ombre des murs tombe à l'est.
            (west + thick, north, west + thick + 0.3f, gate0), (west + thick, gate1, west + thick + 0.3f, south),
            (x0 + t, y0 + t, x0 + t + 0.22f, y1 - t), (from, y0, from + 0.22f, cut),
        } });
        return covered;
    }

    private Vector2 At(float x, float y, float z) => Iso.ToScreen(x, y) - new Vector2(0, z * PxPerMeter) - Position;

    private float Chance(int n) => (((uint)n + _seed * 7919u) * 2654435761u >> 9) % 1009 / 1009f;

    public override void _Draw()
    {
        // Brique crue de limon : une face au soleil, une face à l'ombre, un dessus clair d'enduit.
        bool along = _x1 - _x0 > _y1 - _y0;
        if (along || _last) Face(new(_x0, _y1), new(_x1, _y1), new Color("bd9767"), 11);
        if (!along || _last) Face(new(_x1, _y1), new(_x1, _y0), new Color("8a6644"), 23);
        var top = new[] { At(_x0, _y0, _high), At(_x1, _y0, _high), At(_x1, _y1, _high), At(_x0, _y1, _high) };
        DrawColoredPolygon(top, new Color("dcbd8b").Darkened(Chance(5) * 0.05f));
        var edge = new Color("5d4029", 0.55f);
        if (along) { DrawLine(top[3], top[2], edge, 1.2f); DrawLine(top[0], top[1], edge, 1f); DrawLine(At(_x0, _y1, 0), At(_x1, _y1, 0), edge, 1.4f); }
        else { DrawLine(top[1], top[2], edge, 1.2f); DrawLine(top[0], top[3], edge, 1f); DrawLine(At(_x1, _y0, 0), At(_x1, _y1, 0), edge, 1.4f); }
        if (float.IsNaN(_door)) return;
        // Porte de bois au bout de la chaussée, vue depuis le quai.
        float w = DoorWide / Cell / 2;
        Vector2[] Leaf(float grow, float high) => new[] { At(_x1, _door + w + grow, 0), At(_x1, _door - w - grow, 0), At(_x1, _door - w - grow, high), At(_x1, _door + w + grow, high) };
        DrawColoredPolygon(Leaf(0.04f, DoorHigh + 0.4f), new Color("d9c394"));
        DrawColoredPolygon(Leaf(0, DoorHigh), new Color("5a3820"));
    }

    /// <summary>Une face du mur : lits de brique, et taches où l'enduit de limon a tenu ou s'est lavé.</summary>
    private void Face(Vector2 a, Vector2 b, Color mud, int salt)
    {
        Vector2 P(float t, float z) { var p = a.Lerp(b, t); return At(p.X, p.Y, z); }
        DrawPolygon(new[] { P(0, 0), P(1, 0), P(1, _high), P(0, _high) }, new[] { mud.Darkened(0.16f), mud.Darkened(0.16f), mud, mud });
        float wide = (b - a).Length() * Cell;
        for (int k = 0; k < wide / 2.2f; k++)
        {
            float t = Chance(salt + k * 3), long1 = (0.8f + Chance(salt + k * 3 + 1) * 1.8f) / wide, z = Mathf.Floor(Chance(salt + k * 3 + 2) * (_high / Course - 2)) * Course;
            float u = Mathf.Min(1, t + long1);
            if (u - t < 0.01f) continue;
            DrawColoredPolygon(new[] { P(t, z), P(u, z), P(u, z + Course * 2), P(t, z + Course * 2) }, k % 2 == 0 ? new Color(1, 0.9f, 0.7f, 0.13f) : new Color(0.25f, 0.13f, 0.06f, 0.12f));
        }
        var beds = new List<Vector2>();
        for (float z = Course; z < _high - 0.1f; z += Course) { beds.Add(P(0, z)); beds.Add(P(1, z)); }
        DrawMultiline(beds.ToArray(), new Color(0.3f, 0.18f, 0.09f, 0.24f), 0.7f);
    }

    /// <summary>Sol de la chaussée, en limon tassé, et ombres portées des murs.</summary>
    private partial class Floor : Node2D
    {
        public (float X0, float Y0, float X1, float Y1) Way;
        public (float X0, float Y0, float X1, float Y1)[] Shades = Array.Empty<(float, float, float, float)>();

        private void Fill((float X0, float Y0, float X1, float Y1) r, Color c) =>
            DrawColoredPolygon(new[] { Iso.ToScreen(r.X0, r.Y0), Iso.ToScreen(r.X1, r.Y0), Iso.ToScreen(r.X1, r.Y1), Iso.ToScreen(r.X0, r.Y1) }, c);

        public override void _Draw()
        {
            Fill(Way, new Color("c9a672"));
            foreach (var s in Shades) Fill(s, new Color(0.24f, 0.13f, 0.16f, 0.32f));
        }
    }
}
