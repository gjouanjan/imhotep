using Godot;
using Imhotep.Simulation.Today;

namespace Imhotep.Game;

/// <summary>Le même lieu de nos jours. Il vit dans sa propre vue (SubViewport), sous la même caméra que le chantier achevé.</summary>
public abstract partial class TodayWorld : Node2D
{
    private static TodayBook? _book;
    public static TodayBook Book => _book ??= TodayBook.FromJson(Godot.FileAccess.GetFileAsString("res://data/aujourdhui.json"));

    /// <summary>À chaque image, pour la partie du monde visible.</summary>
    public abstract void Refresh(float delta, Rect2 view, float zoom);

    /// <summary>Suite reproductible de nombres entre 0 et 1.</summary>
    protected static float Roll(int a, int b) => ((uint)(a * 374761393 + b * 668265263) * 2654435761u >> 8) % 10007 / 10007f;

    /// <summary>Bande de route ou d'allée posée à plat, d'un point à l'autre ; « dashes » : ligne blanche discontinue.</summary>
    protected static void Road(Node2D ground, Vector2[] path, float wide, Color color, bool dashes, Func<Vector2, Vector2>? place = null)
    {
        place ??= p => Iso.ToScreen(p.X, p.Y);
        var layer = new Node2D { Name = "Route", ZIndex = -8 };
        ground.AddChild(layer);
        for (int k = 0; k + 1 < path.Length; k++)
        {
            var way = (path[k + 1] - path[k]).Normalized();
            Vector2 side = new Vector2(-way.Y, way.X) * wide / 2, a = path[k] - way * wide / 2, b = path[k + 1] + way * wide / 2;
            void Strip(Vector2 from, Vector2 to, Vector2 half, Color c) => layer.AddChild(new Polygon2D { Color = c, Polygon = new[] { from + half, to + half, to - half, from - half }.Select(place).ToArray() });
            Strip(a - way * wide * 0.12f, b + way * wide * 0.12f, side * 1.22f, new Color("d8bd8c", 0.75f)); // accotement ensablé
            Strip(a, b, side, color);
            if (!dashes) continue;
            float length = (b - a).Length(), dash = wide * 0.45f;
            for (float d = wide; d < length - wide; d += dash * 2.4f) Strip(a + way * d, a + way * (d + dash), side * 0.05f, new Color("e9e4d6", 0.85f));
        }
    }
}
