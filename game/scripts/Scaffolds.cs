using Godot;
using Imhotep.Simulation.Excavation;

namespace Imhotep.Game;

/// <summary>
/// Échafaudages de bois au-dessus de la terrasse, là où l'on sculpte et où l'on peint, et l'échelle qui mène du sentier à la terrasse.
/// Autour d'une statue, ils se dressent devant le flanc du sud. Perches liées et planches : les scènes de sculpture des tombes thébaines en montrent (tombe de Rekhmirê).
/// </summary>
public partial class Scaffolds : Node2D
{
    public TombSimulation Sim = null!;
    private static readonly Color Dark = new("3f2817"), Wood = new("8a5f38"), Light = new("bd9058"), Rope = new("d9c08a");

    /// <summary>De la hauteur comptée par la simulation à celle qu'on dessine.</summary>
    public Func<float, float> Rise = z => z;
    private Vector2 P(float x, float y, float z) => Iso.ToScreen(x, y) - new Vector2(0, Rise(z) * TombRenderer.DepthPx);

    private void Pole(Vector2 a, Vector2 b, float w = 9)
    {
        DrawLine(a, b, Dark, w + 4);
        DrawLine(a, b, Wood, w);
        DrawLine(a - new Vector2(w * 0.25f, 0), b - new Vector2(w * 0.25f, 0), Light, w * 0.3f);
    }

    public override void _Draw()
    {
        int n = Sim.Bands;
        if (Sim.Front is not { } f || Sim.FacadeDone) return;
        for (int b = 0; b < n; b++)
        {
            float ground = Sim.LineAt(b, FaceWork.Cut), carve = Sim.LineAt(b, FaceWork.Carve), paint = Sim.LineAt(b, FaceWork.Paint), x = Sim.BandX(b);
            if (!Sim.Started(b)) continue;
            float top = Sim.RowsDone(b, FaceWork.Carve) < f.Height ? carve : paint;
            if (Sim.RowsDone(b, FaceWork.Paint) > 0 && Sim.RowsDone(b, FaceWork.Paint) < f.Height) top = Math.Max(top, paint);
            if (Sim.RowsDone(b, FaceWork.Paint) >= f.Height) continue;
            top = Math.Min(top, f.Height) - 1.3f;
            if (top - ground < 0.8f) continue;
            // Le pied des perches passe devant ce qui dépasse le plus sous le plancher.
            float y = 0;
            for (float z = ground; z <= top + 0.1f; z += 1f) y = Math.Max(y, Sim.MassFront(x, z));
            y += 1.5f;
            float left = x - 1, right = x + 1;
            Pole(P(left, y, ground), P(left, y, top + 1.1f));
            if (b == n - 1 || Sim.RowsDone(b + 1, FaceWork.Paint) >= f.Height) Pole(P(right, y, ground), P(right, y, top + 1.1f));
            int decks = 0;
            for (float z = top; z > ground + 0.7f; z -= 2.6f, decks++)
            {
                float back = Math.Max(Sim.MassFront(x, z), 0.5f) + 0.25f;
                if (decks == 0 || z <= Math.Min(carve, paint) + 0.2f && z > Math.Min(carve, paint) - 2.7f)
                {
                    var deck = new[] { P(left, back, z), P(right, back, z), P(right, y, z), P(left, y, z) };
                    DrawColoredPolygon(deck, new Color("a87a4a"));
                    for (float t = 0.2f; t < 1; t += 0.2f) DrawLine(P(left, Mathf.Lerp(back, y, t), z), P(right, Mathf.Lerp(back, y, t), z), new Color(Dark, 0.55f), 2);
                    DrawLine(deck[3], deck[2], Dark, 9);
                    DrawLine(deck[3], deck[2], Light, 5);
                }
                else Pole(P(left, y, z), P(right, y, z), 5);
                DrawCircle(P(left, y, z), 7, Rope);
            }
            if ((b & 1) == 0 && top - ground > 3) Pole(P(left, y, ground), P(right, y, Math.Min(top, ground + 5.2f)), 4);
        }
        Ladder();
    }

    /// <summary>Du palier du sentier le plus proche jusqu'à la terrasse du nord ; devant une statue, du sol jusqu'à la terrasse.</summary>
    private void Ladder()
    {
        int b0 = Sim.LadderBand;
        float z = Sim.LineAt(b0, FaceWork.Cut);
        if (!Sim.Started(b0)) return;
        var ((ax, ay, az), (bx, by, bz)) = Sim.LadderFor(z);
        if (Mathf.Abs(bz - az) < 0.8f) return;
        Vector2 a = P(ax, ay, az), b = P(bx, by, bz), wide = new(17, 6);
        Pole(a - wide, b - wide, 6);
        Pole(a + wide, b + wide, 6);
        int steps = (int)(Mathf.Abs(bz - az) / 0.35f);
        for (int s = 1; s < steps; s++) { var m = a.Lerp(b, s / (float)steps); DrawLine(m - wide, m + wide, Light, 5); }
    }
}
