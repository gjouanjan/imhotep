using Godot;

namespace Imhotep.Game;

/// <summary>
/// Volumes simples vus de trois quarts : pierres de taille, murs, mastabas, chaussée. Le soleil vient du sud-ouest, comme dans les images
/// du Sphinx : le dessus et la face sud sont clairs, la face est dans l'ombre. Mesures en mètres, une case valant un mètre.
/// </summary>
public static class Masonry
{
    public static readonly Color Limestone = new("f2deb0"), Granite = new("c78a6c"), Mud = new("b08a5e"), Rough = new("e4bf84"), Wood = new("8a5f38");

    public static Vector2 P(Vector2 at, float z) => Iso.ToScreen(at.X, at.Y) - new Vector2(0, z * TombRenderer.DepthPx);

    /// <summary>Un prisme droit posé sur un quadrilatère convexe donné dans l'ordre des aiguilles d'une montre vu du ciel (ouest-nord, est-nord, est-sud, ouest-sud).</summary>
    /// <param name="slope">Fruit des murs : retrait du sommet, en mètres.</param>
    public static void Prism(CanvasItem on, Vector2[] foot, float low, float high, Color stone, Texture2D? grain = null, float line = 3, float slope = 0)
    {
        var middle = foot.Aggregate((a, b) => a + b) / foot.Length;
        var head = slope <= 0 ? foot : foot.Select(p => p + new Vector2(Mathf.Sign(middle.X - p.X), Mathf.Sign(middle.Y - p.Y)) * slope).ToArray();
        void Face(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float light, float foot2)
        {
            var points = new[] { a, b, c, d };
            Color top = Lit(stone, light), bottom = Lit(stone, light * foot2);
            on.DrawPolygon(points, new[] { bottom, bottom, top, top });
            if (grain != null) on.DrawPolygon(points, Veil(4, light), points.Select(p => p / new Vector2(430, 300)).ToArray(), grain);
        }
        var edge = Lit(stone, 0.42f);
        for (int k = 0; k < foot.Length; k++)
        {
            Vector2 a = foot[k], b = foot[(k + 1) % foot.Length], along = b - a, normal = new Vector2(along.Y, -along.X).Normalized();
            if (normal.X + normal.Y <= 0.01f) continue; // tournée vers le nord ou l'ouest : cachée
            Vector2 a2 = head[k], b2 = head[(k + 1) % foot.Length];
            float light = Mathf.Lerp(0.60f, 0.92f, Mathf.Clamp(normal.Y - normal.X * 0.5f + 0.5f, 0, 1));
            Face(P(a, low), P(b, low), P(b2, high), P(a2, high), light, 0.86f);
            if (line > 0) on.DrawPolyline(new[] { P(a2, high), P(a, low), P(b, low), P(b2, high) }, new Color(edge, 0.75f), line);
        }
        var roof = head.Select(p => P(p, high)).ToArray();
        var tops = Enumerable.Repeat(Lit(stone, 1.06f), roof.Length).ToArray();
        on.DrawPolygon(roof, tops);
        if (grain != null) on.DrawPolygon(roof, Veil(roof.Length, 1), roof.Select(p => p / new Vector2(512, 256)).ToArray(), grain);
        if (line > 0) on.DrawPolyline(roof.Append(roof[0]).ToArray(), new Color(edge, 0.55f), line * 0.7f);
    }

    /// <summary>
    /// Les pierres d'un mur déjà dessiné par <see cref="Prism"/> : assises à joints décalés, chaque pierre un peu plus claire ou plus sombre que sa voisine.
    /// </summary>
    /// <param name="course">Hauteur d'une assise, en mètres.</param>
    /// <param name="length">Longueur moyenne d'une pierre, en mètres.</param>
    public static void Stones(CanvasItem on, Vector2[] foot, float low, float high, float course, float length, float slope = 0, float line = 2.5f, float contrast = 0.09f)
    {
        var middle = foot.Aggregate((a, b) => a + b) / foot.Length;
        Vector2 Lean(Vector2 p, float z) => p + new Vector2(Mathf.Sign(middle.X - p.X), Mathf.Sign(middle.Y - p.Y)) * slope * (z - low) / (high - low);
        int courses = Math.Max(1, Mathf.RoundToInt((high - low) / course));
        var joints = new List<Vector2>();
        for (int k = 0; k < foot.Length; k++)
        {
            Vector2 a = foot[k], b = foot[(k + 1) % foot.Length], along = b - a, normal = new Vector2(along.Y, -along.X);
            if (normal.X + normal.Y <= 0.01f) continue;
            float wide = along.Length();
            for (int c = 0; c < courses; c++)
            {
                float z = Mathf.Lerp(low, high, c / (float)courses), up = Mathf.Lerp(low, high, (c + 1f) / courses);
                Vector2 a0 = Lean(a, z), b0 = Lean(b, z), a1 = Lean(a, up), b1 = Lean(b, up);
                if (c > 0) { joints.Add(P(a0, z)); joints.Add(P(b0, z)); }
                for (float from = 0, to; from < wide; from = to)
                {
                    float roll = Chance((int)(from * 10) + c * 977 + k * 31);
                    to = from == 0 && c % 2 == 1 ? length * 0.5f : from + length * (0.7f + 0.6f * roll);
                    if (to > wide - length * 0.35f) to = wide;
                    float t = from / wide, u = to / wide;
                    var tone = (Chance((int)(from * 10) + c * 353 + k * 71 + 5) - 0.5f) * 2;
                    on.DrawColoredPolygon(new[] { P(a0.Lerp(b0, t), z), P(a0.Lerp(b0, u), z), P(a1.Lerp(b1, u), up), P(a1.Lerp(b1, t), up) }, tone > 0 ? new Color(1, 0.95f, 0.82f, tone * contrast) : new Color(0.24f, 0.12f, 0.06f, -tone * contrast));
                    if (to < wide) { joints.Add(P(a0.Lerp(b0, u), z)); joints.Add(P(a1.Lerp(b1, u), up)); }
                }
            }
        }
        if (joints.Count > 0) on.DrawMultiline(joints.ToArray(), new Color(0.27f, 0.16f, 0.09f, 0.34f), line);
    }

    /// <summary>Une cour ou un puits de lumière ouvert dans un toit : le fond, et les deux parois que l'on voit d'ici.</summary>
    public static void Pit(CanvasItem on, float x, float y, float wide, float deep, float top, float floor, Color stone, Color ground)
    {
        Vector2 a = new(x, y), b = new(x + wide, y), c = new(x + wide, y + deep), d = new(x, y + deep);
        on.DrawColoredPolygon(new[] { a, b, c, d }.Select(p => P(p, top)).ToArray(), Lit(stone, 0.45f));
        // Le fond n'apparaît que derrière les deux bords proches ; plus bas, ce sont eux qui le cachent.
        float drop = (top - floor) * TombRenderer.DepthPx / 64f; // recul du fond, en mètres le long de chaque axe
        if (wide > drop && deep > drop) on.DrawColoredPolygon(new[] { P(a, floor), P(b - new Vector2(drop, 0), floor), P(c - new Vector2(drop, drop), floor), P(d - new Vector2(0, drop), floor) }, ground);
        on.DrawColoredPolygon(new[] { P(a, floor), P(new(x + Mathf.Max(0, wide - drop), y), floor), P(b, top), P(a, top) }, Lit(stone, 0.80f));
        on.DrawColoredPolygon(new[] { P(a, floor), P(new(x, y + Mathf.Max(0, deep - drop)), floor), P(d, top), P(a, top) }, Lit(stone, 0.55f));
        on.DrawPolyline(new[] { P(a, top), P(b, top), P(c, top), P(d, top), P(a, top) }, new Color(0.27f, 0.16f, 0.09f, 0.5f), 3);
    }

    private static float Chance(int n) => ((uint)n * 2654435761u ^ (uint)n * 40503u) % 10007 / 10007f;

    /// <summary>Le grain de la roche, posé en voile léger sur la couleur de la pierre.</summary>
    private static Color[] Veil(int points, float light) => Enumerable.Repeat(new Color(light, light * 0.93f, light * 0.80f, 0.26f), points).ToArray();

    private static Color Lit(Color c, float light) => new(Mathf.Min(1, c.R * light), Mathf.Min(1, c.G * light * Mathf.Lerp(0.97f, 1, light)), Mathf.Min(1, c.B * light));

    public static Vector2[] Box(float x, float y, float wide, float deep) => new Vector2[] { new(x, y), new(x + wide, y), new(x + wide, y + deep), new(x, y + deep) };

    /// <summary>Rectangle orienté, long de « length » dans le sens (dx, dy).</summary>
    public static Vector2[] Turned(Vector2 at, Vector2 way, float length, float wide)
    {
        Vector2 l = way.Normalized() * length / 2, w = new Vector2(-way.Y, way.X).Normalized() * wide / 2;
        return new[] { at - l - w, at + l - w, at + l + w, at - l + w };
    }
}
