using Godot;
using Imhotep.Simulation.World;

namespace Imhotep.Game;

/// <summary>
/// Pyramide lisse déjà achevée, à côté du chantier : Khéops vue pendant celui de Khéphren. Deux faces et leurs assises,
/// sans un seul bloc : elle ne coûte qu'un dessin, à sa vraie taille et à sa vraie distance (data/abords, « voisins »).
/// </summary>
public partial class NeighbourPyramid : Node2D
{
    private float _half, _height;

    public static void Add(Surroundings.Neighbour n, Vector2 centre, Node2D entities, Node2D ground)
    {
        float half = n.BaseMeters / 20f, height = n.HeightMeters * (Iso.PxPerMeter ?? 7.84f);
        entities.AddChild(new NeighbourPyramid { Name = n.Name, Position = Iso.ToScreen(centre.X, centre.Y), _half = half, _height = height, UseParentMaterial = true });
        // Ombre vers l'est, comme celle du monument en chantier.
        float reach = n.HeightMeters / 10f * 0.9f;
        ground.AddChild(new Polygon2D
        {
            ZIndex = -6, Color = new Color(0.24f, 0.13f, 0.16f, 0.36f), UseParentMaterial = true,
            Polygon = new[] { Iso.ToScreen(centre.X + half, centre.Y - half), Iso.ToScreen(centre.X + reach, centre.Y + reach / 3), Iso.ToScreen(centre.X + half, centre.Y + half), Iso.ToScreen(centre.X, centre.Y) },
        });
    }

    public override void _Draw()
    {
        Vector2 west = Iso.ToScreen(-_half, _half), south = Iso.ToScreen(_half, _half), east = Iso.ToScreen(_half, -_half), top = new(0, -_height);
        Color light = new("f3e8cb"), lightLow = new("e2cf9f"), dark = new("b79f76"), darkLow = new("a1865c");
        DrawPolygon(new[] { west, south, top }, new[] { lightLow, lightLow, light });
        DrawPolygon(new[] { south, east, top }, new[] { darkLow, darkLow, dark });
        int courses = Mathf.RoundToInt(_height / Iso.BlockLayerH);
        var joints = new List<Vector2>();
        var shaded = new List<Vector2>();
        for (int k = 1; k < courses; k++)
        {
            float t = k / (float)courses;
            joints.Add(west.Lerp(top, t)); joints.Add(south.Lerp(top, t));
            shaded.Add(south.Lerp(top, t)); shaded.Add(east.Lerp(top, t));
        }
        DrawMultiline(joints.ToArray(), new Color("b99c66", 0.5f), 2);
        DrawMultiline(shaded.ToArray(), new Color("7d6442", 0.5f), 2);
        DrawPolyline(new[] { west, top, east }, new Color("6b4a2a", 0.6f), 2, true);
        DrawLine(south, top, new Color("fff6dc", 0.7f), 3, true);
    }
}
