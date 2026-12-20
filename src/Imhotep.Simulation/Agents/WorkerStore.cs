namespace Imhotep.Simulation.Agents;

public enum WorkerKind : byte { Porter = 0, Digger = 1 }

public enum WorkerState : byte
{
    Idle = 0,
    ToQuarry = 1,   // porteur : va à la carrière
    Loading = 2,    // porteur : charge un bloc
    ToSite = 3,     // porteur : apporte le bloc au monument
    Placing = 4,    // porteur : pose le bloc
    ToFace = 5,     // creuseur : va au front de taille souterrain
    Digging = 6,    // creuseur : creuse
    ToDump = 7,     // creuseur : remonte les déblais
    Dumping = 8,    // creuseur : vide son panier
}

/// <summary>
/// Personnages en structure de tableaux. Position en coordonnées de tuiles (flottantes,
/// centre d'une case = entier + 0,5). Prev* sert à l'interpolation du rendu entre deux ticks.
/// </summary>
public sealed class WorkerStore
{
    public readonly int Count;
    public readonly float[] X, Y, PrevX, PrevY;
    public readonly byte[] Level, PrevLevel;
    public readonly WorkerKind[] Kind;
    public readonly WorkerState[] State;
    public readonly float[] Timer;
    /// <summary>Id du bloc porté, -1 = rien, -2 = déblais.</summary>
    public readonly int[] Carry;
    /// <summary>Case visée par le pas en cours (index de grille), -1 = aucune.</summary>
    public readonly int[] StepTarget;
    /// <summary>Case du plan de creusement attribuée (creuseurs).</summary>
    public readonly int[] DigTask;
    public readonly float[] Speed;
    /// <summary>+1 / -1 : orientation à l'écran (pour retourner le sprite).</summary>
    public readonly sbyte[] Facing;

    /// <summary>Chemins A* (creuseurs). Non sauvegardés : recalculés au chargement.</summary>
    public readonly List<int>[] Path;
    public readonly int[] PathPos;
    public readonly bool[] NeedsPath;

    public WorkerStore(int count)
    {
        Count = count;
        X = new float[count]; Y = new float[count];
        PrevX = new float[count]; PrevY = new float[count];
        Level = new byte[count]; PrevLevel = new byte[count];
        Kind = new WorkerKind[count];
        State = new WorkerState[count];
        Timer = new float[count];
        Carry = new int[count];
        StepTarget = new int[count];
        DigTask = new int[count];
        Speed = new float[count];
        Facing = new sbyte[count];
        Path = new List<int>[count];
        PathPos = new int[count];
        NeedsPath = new bool[count];
        for (int i = 0; i < count; i++)
        {
            Path[i] = new List<int>(64);
            Carry[i] = -1;
            StepTarget[i] = -1;
            DigTask[i] = -1;
            Facing[i] = 1;
        }
    }

    public bool IsMoving(int i) => State[i] is WorkerState.ToQuarry or WorkerState.ToSite or WorkerState.ToFace or WorkerState.ToDump;
}
