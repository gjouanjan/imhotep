using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Core;
using Imhotep.Simulation.Monuments;

namespace Imhotep.Simulation;

/// <summary>Ordre du joueur quand le sol donne des signes de faiblesse.</summary>
public enum SlopeOrder : byte { Soften = 0, Keep = 1, Shore = 2 }

/// <summary>
/// Le changement de pente (« faces » du monument). Une fois atteinte chaque assise de contrôle, plus aucune pierre ne monte avant
/// un ordre : adoucir la pente, la garder, ou étayer puis la garder. Adoucie, la pyramide est plus basse et demande moins de
/// pierre. Gardée, elle monte plus haut, mais chaque assise de plus peut faire céder le sol : le sommet penche et se redresse
/// bloc à bloc. Le sort de chaque assise est fixé par la graine.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>Incrémenté quand le plan change : le rendu et la coupe se refont alors.</summary>
    public int PlanVersion { get; private set; }

    private FacesDef? Faces => Config.Monument.Faces;

    /// <summary>Le chantier attend l'ordre du joueur sur la pente. Aucune pierre ne monte d'ici là.</summary>
    public bool SlopeAwaitsOrders => Faces is { Decided: false, Bend: > 0 } f && !Site.AllPlaced && Site.CurrentStage == Plan.Stages.Count - 1 && Plan.Courses[Site.CurrentCourse].Layer >= f.Bend;

    /// <summary>Assises qu'il restera à poser, et blocs, si le coude est à cette hauteur (0 : pente gardée jusqu'en haut).</summary>
    public (int Courses, int Blocks) SlopeForecast(int bend)
    {
        var f = Faces!;
        int width = Config.Monument.Base.Width, all = f.CoursesFor(width, bend), blocks = 0, from = Site.AllPlaced ? all : Plan.Courses[Site.CurrentCourse].Layer;
        for (int k = from; k < all; k++) { int side = width - 2 * (f.RecessAt(k, bend) / FacesDef.Unit); blocks += side * side; }
        return (all, blocks);
    }

    /// <summary>Chance qu'un tassement suive chaque assise montée en pente raide, étayée ou non.</summary>
    public float SettlingChance(bool shored) => Faces is { } f ? f.Risk * (shored ? f.ShoredFactor : 1f) : 0f;

    /// <summary>Tassements survenus depuis le début du chantier.</summary>
    public int Settlings => Register.Count(e => e.Kind == SiteEventKind.Settled);

    /// <summary>Blocs que les maçons doivent reprendre pour étayer les chambres et recaler l'assise du sommet.</summary>
    public int ShoringBlocks => Faces is { } f && Site.CurrentCourse > 0 ? Math.Max(1, (int)(Plan.Courses[Site.CurrentCourse - 1].Count * f.Shoring[0])) : 0;

    public bool OrderSlope(SlopeOrder order)
    {
        if (!SlopeAwaitsOrders || Faces is not { } f || order == SlopeOrder.Shore && f.Shored) return false;
        int layer = f.Bend;
        if (order == SlopeOrder.Soften) f.Decided = true;
        else
        {
            int next = f.Checks.IndexOf(layer) + 1;
            f.Bend = next < f.Checks.Count ? f.Checks[next] : 0;
            f.Decided = f.Bend == 0;
            Rearrange();
        }
        Register.Add(new SiteEvent(SiteEventKind.SlopeOrdered, Tick, layer, (int)order));
        if (order != SlopeOrder.Shore) return true;
        f.Shored = true;
        int top = Site.CurrentCourse - 1;
        Loosen(Corner(top, top, f.Shoring[0]), f.Shoring[1]);
        return true;
    }

    /// <summary>Le coude a bougé : tout ce qui est au-dessus de l'assise en cours se recalcule, sans toucher à une pierre posée ou en route.</summary>
    private void Rearrange()
    {
        Config.Monument.ArrangeFaces();
        int course = Plan.Rearrange(), from = Plan.CourseStart[course];
        // Le poids des nouvelles pierres ne dépend que de la partie, pas du moment de l'ordre.
        Plan.Reshape(Blocks, from, new Rng(Config.Seed ^ (uint)(Faces!.Bend * 7919 + 1)));
        Site.OnRearranged();
        if (_flaws != null) Array.Resize(ref _flaws, Plan.Courses.Count);
        (_nextQuarryBlock, _nextBoatBlock) = (Math.Min(_nextQuarryBlock, from), Math.Min(_nextBoatBlock, from));
        _casing = null;
        PlanVersion++;
    }

    private void UpdateSlope()
    {
        // Sans joueur, l'histoire suit son cours : la pente s'adoucit au premier contrôle.
        if (!PlayerDecides && SlopeAwaitsOrders) OrderSlope(SlopeOrder.Soften);
    }

    /// <summary>Monument déjà bâti au-delà du contrôle (mesures, captures) : la question ne se pose plus.</summary>
    private void SkipSlope()
    {
        if (Faces is { } f && SlopeAwaitsOrders && (Site.AllPlaced || Plan.Courses[Site.CurrentCourse].Layer > f.Bend || Site.PlacedPerCourse[Site.CurrentCourse] > 0)) f.Decided = true;
    }

    /// <summary>Une assise de pente raide s'achève au-dessus du premier contrôle : le sol peut céder. Vrai si le sommet penche.</summary>
    private bool Settle(int c)
    {
        if (Faces is not { Checks.Count: > 0 } f || Site.AllPlaced) return false;
        var course = Plan.Courses[c];
        if (course.Stage != Plan.Stages.Count - 1 || course.Layer < f.Checks[0] || f.Bend > 0 && course.Layer >= f.Bend) return false;
        if (Fate(c, 20) >= SettlingChance(f.Shored) || Register.Any(e => e.Kind == SiteEventKind.Settled && e.A == c)) return false;
        // Une assise du bas se fend au coin qui s'enfonce, et celle du sommet penche du même côté.
        int low = Plan.Stages[^1][2 + (int)(Fate(c, 21) * (f.Checks[0] - 4))].Index;
        foreach (int b in Corner(low, c, 0.03f)) { Blocks.Quality[b] = (byte)(Blocks.Quality[b] / 3); Blocks.Touch(b); }
        int hurt = Hurt(Role.Mason, (int)(Fate(c, 22) * (f.Shored ? 2f : 4f)));
        Loosen(Corner(c, c, f.Tilt[0]), f.Tilt[1]);
        Register.Add(new SiteEvent(SiteEventKind.Settled, Tick, c, hurt));
        return true;
    }

    /// <summary>Au-dessus de la rampe, un bloc se lève de gradin en gradin : bien plus lent que de le pousser à plat.</summary>
    private float Leverage(int b)
    {
        if (Plan.Wrap is not { Columns.Count: 0 }) return 1f;
        var c = Plan.Courses[Blocks.Course[b]];
        return 1f + Math.Max(0, c.Layer - Plan.FrontalTop(c.Stage));
    }
}
