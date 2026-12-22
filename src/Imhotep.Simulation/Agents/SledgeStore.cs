namespace Imhotep.Simulation.Agents;

public enum SledgeState : byte
{
    Idle = 0,       // garé, équipage complet ou non
    ToPickup = 1,   // va chercher le bloc
    Loading = 2,    // charge le bloc
    ToDrop = 3,     // transporte le bloc
    Unloading = 4,  // décharge le bloc
}

/// <summary>Mission d'un traîneau (§8.5 : priorités d'approvisionnement).</summary>
public enum SledgeJob : byte { None = 0, ToYard = 1, ToSite = 2, Return = 3 }

/// <summary>
/// Traîneaux de bois tirés par une équipe de haleurs. L'équipe reste attachée au traîneau
/// entre deux missions ; les haleurs marchent devant, en formation, au bout de la corde.
/// </summary>
public sealed class SledgeStore : Movers
{
    public readonly int CrewSize;
    public readonly SledgeState[] State;
    public readonly SledgeJob[] Job;
    public readonly int[] Block;
    /// <summary>Emplacement d'entrepôt réservé pour une mission ToYard, -1 sinon.</summary>
    public readonly int[] DropSlot;
    public readonly float[] Timer;
    /// <summary>Direction du dernier déplacement (l'équipe se place devant, dans cet axe).</summary>
    public readonly float[] DirX, DirY;
    /// <summary>Équipage : CrewSize ouvriers par traîneau, -1 = place libre.</summary>
    public readonly int[] Crew;

    public SledgeStore(int count, int crewSize) : base(count)
    {
        CrewSize = crewSize;
        State = new SledgeState[count];
        Job = new SledgeJob[count];
        Block = new int[count];
        DropSlot = new int[count];
        Timer = new float[count];
        DirX = new float[count];
        DirY = new float[count];
        Crew = new int[count * crewSize];
        Array.Fill(Block, -1);
        Array.Fill(DropSlot, -1);
        Array.Fill(Crew, -1);
    }

    public int CrewOf(int s, int k) => Crew[s * CrewSize + k];
    public void SetCrew(int s, int k, int worker) => Crew[s * CrewSize + k] = worker;

    public int CrewCount(int s)
    {
        int n = 0;
        for (int k = 0; k < CrewSize; k++) if (Crew[s * CrewSize + k] >= 0) n++;
        return n;
    }
}
