namespace Imhotep.Simulation.Construction;

/// <summary>Projet de rampe retenu pour un projet du roi. Posts : poteaux de retenue, comme à Hatnoub.</summary>
public readonly record struct RampChoice(int Run, int Width, bool Posts, bool Decided);

/// <summary>Projet de rampe choisi par le joueur pour chaque agrandissement, et tenue du remblai.</summary>
public sealed partial class ConstructionSite
{
    private readonly RampChoice[] _designs;

    public RampChoice Design => _designs[RampStage];
    public RampChoice DesignOf(int stage) => _designs[stage];

    /// <summary>Paniers pour élever une colonne d'une assise : une rampe étroite en demande moins, des poteaux un quart de plus.</summary>
    public int RampLoads => LoadsFor(Design.Width, Design.Posts);

    public int LoadsFor(int width, bool posts)
    {
        int n = Math.Max(1, Plan.Definition.Ramp.LoadsPerCourse * width / Plan.Definition.Ramp.Width);
        return posts ? n + Math.Max(1, n / 4) : n;
    }

    /// <summary>Plus haute assise dont la tenue du remblai a déjà été éprouvée.</summary>
    public int SlumpChecked { get; internal set; }
    /// <summary>Le remblai craque : plus personne ne monte, il cédera quand la rampe sera vide.</summary>
    public bool SlumpPending { get; internal set; }

    /// <summary>Le projet de rampe d'un agrandissement peut changer tant que sa rampe n'a pas reçu un panier.</summary>
    public bool CanDesign(int stage) => stage > RampStage || stage == RampStage && !RampHasFill() && RampProgress.All(p => p == 0);

    internal void SetDesign(int stage, RampChoice choice)
    {
        _designs[stage] = choice;
        if (stage != RampStage) return;
        LayRampBase();
        RampVersion++;
    }

    private void LayRampBase()
    {
        for (int c = 0; c < RampColumns; c++) RampTop[c] = RampBase[c] = (short)Plan.FinishedHeightAt(RampMinX + c, BandY0, RampStage);
    }

    /// <summary>Reprise d'une partie : la rampe garde son remblai.</summary>
    internal void RestoreDesigns(RampChoice[] designs)
    {
        designs.CopyTo(_designs, 0);
        for (int c = 0; c < RampColumns; c++) RampBase[c] = (short)Plan.FinishedHeightAt(RampMinX + c, BandY0, RampStage);
        RampVersion++;
    }

    /// <summary>Le haut du remblai s'éboule jusqu'à la hauteur donnée. Rend le nombre de paniers retombés au tas.</summary>
    internal int Slump(int height)
    {
        int lost = 0;
        for (int c = 0; c < RampColumns; c++)
        {
            int left = Math.Max(RampBase[c], height);
            if (RampTop[c] <= left) continue;
            lost += (RampTop[c] - left) * RampLoads + RampProgress[c];
            RampTop[c] = (short)left;
            RampProgress[c] = 0;
        }
        RampVersion++;
        return lost;
    }
}
