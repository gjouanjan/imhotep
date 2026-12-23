using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Construction;
using Imhotep.Simulation.Decisions;
using Imhotep.Simulation.World;

namespace Imhotep.Simulation;

public enum SiteEventKind : byte { RampDesigned = 0, RopeBroken = 1, RampSlumped = 2, Exhausted = 3, FlawFound = 4, FlawOrdered = 5, FlawOpened = 6, SlopeOrdered = 7, Settled = 8, DemandAnswered = 9, EdgesOrdered = 10, GraniteOrdered = 11 }

/// <summary>
/// Ligne du registre du scribe. A et B dépendent du genre : bloc et blessés, assise et blessés, équipe et blessés ;
/// pour une malfaçon ou un tassement, rang de l'assise puis gravité, ordre donné ou blessés ; pour la pente, assise et ordre ;
/// pour une demande du roi, son rang et l'ordre donné ; pour les arêtes, assise et ordre ;
/// pour le granit, hauteur en assises puis 0, ou 0 puis l'état des faces.
/// </summary>
public readonly record struct SiteEvent(SiteEventKind Kind, long Tick, int A, int B);

/// <summary>
/// Décisions du joueur et leurs suites. Première décision : le projet de rampe de chaque agrandissement.
///
/// Les malheurs ne sont pas tirés au fil du jeu : leur sort est fixé par la graine et par la pierre ou l'assise concernée.
/// Recharger la partie n'y change donc rien ; seul un autre choix le peut.
/// </summary>
public sealed partial class Simulation
{
    private const float HeldSiteSeconds = 15 * 60f, HealingSiteSeconds = 10 * 3600f;
    private const int SlumpDepth = 10;

    /// <summary>Le chantier attend les ordres du joueur. Sans joueur (mesures, essais), le projet du fichier s'applique.</summary>
    public bool PlayerDecides { get; private set; }
    /// <summary>Registre du scribe, du plus ancien au plus récent.</summary>
    public readonly List<SiteEvent> Register = new();
    private readonly List<(long Tick, Role Role)> _healing = new();
    /// <summary>Haleurs blessés, en réserve jusqu'à leur guérison.</summary>
    public int Wounded => _healing.Count;

    /// <summary>Confie au joueur les décisions du monument, et les projets de rampe qui ne sont pas encore commencés.</summary>
    public void LetPlayerDecide()
    {
        var m = Config.Monument;
        if (PlayerDecides || m.Ramp.Choices == null && m.Flaws == null && m.Faces == null && m.Edges == null && m.Granite == null && !HasFlood && !HasDemands) return;
        PlayerDecides = true;
        if (m.Ramp.Choices == null) return; // tracé fixé par le fichier : rien à dessiner
        for (int g = Site.RampStage; g < Plan.Stages.Count; g++)
            if (Site.CanDesign(g)) Site.SetDesign(g, Site.DesignOf(g) with { Decided = false });
    }

    /// <summary>La rampe devrait s'élever, mais le joueur n'a pas encore choisi son projet.</summary>
    public bool RampAwaitsOrders => !Site.RampRemoval && !Site.Design.Decided && (Site.CourseDelivered || !Site.CurrentCourseServed);

    /// <summary>Agrandissement dont la rampe reste à dessiner, ou -1.</summary>
    public int StageToDesign => Site.AllPlaced || Site.DesignOf(Site.CurrentStage).Decided ? -1 : Site.CurrentStage;

    /// <summary>Ce que donnerait ce projet pour la rampe d'un agrandissement.</summary>
    public RampDesign Preview(int stage, int run, int width) => new(run, width, Plan.FrontalTop(stage), Config.Monument.BlockMeters ?? 1f);

    /// <summary>Paniers à monter pour ce projet, puis à redescendre.</summary>
    public int RampBaskets(RampDesign ramp, bool posts) => ramp.Run * ramp.Courses * (ramp.Courses + 1) / 2 * Site.LoadsFor(ramp.Width, posts);

    /// <summary>Première hauteur où ce remblai risque de s'ébouler, ou -1 s'il tient jusqu'en haut.</summary>
    public int SlumpFrom(RampDesign ramp)
    {
        for (int h = 1; h <= ramp.Courses; h++) if (SlumpChance(h, ramp.Width) > 0f) return h;
        return -1;
    }

    public bool DesignRamp(int stage, int run, int width, bool posts)
    {
        if (Config.Monument.Ramp.Choices is not { } ch || !ch.Runs.Contains(run) || !ch.Widths.Contains(width)) return false;
        if (stage < 0 || stage >= Plan.Stages.Count || !Site.CanDesign(stage)) return false;
        Site.SetDesign(stage, new RampChoice(run, width, posts, true));
        Register.Add(new SiteEvent(SiteEventKind.RampDesigned, Tick, stage, 0));
        return true;
    }

    /// <summary>Chance qu'une corde cède pendant une montée : nulle tant qu'un traîneau lâché s'arrête de lui-même.</summary>
    public float RopeBreakChance(RampDesign ramp, bool posts)
    {
        if (Config.Monument.Ramp.Choices is not { } ch || !ramp.RunsAway(WetTrack)) return 0f;
        float pull = Hauling.HaulersPerTon(ramp.Slope, WetTrack) / Hauling.HaulersPerTon(0f, WetTrack) - 1f;
        return ch.RopeBreak * pull * (posts ? ch.PostsFactor : 1f);
    }

    /// <summary>Chance que le remblai s'affaisse en atteignant cette hauteur : une rampe haute et étroite tient mal.</summary>
    public float SlumpChance(int height, int width)
    {
        if (Config.Monument.Ramp.Choices is not { } ch) return 0f;
        float slender = height * CourseRatio / width;
        return slender <= ch.SafeSlenderness ? 0f : Math.Clamp(ch.Slump * (slender - ch.SafeSlenderness), 0f, 0.5f);
    }

    /// <summary>Sort attaché à une chose du chantier : toujours le même pour une même partie.</summary>
    private float Fate(int thing, uint kind) => Core.Fate.Of(Config.Seed, thing, kind);

    private float SiteTime(float siteSeconds) => siteSeconds / RealTimeRatio;

    /// <summary>Un traîneau dont la corde a cédé reste en travers de la rampe le temps de le recharger.</summary>
    private bool HeldByAccident(int s, float dt)
    {
        if (Sledges.Job[s] != SledgeJob.ToSite || Sledges.Timer[s] <= 0f || Config.Monument.Ramp.Choices == null) return false;
        Sledges.Timer[s] -= dt;
        return true;
    }

    /// <summary>L'attelage vient d'avancer avec sa pierre : la corde tient-elle ?</summary>
    private void RopeMayBreak(int s, int b)
    {
        var sl = Sledges;
        if (sl.Job[s] != SledgeJob.ToSite || Config.Monument.Ramp.Choices == null) return;
        int layer = Blocks.Layer[b];
        // La corde cède quelque part au-dessus du tiers de la montée ; plus bas, le traîneau n'a pas d'élan.
        float at = layer * (0.35f + 0.5f * Fate(b, 2));
        if (layer < 2 || sl.PrevZ[s] >= at || sl.Z[s] < at) return;
        if (Fate(b, 1) >= RopeBreakChance(new RampDesign(Site.RampRun, Site.BandWidth, layer, 1f), Site.Design.Posts) * Led("cordes") * TiredRope(s)) return;
        sl.Timer[s] = SiteTime(HeldSiteSeconds);
        Blocks.Quality[b] = (byte)(Blocks.Quality[b] / 2);
        Register.Add(new SiteEvent(SiteEventKind.RopeBroken, Tick, b, Hurt(Role.Hauler, 1 + (int)(Fate(b, 3) * 3f))));
    }

    /// <summary>Des ouvriers blessés quittent leur métier pour la réserve, le temps de guérir. Rend leur nombre.</summary>
    private int Hurt(Role role, int count)
    {
        int n = 0;
        while (n < count && RequestRoleChange(role, Role.Reserve)) n++;
        for (int k = 0; k < n; k++) _healing.Add((Tick + (long)(SiteTime(HealingSiteSeconds) * Led("guerison") * Config.TickRate), role));
        return n;
    }

    /// <summary>Guérisons, et tenue du remblai chaque fois que la rampe gagne une assise.</summary>
    private void UpdateRampFate()
    {
        while (_healing.Count > 0 && _healing[0].Tick <= Tick)
        {
            // Guéri, il reprend son métier.
            var role = _healing[0].Role;
            _healing.RemoveAt(0);
            if (role != Role.Reserve) RequestRoleChange(Role.Reserve, role);
        }
        if (Config.Monument.Ramp.Choices == null) return;
        if (Site.SlumpPending)
        {
            for (int s = 0; s < Sledges.Count; s++) if (Site.InElevatedZone(Sledges.LeadX[s], Sledges.LeadY[s]) || Site.InElevatedZone(Sledges.X[s], Sledges.Y[s])) return;
            Site.Rubble += Site.Slump(Math.Max(0, Site.SlumpChecked - SlumpDepth));
            Site.SlumpPending = false;
            Register.Add(new SiteEvent(SiteEventKind.RampSlumped, Tick, Site.SlumpChecked, Hurt(Role.RampBuilder, 2 + (int)(Fate(Site.SlumpChecked, 5) * 5f))));
            return;
        }
        int h = Site.RampTarget;
        if (h <= Site.SlumpChecked || !Site.RampReaches(h)) return;
        Site.SlumpChecked = h;
        Site.SlumpPending = Fate(Site.RampStage * 1000 + h, 4) < SlumpChance(h, Site.BandWidth);
    }

    internal void WriteDecisions(BinaryWriter w)
    {
        w.Write(PlayerDecides);
        for (int g = 0; g < Plan.Stages.Count; g++) { var d = Site.DesignOf(g); w.Write(d.Run); w.Write(d.Width); w.Write(d.Posts); w.Write(d.Decided); }
        w.Write(Site.SlumpChecked); w.Write(Site.SlumpPending);
        w.Write(_healing.Count);
        foreach (var (tick, role) in _healing) { w.Write(tick); w.Write((byte)role); }
        w.Write(Register.Count);
        foreach (var e in Register) { w.Write((byte)e.Kind); w.Write(e.Tick); w.Write(e.A); w.Write(e.B); }
        WritePhyles(w);
        WriteFlaws(w);
        WriteFlood(w);
        WriteDemands(w);
        WriteEdges(w);
        WriteGranite(w);
    }

    internal void ReadDecisions(BinaryReader r, int version)
    {
        PlayerDecides = r.ReadBoolean();
        var designs = new RampChoice[Plan.Stages.Count];
        for (int g = 0; g < designs.Length; g++) designs[g] = new RampChoice(r.ReadInt32(), r.ReadInt32(), r.ReadBoolean(), r.ReadBoolean());
        Site.RestoreDesigns(designs);
        Site.SlumpChecked = r.ReadInt32(); Site.SlumpPending = r.ReadBoolean();
        for (int n = r.ReadInt32(); n > 0; n--) _healing.Add((r.ReadInt64(), version >= 8 ? (Role)r.ReadByte() : Role.Reserve));
        for (int n = r.ReadInt32(); n > 0; n--) Register.Add(new SiteEvent((SiteEventKind)r.ReadByte(), r.ReadInt64(), r.ReadInt32(), r.ReadInt32()));
        if (version >= 8) ReadPhyles(r); // partie plus ancienne : elle continue sans repos ni fatigue acquise
        if (version >= 9) ReadFlaws(r);
        if (version >= 11) ReadFlood(r);
        if (version >= 14) ReadDemands(r);
        if (version >= 15) ReadEdges(r);
        if (version >= 16) ReadGranite(r);
    }
}
