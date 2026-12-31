using Godot;

namespace Imhotep.Game;

/// <summary>Ce qui bouge sur les tableaux de Khéops (images calculées par outils/recit/tableaux_kheops.py).</summary>
public partial class StoryTableau
{
    // Repères de la scène « sarcophage » : 6,6 m de large, vue plongeante de 28 degrés ; x le long de la cuve, y vers le fond, z vers le haut.
    private static readonly float Dive = Mathf.DegToRad(28);
    private static Vector2 Tomb(float x, float y, float z) => new(0.5f + x / 6.6f, 0.5f - ((z - 1.62f) * MathF.Cos(Dive) + y * MathF.Sin(Dive)) / 6.6f * 16 / 9);

    /// <summary>La mise au tombeau : le corps descend entre deux bandes de lin, puis le couvercle glisse sur la cuve. « floor » : hauteur du sol, quand la cuve y est enfoncée.</summary>
    private void Entomb(string pieces, float floor = 0)
    {
        var f = Frame(Current());
        float down = Ease((_part - 0.35f) / 0.17f), slack = Ease((_part - 0.53f) / 0.04f), slide = Ease((_part - 0.61f) / 0.17f);
        Vector2 On(float x, float y, float z) => f.Position + Tomb(x, y, z) * f.Size;
        void Piece(string name, float y, float z, float alpha = 1) => DrawTextureRect(Load((name == "corps" ? "kheops/sarcophage_" : pieces) + name), new Rect2(f.Position + (Tomb(0, y, z) - Tomb(0, 0, 0)) * f.Size, f.Size), false, new Color(1, 1, 1, alpha));
        if (slide <= 0) Piece("couvercle", 1.02f, 0);
        float lift = 1.12f * (1 - down) + 0.012f * MathF.Sin((float)_clock * 1.3f) * (1 - down);
        if (slide < 1)
        {
            Piece("corps", 0, lift);
            // Le lin passe sous le corps, sur la poutre, puis dans les mains des hommes.
            var lin = new Color(new Color("bfa67c"), 1 - slack);
            float wide = Math.Max(2, 0.034f / 6.6f * f.Size.X);
            foreach (float s in new[] { -1f, 1f })
            {
                foreach (float x in new[] { 0.52f, 0.60f }) DrawLine(On(s * x, 0.40f, 2.90f), On(s * x, 0.46f, 0.30f + lift), lin, wide, true);
                DrawPolyline(new[] { On(s * 0.54f, 0.40f, 2.90f), On(s * 1.36f, 0.40f, 2.90f), On(s * 1.50f, 0.55f, 1.26f + floor), On(s * 1.56f, 0.55f, 0.55f + floor) }, lin, wide, true);
            }
            Piece("devant", 0, 0);
        }
        else if (pieces.StartsWith("rhomboidale")) Piece("devant", 0, 0); // ses planches ne sont que sur cette pièce
        if (slide > 0) Piece("couvercle", 1.02f * (1 - slide), 0);
    }

    /// <summary>Les marques des maçons, à la peinture rouge : des traits de niveau, des triangles, et le nom du roi, que la lampe éclaire.</summary>
    private void RedMarks()
    {
        var f = Frame(0);
        float u = f.Size.X / 1600, halo = Ease((_part - 0.55f) / 0.08f);
        var red = new Color(0.60f, 0.13f, 0.07f, 0.80f);
        Vector2 On(float x, float y) => f.Position + new Vector2(x, y) * u;
        void Brush(float wide, params Vector2[] p) { DrawPolyline(p, new Color(red, 0.45f), wide * 1.5f * u, true); DrawPolyline(p, red, wide * u, true); }
        // Un trait de niveau, ses repères, des signes d'équipe.
        Brush(5, On(300, 330), On(520, 333), On(760, 329), On(1010, 334), On(1150, 331));
        foreach (float x in new[] { 420f, 700f, 980f }) Brush(5, On(x - 17, 304), On(x, 330), On(x + 17, 304), On(x - 17, 304));
        Brush(6, On(335, 610), On(335, 540), On(395, 540)); Brush(6, On(365, 610), On(365, 560));
        Brush(5, On(1040, 590), On(1085, 520), On(1130, 590)); Brush(5, On(1055, 566), On(1115, 566));
        if (halo > 0) for (int g = 0; g < 40; g++) { DrawSetTransform(On(715, 470), 0, new Vector2(1.5f, 0.8f) * u); DrawCircle(Vector2.Zero, 270 - g * 6.5f, new Color(1, 0.82f, 0.42f, 0.010f * halo)); }
        DrawSetTransform(On(715, 470), -0.035f, Vector2.One * u);
        // Le cartouche : une boucle de corde autour du nom, nouée au bout.
        var ring = new List<Vector2>();
        for (int k = 0; k <= 48; k++) { float a = k / 48f * Mathf.Tau, c = MathF.Cos(a), s = MathF.Sin(a); ring.Add(new Vector2(Math.Sign(c) * 118 + c * 66, s * 72 + 2 * MathF.Sin(a * 5))); }
        DrawPolyline(ring.ToArray(), new Color(red, 0.45f), 12, true);
        DrawPolyline(ring.ToArray(), red, 8, true);
        DrawLine(new Vector2(192, -76), new Vector2(194, 74), red, 10, true);
        foreach (var (o, c) in new[] { (new Vector2(2, 1), new Color(red, 0.4f)), (Vector2.Zero, red) }) DrawString(Hieroglyphs, new Vector2(-168, 32) + o, "𓐍𓅱𓆑𓅱", HorizontalAlignment.Left, -1, 82, c);
        DrawSetTransform(Vector2.Zero);
        if (halo > 0) Caption(On(715, 610), "« Khoufou », le nom de Khéops", halo, 28);
    }

    // Six morceaux de la feuille, de 0 à 1, et d'où ils viennent.
    private static readonly (Vector2[] Shape, Vector2 From, float Turn)[] Shards =
    {
        (new Vector2[] { new(0, 0), new(0.30f, 0), new(0.27f, 0.22f), new(0.33f, 0.41f), new(0.16f, 0.47f), new(0, 0.43f) }, new(-0.35f, -0.30f), 0.5f),
        (new Vector2[] { new(0.31f, 0), new(0.63f, 0), new(0.60f, 0.18f), new(0.66f, 0.38f), new(0.50f, 0.46f), new(0.34f, 0.41f), new(0.28f, 0.22f) }, new(0.05f, -0.55f), -0.4f),
        (new Vector2[] { new(0.64f, 0), new(1, 0), new(1, 0.50f), new(0.84f, 0.44f), new(0.67f, 0.38f), new(0.61f, 0.18f) }, new(0.45f, -0.25f), 0.6f),
        (new Vector2[] { new(0, 0.45f), new(0.16f, 0.49f), new(0.33f, 0.43f), new(0.37f, 0.63f), new(0.31f, 0.80f), new(0.34f, 1), new(0, 1) }, new(-0.45f, 0.35f), -0.5f),
        (new Vector2[] { new(0.34f, 0.43f), new(0.50f, 0.48f), new(0.66f, 0.40f), new(0.70f, 0.60f), new(0.64f, 0.79f), new(0.69f, 1), new(0.35f, 1), new(0.32f, 0.80f), new(0.38f, 0.63f) }, new(-0.05f, 0.60f), 0.35f),
        (new Vector2[] { new(0.67f, 0.40f), new(0.84f, 0.46f), new(1, 0.52f), new(1, 1), new(0.70f, 1), new(0.65f, 0.79f), new(0.71f, 0.60f) }, new(0.50f, 0.40f), -0.7f),
    };

    /// <summary>Le journal de Merer : les fragments glissent sur la table et se rejoignent.</summary>
    private void Fragments()
    {
        var leaf = Load("kheops/papyrus_feuille");
        float wide = Math.Min(Size.X * 0.60f, (Size.Y - 420 * Unit) * leaf.GetWidth() / leaf.GetHeight());
        var size = new Vector2(wide, wide * leaf.GetHeight() / leaf.GetWidth());
        var middle = new Vector2(Size.X / 2, 110 * Unit + size.Y / 2);
        for (int k = 0; k < Shards.Length; k++)
        {
            var (shape, from, turn) = Shards[k];
            float near = Ease((_part - 0.36f - k * 0.03f) / 0.20f);
            var heart = shape.Aggregate(Vector2.Zero, (a, b) => a + b) / shape.Length;
            var at = middle + (heart - new Vector2(0.5f, 0.5f) + from * 0.55f * (1 - near)) * size;
            var points = shape.Select(p => at + ((p - heart) * size).Rotated(turn * (1 - near))).ToArray();
            DrawColoredPolygon(points.Select(p => p + new Vector2(5, 7) * Unit).ToArray(), new Color(0, 0, 0, 0.35f));
            DrawPolygon(points, new[] { Colors.White }, shape, leaf);
            DrawPolyline(points.Append(points[0]).ToArray(), new Color("6b4a22", 0.8f), 1.5f * Unit, true);
        }
        Caption(new Vector2(Size.X / 2, middle.Y + size.Y / 2 + 62 * Unit), "Le journal de Merer (restitution) : une colonne par jour", Ease((_part - 0.62f) / 0.05f), 24);
    }

    private void ThreeKings()
    {
        var f = Frame(0);
        (float X, float Y, string Name, float From)[] all = { (0.835f, 0.395f, "Khéops, 147 m", 0.02f), (0.463f, 0.385f, "Khéphren, 144 m", 0.07f), (0.10f, 0.50f, "Mykérinos, 65 m", 0.17f) };
        foreach (var k in all) Caption(f.Position + new Vector2(k.X, k.Y) * f.Size - new Vector2(0, 26 * Unit), k.Name, Ease((_part - k.From) / 0.05f), 24);
    }
}
