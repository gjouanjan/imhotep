using Godot;
using Imhotep.Simulation.Today;
using Imhotep.Simulation.World;

namespace Imhotep.Game;

/// <summary>
/// Pyramide lisse de nos jours : deux faces et une plate-forme, dont ruine.gdshader dessine chaque assise. Elle a la base, la pente et la
/// hauteur de la pyramide bâtie, moins ce que les siècles ont pris (data/aujourdhui.json).
/// </summary>
public partial class RuinPyramid : Node2D
{
    private static Shader? _shader;
    private readonly Vector2 _half;

    private RuinPyramid(Surroundings.Neighbour n, Wear wear, float eroded, Color? stone, float granite)
    {
        float cell = Iso.PxPerMeter is > 40 ? 1 : 10, px = Iso.PxPerMeter ?? 7.84f, top = n.HeightMeters - wear.TopLost;
        float HalfAt(float z) => n.BendMeters > 0 && z < n.BendMeters ? Mathf.Lerp(n.BaseMeters, n.BendWidth, z / n.BendMeters) / 2
            : n.BendMeters > 0 ? n.BendWidth / 2 * (n.HeightMeters - z) / (n.HeightMeters - n.BendMeters) : n.BaseMeters / 2 * (1 - z / n.HeightMeters);
        var material = new ShaderMaterial { Shader = _shader ??= GD.Load<Shader>("res://shaders/ruine.gdshader") };
        material.SetShaderParameter("forme", new Vector4(n.BaseMeters / 2, n.HeightMeters, n.BendMeters, n.BendWidth / 2));
        material.SetShaderParameter("sommet", top);
        material.SetShaderParameter("ronge", eroded);
        material.SetShaderParameter("granit", granite);
        material.SetShaderParameter("graine", n.BaseMeters % 13);
        if (stone is { } s) material.SetShaderParameter("pierre", s);
        var kept = wear.Casing.Take(3).ToArray();
        material.SetShaderParameter("garde", Enumerable.Range(0, 3).Select(k => k < kept.Length ? new Vector4(kept[k].From, kept[k].To, kept[k].Ragged, kept[k].Corners * 5) : Vector4.Zero).ToArray());
        material.SetShaderParameter("trous", Enumerable.Range(0, 3).Select(k => k < kept.Length ? kept[k].Holes : 0f).ToArray());
        Material = material;
        Vector2 At(float x, float y, float z) => Iso.ToScreen(x / cell, y / cell) - new Vector2(0, z * px);
        var levels = new List<float> { 0 };
        if (n.BendMeters > 0) levels.Add(n.BendMeters);
        levels.Add(top);
        for (int k = 0; k + 1 < levels.Count; k++)
        {
            float z0 = levels[k], z1 = levels[k + 1], h0 = HalfAt(z0), h1 = HalfAt(z1);
            Face(new[] { At(-h0, h0, z0), At(h0, h0, z0), At(h1, h1, z1), At(-h1, h1, z1) }, new[] { new Vector2(-h0, z0), new Vector2(h0, z0), new Vector2(h1, z1), new Vector2(-h1, z1) }, 0);
            // Sur la face est, la place se compte du nord au sud retourné : l'arête tournée vers nous est à gauche.
            Face(new[] { At(h0, h0, z0), At(h0, -h0, z0), At(h1, -h1, z1), At(h1, h1, z1) }, new[] { new Vector2(-h0, z0), new Vector2(h0, z0), new Vector2(h1, z1), new Vector2(-h1, z1) }, 0.5f);
        }
        float t = HalfAt(top) + 0.6f, low = top - 1.4f;
        Face(new[] { At(-t, -t, low), At(t, -t, low), At(t, t, low), At(-t, t, low) }, new[] { new Vector2(-t, -t), new Vector2(t, -t), new Vector2(t, t), new Vector2(-t, t) }, 1, behind: true);
        _half = new Vector2(n.BaseMeters / 2 / cell, top / cell);
    }

    private void Face(Vector2[] points, Vector2[] place, float side, bool behind = false)
    {
        // Des bandes étroites : la place reste juste malgré la forme en trapèze (deux triangles la déformeraient).
        const int slices = 48;
        var (pts, uvs, colors, index) = (new List<Vector2>(), new List<Vector2>(), new List<Color>(), new List<int>());
        for (int k = 0; k <= slices; k++)
        {
            float t = k / (float)slices;
            pts.Add(points[0].Lerp(points[3], t)); pts.Add(points[1].Lerp(points[2], t));
            uvs.Add(place[0].Lerp(place[3], t)); uvs.Add(place[1].Lerp(place[2], t));
            colors.Add(new Color(side, 1, 1)); colors.Add(new Color(side, 1, 1));
            if (k < slices) index.AddRange(new[] { 2 * k, 2 * k + 1, 2 * k + 3, 2 * k, 2 * k + 3, 2 * k + 2 });
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = pts.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = uvs.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = colors.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = index.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        AddChild(new MeshInstance2D { Mesh = mesh, UseParentMaterial = true, ShowBehindParent = behind });
    }

    /// <summary>Pose la ruine, son ombre et ses éboulis.</summary>
    /// <param name="monument">Monument de la campagne, dont on lit l'usure ; vide pour une pyramide de reine.</param>
    public static void Add(Surroundings.Neighbour n, string monument, Vector2 centre, Node2D entities, Node2D ground, bool shadow, float rise = 0)
    {
        var lift = new Vector2(0, -rise * (Iso.PxPerMeter ?? 7.84f));
        var wear = monument.Length > 0 ? TodayWorld.Book.Of(monument)?.Pyramid ?? new Wear() : new Wear { TopLost = n.HeightMeters * 0.42f };
        var p = new RuinPyramid(n, wear, monument.Length > 0 ? 1.7f : 5f, monument == "pyramide_rouge" ? new Color("cf9c72") : null, monument == "mykerinos" ? 30 : monument == "khephren" ? 4 : 0) { Name = n.Name, Position = Iso.ToScreen(centre.X, centre.Y) + lift };
        entities.AddChild(p);
        if (!shadow) return;
        float half = p._half.X, reach = p._half.Y * 0.9f, cut = half * 0.1f;
        ground.AddChild(new Polygon2D { ZIndex = -6, Position = p.Position, Color = new Color(0.24f, 0.13f, 0.16f, 0.36f),
            Polygon = new[] { new Vector2(half, -half), new Vector2(cut + reach, reach / 3 - cut), new Vector2(cut + reach, reach / 3 + cut), new Vector2(half, half), Vector2.Zero }.Select(q => Iso.ToScreen(q.X, q.Y)).ToArray() });
    }
}
