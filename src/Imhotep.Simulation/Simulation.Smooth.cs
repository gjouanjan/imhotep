using Imhotep.Simulation.Agents;
using Imhotep.Simulation.World;

namespace Imhotep.Simulation;

/// <summary>
/// Pyramides à faces lisses : la rampe qui s'enroule autour du monument, et le ravalement. Une fois le sommet posé, les maçons
/// taillent le parement en biais en descendant, debout sur le gradin d'en dessous, pendant que la rampe disparaît sous eux.
/// </summary>
public sealed partial class Simulation
{
    private float PolishTime => Config.Monument.Techniques.PolishHours is > 0 and var hours ? SiteTime(hours * 3600) : 5f;
    /// <summary>Assises ravalées en même temps.</summary>
    private const int PolishDepth = 3;

    // ------------------------------------------------------------------ itinéraires

    /// <summary>Assise en cours (sa hauteur), ou la dernière.</summary>
    private int WorkLayer => Plan.Courses[Math.Min(Site.CurrentCourse, Plan.Courses.Count - 1)].Layer;

    /// <summary>Tronçon de la rampe enveloppante sous un point ; sur le monument, celui par où l'on y accède ; -1 = rampe frontale.</summary>
    private int WrapIndex(float x, float y)
    {
        var wrap = Plan.Wrap!;
        int bx = (int)MathF.Floor(x * 2f), by = (int)MathF.Floor(y * 2f), c = wrap.ColumnAt(bx, by);
        if (c >= 0 && wrap.Columns[c].Reach <= WorkLayer + 1) return c;
        // Le bord de l'assise précédente compte aussi : on peut encore s'y trouver quand la suivante commence.
        if (Site.CurrentCourse is > 0 and var k && k < Plan.Courses.Count && Plan.Courses[k - 1] is var below && bx >= below.X0 && bx < below.X1 && by >= below.Y0 && by < below.Y1) return TopColumn();
        return Plan.Courses[Math.Min(Site.CurrentCourse, Plan.Courses.Count - 1)].Covers(bx, by) || Site.AllPlaced && !OnFrontal(bx, by) ? TopColumn() : -1;
    }

    /// <summary>Tronçon le plus haut déjà bâti pour l'assise en cours : c'est par lui qu'on redescend.</summary>
    private int TopColumn()
    {
        int c = Plan.Wrap!.LastFor(WorkLayer);
        while (c >= 0 && !Site.WrapDone(c)) c--;
        return c;
    }

    private bool OnFrontal(int bx, int by) => bx < Plan.OriginBX + Plan.FrontalTop(0) / 2 && by >= Site.BandY0 && by < Site.BandY0 + Site.BandWidth;

    private (float x, float y) WrapPoint(int c, int lane)
    {
        var wrap = Plan.Wrap!;
        var col = wrap.Columns[c];
        float inward = wrap.LaneOffset * lane + wrap.Drift(c);
        return (col.X + col.InX * inward, col.Y + col.InY * inward);
    }

    private static readonly (float x, float y)[] Along = { (0f, 1f), (1f, 0f), (0f, -1f), (-1f, 0f) };

    /// <summary>
    /// Seuil de l'assise au bout du tronçon c : on quitte la rampe droit vers le cœur, jamais en biais par-dessus le vide.
    /// Ceux qui entrent passent devant, ceux qui sortent juste derrière : ils ne se croisent pas nez à nez.
    /// </summary>
    private (float x, float y) Doorstep(int c, int lane)
    {
        var col = Plan.Wrap!.Columns[c];
        float t = 0f;
        if (!IsCorner(c))
        {
            // Près d'un angle, l'assise s'arrête juste après la rampe : les deux passages reculent, sans quoi l'on entrerait par le vide.
            var k = Plan.Courses[Math.Min(Site.CurrentCourse, Plan.Courses.Count - 1)];
            float edge = col.Face switch { 0 => k.Y1 / 2f - col.Y, 1 => k.X1 / 2f - col.X, 2 => col.Y - k.Y0 / 2f, _ => col.X - k.X0 / 2f };
            t = MathF.Min(0.35f, edge - 0.3f);
            if (lane != UpLane) t -= 0.4f;
        }
        return (col.X + col.InX * 1.5f + Along[col.Face].x * t, col.Y + col.InY * 1.5f + Along[col.Face].y * t);
    }

    private bool OnWrap(float x, float y) => Plan.Wrap!.ColumnAt((int)MathF.Floor(x * 2f), (int)MathF.Floor(y * 2f)) is >= 0 and var c && Plan.Wrap.Columns[c].Reach <= WorkLayer + 1;

    /// <summary>Suit la rampe du tronçon p au tronçon q (-1 = palier de départ). On monte côté vide, on descend côté pyramide : les deux files ne se coupent pas en haut de la rampe frontale.</summary>
    private void FollowWrap(List<Leg> legs, int p, int q)
    {
        var wrap = Plan.Wrap!;
        void Landing(int lane) => legs.Add(Leg.To(wrap.LandingX + wrap.LaneOffset * lane, wrap.LandingY - wrap.LaneOffset * lane));
        void Point(int c, int lane) { var (x, y) = WrapPoint(c, lane); legs.Add(Leg.To(x, y)); }
        if (q > p)
        {
            if (p < 0) Landing(UpLane);
            for (int c = p + 1; c <= q; c++) if (wrap.Columns[c].Waypoint || c == q) Point(c, UpLane);
        }
        else
        {
            for (int c = p; c > q; c--) if (wrap.Columns[c].Waypoint || c == p) Point(c, -UpLane);
            if (q < 0) Landing(-UpLane);
        }
    }

    /// <summary>Itinéraire qui emprunte la rampe enveloppante ; faux s'il n'en a pas besoin.</summary>
    private bool GoAroundWrap(Movers m, int i, float tx, float ty, Station station, bool fromHigh, bool toHigh)
    {
        int p = fromHigh ? WrapIndex(m.X[i], m.Y[i]) : -1, q = toHigh ? WrapIndex(tx, ty) : -1;
        if (p < 0 && q < 0) return false;
        var legs = m.Legs[i];
        float up = Site.BandCenterY + Site.LaneOffset, down = Site.BandCenterY - Site.LaneOffset;
        if (!fromHigh)
        {
            legs.Add(Leg.Via(Station.RampFoot));
            legs.Add(Leg.To(Site.EntryCenterX + 0.8f, up));
        }
        if (p >= 0 && p != q && !OnWrap(m.X[i], m.Y[i])) legs.Add(Leg.To(Doorstep(p, -UpLane).x, Doorstep(p, -UpLane).y));
        if (p != q) FollowWrap(legs, p, q);
        if (q >= 0 && p != q && !OnWrap(tx, ty)) legs.Add(Leg.To(Doorstep(q, UpLane).x, Doorstep(q, UpLane).y));
        if (!toHigh)
        {
            legs.Add(Leg.To(Site.EntryCenterX + 0.8f, down));
            legs.Add(Leg.To(Site.EntryCenterX, Site.EntryCenterY));
            if (station != Station.None) legs.Add(Leg.Via(station));
        }
        legs.Add(Leg.To(tx, ty));
        return true;
    }

    private const int UpLane = -1;

    // ------------------------------------------------------------------ poste de déchargement

    /// <summary>
    /// Où un traîneau livre son bloc, et dans quel sens il y arrive. « Shared » : un seul poste, en haut d'une rampe, où l'on
    /// passe chacun son tour ; sinon l'assise est assez vaste pour que l'attelage aille jusqu'au bloc. « Column » : tronçon
    /// de la rampe enveloppante où il s'arrête, -1 ailleurs.
    /// </summary>
    private readonly record struct BerthSpot(float X, float Y, float Ux, float Uy, bool Shared, int Column)
    {
        /// <summary>Position d'un point par rapport au poste : le long de l'arrivée, puis vers la droite.</summary>
        public (float along, float right) Local(float x, float y) => ((x - X) * Ux + (y - Y) * Uy, (y - Y) * Ux - (x - X) * Uy);
        public (float x, float y) At(float along, float right) => (X + Ux * along - Uy * right, Y + Uy * along + Ux * right);
    }

    /// <summary>Largeur d'assise, en blocs, à partir de laquelle les attelages y circulent.</summary>
    private const int WideCourse = 16;
    /// <summary>Largeur de bande libre, en blocs, où un attelage peut contourner un noyau.</summary>
    private const int WideBand = 6;

    /// <summary>Distance que les attelages gardent avec le bord d'une assise, en tuiles.</summary>
    private const float EdgeGap = 0.9f;

    private readonly List<Leg> _detour = new();

    private BerthSpot SpotFor(int b)
    {
        var front = new BerthSpot(Site.BerthEdgeX() - 1.3f, Site.BandCenterY + Site.LaneOffset, 1f, 0f, true, -1);
        if (Plan.Wrap is not { } wrap || b < 0) return front;
        var course = Plan.Courses[Blocks.Course[b]];
        int last = wrap.LastFor(course.Layer);
        // Au-dessus de la rampe, ou sur une bande trop étroite autour d'un ancien projet, les maçons finissent le trajet.
        if (last < 0 && (course.Layer > Plan.FrontalTop(course.Stage) || course.HasHole && course.HX0 - course.X0 < WideBand)) return front;
        if (course.X1 - course.X0 >= WideCourse)
        {
            var (ex, ey) = last < 0 ? (Site.PlatformEdgeX() + EdgeGap, front.Y) : Doorstep(last, UpLane);
            // L'attelage ne longe pas le bord : pour le parement, il s'arrête en deçà et le maçon pousse le bloc jusqu'à sa place.
            var (tx, ty) = BlockTarget(Blocks, b);
            tx = Math.Clamp(tx, course.X0 / 2f + EdgeGap, course.X1 / 2f - EdgeGap);
            ty = Math.Clamp(ty, course.Y0 / 2f + EdgeGap, course.Y1 / 2f - EdgeGap);
            // La butte de roche des premières assises se contourne : le poste est sur la dernière ligne droite.
            _detour.Clear();
            WalkAround(_detour, ex, ey, tx, ty);
            if (_detour.Count > 1) (ex, ey) = (_detour[^2].X, _detour[^2].Y);
            // Trop près de l'entrée pour que l'attelage tienne : il s'avance tout droit, et le maçon ramène le bloc.
            float reach = 2f * LongestRope + 1.6f;
            if (_detour.Count <= 1 && Distance(ex, ey, tx, ty) < reach)
            {
                var (nx, ny) = last < 0 ? (1f, 0f) : (wrap.Columns[last].InX, (float)wrap.Columns[last].InY);
                float n = MathF.Sqrt(nx * nx + ny * ny), into = LongestRope + 0.6f;
                return new BerthSpot(ex + nx / n * into, ey + ny / n * into, nx / n, ny / n, false, -1);
            }
            float dx = tx - ex, dy = ty - ey, d = MathF.Max(0.01f, MathF.Sqrt(dx * dx + dy * dy)), stop = MathF.Max(0.6f, d - LongestRope - 1f);
            return new BerthSpot(ex + dx / d * stop, ey + dy / d * stop, dx / d, dy / d, false, -1);
        }
        // Il faut une ligne droite devant le traîneau, pour ses haleurs ; à défaut, on décharge en haut de la rampe frontale.
        int room = (int)MathF.Ceiling((LongestRope + 0.3f) * 2f);
        for (int c = last - room; c >= 0; c--)
        {
            bool straight = true;
            for (int k = c; k <= c + room && straight; k++) straight = wrap.Columns[k].Face == wrap.Columns[c].Face && !IsCorner(k);
            if (!straight) continue;
            var (x, y) = WrapPoint(c, UpLane);
            var (ux, uy) = wrap.Columns[c].Face switch { 0 => (0f, 1f), 1 => (1f, 0f), 2 => (0f, -1f), _ => (-1f, 0f) };
            return new BerthSpot(x, y, ux, uy, true, c);
        }
        return front;
    }

    private bool IsCorner(int c) => Plan.Wrap!.Columns[c] is { InX: not 0, InY: not 0 };

    /// <summary>De la rampe frontale au poste où l'attelage livre son bloc.</summary>
    private void ClimbWrap(int s, List<Leg> legs)
    {
        if (Plan.Wrap is not { } wrap || Sledges.Block[s] is not (>= 0 and var b)) return;
        var spot = SpotFor(b);
        int last = wrap.LastFor(Plan.Courses[Blocks.Course[b]].Layer);
        if (spot.Shared) last = spot.Column;
        if (last >= 0)
        {
            FollowWrap(legs, -1, last);
            if (!spot.Shared) legs.Add(Leg.To(Doorstep(last, UpLane).x, Doorstep(last, UpLane).y));
        }
        else if (!spot.Shared) legs.Add(Leg.To(Site.PlatformEdgeX() + EdgeGap, Site.BandCenterY + Site.LaneOffset));
        if (!spot.Shared) for (int k = 0; k + 1 < _detour.Count; k++) legs.Add(_detour[k]);
    }

    /// <summary>De l'endroit où se trouve l'attelage jusqu'en haut de la rampe frontale, par la voie descendante.</summary>
    private void DescendWrap(int s, List<Leg> legs)
    {
        if (Plan.Wrap == null) return;
        float x = Sledges.X[s], y = Sledges.Y[s], edge = Site.PlatformEdgeX();
        if (Plan.Wrap.Columns.Count == 0 && x < Site.BerthEdgeX() - 0.9f) return; // resté en haut de la rampe : il n'a qu'à redescendre
        int c = WrapIndex(x, y);
        if (c >= 0)
        {
            // Les dernières pierres posées dépassent d'une assise : on ne rejoint la rampe que par son extrémité.
            if (!OnWrap(x, y)) WalkAround(legs, x, y, Doorstep(c, -UpLane).x, Doorstep(c, -UpLane).y);
            FollowWrap(legs, c, -1);
        }
        else if (x > edge || x > edge - 2f && MathF.Abs(Sledges.LeadY[s] - Site.BandCenterY + Site.LaneOffset) > 0.35f) // l'assise a pu changer entre-temps
        {
// On se présente droit devant la rampe, du côté de ceux qui descendent, sans couper la file qui monte.
            float down = Site.BandCenterY - Site.LaneOffset, lx = Sledges.LeadX[s], ly = Sledges.LeadY[s];
            if (lx > edge + 1.8f || MathF.Abs(ly - down) > 0.4f) WalkAround(legs, x, y, edge + 1.5f, down);
            legs.Add(Leg.To(edge, Site.BandCenterY - Site.LaneOffset));
        }
    }

    private int _routedCourse = -1;

    /// <summary>L'assise vient de changer : l'entrée aussi. Ceux qui sont encore en haut reprennent leur chemin par la nouvelle.</summary>
    private void RerouteFromTop()
    {
        if (Plan.Wrap == null || Site.CurrentCourse == _routedCourse) return;
        bool first = _routedCourse < 0;
        _routedCourse = Site.CurrentCourse;
        if (first || Site.CurrentCourse == 0) return;
        var c = Plan.Courses[Site.CurrentCourse - 1];
        var sl = Sledges;
        for (int s = 0; s < sl.Count; s++)
        {
            if (!sl.HasRoute(s) || sl.Block[s] >= 0 && sl.State[s] != SledgeState.ToPickup) continue;
            float x = sl.X[s] * 2f, y = sl.Y[s] * 2f;
            if (x < c.X0 || x >= c.X1 || y < c.Y0 || y >= c.Y1) continue;
            var goal = sl.Legs[s][^1];
            Drive(s, goal.X, goal.Y);
        }
    }

    /// <summary>Chemin du bloc poussé par le maçon, du poste jusqu'à sa place.</summary>
    private void PushPath(List<Leg> legs, in BerthSpot spot, int b, float x, float y)
    {
        var (tx, ty) = BlockTarget(Blocks, b);
        if (spot.Column >= 0)
        {
            int last = Plan.Wrap!.LastFor(Plan.Courses[Blocks.Course[b]].Layer);
            FollowWrap(legs, spot.Column, last);
            (x, y) = Doorstep(last, UpLane);
            legs.Add(Leg.To(x, y));
        }
        else if (spot.Shared)
        {
            float edge = Site.PlatformEdgeX();
            legs.Add(Leg.To(edge, y));
            WalkAround(legs, edge, y, tx, ty);
            return;
        }
        WalkAround(legs, x, y, tx, ty);
    }

    /// <summary>Gradin déjà fermé, sous l'assise en cours : un attelage n'y descend pas, il ne passe que par les rampes.</summary>
    private bool OverEdge(float x, float y)
    {
        if (Plan.Wrap == null || Site.CurrentCourse == 0) return false;
        int bx = (int)MathF.Floor(x * 2f), by = (int)MathF.Floor(y * 2f);
        var c = Plan.Courses[Math.Min(Site.CurrentCourse, Plan.Courses.Count) - 1];
        if (c.Stage != Site.CurrentStage) return false; // l'agrandissement repart du sol
        if (bx >= c.X0 && bx < c.X1 && by >= c.Y0 && by < c.Y1) return false;
        if (bx < Plan.OriginBX || OnWrapWay(x, y) || bx < c.X0 && by >= Site.BandY0 && by < Site.BandY0 + Site.BandWidth) return false;
        // Dans les virages, la rampe affleure le gradin : on peut y poser le pied.
        float h = Site.SurfaceHeight(x, y);
        for (int k = 0; k < 9; k++)
        {
            float nx = x + (k % 3 - 1) * 0.5f, ny = y + (k / 3 - 1) * 0.5f;
            if (OnWrapWay(nx, ny) && MathF.Abs(Site.SurfaceHeight(nx, ny) - h) < 0.6f) return false;
        }
        return true;
    }

    private bool OnWrapWay(float x, float y) =>
        Plan.Wrap is { } wrap && wrap.ColumnAt((int)MathF.Floor(x * 2f), (int)MathF.Floor(y * 2f)) is >= 0 and var c && Site.WrapLoad[c] > 0 && wrap.Columns[c].Reach <= WorkLayer + 1;

    // ------------------------------------------------------------------ remblai

    /// <summary>Un remblayeur travaille depuis le tronçon précédent, déjà solide.</summary>
    private (float x, float y) WrapSpot(int c)
    {
        var wrap = Plan.Wrap!;
        return c == 0 ? (wrap.LandingX, wrap.LandingY) : (wrap.Columns[c - 1].X, wrap.Columns[c - 1].Y);
    }

    /// <summary>Prochain tronçon à élever ; la rampe ne dépasse l'assise en cours qu'une fois celle-ci livrée. -1 si elle est à hauteur.</summary>
    private int ChooseWrapColumn(int course)
    {
        if (Plan.Wrap is not { } wrap || course >= Plan.Courses.Count) return -1;
        int layer = Plan.Courses[course].Layer, reach = layer + (Site.CourseDelivered ? 1 : 0);
        for (int c = 0; c < wrap.Columns.Count && wrap.Columns[c].Reach <= reach; c++)
        {
            if (course + 1 < Plan.Courses.Count && wrap.Columns[c].Reach > layer && MissingSkillFor(course + 1) >= 0) return -1;
            int deficit = wrap.Columns[c].Need - Site.WrapLoad[c];
            if (deficit > Site.RampAssigned[Site.RampColumns + c]) return Site.RampColumns + c;
        }
        return -1;
    }

    /// <summary>Tronçon à démonter : le plus haut, une fois le parement voisin taillé.</summary>
    private int ChooseWrapRemoval()
    {
        var wrap = Plan.Wrap!;
        for (int c = wrap.Columns.Count - 1; c >= 0; c--)
        {
            if (Site.WrapLoad[c] == 0) continue;
            if (Polishing && !PolishedFrom(wrap.Columns[c].Top)) return -1;
            if (Site.WrapLoad[c] > Site.RampAssigned[Site.RampColumns + c]) return Site.RampColumns + c;
        }
        return -1;
    }

    private void TipOnWrap(int i, int c)
    {
        if (c > 0 && !Site.WrapDone(c - 1) && !Site.RampRemoval) { Workers.Timer[i] = 0.5f; return; } // le tronçon d'avant n'est pas fini
        if (!Site.RampRemoval && !Site.WrapDone(c))
        {
            Workers.Carry[i] = -1;
            Skills?.Observe("panier_verse");
            Site.WrapLoad[c]++;
            Site.RampVersion++;
        }
        Site.RampAssigned[Site.RampColumns + c]--;
        BecomeIdle(i);
    }

    private void DigFromWrap(int i, int c)
    {
        if (c + 1 < Site.WrapLoad.Length && Site.WrapLoad[c + 1] > 0) { Workers.Timer[i] = 0.5f; return; }
        Site.RampAssigned[Site.RampColumns + c]--;
        Workers.Task[i] = -1;
        if (Site.WrapLoad[c] == 0) { BecomeIdle(i); return; }
        Site.WrapLoad[c]--;
        Site.RampVersion++;
        Workers.Carry[i] = -2;
        Workers.State[i] = WorkerState.ToHeapReturn;
        GoTo(Workers, i, HeapSpot(i).x, HeapSpot(i).y, Station.Heap);
    }

    // ------------------------------------------------------------------ ravalement

    private List<int>[]? _casing;
    private int _polishLayer;

    private List<int>[] Casing
    {
        get
        {
            if (_casing != null) return _casing;
            _casing = Enumerable.Range(0, Plan.Layers).Select(_ => new List<int>()).ToArray();
            for (int b = 0; b < Blocks.Count; b++) if (Blocks.Casing[b]) _casing[Blocks.Layer[b]].Add(b);
            _polishLayer = Plan.Layers - 1;
            return _casing;
        }
    }

    /// <summary>Plus haute assise dont le parement n'est pas entièrement taillé ; -1 quand tout est lisse.</summary>
    public int PolishLayer
    {
        get
        {
            if (Told) return _dressed >= _skin.Length ? -1 : Blocks.Layer[_skin[_dressed]]; // le récit peut revenir en arrière
            var casing = Casing;
            while (_polishLayer >= 0 && casing[_polishLayer].All(b => Blocks.State[b] == BlockState.Finished)) _polishLayer--;
            return _polishLayer;
        }
    }

    /// <summary>Toutes les pierres sont posées et le parement reste à tailler, du sommet vers la base.</summary>
    public bool Polishing => Config.Monument.Smooth && Site.AllPlaced && PolishLayer >= 0;

    /// <summary>
    /// Assises entourées d'un échafaudage léger, bornes comprises (from > to : aucune) : celles que la rampe n'atteint plus, montées au
    /// levier, puis celles où les maçons taillent le parement.
    /// </summary>
    public (int From, int To) Scaffolding
    {
        get
        {
            if (!Config.Monument.Smooth || Plan.Wrap is not { } wrap) return (0, -1);
            // Par gradins entiers : les perches s'appuient sur la dernière pierre du gradin d'en dessous.
            if (Polishing) return (Plan.StepAround(PolishLayer - PolishDepth + 1).From, Plan.StepAround(PolishLayer + 1).To);
            if (Site.AllPlaced || Site.CurrentStage < Plan.Stages.Count - 1) return (0, -1);
            return (wrap.Columns.Count == 0 ? Plan.FrontalTop(Site.CurrentStage) + 1 : wrap.Columns.Max(c => c.Top), Plan.Courses[Site.CurrentCourse].Layer);
        }
    }

    private bool PolishedFrom(int layer) => PolishLayer < layer;

    /// <summary>Direction de l'extérieur pour un bloc de parement ; dans un angle, l'une ou l'autre face.</summary>
    private (int x, int y) Outward(int b)
    {
        var c = Plan.Courses[Blocks.Course[b]];
        int bx = Blocks.BX[b], by = Blocks.BY[b];
        int x = bx == c.X0 ? -1 : bx == c.X1 - 1 ? 1 : 0, y = by == c.Y0 ? -1 : by == c.Y1 - 1 ? 1 : 0;
        return x != 0 && y != 0 ? b % 2 == 0 ? (x, 0) : (0, y) : (x, y);
    }

    private bool Reachable(int b)
    {
        int bx = Blocks.BX[b], by = Blocks.BY[b], layer = Blocks.Layer[b];
        var (ox, oy) = Outward(b);
        return !Site.RampCovers(bx, by, layer + 1) && !Site.RampCovers(bx + ox, by + oy, layer);
    }

    private void DispatchPolishers(List<int> pool)
    {
        int top = PolishLayer;
        for (int layer = top; layer >= 0 && layer > top - PolishDepth; layer--)
            foreach (int b in GraniteFaceHeld(layer) ? new List<int>() : Casing[layer])
            {
                if (pool.Count == 0) return;
                if (Blocks.State[b] != BlockState.Placed || Blocks.Holder[b] != -1 || !Reachable(b)) continue;
                var (x, y) = BlockTarget(Blocks, b);
                var (ox, oy) = Outward(b);
                int i = TakeNearest(pool, x, y);
                Blocks.Holder[b] = i;
                Workers.Task[i] = b;
                Workers.State[i] = WorkerState.ToBlock;
                GoToLedge(i, Plan.Courses[Blocks.Course[b]], x + ox * LedgeGap, y + oy * LedgeGap);
            }
    }

    /// <summary>Distance entre le milieu d'un bloc de parement et l'homme qui le taille, en tuiles.</summary>
    private const float LedgeGap = 0.42f;

    /// <summary>Rejoint le gradin au pied d'une assise, en longeant la pyramide au lieu de la traverser.</summary>
    private void GoToLedge(int i, Monuments.Course c, float tx, float ty)
    {
        var w = Workers;
        w.ClearRoute(i);
        var legs = w.Legs[i];
        float x = w.X[i], y = w.Y[i];
        const float gap = LedgeGap - 0.25f;
        float x0 = c.X0 / 2f - gap, y0 = c.Y0 / 2f - gap, x1 = c.X1 / 2f + gap, y1 = c.Y1 / 2f + gap;
        bool near = x > x0 - 4 && x < x1 + 4 && y > y0 - 4 && y < y1 + 4;
        if (!near)
        {
            legs.Add(Leg.Via(Station.RampFoot));
            (x, y) = (Site.EntryCenterX, Site.EntryCenterY);
        }
        // Contour du gradin, parcouru dans le sens le plus court entre les deux points ramenés sur ce contour.
        float width = x1 - x0, depth = y1 - y0, around = 2 * (width + depth);
        float Along(float px, float py)
        {
            float cx = Math.Clamp(px, x0, x1), cy = Math.Clamp(py, y0, y1);
            float n = cy - y0, s = y1 - cy, o = cx - x0, e = x1 - cx, min = MathF.Min(MathF.Min(n, s), MathF.Min(o, e));
            return min == n ? cx - x0 : min == e ? width + cy - y0 : min == s ? width + depth + x1 - cx : 2 * width + depth + y1 - cy;
        }
        (float x, float y) At(float s)
        {
            s = (s % around + around) % around;
            if (s < width) return (x0 + s, y0);
            if ((s -= width) < depth) return (x1, y0 + s);
            if ((s -= depth) < width) return (x1 - s, y1);
            return (x0, y1 - (s - width));
        }
        float from = Along(x, y), to = Along(tx, ty), d = ((to - from) % around + around) % around;
        bool forward = d <= around / 2;
        if (!forward) d = around - d;
        var start = At(from);
        legs.Add(Leg.To(start.x, start.y));
        // Les angles rencontrés en chemin.
        var corners = new[] { 0f, width, width + depth, 2 * width + depth };
        foreach (var (cs, dist) in corners.Select(s => (s, dist: (((forward ? s - from : from - s) % around) + around) % around)).Where(k => k.dist > 0 && k.dist < d).OrderBy(k => k.dist))
            legs.Add(Leg.To(At(cs).x, At(cs).y));
        legs.Add(Leg.To(tx, ty));
    }
}
