using Godot;
using Imhotep.Simulation.World;

namespace Imhotep.Game;

/// <summary>
/// Pyramide lisse déjà achevée, à côté du chantier : Khéops vue pendant celui de Khéphren. Deux faces et leurs assises,
/// sans un seul bloc : elle ne coûte qu'un dessin, à sa vraie taille (data/abords, « voisins »). Avec un coude, chaque face a deux pentes.
/// </summary>
public partial class NeighbourPyramid : Node2D
{
    private Surroundings.Neighbour _shape = null!;

    private static float PxPerMeter => Iso.PxPerMeter ?? 7.84f;
    /// <summary>Mètres par case : 10 sur le chantier d'une pyramide, 1 là où une case vaut un mètre.</summary>
    private static float Cell => Iso.PxPerMeter is > 40 ? 1 : 10;

    /// <param name="rise">Hauteur du plateau sous la pyramide, en mètres.</param>
    public static void Add(Surroundings.Neighbour n, Vector2 centre, Node2D entities, Node2D ground, float rise = 0)
    {
        var up = new Vector2(0, -rise * PxPerMeter);
        entities.AddChild(new NeighbourPyramid { Name = n.Name, Position = Iso.ToScreen(centre.X, centre.Y) + up, _shape = n, UseParentMaterial = true });
        // Ombre vers l'est, comme celle du monument en chantier.
        float half = n.BaseMeters / 2f / Cell, reach = n.HeightMeters / Cell * 0.9f;
        ground.AddChild(new Polygon2D
        {
            ZIndex = -6, Position = up, Color = new Color(0.24f, 0.13f, 0.16f, 0.36f), UseParentMaterial = true,
            Polygon = new[] { Iso.ToScreen(centre.X + half, centre.Y - half), Iso.ToScreen(centre.X + reach, centre.Y + reach / 3), Iso.ToScreen(centre.X + half, centre.Y + half), Iso.ToScreen(centre.X, centre.Y) },
        });
    }

    /// <summary>Point de la pyramide, depuis le centre de sa base : dx et dy valent -1 ou 1 selon l'arête suivie.</summary>
    private static Vector2 Edge((float Half, float Height) level, int dx, int dy) => Iso.ToScreen(dx * level.Half / Cell, dy * level.Half / Cell) - new Vector2(0, level.Height * PxPerMeter);

    /// <summary>Contours des deux faces visibles, l'une au soleil, l'autre à l'ombre.</summary>
    public static (Vector2[] Light, Vector2[] Shade) Faces(Surroundings.Neighbour n, Func<Vector2, Vector2> place)
    {
        var levels = n.Outline;
        IEnumerable<Vector2> Ridge(int dx, int dy) => levels.SkipLast(1).Select(l => Edge(l, dx, dy));
        var peak = Edge(levels[^1], 0, 0);
        Vector2[] Face(int ax, int ay, int bx, int by) => Ridge(ax, ay).Reverse().Concat(Ridge(bx, by)).Append(peak).Select(place).ToArray();
        return (Face(-1, 1, 1, 1), Face(1, 1, 1, -1));
    }

    public override void _Draw()
    {
        Color light = new("f3e8cb"), lightLow = new("e2cf9f"), dark = new("b79f76"), darkLow = new("a1865c");
        var levels = _shape.Outline;
        var joints = new List<Vector2>();
        var shaded = new List<Vector2>();
        for (int k = 0; k + 1 < levels.Count; k++)
        {
            var (low, high) = (levels[k], levels[k + 1]);
            Vector2 west = Edge(low, -1, 1), south = Edge(low, 1, 1), east = Edge(low, 1, -1), westUp = Edge(high, -1, 1), southUp = Edge(high, 1, 1), eastUp = Edge(high, 1, -1);
            float a = low.Height / _shape.HeightMeters, b = high.Height / _shape.HeightMeters;
            // Une pente plus douce regarde davantage le ciel : elle prend un peu plus de lumière.
            float sky = k == 0 ? 0 : 0.12f;
            Color l0 = lightLow.Lerp(light, a).Lightened(sky), l1 = lightLow.Lerp(light, b).Lightened(sky), d0 = darkLow.Lerp(dark, a).Lightened(sky), d1 = darkLow.Lerp(dark, b).Lightened(sky);
            bool tip = high.Half == 0;
            DrawPolygon(tip ? new[] { west, south, southUp } : new[] { west, south, southUp, westUp }, tip ? new[] { l0, l0, l1 } : new[] { l0, l0, l1, l1 });
            DrawPolygon(tip ? new[] { south, east, southUp } : new[] { south, east, eastUp, southUp }, tip ? new[] { d0, d0, d1 } : new[] { d0, d0, d1, d1 });
            int courses = Mathf.RoundToInt((high.Height - low.Height) * (Cell > 1 ? PxPerMeter / Iso.BlockLayerH : 0.313f));
            for (int c = k == 0 ? 1 : 0; c < courses; c++)
            {
                float t = c / (float)courses;
                joints.Add(west.Lerp(westUp, t)); joints.Add(south.Lerp(southUp, t));
                shaded.Add(south.Lerp(southUp, t)); shaded.Add(east.Lerp(eastUp, t));
            }
        }
        if (_shape.GraniteMeters > 0)
        {
            // Pied de granit rose : le bas des deux faces, repeint.
            var (low, up) = (levels[0], levels[1]);
            float t = _shape.GraniteMeters / up.Height;
            var top = (Half: Mathf.Lerp(low.Half, up.Half, t), Height: _shape.GraniteMeters);
            DrawColoredPolygon(new[] { Edge(low, -1, 1), Edge(low, 1, 1), Edge(top, 1, 1), Edge(top, -1, 1) }, new Color("cf9c8c"));
            DrawColoredPolygon(new[] { Edge(low, 1, 1), Edge(low, 1, -1), Edge(top, 1, -1), Edge(top, 1, 1) }, new Color("8f675a"));
        }
        DrawMultiline(joints.ToArray(), new Color("b99c66", 0.5f), 20 / Cell);
        DrawMultiline(shaded.ToArray(), new Color("7d6442", 0.5f), 20 / Cell);
        Vector2[] Line(int dx, int dy) => levels.Select(l => Edge(l, dx, dy)).ToArray();
        DrawPolyline(Line(-1, 1), new Color("6b4a2a", 0.6f), 20 / Cell, true);
        DrawPolyline(Line(1, -1), new Color("6b4a2a", 0.6f), 20 / Cell, true);
        DrawPolyline(Line(1, 1), new Color("fff6dc", 0.7f), 30 / Cell, true);
    }
}
