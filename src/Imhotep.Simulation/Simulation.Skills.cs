using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Construction;
using Imhotep.Simulation.Monuments;
using Imhotep.Simulation.Skills;

namespace Imhotep.Simulation;

/// <summary>Connaissances (§9) : phases verrouillées, observation du travail et essais menés par des ouvriers de la réserve.</summary>
public sealed partial class Simulation
{
    /// <summary>Null si le chantier se joue sans connaissances (mesures de performance, anciennes parties).</summary>
    public SkillState? Skills { get; internal set; }

    /// <summary>Durée d'un tâtonnement complet, en secondes : une phase verrouillée finit toujours par s'ouvrir.</summary>
    public const float GropingSeconds = 150f;

    /// <summary>Contremaître choisi au début du chantier, ou null : le chantier se mène alors sans lui.</summary>
    public Campaign.Foreman? Foreman { get; private set; }

    /// <summary>Place un contremaître à la tête du chantier, une fois pour toutes, avant la première heure de travail.</summary>
    public bool Lead(Campaign.Foreman foreman)
    {
        if (Foreman != null || Tick > 0) return false;
        Foreman = foreman;
        return true;
    }

    internal void RestoreForeman(Campaign.Foreman? foreman) => Foreman = foreman;

    private float Boost(string effect) => Skills?.Boost(effect) ?? 1f;
    /// <summary>Talent de la maison qui mène le chantier ; 1 sans contremaître.</summary>
    private float Led(string effect) => Foreman?.Factor(effect) ?? 1f;
    private int QualityBonus => (int)((Skills?.Boost("qualite") ?? 0f) + 255f * (Led("qualite") - 1f));

    /// <summary>Centre de l'aire d'essai, entre l'atelier des tailleurs et l'entrepôt.</summary>
    public (float X, float Y) TrialGround => (Site.EntryX - 10f, Site.EntryY - 1.5f);

    private MonumentDefinition.PhaseDef? PhaseOfCourse(int course)
    {
        foreach (var p in Config.Monument.Phases) if (p.Type == "assises" && p.UntilCourse >= course) return p;
        return null;
    }

    /// <summary>Première connaissance qui manque pour bâtir cette assise ; -1 si rien ne bloque.</summary>
    public int MissingSkillFor(int course)
    {
        if (Skills == null || PhaseOfCourse(course) is not { } phase) return -1;
        foreach (var id in phase.Requires)
        {
            int k = Skills.Catalogue.IndexOf(id);
            if (k < 0 || Skills.Has(k)) continue;
            // Il faut d'abord acquérir ses propres prérequis.
            while (!Skills.Reachable(k)) k = Skills.Catalogue.IndexOf(Skills.Catalogue.Skills[k].Requires.First(r => !Skills.Has(r)));
            return k;
        }
        return -1;
    }

    /// <summary>Connaissance qui bloque la phase en cours ; -1 si aucune.</summary>
    public int BlockingSkill => Site.AllPlaced ? -1 : MissingSkillFor(Site.CurrentCourse);

    /// <summary>Raison qui empêche de lancer un essai, ou null s'il peut commencer.</summary>
    public string? TrialObstacle(int k)
    {
        if (Skills == null) return "Ce chantier se joue sans connaissances.";
        var s = Skills.Catalogue.Skills[k];
        if (Skills.Has(k)) return "Déjà acquise.";
        if (!Skills.Reachable(k)) return "Il faut d'abord : " + string.Join(", ", s.Requires.Where(r => !Skills.Has(r)).Select(r => Skills.Catalogue.Skills[Skills.Catalogue.IndexOf(r)].Name)) + ".";
        if (Skills.Trial >= 0) return "Un autre essai est en cours.";
        int free = FreeForTrial().Count();
        if (free < s.Trial!.Workers) return $"Il faut {s.Trial.Workers} ouvriers libres en réserve ({free} pour l'instant).";
        if (Site.Rubble < s.Trial.Rubble) return $"Il faut {s.Trial.Rubble} paniers de gravats au tas ({Site.Rubble} pour l'instant).";
        return null;
    }

    private IEnumerable<int> FreeForTrial()
    {
        for (int i = 0; i < Workers.Count; i++)
            if (Workers.Role[i] == Role.Reserve && Workers.State[i] == WorkerState.Idle && Workers.PendingRole[i] == NoPendingRole) yield return i;
    }

    /// <summary>Lance un essai : les ouvriers rejoignent l'aire, puis l'essai dure le temps prévu.</summary>
    public bool StartTrial(int k)
    {
        if (TrialObstacle(k) != null) return false;
        var trial = Skills!.Catalogue.Skills[k].Trial!;
        var (cx, cy) = TrialGround;
        var team = FreeForTrial().OrderBy(i => MathF.Abs(Workers.X[i] - cx) + MathF.Abs(Workers.Y[i] - cy)).ThenBy(i => i).Take(trial.Workers).ToList();
        for (int n = 0; n < team.Count; n++)
        {
            int i = team[n];
            Workers.Task[i] = n;
            Workers.State[i] = WorkerState.ToTrial;
            float a = MathF.Tau * n / team.Count + 0.4f;
            GoTo(Workers, i, cx + MathF.Cos(a) * 1.5f, cy + MathF.Sin(a) * 1.2f, Station.RampFoot);
        }
        Site.Rubble -= trial.Rubble;
        Skills.Trial = k;
        Skills.TrialLeft = trial.Seconds;
        return true;
    }

    /// <summary>Ouvriers de l'essai : arrivés, ils travaillent jusqu'à la fin. Vrai si l'ouvrier est pris par un essai.</summary>
    private bool UpdateTrialWorker(int i, float dt)
    {
        var w = Workers;
        if (w.State[i] == WorkerState.ToTrial)
        {
            if (Move(w, i, w.Speed[i], dt)) w.State[i] = WorkerState.Trial;
            return true;
        }
        if (w.State[i] != WorkerState.Trial) return false;
        UpdateHeight(w, i, dt);
        return true;
    }

    private void UpdateSkills(float dt)
    {
        if (Skills == null) return;
        int blocking = BlockingSkill;
        if (blocking >= 0) Skills.Learn(blocking, dt / GropingSeconds, "Sans essai, les équipes ont tâtonné longtemps, puis trouvé.");
        if (Skills.Trial < 0) return;
        for (int i = 0; i < Workers.Count; i++) if (Workers.State[i] == WorkerState.ToTrial) return; // on attend tout le monde
        if ((Skills.TrialLeft -= dt) > 0) return;

        int k = Skills.Trial;
        var trial = Skills.Catalogue.Skills[k].Trial!;
        Skills.Trial = -1;
        for (int i = 0; i < Workers.Count; i++) if (Workers.State[i] == WorkerState.Trial) BecomeIdle(i);
        if (Skills.Has(k)) return; // comprise entre-temps en observant
        if (Rng.NextFloat() >= trial.Risk) Skills.Learn(k, 1f, trial.Success);
        else if (!Skills.Learn(k, SkillState.FailureLesson, trial.Failure)) Skills.News.Enqueue(new SkillNews(k, false, trial.Failure));
    }

    /// <summary>
    /// Donne des connaissances à une partie qui n'en avait pas : ce que ses phases passées exigeaient est acquis.
    /// </summary>
    public void AttachSkills(SkillCatalogue catalogue)
    {
        if (Skills != null) return;
        Skills = new SkillState(catalogue);
        for (int c = 0; c < Math.Min(Site.CurrentCourse + 1, Plan.Courses.Count); c++)
            for (int k = MissingSkillFor(c); k >= 0; k = MissingSkillFor(c)) Skills.Progress[k] = 1f;
        Skills.RefreshBoosts();
        Skills.News.Clear();
    }
}
