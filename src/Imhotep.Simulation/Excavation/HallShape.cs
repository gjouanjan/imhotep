namespace Imhotep.Simulation.Excavation;

/// <summary>
/// Plan de la grande salle hypostyle de Karnak, en mètres depuis le milieu de sa porte ouest : x du nord au sud, y vers l'ouest (la salle
/// va de 0 à -52). Seize rangées de colonnes, donc cent trente-quatre fûts : le compte, les hauteurs et les emprises sont publiés ; les
/// entraxes sont ramenés à un pas régulier. Les mêmes nombres servent aux images (outils/karnak/formes.py).
/// </summary>
public static class HallShape
{
    public const int Rows = 16;
    public const float HalfWidth = 52, Deep = 52;
    /// <summary>Dessus du toit des bas-côtés, puis de celui de la nef.</summary>
    public const int WingTop = 17, NaveTop = 24;
    /// <summary>Assises d'une colonne sous les architraves : quinze mètres dans les bas-côtés, vingt et un dans la nef, abaque compris.</summary>
    public const int SmallColumn = 15, GreatColumn = 21;
    public const float SmallRadius = 1.35f, GreatRadius = 1.75f;
    /// <summary>Allée libre qui traverse toute la salle, de la porte du sud à celle du nord : les traîneaux y passent.</summary>
    public const float CrossLane = -23.25f;
    /// <summary>La rampe du sud : du mur jusqu'à son pied, et ses deux bords.</summary>
    public const float WallOut = 54.5f, RampFoot = 122, RampNear = -14, RampFar = -27;
    /// <summary>Avancée du troisième pylône dans la salle, autour de la porte de l'est.</summary>
    public const float PorchHalf = 10.5f, PorchFrom = -45;

    /// <summary>Axe de chaque rangée, du nord au sud ; la septième et la huitième bordent la nef.</summary>
    public static readonly float[] RowX = Enumerable.Range(0, Rows).Select(b => b switch { < 7 => -12.4f - 5.9f * (6 - b), 7 => -5.5f, 8 => 5.5f, _ => 12.4f + 5.9f * (b - 9) }).ToArray();
    /// <summary>Milieu de l'allée que l'on voit devant chaque rangée, côté sud.</summary>
    public static readonly float[] AisleX = Enumerable.Range(0, Rows).Select(b => b == Rows - 1 ? 50f : (RowX[b] + RowX[b + 1]) / 2).ToArray();

    public static bool Nave(int row) => row is 7 or 8;
    public static int TopOf(int row) => Nave(row) ? NaveTop : WingTop;
    public static float RadiusOf(int row) => Nave(row) ? GreatRadius : SmallRadius;

    /// <summary>Places des colonnes d'une rangée, d'ouest en est : six grandes, neuf petites, ou sept contre le porche.</summary>
    public static IEnumerable<float> ColumnsY(int row) =>
        Nave(row) ? Enumerable.Range(0, 6).Select(k => -4.25f - 7.6f * k) : Enumerable.Range(0, row is 6 or 9 ? 7 : 9).Select(k => -4f - 5.5f * k);

    /// <summary>L'intérieur de la salle, hors des colonnes et du porche.</summary>
    public static bool Floor(float x, float y)
    {
        if (MathF.Abs(x) >= HalfWidth || y >= 0 || y <= -Deep || MathF.Abs(x) < PorchHalf && y < PorchFrom) return false;
        for (int b = 0; b < Rows; b++)
        {
            float r = RadiusOf(b) + 0.2f;
            if (MathF.Abs(x - RowX[b]) >= r) continue;
            foreach (float c in ColumnsY(b)) if ((x - RowX[b]) * (x - RowX[b]) + (y - c) * (y - c) < r * r) return false;
        }
        return true;
    }

    /// <summary>La rampe et la brèche qu'elle ouvre dans le mur du sud.</summary>
    public static bool Ramp(float x, float y) => x > HalfWidth && x < RampFoot && y > RampFar && y < RampNear;
    /// <summary>Au pied des flancs de la rampe on ne passe pas : la marche serait de plusieurs mètres.</summary>
    public static bool Barred(float x, float y) => x > HalfWidth && x < RampFoot && y > RampFar - 1 && y < RampNear + 1 && !Ramp(x, y);
}
