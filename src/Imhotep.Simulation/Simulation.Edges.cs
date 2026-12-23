using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Monuments;
using Imhotep.Simulation.World;

namespace Imhotep.Simulation;

/// <summary>Ordre du joueur quand les angles ne visent plus le même sommet.</summary>
public enum EdgeOrder : byte { Redo = 0, Turn = 1, Leave = 2 }

/// <summary>
/// Les quatre arêtes (« aretes » du monument). Chaque assise achevée tourne d'un rien ; l'écart s'additionne et ne se voit qu'en visant
/// les angles. À chaque contrôle, plus aucune pierre ne monte avant un ordre. Une assise ne rattrape qu'un petit écart, et tourner les
/// faces demande des assises devant soi : ce que l'on laisse en bas ne se corrige plus en haut. La dérive est fixée par la graine.
/// </summary>
public sealed partial class Simulation
{
    private float _edgeMiss;
    /// <summary>Assises déjà mesurées, assises qui tournent encore, et contrôle en attente (hauteur, ou 0).</summary>
    private int _edgeLayer, _turning, _edgeCheck;
    private long _edgeTick;

    public bool HasEdges => Config.Monument.Edges != null;
    /// <summary>Écart actuel des arêtes, en centimètres au bout des faces de la base.</summary>
    public float EdgeMiss => Math.Abs(_edgeMiss);
    /// <summary>Un contrôle attend l'ordre du joueur : aucune pierre ne monte d'ici là.</summary>
    public bool EdgesAwaitOrders => _edgeCheck > 0;
    /// <summary>Hauteur du contrôle en attente, en assises posées, ou 0.</summary>
    public int EdgeCheck => _edgeCheck;
    /// <summary>Assises qu'il reste à faire tourner.</summary>
    public int CoursesToTurn => _turning;
    /// <summary>Assises entre ce contrôle et le suivant, ou le sommet.</summary>
    public int CoursesToNextSight => (Config.Monument.Edges!.Checks.Find(c => c > _edgeLayer) is > 0 and var next ? next : Plan.Layers) - _edgeLayer;
    public double EdgeForemanDecidesIn => EdgesAwaitOrders ? Math.Max(0, _edgeTick - Tick) / (double)Config.TickRate * RealTimeRatio : 0;

    /// <summary>Écart qu'il resterait juste après cet ordre, avant la dérive des assises à venir.</summary>
    public float EdgeMissAfter(EdgeOrder order)
    {
        var def = Config.Monument.Edges!;
        return order switch
        {
            EdgeOrder.Redo => Math.Max(0, EdgeMiss - def.RedoMost),
            EdgeOrder.Turn => Math.Max(0, EdgeMiss - def.TurnPerCourse * Math.Min(def.TurnCourses, Plan.Layers - _edgeLayer)),
            _ => EdgeMiss,
        };
    }

    /// <summary>Blocs que les maçons doivent reprendre pour redresser les angles de l'assise du sommet.</summary>
    public int EdgeBlocks => EdgesAwaitOrders ? CornerStones().Count : 0;
    /// <summary>Minutes de chantier que cette reprise demande, si tous les maçons s'y mettent.</summary>
    public float EdgeMinutes => MathF.Ceiling(EdgeBlocks / (float)Math.Max(1, CountRole(Role.Mason) * (PhyleCount - RestingPhyles) / PhyleCount)) * Config.Monument.Edges!.Redo[1];

    public bool OrderEdges(EdgeOrder order) => OrderEdges(order, false);

    private bool OrderEdges(EdgeOrder order, bool foreman)
    {
        if (!EdgesAwaitOrders) return false;
        var def = Config.Monument.Edges!;
        var stones = CornerStones();
        _edgeCheck = 0;
        Register.Add(new SiteEvent(SiteEventKind.EdgesOrdered, Tick, _edgeLayer - 1, (int)order + (foreman ? ByForeman : 0)));
        _turning = order == EdgeOrder.Turn ? def.TurnCourses : 0;
        if (order != EdgeOrder.Redo) return true;
        _edgeMiss = Math.Sign(_edgeMiss) * EdgeMissAfter(EdgeOrder.Redo);
        Loosen(stones, def.Redo[1]);
        return true;
    }

    /// <summary>Les pierres des quatre angles de la dernière assise posée.</summary>
    private List<int> CornerStones()
    {
        var c = Plan.Courses[_edgeLayer - 1];
        int from = Plan.CourseStart[c.Index], count = Plan.CourseStart[c.Index + 1] - from;
        int Away(int b)
        {
            int dx = Math.Min(Blocks.BX[b] - c.X0, c.X1 - 1 - Blocks.BX[b]), dy = Math.Min(Blocks.BY[b] - c.Y0, c.Y1 - 1 - Blocks.BY[b]);
            return dx * dx + dy * dy;
        }
        return Enumerable.Range(from, count).OrderBy(Away).ThenBy(b => b).Take(Math.Max(4, (int)(count * Config.Monument.Edges!.Redo[0]))).ToList();
    }

    /// <summary>Soin supplémentaire que demande une pierre de parement pendant que les faces tournent : 1 = aucun.</summary>
    private float EdgeCare(int b) => _turning > 0 && Blocks.Casing[b] && !_rework.ContainsKey(b) ? Config.Monument.Edges!.TurnSlowness : 1f;

    /// <summary>Une assise vient de s'achever : sa dérive s'ajoute, puis l'on vise les angles si c'est la hauteur d'un contrôle.</summary>
    private void MeasureEdges(int course)
    {
        // Une assise reprise se referme une seconde fois : elle a déjà été mesurée.
        if (Config.Monument.Edges is not { } def || Plan.Courses[course].Layer != _edgeLayer) return;
        _edgeLayer++;
        if (_turning > 0)
        {
            _edgeMiss = Math.Sign(_edgeMiss) * Math.Max(0, EdgeMiss - def.TurnPerCourse);
            _turning--;
        }
        bool sharp = def.Skill.Length > 0 && Skills != null && Skills.Catalogue.IndexOf(def.Skill) is >= 0 and var k && Skills.Has(k);
        _edgeMiss += EdgeSide * float.Lerp(def.Drift[0], def.Drift[1], Fate(course, 31)) * (1f + def.TiredDrift * AverageFatigue) * (sharp ? def.SkilledDrift : 1f);
        if (Site.AllPlaced || !def.Checks.Contains(_edgeLayer) || EdgeMiss < def.Least) return;
        _edgeCheck = _edgeLayer;
        _edgeTick = Tick + (long)(SiteTime(def.DelayMinutes * 60f) * Config.TickRate);
    }

    /// <summary>Sens dans lequel ce chantier tourne : 1 dans le sens du soleil, -1 dans l'autre.</summary>
    public int EdgeSide => Fate(0, 30) < 0.5f ? 1 : -1;

    private void UpdateEdges()
    {
        // Sans joueur, l'histoire suit son cours : les faces tournent en montant, comme Petrie l'a mesuré.
        if (EdgesAwaitOrders && (!PlayerDecides || Tick >= _edgeTick)) OrderEdges(EdgeOrder.Turn, PlayerDecides);
    }

    /// <summary>Monument déjà en partie bâti (mesures, captures) : l'écart est celui de Petrie, et les contrôles d'en dessous sont passés.</summary>
    private void SkipEdges()
    {
        if (!HasEdges || Site.CurrentCourse == 0) return;
        _edgeLayer = Site.CurrentCourse;
        _edgeMiss = EdgeSide * Math.Min(5f, _edgeLayer * 0.4f);
    }

    /// <summary>Le plateau penche : au nord et à l'ouest, la base est taillée dans la roche, et une paroi reste derrière elle.</summary>
    private void CutTerrace()
    {
        if (Config.Monument.Groundwork?.Terrace is not { } t) return;
        int x0 = Plan.TileX0 - t.Gap, y0 = Plan.TileY0 - t.Gap;
        Grid.Fill(x0, y0, Plan.TileX0 + Plan.TileW, y0, Grid.Surface, Terrain.Rock);
        Grid.Fill(x0, y0, x0, Site.CorridorTiles.Y0 - 4, Grid.Surface, Terrain.Rock); // la rampe et ses abords restent libres
    }

    private void DiagnoseEdges(List<string> into)
    {
        if (EdgesAwaitOrders) into.Insert(0, "Les arêtes dévient : aucune pierre ne monte avant ton ordre (M).");
        else if (_turning > 0) into.Add($"Les faces tournent d'un rien : encore {_turning} assise{(_turning > 1 ? "s" : "")}, posées plus lentement au bord.");
    }

    private void WriteEdges(BinaryWriter w)
    {
        w.Write(_edgeMiss); w.Write(_edgeLayer); w.Write(_turning); w.Write(_edgeCheck); w.Write(_edgeTick);
    }

    private void ReadEdges(BinaryReader r) => (_edgeMiss, _edgeLayer, _turning, _edgeCheck, _edgeTick) = (r.ReadSingle(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt64());
}
