namespace Imhotep.Simulation.Agents;

/// <summary>Lieux desservis par un champ de flux partagé (§17 : un seul calcul pour tous les agents).</summary>
public enum Station : byte { None = 0, Quarry = 1, Yard = 2, RampFoot = 3, Heap = 4, Quay = 5, Village = 6 }

/// <summary>
/// Étape d'un itinéraire : soit descendre un champ de flux jusqu'à une station,
/// soit marcher en ligne droite vers un point (sur une aire dégagée, la rampe ou le monument).
/// </summary>
public readonly record struct Leg(Station Flow, float X, float Y)
{
    public static Leg To(float x, float y) => new(Station.None, x, y);
    public static Leg Via(Station s) => new(s, 0, 0);
    public bool IsFlow => Flow != Station.None;
}

/// <summary>
/// Tout ce qui se déplace (ouvriers, traîneaux), en structure de tableaux.
/// Position en coordonnées de tuiles (flottantes) ; Z = hauteur en assises (1 assise = 24 px à l'écran).
/// Prev* sert à l'interpolation du rendu entre deux ticks.
/// </summary>
public abstract class Movers
{
    public readonly int Count;
    public readonly float[] X, Y, Z, PrevX, PrevY, PrevZ;
    public readonly byte[] Level, PrevLevel;
    public readonly float[] Speed;
    /// <summary>+1 / -1 : orientation à l'écran (pour retourner le sprite).</summary>
    public readonly sbyte[] Facing;
    /// <summary>Case visée par le pas de champ de flux en cours (index de grille), -1 = aucune.</summary>
    public readonly int[] StepTarget;
    /// <summary>Itinéraire en cours et position dans celui-ci.</summary>
    public readonly List<Leg>[] Legs;
    public readonly int[] LegPos;

    protected Movers(int count)
    {
        Count = count;
        X = new float[count]; Y = new float[count]; Z = new float[count];
        PrevX = new float[count]; PrevY = new float[count]; PrevZ = new float[count];
        Level = new byte[count]; PrevLevel = new byte[count];
        Speed = new float[count];
        Facing = new sbyte[count];
        StepTarget = new int[count];
        Legs = new List<Leg>[count];
        LegPos = new int[count];
        for (int i = 0; i < count; i++)
        {
            Legs[i] = new List<Leg>(6);
            StepTarget[i] = -1;
            Facing[i] = 1;
        }
    }

    public bool HasRoute(int i) => LegPos[i] < Legs[i].Count;

    public void ClearRoute(int i)
    {
        Legs[i].Clear();
        LegPos[i] = 0;
        StepTarget[i] = -1;
    }

    public void SavePrev(int i)
    {
        PrevX[i] = X[i]; PrevY[i] = Y[i]; PrevZ[i] = Z[i]; PrevLevel[i] = Level[i];
    }

    public void Teleport(int i, float x, float y)
    {
        X[i] = PrevX[i] = x;
        Y[i] = PrevY[i] = y;
    }
}
