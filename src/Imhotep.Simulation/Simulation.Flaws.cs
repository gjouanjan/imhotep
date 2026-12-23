using Imhotep.Simulation.Agents;

namespace Imhotep.Simulation;

/// <summary>Ordre du joueur devant une malfaçon.</summary>
public enum FlawOrder : byte { Rebuild = 0, Wedge = 1, Silence = 2 }

/// <summary>Où en est l'assise : contrôlée et saine, défaut en attente d'un ordre, puis suite de cet ordre.</summary>
public enum FlawState : byte { Unchecked = 0, Sound = 1, Waiting = 2, Rebuilt = 3, Wedged = 4, Silent = 5, Opened = 6 }

/// <summary>
/// Troisième décision du joueur : la malfaçon. Le scribe contrôle chaque assise achevée. Un défaut y naît d'autant plus
/// souvent que les hommes sont fatigués. Démonter, caler ou se taire : la suite dépend du poids posé au-dessus.
///
/// Rien n'est joué en coulisse : les maçons descellent et reposent de vrais blocs, et l'assise redevient celle en cours.
/// Quand un défaut s'ouvre, c'est l'assise du sommet qui penche et qu'il faut redresser.
/// </summary>
public sealed partial class Simulation
{
    private FlawState[]? _flaws;
    private int _flawed = -1;
    private long _foremanTick;
    /// <summary>Blocs à reprendre, avec le temps de chantier (en secondes) que chacun demande.</summary>
    private readonly SortedDictionary<int, float> _rework = new();

    private FlawState[] Flaws => _flaws ??= new FlawState[Plan.Courses.Count];

    /// <summary>Assise (rang de pose) dont le défaut attend un ordre, ou -1. Aucune pierre ne monte d'ici là.</summary>
    public int FlawedCourse => _flawed;
    private bool FlawAwaitsOrders => _flawed >= 0;
    /// <summary>Blocs descellés que les maçons doivent encore reposer.</summary>
    public int BlocksToRework => _rework.Count;
    public FlawState FlawOf(int course) => Flaws[course];

    /// <summary>Secondes de chantier avant que le contremaître ne tranche.</summary>
    public double ForemanDecidesIn => FlawAwaitsOrders ? Math.Max(0, _foremanTick - Tick) / (double)Config.TickRate * RealTimeRatio : 0;

    /// <summary>Gravité d'un défaut : 0 léger, 1 net, 2 grave.</summary>
    public int FlawGravity(int course) => (int)(Fate(course, 9) * 3f);

    /// <summary>Assises que le projet en cours posera encore au-dessus de celle-ci.</summary>
    public int CoursesAbove(int course) => Plan.Stages[Plan.Courses[course].Stage].Count - 1 - Plan.Courses[course].Layer;

    /// <summary>Chance qu'une assise achevée maintenant ait un défaut.</summary>
    public float FlawChance => Config.Monument.Flaws is { } def ? (def.Chance + def.TiredChance * AverageFatigue) * Led("malfacon") : 0f;

    /// <summary>Blocs à reprendre pour cet ordre, du coin qui s'enfonce vers le milieu de l'assise.</summary>
    public List<int> FlawZone(int course, FlawOrder order) => order == FlawOrder.Silence ? new() : Corner(course, course, Recipe(order)[0]);

    /// <summary>Minutes de chantier que cet ordre demande aux maçons, s'ils sont tous là.</summary>
    public float FlawMinutes(int course, FlawOrder order)
    {
        if (order == FlawOrder.Silence) return 0f;
        int masons = Math.Max(1, CountRole(Role.Mason) * (PhyleCount - RestingPhyles) / PhyleCount);
        return MathF.Ceiling(FlawZone(course, order).Count / (float)masons) * Recipe(order)[1];
    }

    private float[] Recipe(FlawOrder order) => order == FlawOrder.Rebuild ? Config.Monument.Flaws!.Rebuild : Config.Monument.Flaws!.Wedge;

    /// <summary>Le joueur, ou à défaut le contremaître, dit quoi faire du défaut.</summary>
    public bool OrderFlaw(FlawOrder order) => Order(order, false);

    private bool Order(FlawOrder order, bool foreman)
    {
        if (!FlawAwaitsOrders) return false;
        int c = _flawed;
        _flawed = -1;
        Flaws[c] = order switch { FlawOrder.Rebuild => FlawState.Rebuilt, FlawOrder.Wedge => FlawState.Wedged, _ => FlawState.Silent };
        Register.Add(new SiteEvent(SiteEventKind.FlawOrdered, Tick, c, (int)order + (foreman ? ByForeman : 0)));
        if (order != FlawOrder.Silence) Loosen(FlawZone(c, order), Recipe(order)[1]);
        return true;
    }

    /// <summary>Ajouté à l'ordre inscrit au registre quand le contremaître a tranché seul.</summary>
    public const int ByForeman = 10;

    /// <summary>Une assise vient de s'achever : son poids éprouve les anciens défauts, puis le scribe la contrôle.</summary>
    private void Inspect(int c)
    {
        if (Config.Monument.Flaws is not { } def || Site.AllPlaced) return;
        var course = Plan.Courses[c];
        // Le sommet d'un projet n'est jamais redescellé : le roi a déjà changé d'avis, et la rampe avec lui.
        if (CoursesAbove(c) > 0 && c == TopCourse(c))
            for (int k = 0; k < c; k++)
                if (Flaws[k] is FlawState.Wedged or FlawState.Silent && course.Layer - Plan.Courses[k].Layer >= Bears(k, def)) { Open(k, c, def); return; }
        if (Flaws[c] != FlawState.Unchecked) return;
        Flaws[c] = FlawState.Sound;
        if (CoursesAbove(c) < def.MinAbove || Fate(c, 8) >= FlawChance) return;
        Flaws[c] = FlawState.Waiting;
        _flawed = c;
        _foremanTick = Tick + (long)(SiteTime(def.DelayMinutes * 60f) * Config.TickRate);
        Register.Add(new SiteEvent(SiteEventKind.FlawFound, Tick, c, FlawGravity(c)));
        if (!PlayerDecides) Order(FlawOrder.Wedge, true);
    }

    /// <summary>L'assise la plus haute posée jusqu'ici, celle-ci comprise.</summary>
    private int TopCourse(int c)
    {
        int top = c;
        for (int k = 0; k < c; k++) if (Plan.Courses[k].Layer >= Plan.Courses[top].Layer) top = k;
        return top;
    }

    /// <summary>Assises que ce défaut supporte. Le sort de l'assise déplace la limite d'un tiers au plus : on l'évalue, on ne la connaît pas.</summary>
    private float Bears(int c, Monuments.MonumentDefinition.FlawsDef def) =>
        (Flaws[c] == FlawState.Wedged ? def.BearsWedged : def.BearsSilent)[FlawGravity(c)] * (0.7f + 0.6f * Fate(c, 10));

    /// <summary>Le défaut cède sous la charge : le parement se fend et l'assise du sommet penche.</summary>
    private void Open(int flaw, int top, Monuments.MonumentDefinition.FlawsDef def)
    {
        bool wedged = Flaws[flaw] == FlawState.Wedged;
        Flaws[flaw] = FlawState.Opened;
        foreach (int b in Corner(flaw, flaw, def.Rebuild[0])) { Blocks.Quality[b] = (byte)(Blocks.Quality[b] / 3); Blocks.Touch(b); }
        // Calé, il s'ouvre doucement ; tu, il surprend les hommes et fait pencher plus de pierres.
        int hurt = Hurt(Role.Mason, wedged ? (int)(Fate(flaw, 11) * 2f) : 1 + (int)(Fate(flaw, 11) * 3f));
        Loosen(Corner(top, flaw, def.Straighten[0] * (wedged ? 0.7f : 1f)), def.Straighten[1]);
        Register.Add(new SiteEvent(SiteEventKind.FlawOpened, Tick, flaw, hurt));
    }

    /// <summary>Part d'une assise la plus proche du coin où ce défaut s'enfonce.</summary>
    private List<int> Corner(int course, int flaw, float share)
    {
        var c = Plan.Courses[course];
        int corner = 1 + (int)(Fate(flaw, 12) * 3f); // jamais le coin nord-ouest, que la vue cache : le joueur doit voir la fissure
        int cx = corner % 2 == 0 ? c.X0 : c.X1 - 1, cy = corner < 2 ? c.Y0 : c.Y1 - 1;
        int from = Plan.CourseStart[course], count = Plan.CourseStart[course + 1] - from;
        return Enumerable.Range(from, count)
            .OrderBy(b => (Blocks.BX[b] - cx) * (Blocks.BX[b] - cx) + (Blocks.BY[b] - cy) * (Blocks.BY[b] - cy)).ThenBy(b => b)
            .Take(Math.Max(1, (int)(count * share))).ToList();
    }

    private void Loosen(List<int> blocks, float minutes)
    {
        foreach (int b in blocks)
        {
            if (!Blocks.IsInMonument(b) || BeingFinished(b)) continue;
            Blocks.Unplace(b);
            Site.OnRemoved(Blocks.BX[b], Blocks.BY[b], Blocks.Layer[b], Blocks.Course[b]);
            LooseBlocks.Add(b);
            _rework[b] = minutes * 60f;
        }
    }

    private bool BeingFinished(int b)
    {
        for (int i = 0; i < Workers.Count; i++) if (Workers.Role[i] == Role.Mason && Workers.Task[i] == b) return true;
        return false;
    }

    private void UpdateFlaws()
    {
        if (FlawAwaitsOrders && Tick >= _foremanTick) Order(FlawOrder.Wedge, true);
    }

    private void DiagnoseFlaws(List<string> into)
    {
        if (FlawAwaitsOrders) into.Insert(0, "Malfaçon : une assise s'enfonce. Aucune pierre ne monte avant ton ordre.");
        else if (_rework.Count > 0) into.Insert(0, $"Reprise de l'assise : {_rework.Count} bloc{(_rework.Count > 1 ? "s" : "")} à reposer.");
    }

    private void WriteFlaws(BinaryWriter w)
    {
        foreach (var f in Flaws) w.Write((byte)f);
        w.Write(_flawed); w.Write(_foremanTick);
        w.Write(_rework.Count);
        foreach (var (b, seconds) in _rework) { w.Write(b); w.Write(seconds); }
    }

    private void ReadFlaws(BinaryReader r)
    {
        for (int c = 0; c < Flaws.Length; c++) Flaws[c] = (FlawState)r.ReadByte();
        _flawed = r.ReadInt32(); _foremanTick = r.ReadInt64();
        for (int n = r.ReadInt32(); n > 0; n--) { int b = r.ReadInt32(); _rework[b] = r.ReadSingle(); }
    }
}
