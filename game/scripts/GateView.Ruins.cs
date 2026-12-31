using Godot;

namespace Imhotep.Game;

/// <summary>
/// Le Ramesséum d'aujourd'hui : un pylône affaissé, le géant à terre, quelques piliers osiriaques, la salle aux colonnes presque entière et
/// les magasins de brique crevés. Ce qui tient encore debout suit les descriptions du site ; la place exacte de chaque pierre est simplifiée.
/// </summary>
public partial class GateView
{
    private static float Luck(int a, int b) => ((uint)(a * 374761393 + b * 668265263) * 2654435761u >> 8) % 10007 / 10007f;

    private void BuildRuins()
    {
        void Old(Action<Part> paint, int layer = -20) { Piece(() => 0, paint, layer); _parts[^1].Material = HallView.Old(0.7f); }
        int stores = _sim.Magazines.Length;
        float Left(int k) => Luck(k, 3) is var r && r < 0.3f ? 0.62f + r * 0.6f : r < 0.55f ? 0.45f + r * 0.2f : 0.1f + r * 0.2f;
        Old(on => Ridge(on, true));
        for (int k = stores - 1; k >= stores / 2; k--) { int m = k; Old(on => Vault(on, m, Left(m))); }
        Old(on =>
        {
            foreach (var (x, y, w, d) in new[] { (-58f, -51f, 26f, 1f), (-58f, -50f, 1f, 35f), (-51f, -42f, 1f, 18f), (-38f, -42f, 1f, 18f), (-58f, -24f, 26f, 1f), (-33f, -50f, 1f, 35f) }) Mud(on, x, y, w, d, 0, 0.5f + Luck((int)x, (int)y) * 0.7f, Clay);
            for (int k = 0; k < 16; k++) Stoned(on, -49 + k % 4 * 3.2f, -39 + k / 4 * 3.6f, 1, 1, 0, 0.35f, null, false);
        });
        Old(Shrines);
        Old(Forest);
        Old(on =>
        {
            Paving(on, -26.5f, HallFrom + 1.2f, 26.5f, G.CourtEnd - G.InnerDeep, true);
            Paving(on, -26.5f, G.CourtEnd, 26.5f, -Simulation.Excavation.GateShape.Deep, true);
            Stump(on, -G.WallOut, HallFrom, 2.5f, -HallFrom - Simulation.Excavation.GateShape.Deep, 1.4f, 5);
        });
        Old(OldCourt);
        (_innerFace, _inner) = Facing("second", "offrande", G.WallOut, (G.WallOut - Simulation.Excavation.GateShape.GateHalf) / (G.InnerBands / 2f), G.InnerBands, true);
        _inner.SetShaderParameter("taille", Image("second_taille_offrande"));
        _inner.SetShaderParameter("peint", Image("second_peint_offrande"));
        _inner.SetShaderParameter("porte", 0f);
        _inner.SetShaderParameter("sommet", Inner);
        _inner.SetShaderParameter("ligne_taille", new float[16]);
        _inner.SetShaderParameter("ligne_peinture", Enumerable.Repeat(99f, 16).ToArray());
        (_innerFace.ZIndex, _innerFace.Position) = (-20, P(0, G.CourtEnd, 0));
        Old(InnerCaps);
        AddChild(_innerFace);
        Old(Colossus);
        Old(on => Stump(on, G.WallOut - 2.5f, HallFrom, 2.5f, -HallFrom - Simulation.Excavation.GateShape.Deep, 1.5f, 8));
        Old(QueensGround);
        for (int k = stores / 2 - 1; k >= 0; k--) { int m = k; Old(on => Vault(on, m, Left(m)), -15); }
        Old(on => Ridge(on, false), -15);
    }

    /// <summary>Hauteur restante des quatre tranches du second pylône : seule la tour du nord tient encore.</summary>
    private static readonly float[] Inner = { 1, 3, 13, 9, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 };

    private void InnerCaps(Part on)
    {
        float wide = (G.WallOut - Simulation.Excavation.GateShape.GateHalf) / 2;
        foreach (int k in new[] { 0, 1, 2, 3 })
        {
            float h = Inner[k], i = Simulation.Excavation.GateShape.Lean * h, x0 = k < 2 ? -G.WallOut + k * wide : 3 + (k - 2) * wide, x1 = x0 + wide, y0 = G.CourtEnd - G.InnerDeep + i, y1 = G.CourtEnd - i;
            if (k == 0) x0 += i; if (k == 3) x1 -= i;
            Quad(on, P(x0, y0, h), P(x1, y0, h), P(x1, y1, h), P(x0, y1, h), HallView.Fresh.Lightened(0.1f), TombArt.Ground(3, 0.45f));
            for (float x = x0 + 2; x < x1; x += 2) on.DrawLine(P(x, y0, h), P(x, y1, h), new Color("8a5f36", 0.4f), 4);
            float next = k is 0 or 2 ? Inner[k + 1] : 0;
            for (float z = next; z < h; z++) Quad(on, P(x1, y1, z + 1), P(x1, y0, z + 1), P(x1, y0, z), P(x1, y1, z), HallView.Stone.Darkened(0.30f + 0.05f * ((int)z % 3)), null);
        }
    }

    /// <summary>Le petit temple de Touy et de Néfertari, démonté sous Achoris pour bâtir à Médinet Habou : le plan se lit encore au sol, et c'est tout.</summary>
    private static void QueensGround(Part on)
    {
        const float x0 = QueensX, x1 = QueensX + QueensWide, mid = x0 + QueensWide / 2;
        Paving(on, x0, HallTo, x1, QueensFront, false);
        Stump(on, x0, HallTo, QueensWide, 1, 0.5f, 51);
        Stump(on, mid - 0.5f, HallTo + 1, 1, 14, 0.4f, 52);
        Stump(on, x0, QueensDoors - 1, QueensWide, 1, 0.4f, 53);
        foreach (float x in new[] { x0 + 1.2f, x0 + 4.4f, x1 - 4.4f, x1 - 1.9f }) Stoned(on, x - 0.6f, QueensDoors + 3.2f, 1.2f, 1.2f, 0, 0.3f, null, false);
        Stump(on, x1 - 1, HallTo, 1, QueensFront - HallTo, 0.5f, 54);
        Stump(on, x0, QueensFront - 1, 4, 1, 0.4f, 55); Stump(on, x0 + 7, QueensFront - 1, 4, 1, 0.4f, 56);
    }

    /// <summary>Un mur arasé, avec quelques blocs encore en place.</summary>
    private static void Stump(Part on, float x, float y, float wide, float deep, float high, int seed)
    {
        bool along = deep > wide;
        float length = along ? deep : wide;
        for (float a = 0; a < length - 0.5f; a += 3.2f)
        {
            float part = Math.Min(3.2f, length - a), h = high * (0.25f + 1.1f * Luck((int)(a * 3), seed));
            if (Luck((int)(a * 5), seed + 1) < 0.18f) continue;
            if (along) Stoned(on, x, y + a, wide, part, 0, h, null, false); else Stoned(on, x + a, y, part, deep, 0, h, null, false);
        }
    }

    /// <summary>L'enceinte de brique crue, fondue par la pluie et le vent.</summary>
    private void Ridge(Part on, bool far)
    {
        void Run(float x, float y, float wide, float deep)
        {
            bool along = deep > wide;
            for (float a = 0; a < (along ? deep : wide) - 1; a += 5)
            {
                float h = 0.3f + 1.9f * Luck((int)a, (int)(x + y)) * Luck((int)a + 1, (int)(x - y));
                if (along) Masonry.Prism(on, Masonry.Box(x, y + a, wide, 5), 0, h, Clay.Lightened(0.08f), TombArt.Ground(0, 0.8f), 0, h * 0.4f); else Masonry.Prism(on, Masonry.Box(x + a, y, 5, deep), 0, h, Clay.Lightened(0.08f), TombArt.Ground(0, 0.8f), 0, h * 0.4f);
            }
        }
        if (far) { Run(-Fence, FenceEnd, 2 * Fence, 3.4f); Run(-Fence, FenceEnd, 3.4f, 190); }
        else Run(Fence, FenceEnd, 3.4f, 198);
    }

    /// <summary>Au fond : la salle au plafond astronomique encore couverte, et derrière elle des murs arasés.</summary>
    private void Shrines(Part on)
    {
        Paving(on, -15, -169, 15, -133, true);
        for (int k = 0; k < 4; k++) Stump(on, -15, -168 + k * 3.4f, 30, 1.2f, 0.9f, 20 + k);
        foreach (float x in new[] { -27.5f, -21f, 15f, 21f }) Stump(on, x, -166, 1.2f, 33, 1.1f, (int)x + 40);
        foreach (float x in new[] { -9f, -3.4f, 3.4f, 9f }) foreach (float y in new[] { -152f, -148f }) Shaft(on, x, y, 0, Luck((int)x, (int)y) < 0.4f ? 3 : 7, 7, false);
        Stoned(on, -15, -144, 1.4f, 11, 0, 9); Stoned(on, -13.6f, -144, 27.2f, 1.2f, 0, 9);
        foreach (float x in new[] { -9f, -3.4f, 3.4f, 9f }) foreach (float y in new[] { -140.6f, -136.6f }) Shaft(on, x, y, 0, 8, 8, false);
        Stoned(on, 13.6f, -144, 1.4f, 11, 0, 8);
        Slabs(on, -13.6f, -143, 20, 9.6f, 8, 9.1f, false);
    }

    /// <summary>La salle hypostyle : trente-neuf colonnes sur quarante-huit, un morceau du toit au-dessus de la nef.</summary>
    private void Forest(Part on)
    {
        Paving(on, -HallHalf, HallTo, HallHalf, HallFrom, true);
        Stump(on, -HallHalf - 1, HallTo - 1, 2 * HallHalf, 1.4f, 3.2f, 31);
        Stump(on, -HallHalf - 1.4f, HallTo, 1.4f, 30, 2.4f, 33);
        var gone = new HashSet<(int, int)> { (0, 0), (0, 1), (0, 2), (1, 0), (7, 0), (7, 1), (7, 5), (0, 5), (6, 0) };
        float[] xs = { -17.2f, -13f, -8.8f, -4.3f, 4.3f, 8.8f, 13f, 17.2f };
        for (int row = 5; row >= 0; row--)
            for (int k = 0; k < 8; k++)
            {
                bool great = k is 3 or 4;
                float y = -105.6f - row * 5;
                if (gone.Contains((k, row))) Stoned(on, xs[k] - 0.8f, y - 0.8f, 1.6f, 1.6f, 0, 0.5f, null, false);
                else Shaft(on, xs[k], y, 0, 13, great ? 10 : 7.6f, false, great);
            }
        for (int k = 0; k < 8; k++)
        {
            if (k is 0 or 7) continue;
            bool great = k is 3 or 4;
            float z = great ? 10 : 7.6f;
            Masonry.Prism(on, Masonry.Box(xs[k] - 0.8f, HallTo + 0.8f, 1.6f, great ? 28 : k is 2 or 5 ? 23 : 13), z, z + 1.2f, HallView.Stone, TombArt.Ground(3, 0.45f), 4);
        }
        Slabs(on, -5.6f, HallTo + 0.6f, 11.2f, 16, 11.2f, 12, false);
        Slabs(on, 5.6f, HallTo + 0.6f, 8, 9, 8.8f, 9.6f, false);
        Stump(on, HallHalf, HallTo, 1.4f, 30, 2, 35);
        Stoned(on, 4, HallFrom, 9, 1.4f, 0, 6.5f); Stoned(on, 13, HallFrom, 4, 1.4f, 0, 3.4f);
        Stoned(on, -9, HallFrom, 6, 1.4f, 0, 4.4f); Stump(on, -HallHalf, HallFrom, 10, 1.4f, 1.8f, 36);
    }

    /// <summary>La deuxième cour : quatre rois en Osiris au fond, quatre piliers contre le second pylône, la tête de granit au sol.</summary>
    private void OldCourt(Part on)
    {
        Stoned(on, -26.5f, HallFrom + 1.6f, 53, 9, 0, 0.5f, null, false);
        foreach (float x in new[] { -24.2f, -18.6f, -13, -7.4f, 7.4f, 13, 18.6f, 24.2f }) Shaft(on, x, -98.6f, 0.4f, MathF.Abs(x) < 14 ? Roof1 : 0.4f + 2.4f * Luck((int)x, 7), Roof1, false);
        foreach (float x in new[] { -13f, -7.4f, 7.4f, 13f }) Osiris(on, x, -94, 0.4f, Roof1, Roof1, true);
        foreach (float x in new[] { -24.2f, -18.6f, 18.6f, 24.2f }) Stoned(on, x - 0.95f, -94.95f, 1.9f, 1.9f, 0.4f, 1.3f, null, false);
        Slabs(on, -14.4f, -95.6f, 8.6f, 2.6f, Roof1, Roof1 + 1.2f, false); Slabs(on, 6, -95.6f, 8.6f, 2.6f, Roof1, Roof1 + 1.2f, false);
        for (int k = 0; k < 6; k++) foreach (float x in new[] { -24f, -19.6f, 19.6f, 24f }) if (Luck(k, (int)x) < 0.8f) Stoned(on, x - 0.9f, -90.4f + k * 4.6f, 1.8f, 1.8f, 0, 0.4f + (Luck(k, (int)x + 9) < 0.2f ? 1.6f : 0), null, false);
        // Les deux rois assis : un socle, un bloc de granit noir, et la tête restée là ; l'autre est à Londres.
        var black = new Color("5f5a5a");
        for (int m = 2; m < 4; m++) { var s = G.Monoliths[m]; Stoned(on, s.X - 1.5f, s.Y - 1.8f, 3, 3.4f, 0, 1.1f, black, false); if (m == 2) Stoned(on, s.X - 1.1f, s.Y - 1.6f, 2.2f, 1.6f, 1.1f, 2.6f, black, false); }
        var h = G.Monoliths[2];
        on.DrawTextureRectRegion(Image("assis"), new Rect2(P(h.X + 3.4f, h.Y + 2.4f, 0) - new Vector2(95, 175), new Vector2(190, 190)), new Rect2(195, 90, 250, 250), new Color(0.8f, 0.78f, 0.78f));
        foreach (float x in new[] { 7.4f, 13, 18.6f, 24.2f }) Osiris(on, x, -63.4f, 0, Roof1, Roof1, false);
        Slabs(on, 6, -64.6f, 19.6f, 2.6f, Roof1, Roof1 + 1.2f, false);
        foreach (float x in new[] { -24.2f, -18.6f, -13, -7.4f }) Stoned(on, x - 0.95f, -64.35f, 1.9f, 1.9f, 0, 0.7f, null, false);
    }

    /// <summary>« Je suis Ozymandias, roi des rois » : le buste du géant sur le dos, son trône en morceaux.</summary>
    private void Colossus(Part on)
    {
        var g = G.Monoliths[0];
        var rose = new Color("c28069");
        for (int k = 9; k >= 0; k--) if (Luck(k, 71) < 0.75f) Stoned(on, -24.9f, -13.5f - k * 4.2f, 1.8f, 1.8f, 0, 0.4f + (k is 2 or 5 ? 3.2f : 0), null, false);
        // Le socle et le bas du trône.
        Stoned(on, g.X - 4.4f, g.Y - 4.6f, 8.8f, 9.2f, 0, 1.3f, rose.Darkened(0.12f), false);
        Stoned(on, g.X - 4, g.Y - 4.2f, 4.6f, 4, 1.3f, 4.4f, rose, false);
        Stoned(on, g.X + 0.6f, g.Y - 4.2f, 3, 5, 1.3f, 2.8f, rose.Lightened(0.05f), false);
        for (int k = 0; k < 16; k++)
        {
            float x = g.X - 6 + Luck(k, 72) * 17, y = g.Y + 5 + Luck(k, 73) * 11, a = 0.6f + Luck(k, 74) * 1.7f, b = 0.6f + Luck(k, 75) * 1.3f;
            if (x + a > 24 || y + b > -12) continue;
            Stoned(on, x, y, a, b, 0, 0.4f + Luck(k, 76) * 1.1f, rose.Darkened(Luck(k, 77) * 0.16f), false);
        }
        // Le buste, découpé dans l'image du colosse debout, couché sur le dos.
        var f = Frame("geant");
        var image = Image("geant");
        Vector2 size = f.Size, texture = image.GetSize();
        (float U, float V)[] cut = { (0.30f, 0.20f), (0.36f, 0.115f), (0.52f, 0.095f), (0.64f, 0.12f), (0.70f, 0.20f), (0.84f, 0.27f), (0.90f, 0.36f), (0.87f, 0.45f), (0.76f, 0.475f), (0.62f, 0.455f), (0.48f, 0.49f), (0.33f, 0.47f), (0.22f, 0.475f), (0.15f, 0.40f), (0.18f, 0.28f) };
        var middle = new Vector2(0.52f, 0.30f) * size;
        var at = P(g.X + 8.4f, g.Y + 1.5f, 1.5f);
        var turn = Transform2D.Identity.Scaled(new Vector2(1, 0.86f)).RotatedLocal(1.32f);
        var points = cut.Select(c => at + turn * (new Vector2(c.U, c.V) * size - middle)).ToArray();
        on.DrawColoredPolygon(points.Select(p => p + new Vector2(26, 62)).ToArray(), new Color(HallView.Shade, 0.35f));
        // L'épaisseur du granit, sous la face que l'on voit.
        for (int k = 8; k > 0; k--) on.DrawColoredPolygon(points.Select(p => p + new Vector2(0, k * 7)).ToArray(), rose.Darkened(0.34f + k * 0.015f));
        on.DrawPolygon(points, Enumerable.Repeat(Colors.White, points.Length).ToArray(), cut.Select(c => new Vector2(c.U, c.V)).ToArray(), image);
        on.DrawPolyline(points.Append(points[0]).ToArray(), new Color("5a2f22", 0.8f), 7);
    }
}
