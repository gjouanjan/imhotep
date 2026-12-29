using Godot;
using Imhotep.Simulation.Agents;

namespace Imhotep.Game;

/// <summary>
/// Équipement du grand puits : chevalet de bois au-dessus de la bouche, cordes qui glissent sur la traverse (la poulie
/// n'existe pas encore), paniers, échelle. Dessiné par un repère fourni par la vue : dehors, ou dans les appartements.
/// </summary>
internal static class PitGear
{
    private static readonly Color Wood = new("7a4f2b"), WoodLit = new("a8733f"), WoodDark = new("4a2e18"), Rope = new("dcc391"), RopeDark = new("6f5433");
    /// <summary>Hauteur de la traverse au-dessus du bord, en mètres, et place de ses pieds, en tuiles depuis le milieu.</summary>
    public const float BeamHeight = 3.1f;
    private const float Foot = 0.43f, Spread = 0.13f;
    /// <summary>Écart de chaque corde au milieu du puits, en tuiles.</summary>
    public static float RopeX(int r) => r == 0 ? -0.15f : 0.15f;

    /// <summary>« at » place un point : x et y en tuiles depuis le milieu du puits, hauteur en mètres au-dessus du bord ; « m » : pixels par mètre.</summary>
    public static void Frame(CanvasItem on, Func<float, float, float, Vector2> at, float m)
    {
        void Pole(Vector2 a, Vector2 b, float thick)
        {
            on.DrawLine(a, b, WoodDark, thick * m + 1.2f * m / 8);
            on.DrawLine(a, b, Wood, thick * m);
            on.DrawLine(a + new Vector2(-0.05f * m, 0), b + new Vector2(-0.05f * m, 0), WoodLit, thick * m * 0.35f);
        }
        foreach (float x in new[] { -Foot, Foot })
        {
            var top = at(x, 0, BeamHeight + 0.35f);
            foreach (float y in new[] { -Spread, Spread })
            {
                on.DrawCircle(at(x, y, 0), 0.28f * m, new Color(0.2f, 0.12f, 0.08f, 0.35f));
                Pole(at(x, y, 0), top, 0.2f);
            }
            Pole(at(x, -Spread * 0.55f, 1.4f), at(x, Spread * 0.55f, 1.4f), 0.14f);
        }
        Pole(at(-Foot - 0.05f, 0, BeamHeight), at(Foot + 0.05f, 0, BeamHeight), 0.24f);
        // Ligatures aux angles, et gorge usée sous chaque corde.
        foreach (float x in new[] { -Foot, Foot, RopeX(0), RopeX(1) })
            on.DrawLine(at(x, 0, BeamHeight - 0.16f), at(x, 0, BeamHeight + 0.18f), x is -Foot or Foot ? Rope : WoodDark, 0.22f * m);
    }

    public static void Line(CanvasItem on, Vector2 a, Vector2 b, float m, float sag = 0)
    {
        var points = new Vector2[sag > 0 ? 7 : 2];
        for (int k = 0; k < points.Length; k++) { float t = k / (points.Length - 1f); points[k] = a.Lerp(b, t) + new Vector2(0, 4 * sag * t * (1 - t)); }
        on.DrawPolyline(points, RopeDark, 0.13f * m, false);
        on.DrawPolyline(points, Rope, 0.075f * m, false);
    }

    /// <summary>Échelle contre la paroi nord, du haut (dépassant du bord) jusqu'au fond.</summary>
    public static void Ladder(CanvasItem on, Func<float, float, float, Vector2> at, float m, float depth)
    {
        const float x = 0.17f, half = 0.03f, y = -0.335f, over = 1.1f;
        foreach (float side in new[] { -half, half })
        {
            on.DrawLine(at(x + side, y, over), at(x + side, y + 0.03f, -depth), WoodDark, 0.2f * m);
            on.DrawLine(at(x + side, y, over), at(x + side, y + 0.03f, -depth), WoodLit, 0.11f * m);
        }
        for (float h = over - 0.25f; h > -depth; h -= 0.45f)
            on.DrawLine(at(x - half, y, h), at(x + half, y, h), Wood, 0.12f * m);
    }

    /// <summary>Trépied d'un petit puits : trois perches, une corde et son panier.</summary>
    public static void Tripod(CanvasItem on, Vector2 foot, float m, float drop)
    {
        var top = foot - new Vector2(0, 2.7f * m);
        foreach (var leg in new[] { new Vector2(-1.7f, 0.1f), new Vector2(1.7f, 0.1f), new Vector2(0.2f, -1.1f) })
        {
            on.DrawLine(foot + leg * m, top, WoodDark, 0.26f * m);
            on.DrawLine(foot + leg * m, top, WoodLit, 0.14f * m);
        }
        var end = foot + new Vector2(0, drop * m);
        Line(on, top, end, m);
        on.DrawCircle(end, 0.24f * m, WoodDark);
        on.DrawCircle(end, 0.18f * m, new Color("b98a4d"));
    }

    /// <summary>Image d'un terrassier du fond ou de l'échelle ; la même dans toutes les vues.</summary>
    public static (Clip Clip, float Fps, int Dir) Pose(WorkerStore w, int i, bool pulling) => w.State[i] switch
    {
        WorkerState.OnLadder => (SpriteBank.Clip("ouvrier_walk"), 6f, 3),
        WorkerState.Sinking when w.StepTarget[i] >= 0 => (SpriteBank.Clip("ouvrier_walk"), 9f, -1),
        WorkerState.Sinking => i % 4 == 3 ? (SpriteBank.Clip("excavateur_scoop"), 4f, i % 2 * 7) : (SpriteBank.Clip("excavateur_dig"), 7f, new[] { 1, 7, 0, 2, 6 }[i % 5]),
        WorkerState.Hoisting => pulling ? (SpriteBank.Clip("tireur_pull"), 8f, 7) : (SpriteBank.Clip("tireur_stand"), 1f, 7),
        _ => (SpriteBank.Clip("ouvrier_idle"), 4f, -1),
    };
}
