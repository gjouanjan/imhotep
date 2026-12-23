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
