using Godot;
using Imhotep.Simulation.World;

namespace Imhotep.Game;

/// <summary>
/// Pyramide lisse déjà achevée, ou en train de monter, à côté du chantier : Khéops vue pendant celui de Khéphren. Deux faces et leurs assises,
/// sans un seul bloc : elle ne coûte qu'un dessin, à sa vraie taille (data/abords, « voisins »). Avec un coude, chaque face a deux pentes.
/// </summary>
public partial class NeighbourPyramid : Node2D
{
    private Surroundings.Neighbour _shape = null!;
    private Polygon2D _shadow = null!;
    private float _raised = 1;

    /// <summary>Part de la hauteur déjà bâtie ; en dessous de 1, la pyramide finit par un plateau et porte sa rampe.</summary>
    public float Raised
    {
        get => _raised;
        set
        {
            value = Mathf.Round(Mathf.Clamp(value, 0.02f, 1) * 200) / 200;
            if (value == _raised) return;
            _raised = value;
            _shadow.Polygon = Shade(_shape, value);
            QueueRedraw();
        }
    }

    /// <summary>Le profil bâti : celui de la pyramide entière, coupé à la hauteur atteinte.</summary>
    private IReadOnlyList<(float Half, float Height)> Built()
    {
        var whole = _shape.Outline;
        if (_raised >= 1) return whole;
        float top = _raised * _shape.HeightMeters;
        int k = 0;
        while (whole[k + 1].Height < top) k++;
        float t = (top - whole[k].Height) / (whole[k + 1].Height - whole[k].Height);
        return whole.Take(k + 1).Append((Mathf.Lerp(whole[k].Half, whole[k + 1].Half, t), top)).ToList();
    }

    /// <summary>Ombre vers l'est, comme celle du monument en chantier, depuis le centre de la base.</summary>
    private static Vector2[] Shade(Surroundings.Neighbour n, float raised)
    {
        float half = n.BaseMeters / 2f / Cell, reach = raised * n.HeightMeters / Cell * 0.9f, top = half * (1 - raised);
        var points = new List<Vector2> { new(half, -half), new(top + reach, reach / 3 - top) };
        if (raised < 1) points.Add(new Vector2(top + reach, reach / 3 + top));
        return points.Append(new Vector2(half, half)).Append(Vector2.Zero).Select(p => Iso.ToScreen(p.X, p.Y)).ToArray();
    }

    private static float PxPerMeter => Iso.PxPerMeter ?? 7.84f;
    /// <summary>Mètres par case : 10 sur le chantier d'une pyramide, 1 là où une case vaut un mètre.</summary>
    private static float Cell => Iso.PxPerMeter is > 40 ? 1 : 10;

    /// <param name="rise">Hauteur du plateau sous la pyramide, en mètres.</param>
    public static NeighbourPyramid Add(Surroundings.Neighbour n, Vector2 centre, Node2D entities, Node2D ground, float rise = 0)
    {
        var up = new Vector2(0, -rise * PxPerMeter);
        var shadow = new Polygon2D { ZIndex = -6, Position = Iso.ToScreen(centre.X, centre.Y) + up, Color = new Color(0.24f, 0.13f, 0.16f, 0.36f), UseParentMaterial = true, Polygon = Shade(n, 1) };
        var pyramid = new NeighbourPyramid { Name = n.Name, Position = Iso.ToScreen(centre.X, centre.Y) + up, _shape = n, _shadow = shadow, UseParentMaterial = true };
        entities.AddChild(pyramid);
        ground.AddChild(shadow);
        return pyramid;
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
        var levels = Built();
        if (_raised < 1) Ramp(levels[^1]);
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
        if (_raised < 1)
        {
            // La dernière assise posée, vue de dessus.
            var top = levels[^1];
            var roof = new[] { Edge(top, -1, -1), Edge(top, 1, -1), Edge(top, 1, 1), Edge(top, -1, 1) };
            DrawColoredPolygon(roof, new Color("e8d3a0"));
            DrawPolyline(roof.Append(roof[0]).ToArray(), new Color("8a6b42", 0.7f), 30 / Cell);
        }
        Vector2[] Line(int dx, int dy) => levels.Select(l => Edge(l, dx, dy)).ToArray();
        DrawPolyline(Line(-1, 1), new Color("6b4a2a", 0.6f), 20 / Cell, true);
        DrawPolyline(Line(1, -1), new Color("6b4a2a", 0.6f), 20 / Cell, true);
        DrawPolyline(Line(1, 1), new Color("fff6dc", 0.7f), 30 / Cell, true);
    }

    /// <summary>La rampe de brique du chantier, à l'ouest : on la voit dépasser derrière la face sud.</summary>
    private void Ramp((float Half, float Height) top)
    {
        float wide = 16, length = top.Height * 6;
        Vector2 At(float x, float y, float z) => Iso.ToScreen(x / Cell, y / Cell) - new Vector2(0, z * PxPerMeter);
        float west = -_shape.BaseMeters / 2 - length + (_shape.BaseMeters / 2 - top.Half);
        DrawColoredPolygon(new[] { At(west, wide, 0), At(-top.Half, wide, 0), At(-top.Half, wide, top.Height) }, new Color("a5654a"));
        for (int c = 1; c < 12; c++) { float t = c / 12f; DrawLine(At(Mathf.Lerp(west, -top.Half, t), wide, top.Height * t), At(-top.Half, wide, top.Height * t), new Color("6b3a2a", 0.4f), 20 / Cell); }
        DrawColoredPolygon(new[] { At(west, -wide, 0), At(-top.Half, -wide, top.Height), At(-top.Half, wide, top.Height), At(west, wide, 0) }, new Color("d9b77d"));
        DrawPolyline(new[] { At(west, wide, 0), At(-top.Half, wide, top.Height) }, new Color("6b4a2a", 0.6f), 30 / Cell);
    }
}
