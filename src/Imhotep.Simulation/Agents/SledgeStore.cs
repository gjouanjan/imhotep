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
    /// <summary>Haleurs voulus pour cet attelage, au plus CrewSize.</summary>
    public readonly int[] Size;
    public readonly SledgeState[] State;
    public readonly SledgeJob[] Job;
    public readonly int[] Block;
    /// <summary>Mission ToYard : emplacement d'entrepôt réservé. Mission ToSite : maçon qui attend le bloc. -1 sinon.</summary>
    public readonly int[] DropSlot;
    public readonly float[] Timer;
    /// <summary>Direction du dernier déplacement (l'équipe se place devant, dans cet axe).</summary>
    public readonly float[] DirX, DirY;
    /// <summary>Milieu des haleurs de queue, au bout de la corde, et direction de leur marche.</summary>
    public readonly float[] LeadX, LeadY, HeadX, HeadY;
    /// <summary>Secondes passées à attendre derrière un obstacle, et temps restant pour forcer un carrefour bloqué.</summary>
    public readonly float[] Waited, Forcing;
    /// <summary>Secondes avant de pouvoir recalculer à nouveau son chemin au bord du vide. Non sauvegardé.</summary>
    public readonly float[] Replan;
    /// <summary>Dernier point où l'attelage a vraiment progressé, et secondes passées à bouger sans s'en éloigner. Non sauvegardé.</summary>
    public readonly float[] MarkX, MarkY, Dither;
    /// <summary>Attelage derrière lequel celui-ci attend, -1 sinon.</summary>
    public readonly int[] Blocker;
    /// <summary>Équipage : CrewSize places par traîneau, -1 = place libre.</summary>
    public readonly int[] Crew;

    public SledgeStore(int count, int crewSize) : base(count)
    {
        CrewSize = crewSize;
        Size = new int[count];
        Array.Fill(Size, crewSize);
        State = new SledgeState[count];
        Job = new SledgeJob[count];
        Block = new int[count];
        DropSlot = new int[count];
        Timer = new float[count];
        DirX = new float[count];
        DirY = new float[count];
        LeadX = new float[count]; LeadY = new float[count];
        HeadX = new float[count]; HeadY = new float[count];
        Waited = new float[count]; Forcing = new float[count]; Replan = new float[count];
        MarkX = new float[count]; MarkY = new float[count]; Dither = new float[count];
        Crew = new int[count * crewSize];
        Blocker = new int[count];
        Array.Fill(Blocker, -1);
        Array.Fill(Block, -1);
        Array.Fill(DropSlot, -1);
        Array.Fill(Crew, -1);
    }

    /// <summary>Place les haleurs devant le traîneau, corde tendue (mise en place, anciennes sauvegardes).</summary>
    public void Straighten(int s, float rope)
    {
        LeadX[s] = X[s] + DirX[s] * rope; LeadY[s] = Y[s] + DirY[s] * rope;
        HeadX[s] = DirX[s]; HeadY[s] = DirY[s];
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
