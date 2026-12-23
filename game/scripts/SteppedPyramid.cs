using Godot;

namespace Imhotep.Game;

/// <summary>
/// Petite pyramide à degrés d'une reine (« pyramide_degres » du monument) : quatre gradins de calcaire du plateau, restés sans parement.
/// Mesures de G III-c : 31,2 m de base et 21,2 m de haut. Elle monte gradin après gradin, comme celles de Khéops.
/// </summary>
public partial class SteppedPyramid : Node2D
{
    private const float BaseMeters = 31.2f, HeightMeters = 21.2f;
    private const int Steps = 4, Rows = 5;
    private float _built = -1;
    private int _shown = -1;

    /// <summary>Avancement, de 0 à 1 ; négatif : rien n'est commencé.</summary>
    public float Built { set { _built = value; int rows = Math.Clamp((int)(value * Steps * Rows), 0, Steps * Rows); if (rows == _shown) return; _shown = rows; QueueRedraw(); } }

    public static SteppedPyramid Add(Node2D entities, Node2D ground, float x, float y)
    {
        var p = new SteppedPyramid { Position = Iso.ToScreen(x, y), UseParentMaterial = true };
        entities.AddChild(p);
        return p;
    }

    public override void _Draw()
    {
        if (_shown <= 0) return;
        float px = Iso.PxPerMeter ?? 7.84f, row = HeightMeters / (Steps * Rows);
        Color top = new("ead9b0"), light = new("dcc693"), dark = new("a78d62"), line = new("7d6442", 0.55f);
        Vector2 At(float half, int dx, int dy, float up) => Iso.ToScreen(dx * half / 10f, dy * half / 10f) - new Vector2(0, up * px);
        // Ombre vers l'est, comme les autres.
        float reach = _shown * row / 10f * 0.9f, h = BaseMeters / 20f;
        DrawColoredPolygon(new[] { Iso.ToScreen(h, -h), Iso.ToScreen(h + reach, -h + reach / 3), Iso.ToScreen(h + reach, h + reach / 3), Iso.ToScreen(h, h) }, new Color(0.24f, 0.13f, 0.16f, 0.3f));
        for (int s = 0; s < Steps; s++)
        {
            int rows = Math.Min(Rows, _shown - s * Rows);
            if (rows <= 0) break;
            float half = BaseMeters / 2 * (1 - s / (Steps + 0.6f)), low = s * Rows * row, high = low + rows * row;
            DrawColoredPolygon(new[] { At(half, -1, 1, low), At(half, 1, 1, low), At(half, 1, 1, high), At(half, -1, 1, high) }, light);
            DrawColoredPolygon(new[] { At(half, 1, 1, low), At(half, 1, -1, low), At(half, 1, -1, high), At(half, 1, 1, high) }, dark);
            DrawColoredPolygon(new[] { At(half, -1, -1, high), At(half, 1, -1, high), At(half, 1, 1, high), At(half, -1, 1, high) }, top);
            for (int k = 0; k <= rows; k++)
            {
                float z = low + k * row;
                DrawLine(At(half, -1, 1, z), At(half, 1, 1, z), line, 1.2f);
                DrawLine(At(half, 1, 1, z), At(half, 1, -1, z), line, 1.2f);
            }
            // Joints des gros blocs, décalés d'un rang à l'autre.
            for (int k = 0; k < rows; k++)
                for (float u = -1 + (k % 2 == 0 ? 0.13f : 0.26f); u < 1; u += 0.26f)
                {
                    float z = low + k * row, a = u * half;
                    DrawLine(Iso.ToScreen(a / 10, half / 10) - new Vector2(0, z * px), Iso.ToScreen(a / 10, half / 10) - new Vector2(0, (z + row) * px), line, 1);
                    DrawLine(Iso.ToScreen(half / 10, a / 10) - new Vector2(0, z * px), Iso.ToScreen(half / 10, a / 10) - new Vector2(0, (z + row) * px), line, 1);
                }
            DrawLine(At(half, 1, 1, low), At(half, 1, 1, high), new Color("fff6dc", 0.6f), 1.6f);
        }
    }
}
