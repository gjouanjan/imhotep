using Imhotep.Simulation.Core;

namespace Imhotep.Simulation.MiniGames;

public enum DressingTool { Point, Chisel, Polisher }

/// <summary>Exigence d'une partie : écart toléré au plan (mm), contrôles à la règle, temps, solidité des arêtes.</summary>
public sealed record DressingLevel(string Id, string Name, string Text, float Tolerance, int Checks, float Seconds, float EdgeStrength, float Roughness)
{
    public static readonly DressingLevel[] All =
    {
        new("apprenti", "Apprenti", "Écart toléré : 1,5 mm. Règle à volonté, pas de limite de temps.", 1.5f, int.MaxValue, 0, 0.75f, 8f),
        new("compagnon", "Compagnon", "Écart toléré : 1 mm. Huit contrôles à la règle, quatre minutes.", 1.0f, 8, 240, 0.6f, 10f),
        new("maitre", "Maître", "Écart toléré : 0,6 mm. Quatre contrôles, trois minutes, arêtes fragiles.", 0.6f, 4, 180, 0.45f, 11f),
    };
}

/// <summary>Résultat d'un coup : ce qui est tombé, et si une arête a sauté.</summary>
public readonly record struct StrikeResult(float Removed, bool Chipped);

/// <summary>
/// Mini-jeu « Dresser le bloc » (§11) : amener une face de calcaire à un plan. La hauteur de chaque point est comptée en
/// millimètres au-dessus du plan voulu. Ne connaît rien du chantier : il ne peut ni l'aider ni le gêner.
/// </summary>
public sealed class StoneDressing
{
    public const int Width = 144, Height = 96;
    /// <summary>Bande où un coup trop fort fait sauter l'arête.</summary>
    public const int EdgeBand = 9;

    public DressingLevel Level { get; }
    public readonly float[] H = new float[Width * Height];
    /// <summary>Ocre laissé par la règle sur les points trop hauts (0 à 1).</summary>
    public readonly float[] Ochre = new float[Width * Height];
    public int ChecksLeft { get; private set; }
    public int Checks { get; private set; }
    public int Strikes { get; private set; }
    public int Chips { get; private set; }
    public float Elapsed { get; private set; }
    public bool Finished { get; private set; }
    /// <summary>Augmente à chaque modification de la pierre ou de l'ocre.</summary>
    public int Version { get; private set; }
    private readonly Rng _rng;

    public float TimeLeft => Level.Seconds <= 0 ? float.PositiveInfinity : Math.Max(0, Level.Seconds - Elapsed);

    public StoneDressing(DressingLevel level, uint seed)
    {
        Level = level;
        ChecksLeft = level.Checks;
        _rng = new Rng(seed);
        // Trois réseaux de bosses de plus en plus fins, puis quelques éclats de carrière bien visibles.
        float[] scales = { 38, 17, 7 }, weights = { 0.55f, 0.33f, 0.12f };
        for (int o = 0; o < 3; o++)
        {
            int cols = (int)(Width / scales[o]) + 3, rows = (int)(Height / scales[o]) + 3;
            var n = new float[cols * rows];
            for (int k = 0; k < n.Length; k++) n[k] = _rng.NextFloat();
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                {
                    float fx = x / scales[o], fy = y / scales[o];
                    int ix = (int)fx, iy = (int)fy;
                    float tx = Smooth(fx - ix), ty = Smooth(fy - iy);
                    float a = n[iy * cols + ix] * (1 - tx) + n[iy * cols + ix + 1] * tx, b = n[(iy + 1) * cols + ix] * (1 - tx) + n[(iy + 1) * cols + ix + 1] * tx;
                    H[y * Width + x] += (a * (1 - ty) + b * ty) * weights[o] * level.Roughness;
                }
        }
        for (int k = 0; k < 7; k++)
        {
            float cx = _rng.NextFloat() * Width, cy = _rng.NextFloat() * Height, r = 8 + _rng.NextFloat() * 10, up = 2 + _rng.NextFloat() * 3;
            Each(cx, cy, r, (i, d) => H[i] += up * (1 - d * d));
        }
        float low = H.Min();
        for (int i = 0; i < H.Length; i++) H[i] += 0.7f - low; // la face part tout entière au-dessus du plan
    }

    private static float Smooth(float t) => t * t * (3 - 2 * t);

    /// <summary>Applique une action aux points à moins de r ; d vaut 0 au centre, 1 au bord.</summary>
    private static void Each(float cx, float cy, float r, Action<int, float> f)
    {
        for (int y = Math.Max(0, (int)(cy - r)); y <= Math.Min(Height - 1, (int)(cy + r) + 1); y++)
            for (int x = Math.Max(0, (int)(cx - r)); x <= Math.Min(Width - 1, (int)(cx + r) + 1); x++)
            {
                float d = MathF.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / r;
                if (d < 1) f(y * Width + x, d);
            }
    }

    public static float Radius(DressingTool tool) => tool switch { DressingTool.Point => 7f, DressingTool.Chisel => 16f, _ => 18f };

    /// <summary>Hauteur moyenne sous l'outil.</summary>
    public float MeanAt(float cx, float cy, float r)
    {
        float sum = 0; int n = 0;
        Each(cx, cy, r, (i, _) => { sum += H[i]; n++; });
        return n == 0 ? 0 : sum / n;
    }

    /// <summary>
    /// Un coup de maillet. La pointerolle creuse un cratère sous le point touché ; le ciseau rase tout ce qui dépasse d'un
    /// plan passant un peu sous la surface moyenne. Frapper fort près du bord fait sauter l'arête.
    /// </summary>
    public StrikeResult Strike(DressingTool tool, float cx, float cy, float power)
    {
        if (Finished || tool == DressingTool.Polisher || cx < 0 || cy < 0 || cx >= Width || cy >= Height) return default;
        power = Math.Clamp(power, 0.05f, 1f);
        Strikes++;
        float r = Radius(tool), before = H[(int)cy * Width + (int)cx], removed = 0;
        bool point = tool == DressingTool.Point;
        float floor = point ? before - 6f * power : MeanAt(cx, cy, r) - 2.6f * power;
        float turn = _rng.NextFloat() * MathF.Tau;
        Each(cx, cy, r, (i, d) =>
        {
            // Un éclat n'est jamais rond : le contour ondule, et la pierre casse en biseau plutôt qu'à pic.
            float a = MathF.Atan2(i / Width - cy, i % Width - cx);
            d *= 1.08f + 0.05f * MathF.Sin(3 * a + turn) + 0.03f * MathF.Sin(7 * a - 2 * turn);
            float rim = Math.Max(0, (d - 0.78f) / 0.22f);
            float cut = floor + (point ? 5f * d * d : 0.4f * d * d * d * d + 3f * rim * rim);
            if (H[i] <= cut) return;
            removed += H[i] - cut;
            H[i] = cut;
            Ochre[i] *= 0.15f; // le coup emporte la marque avec la pierre
        });
        float edge = Math.Min(Math.Min(cx, Width - 1 - cx), Math.Min(cy, Height - 1 - cy));
        bool chipped = edge < EdgeBand && power * (point ? 1.25f : 1f) > Level.EdgeStrength;
        if (chipped)
        {
            Chips++;
            float ex = cx < Width - cx ? 0 : Width - 1, ey = cy < Height - cy ? 0 : Height - 1;
            bool side = Math.Min(cx, Width - 1 - cx) < Math.Min(cy, Height - 1 - cy);
            Each(side ? ex : cx, side ? cy : ey, 7 + 5 * _rng.NextFloat(), (i, d) => H[i] = Math.Min(H[i], -7f * (1 - d)));
        }
        Version++;
        return new StrikeResult(removed, chipped);
    }

    /// <summary>Le polissoir use les petites crêtes et ne descend jamais sous le plan : il finit, il ne dégrossit pas.</summary>
    public float Polish(float cx, float cy, float seconds)
    {
        if (Finished) return 0;
        float r = Radius(DressingTool.Polisher), mean = MeanAt(cx, cy, r), removed = 0;
        Each(cx, cy, r, (i, d) =>
        {
            if (H[i] <= 0) return;
            float cut = Math.Min(H[i], (0.8f + 3f * Math.Max(0, H[i] - mean)) * seconds * (1 - d * d) * (H[i] > 4 ? 0.4f : 1f));
            removed += cut;
            H[i] -= cut;
            Ochre[i] = Math.Max(0, Ochre[i] - seconds * 1.5f * (1 - d));
        });
        Version++;
        return removed;
    }

    /// <summary>Pose la règle enduite d'ocre : elle marque tout ce qui dépasse la tolérance.</summary>
    public bool Check()
    {
        if (Finished || ChecksLeft <= 0) return false;
        if (ChecksLeft != int.MaxValue) ChecksLeft--;
        Checks++;
        for (int i = 0; i < H.Length; i++) Ochre[i] = Math.Clamp((H[i] - Level.Tolerance) / 1.2f + 0.25f, 0, 1) * (H[i] > Level.Tolerance ? 1 : 0);
        Version++;
        return true;
    }

    /// <summary>Fait passer le temps ; la partie s'arrête d'elle-même quand il est écoulé.</summary>
    public void Advance(float seconds)
    {
        if (Finished) return;
        Elapsed += seconds;
        if (TimeLeft <= 0) Finish();
    }

    public void Finish() => Finished = true;

    /// <summary>Part de la face dans la tolérance.</summary>
    public float Flatness => H.Count(h => MathF.Abs(h) <= Level.Tolerance) / (float)H.Length;
    /// <summary>Part creusée trop bas : cette pierre-là ne se remet pas.</summary>
    public float TooDeep => H.Count(h => h < -Level.Tolerance) / (float)H.Length;

    /// <summary>Note sur 100 : la planéité d'abord, puis les creux et les arêtes perdues.</summary>
    public int Score => (int)Math.Clamp(MathF.Round(100f * Flatness - 60f * TooDeep - 5f * Chips), 0, 100);
    public int Stars => StarsFor(Score);
    public static int StarsFor(int score) => score >= 92 ? 3 : score >= 80 ? 2 : score >= 60 ? 1 : 0;

    public string Verdict => Stars switch
    {
        3 => "L'ocre ne marque plus que d'un voile uni. Imhotep choisira ce bloc pour le premier rang.",
        2 => "Belle face. Une fois au soleil, seul un maître verra les derniers défauts.",
        1 => TooDeep > 0.15f ? "La face est droite par endroits, mais des creux resteront dans l'ombre." : "Le plan est là, il manque un dernier passage.",
        _ => TooDeep > 0.25f ? "Trop creusé : ce bloc ira dans le cœur de la pyramide." : "La face est encore brute. Un bloc ne se dresse pas en un jour.",
    };
}
