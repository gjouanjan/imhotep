using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Construction;
using Imhotep.Simulation.Monuments;
using Imhotep.Simulation.World;

namespace Imhotep.Simulation;

/// <summary>
/// Conduite des attelages. Ce sont les haleurs qui suivent l'itinéraire ; le traîneau vient derrière, tiré par la corde
/// tendue, comme une remorque. Il ne pivote donc jamais sur place et personne ne glisse de côté.
///
/// Circulation : on se croise en tenant chacun sa voie, on suit celui qui précède, on contourne un attelage arrêté.
/// Deux attelages n'occupent jamais la même place, sauf en dernier recours, quand un carrefour est bloqué depuis longtemps.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>Taille d'un corps par rapport aux grands personnages de départ : 0,1874 à l'échelle réelle (1,70 m, bloc de 5,007 m).</summary>
    public float Body { get; private set; } = 1f;
    private static float BodyFor(MonumentDefinition m) => m.BlockMeters is { } side ? 0.9384f / side : 1f;

    private float ShortRope => 1.15f * Body;     // du milieu du traîneau aux haleurs les plus proches, en tuiles
    private float RowGap => 0.45f * Body;        // d'un rang de haleurs au suivant
    private float CrewSide => 0.19f * Body;      // écart des haleurs à l'axe de la corde
    private float LeadLead => 0.74f * Body;      // distances minimales entre deux attelages
    private float LeadSledge => 0.78f * Body;
    private float SledgeSledge => 0.9f * Body;
    private float OwnSledge => 0.55f * Body;
    private int CrewRows(int s) => (Sledges.Size[s] + 1) / 2;
    /// <summary>Longueur de la corde tendue de l'attelage s, du milieu du traîneau aux haleurs de tête, en tuiles.</summary>
    public float RopeLength(int s) => ShortRope + RowGap * (CrewRows(s) - 1);
    private const float LaneShift = 0.5f;        // chaque sens roule de son côté de la piste
    /// <summary>Corde du plus grand attelage : c'est elle qui fixe la place à prévoir.</summary>
    private float LongestRope => ShortRope + RowGap * ((Sledges.CrewSize + 1) / 2 - 1);
    private const float TurnRate = 5f;           // radians par seconde
    private const float Patience = 2.5f, LastResort = 9f, ForcedTime = 2.5f, ReplanEvery = 20f, DitherLimit = 3f; // secondes d'attente avant de contourner, puis de forcer
    private static readonly float[] Detours = { 0f, 0.45f, -0.45f, 0.9f, -0.9f, 1.4f, -1.4f, 2f, -2f };

    /// <summary>Fait avancer un attelage sur son itinéraire ; true quand il est arrivé.</summary>
    private bool MoveTeam(int s, float speed, float dt)
    {
        var sl = Sledges;
        if (!sl.HasRoute(s)) return true;
        if (!Assembled(s)) return false;
        if (Parked(s))
        {
            if (!MayDepart(s)) return false;
            sl.LegPos[s]++; // la première étape est la place elle-même : on la quitte
        }
        float step = speed * dt;
        bool pullIn = false, high = Site.InElevatedZone(sl.LeadX[s], sl.LeadY[s]);
        bool onRamp = OnRampWay(sl.LeadX[s], sl.LeadY[s]);
        float gx, gy;
        while (true)
        {
            if (!sl.HasRoute(s)) return true;
            var leg = sl.Legs[s][sl.LegPos[s]];
            float lx = sl.LeadX[s], ly = sl.LeadY[s];
            if (leg.IsFlow)
            {
                // Case du milieu de la piste, dont la voie est décalée d'une demi-tuile.
                int cx = (int)(lx + sl.HeadY[s] * LaneShift), cy = (int)(ly - sl.HeadX[s] * LaneShift);
                if (!Grid.Walkable(cx, cy, Grid.Surface)) { cx = (int)lx; cy = (int)ly; }
                if (Grid.InBounds(cx, cy) && _flows[leg.Flow].Next(cx, cy, out int nx, out int ny))
                {
                    float hx = nx - cx, hy = ny - cy, n = MathF.Sqrt(hx * hx + hy * hy);
                    gx = nx + 0.5f - hy / n * LaneShift;
                    gy = ny + 0.5f + hx / n * LaneShift;
                    break;
                }
                sl.LegPos[s]++;
                continue;
            }
            // Dernière étape : les haleurs dépassent le but de la longueur de la corde, pour y amener le traîneau.
            pullIn = sl.LegPos[s] == sl.Legs[s].Count - 1;
            if (pullIn)
            {
                float ux = leg.X - sl.X[s], uy = leg.Y - sl.Y[s], left = MathF.Sqrt(ux * ux + uy * uy);
                if (left < 0.12f) { sl.LegPos[s]++; return true; }
                gx = leg.X + ux / left * RopeLength(s); gy = leg.Y + uy / left * RopeLength(s);
                break;
            }
            bool last = sl.LegPos[s] == sl.Legs[s].Count - 2;
            if (last && Distance(sl.X[s], sl.Y[s], leg.X, leg.Y) < 0.4f) { sl.LegPos[s] += 2; return true; } // déjà sur place
            if (Distance(lx, ly, leg.X, leg.Y) < 0.3f || !last && Distance(sl.X[s], sl.Y[s], leg.X, leg.Y) < 0.6f * Body) { sl.LegPos[s]++; continue; }
            gx = leg.X; gy = leg.Y;
            // Sur la rampe, chacun reste dans sa voie.
            if (onRamp && !OnWrapWay(lx, ly)) gx = lx + Math.Clamp(gx - lx, -0.8f, 0.8f);
            break;
        }

        sl.Blocker[s] = -1;
        bool rescued = Rescued(s, dt);
        if (!rescued && Plan.Wrap != null && !MayCross(s, dt)) return false;
        if (!rescued && GatesKept && !MayEnterGate(s, gx, gy, dt)) return false;
        if (!rescued && sl.Block[s] >= 0 && sl.Job[s] == SledgeJob.ToSite && sl.State[s] == SledgeState.ToDrop && BerthTaken(s)) return false;

        float dx = gx - sl.LeadX[s], dy = gy - sl.LeadY[s], dist = MathF.Sqrt(dx * dx + dy * dy);
        if (dist < 0.02f)
        {
            if (pullIn) sl.LegPos[s]++;
            return pullIn;
        }
        dx /= dist; dy /= dist;
        step = MathF.Min(step, dist);
        if (rescued) { Advance(s, dx, dy, step, dt); return false; }

        if (sl.Forcing[s] > 0f) sl.Forcing[s] -= dt;
        if (sl.Replan[s] > 0f) sl.Replan[s] -= dt;
        bool forced = sl.Forcing[s] > 0f;
        int ahead = -1;
        foreach (float angle in Detours)
        {
            // Au bord du vide, inutile de chercher à tâtons : on reprend son chemin depuis l'endroit où l'on est.
            if (angle != 0f && ahead < 0 && high && Plan.Wrap != null && sl.Waited[s] > Patience && sl.Replan[s] <= 0f && !pullIn && !Site.InElevatedZone(sl.Legs[s][^1].X, sl.Legs[s][^1].Y))
            {
                // Pas plus d'une fois de temps en temps : sinon la patience retombe sans cesse et l'interblocage n'est jamais reconnu.
                sl.Replan[s] = ReplanEvery;
                var goal = sl.Legs[s][^1];
                Drive(s, goal.X, goal.Y);
                return false;
            }
            // On ne contourne un attelage qu'après avoir laissé le temps à la file d'avancer ; l'obstacle fixe, lui, n'attend pas.
            float ca = MathF.Cos(angle), sa = MathF.Sin(angle);
            float vx = dx * ca - dy * sa, vy = dx * sa + dy * ca;
            var hurdle = Hurdle(s, vx, vy, step, forced, out int who);
            if (who >= 0 && angle == 0f) ahead = who;
            if (hurdle == Obstacle.None)
            {
                Advance(s, vx, vy, step, dt);
                // La voie est libre : la patience revient. Pendant un contournement, elle continue de s'user, moins vite.
                sl.Waited[s] = angle == 0f ? MathF.Max(0f, sl.Waited[s] - dt * 2f) : sl.Waited[s] + dt * 0.5f;
                // Deux attelages face à face peuvent avancer et reculer d'un cheveu sans fin : bouger sans progresser use une autre patience.
                if (Distance(sl.LeadX[s], sl.LeadY[s], sl.MarkX[s], sl.MarkY[s]) > 0.3f) { sl.MarkX[s] = sl.LeadX[s]; sl.MarkY[s] = sl.LeadY[s]; sl.Dither[s] = 0f; }
                else if (angle != 0f && (sl.Dither[s] += dt) > (Plan.Wrap != null && high ? 5f : 1f) * DitherLimit) { sl.Dither[s] = 0f; sl.Waited[s] = 0f; sl.Forcing[s] = ForcedTime; }
                if (pullIn && angle != 0f && sl.Waited[s] > 4f) { sl.LegPos[s]++; sl.Waited[s] = 0f; return true; } // tout près : inutile de tourner autour du but
                if (angle != 0f && sl.Waited[s] > LastResort) { sl.Waited[s] = 0f; sl.Forcing[s] = ForcedTime; }
                return false;
            }
            // Seul un attelage à l'arrêt se contourne ; derrière un attelage en route, on attend son tour.
            if (hurdle == Obstacle.Team && (onRamp || QueueInYard(s) || sl.Waited[s] < Patience || sl.HasRoute(who) && (!high || sl.HeadX[s] * sl.HeadX[who] + sl.HeadY[s] * sl.HeadY[who] > 0.3f))) break;
            if (pullIn && hurdle == Obstacle.Ground) break; // au bord de l'assise : on s'arrête là, le bloc finit au levier
        }
        sl.Waited[s] += dt;
        sl.Blocker[s] = ahead;
        if (pullIn && (sl.Waited[s] > 1f && Hurdle(s, dx, dy, step, true, out _) == Obstacle.Ground || sl.Waited[s] > 4f)) { sl.LegPos[s]++; sl.Waited[s] = 0f; return true; }
        // On attend son tour aussi longtemps qu'il faut ; seuls des attelages qui s'attendent en rond finissent par se frôler.
        // Dans la file du poste de déchargement, on ne force jamais : c'est à celui qui repart de se dégager.
        if (ahead >= 0 && (Plan.Wrap != null && high && sl.Waited[s] < HeldLimit || QueueInYard(s))) return false;
        if (sl.Waited[s] > Patience && (Interlocked(s) || sl.Waited[s] > LastResort && (ahead < 0 || sl.State[ahead] == SledgeState.Idle))) { sl.Waited[s] = 0f; sl.Forcing[s] = ForcedTime; }
        return false;
    }

    private const float RescueAfter = 300f, RescueTime = 12f;
    private int _lastPlaced = -1;
    private float _quiet;

    internal void WriteTraffic(BinaryWriter w) { Sledges.WriteTraffic(w); w.Write(_lastPlaced); w.Write(_quiet); }
    internal void ReadTraffic(BinaryReader r) { Sledges.ReadTraffic(r); _lastPlaced = r.ReadInt32(); _quiet = r.ReadSingle(); }

    /// <summary>Secondes écoulées depuis la dernière pierre posée.</summary>
    private void WatchProgress(float dt)
    {
        if (Blocks.PlacedCount != _lastPlaced) { _lastPlaced = Blocks.PlacedCount; _quiet = 0f; }
        else _quiet += dt;
    }

    /// <summary>
    /// Filet de sécurité : si plus rien ne se pose et qu'un attelage piétine depuis cinq minutes, il reprend son chemin à pied,
    /// droit vers sa prochaine étape, sans céder à personne. Un seul à la fois, le plus haut d'abord : c'est lui qui bouche la file.
    /// </summary>
    private bool Rescued(int s, float dt)
    {
        var sl = Sledges;
        if (sl.Rescue[s] > 0f) { sl.Rescue[s] -= dt; return true; }
        if (Distance(sl.LeadX[s], sl.LeadY[s], sl.StillX[s], sl.StillY[s]) > 0.6f) { sl.StillX[s] = sl.LeadX[s]; sl.StillY[s] = sl.LeadY[s]; sl.Still[s] = 0f; }
        else sl.Still[s] += dt;
        if (_quiet < RescueAfter || sl.Still[s] < RescueAfter) return false;
        for (int o = 0; o < sl.Count; o++)
            if (o != s && sl.HasRoute(o) && (sl.Rescue[o] > 0f || sl.Still[o] >= RescueAfter && (sl.Z[o] > sl.Z[s] || sl.Z[o] == sl.Z[s] && o < s))) return false;
        sl.Rescue[s] = RescueTime;
        sl.Still[s] = 0f;
        Rescues++;
        return true;
    }

    /// <summary>Nombre de fois où le filet de sécurité a servi : il doit rester à zéro sur un chantier normal.</summary>
    internal int Rescues { get; private set; }

    /// <summary>L'attelage s attend-il quelqu'un qui, de proche en proche, l'attend lui-même ?</summary>
    private bool Interlocked(int s)
    {
        int o = Sledges.Blocker[s];
        for (int n = 0; n < Sledges.Count && o >= 0; n++, o = Sledges.Blocker[o])
            if (o == s) return true;
            else if (o < s) return false; // un seul passe en force : le premier de la ronde
        return false;
    }

    /// <summary>
    /// Attelages en route à la fois vers l'assise et vers l'entrepôt. Au-delà, ils se gênent plus qu'ils n'apportent :
    /// les autres attendent, rangés à l'écart des pistes.
    /// </summary>
    private const int MaxToSite = 11, MaxToQuay = 10, MaxToQuarry = 8;

    /// <summary>Une équipe sans mission libère le passage et va se ranger au sud de l'entrepôt.</summary>
    private void Park(int s)
    {
        var sl = Sledges;
        var (x, y) = ParkSpot(s);
        if (Distance(sl.X[s], sl.Y[s], x, y) < 0.6f) return;
        sl.Job[s] = SledgeJob.Return;
        sl.State[s] = SledgeState.ToDrop;
        Drive(s, x, y);
    }

    /// <summary>
    /// Poste de déchargement, en haut de la rampe : l'assise est trop étroite pour qu'un attelage y tourne. Le traîneau
    /// s'arrête là, les maçons prennent le bloc et le poussent jusqu'à sa place.
    /// </summary>
    private BerthSpot Berth(int s) => SpotFor(Sledges.Block[s]);

    /// <summary>Un seul attelage au poste : le suivant attend juste derrière, sans gêner la manœuvre.</summary>
    private bool BerthTaken(int s)
    {
        var sl = Sledges;
        if (!Site.InElevatedZone(sl.LeadX[s], sl.LeadY[s])) return false;
        var spot = Berth(s);
        if (!spot.Shared) return false;
        var (along, right) = spot.Local(sl.LeadX[s], sl.LeadY[s]);
        float hold = RopeLength(s) - 2.9f; // corde courte, grands personnages : 1,75 tuile avant le poste
        // Sur la rampe enveloppante, l'approche peut commencer après un virage : on s'y arrête où l'on est.
        float until = spot.Column < 0 ? hold + 0.55f : -1.2f * Body;
        if (along < hold || along > until || MathF.Abs(right) > 0.4f) return false;
        for (int o = 0; o < sl.Count; o++)
        {
            if (o == s || sl.CrewCount(o) == 0 || !Site.InElevatedZone(sl.X[o], sl.Y[o])) continue;
            var (oa, or) = spot.Local(sl.X[o], sl.Y[o]);
            // L'autre côté de la pyramide ne compte pas.
            if (spot.Column >= 0 && (oa > 3f || MathF.Abs(or) > 1.3f || MathF.Abs(sl.Z[o] - sl.Z[s]) > 3f)) continue;
            float lead = spot.Local(sl.LeadX[o], sl.LeadY[o]).along;
            if (oa > -0.7f || sl.Block[o] >= 0 && lead > hold + 0.55f && lead > along) return true;
        }
        return false;
    }

    private bool OnRampWay(float x, float y)
    {
        var c = Site.CorridorTiles;
        return OnWrapWay(x, y) || x >= c.X0 && x < MathF.Max(c.X1 + 1, Site.PlatformEdgeX() - 0.8f) && y >= c.Y0 && y < c.Y1 + 1;
    }

    /// <summary>Attelage chargé en route vers l'assise.</summary>
    private bool GoesUp(int s) => Sledges.Block[s] >= 0 && Sledges.State[s] == SledgeState.ToDrop && Sledges.Job[s] == SledgeJob.ToSite;

    private enum Obstacle { None, Team, Ground }

    /// <summary>Qu'est-ce qui empêche l'attelage s de faire un pas dans la direction (vx, vy) ?</summary>
    private Obstacle Hurdle(int s, float vx, float vy, float step, bool ignoreTeams, out int who)
    {
        who = -1;
        var sl = Sledges;
        float lx = sl.LeadX[s], ly = sl.LeadY[s], nx = lx + vx * step, ny = ly + vy * step;
        float look = MathF.Max(0.3f * Body, step), px = lx + vx * look, py = ly + vy * look;
        int cx = (int)MathF.Floor(px), cy = (int)MathF.Floor(py);
        if (!Grid.InBounds(cx, cy)) return Obstacle.Ground;
        bool high = Site.InElevatedZone(px, py);
        if (!high && !Grid.Walkable(cx, cy, Grid.Surface)) return Obstacle.Ground;
        if (MathF.Abs(Site.SurfaceHeight(px, py) - Site.SurfaceHeight(lx, ly)) > 1.2f || InOldCore(px, py) && !InOldCore(lx, ly) || high && OverEdge(px, py) && !OverEdge(lx, ly)) return Obstacle.Ground;
        if (Nearing(lx, ly, nx, ny, sl.X[s], sl.Y[s], OwnSledge)) return Obstacle.Ground;

        var (tx, ty) = Towed(s, sl.X[s], sl.Y[s], nx, ny);
        for (int o = 0; o < sl.Count; o++)
        {
            if (o == s) continue;
            bool together = sl.Pass[s] is Passage.In or Passage.Out && sl.Pass[s] == sl.Pass[o]; // même sens sur l'assise
            bool file = Plan.Wrap != null && GoesUp(s) == GoesUp(o) && (together || OnRampWay(lx, ly));
            if (!file && ignoreTeams && (sl.Waited[o] > 0f || !sl.HasRoute(o))) continue; // en force, on ne frôle que des attelages arrêtés
            if (MathF.Abs(sl.X[o] - sl.X[s]) > 4f || MathF.Abs(sl.Y[o] - sl.Y[s]) > 4f || MathF.Abs(sl.Z[o] - sl.Z[s]) > 2.5f) continue;
            // Sur la rampe, on se croise en tenant chacun sa voie.
            if (sl.HeadX[s] * sl.HeadX[o] + sl.HeadY[s] * sl.HeadY[o] < 0f
                && MathF.Abs((ly - sl.LeadY[o]) * sl.HeadX[s] - (lx - sl.LeadX[o]) * sl.HeadY[s]) > 0.6f
                && MathF.Abs((ly - sl.Y[o]) * sl.HeadX[s] - (lx - sl.X[o]) * sl.HeadY[s]) > 0.6f
                && OnRampWay(lx, ly) && OnRampWay(sl.LeadX[o], sl.LeadY[o])) continue;
            // Même sens et derrière nous : c'est à lui d'attendre.
            float headings = sl.HeadX[s] * sl.HeadX[o] + sl.HeadY[s] * sl.HeadY[o];
            // Comparés le long de leur direction commune, pour que l'un des deux exactement cède le passage.
            float ahead = (sl.X[o] + sl.LeadX[o] - sl.X[s] - lx) * (sl.HeadX[s] + sl.HeadX[o]) + (sl.Y[o] + sl.LeadY[o] - sl.Y[s] - ly) * (sl.HeadY[s] + sl.HeadY[o]);
            if (MathF.Abs(ahead) < 1e-3f) ahead = o > s ? -1f : 1f; // côte à côte au millimètre : l'un des deux passe, sinon ils s'attendent sans fin
            // Sur la rampe enroulée et celle qui y mène, une file par sens : on ne remonte jamais le long de l'équipe qui précède.
            if (file && (together || OnRampWay(sl.X[o], sl.Y[o]) || OnRampWay(sl.LeadX[o], sl.LeadY[o])))
            {
                float higher = (sl.Z[o] - sl.Z[s]) * (GoesUp(s) ? 1f : -1f);
                if (MathF.Abs(higher) < 1.2f) higher = ahead; // les rampes montent par paliers
                if (higher < 0f) continue;
                if (SegmentGap((nx, ny), (nx, ny), (sl.X[o], sl.Y[o]), (sl.LeadX[o], sl.LeadY[o])) >= PassGap) continue;
                who = o;
                return Obstacle.Team;
            }
            if (headings > 0.3f && ahead < 0f && sl.HasRoute(o)) continue;
            // Au sol, on se suit de même en file : jamais côte à côte sur une piste trop étroite.
            if (GatesKept && !high && !ignoreTeams && headings > 0.7f && ahead > 0f && sl.HasRoute(o) && !Parked(o)
                && SegmentGap((nx, ny), (nx, ny), (sl.X[o], sl.Y[o]), (sl.LeadX[o], sl.LeadY[o])) < PassGap) { who = o; return Obstacle.Team; }
            // Trop près de celui qui précède et qui avance : on le laisse reprendre ses distances.
            if (headings > 0.3f && sl.HasRoute(o) && sl.Waited[o] <= 0f && TooClose(lx, ly, o)) { who = o; return Obstacle.Team; }
            bool crewed = sl.CrewCount(o) > 0;
            if (Nearing(lx, ly, nx, ny, sl.X[o], sl.Y[o], LeadSledge)
                || crewed && Nearing(lx, ly, nx, ny, sl.LeadX[o], sl.LeadY[o], LeadLead)
                || Nearing(sl.X[s], sl.Y[s], tx, ty, sl.X[o], sl.Y[o], SledgeSledge)
                || crewed && Nearing(sl.X[s], sl.Y[s], tx, ty, sl.LeadX[o], sl.LeadY[o], LeadSledge)
                || crewed && CrewRows(o) > 1 && NearingRope(lx, ly, nx, ny, tx, ty, s, o))
            {
                who = o;
                return Obstacle.Team;
            }
        }
        return Obstacle.None;
    }

    /// <summary>Point de la corde de l'attelage o, entre son premier et son dernier rang, le plus proche de (x, y).</summary>
    private (float x, float y) OnRope(int o, float x, float y)
    {
        var sl = Sledges;
        var (ax, ay) = RopeAxis(o);
        float t = Math.Clamp((sl.LeadX[o] - x) * ax + (sl.LeadY[o] - y) * ay, 0f, RowGap * (CrewRows(o) - 1));
        return (sl.LeadX[o] - ax * t, sl.LeadY[o] - ay * t);
    }

    private bool TooClose(float x, float y, int o)
    {
        if (Distance(x, y, Sledges.X[o], Sledges.Y[o]) < LeadSledge - 0.06f * Body) return true;
        if (CrewRows(o) == 1) return false;
        var (rx, ry) = OnRope(o, x, y);
        return Distance(x, y, rx, ry) < LeadLead - 0.06f * Body;
    }

    /// <summary>Longues cordes : ni nos haleurs de tête ni notre traîneau ne traversent les rangs de l'autre équipe.</summary>
    private bool NearingRope(float lx, float ly, float nx, float ny, float tx, float ty, int s, int o)
    {
        var sl = Sledges;
        var (hx, hy) = OnRope(o, lx, ly);
        var (bx, by) = OnRope(o, sl.X[s], sl.Y[s]);
        return Nearing(lx, ly, nx, ny, hx, hy, LeadLead) || Nearing(sl.X[s], sl.Y[s], tx, ty, bx, by, LeadSledge);
    }

    /// <summary>Le déplacement de a vers b rapproche-t-il du point c, en deçà de la distance permise ?</summary>
    private static bool Nearing(float ax, float ay, float bx, float by, float cx, float cy, float min)
    {
        float after = (bx - cx) * (bx - cx) + (by - cy) * (by - cy);
        return after < min * min && after < (ax - cx) * (ax - cx) + (ay - cy) * (ay - cy) - 1e-6f;
    }

    /// <summary>Place du traîneau quand les haleurs sont en (lx, ly) : il ne bouge que si la corde se tend.</summary>
    private (float x, float y) Towed(int s, float x, float y, float lx, float ly)
    {
        float rope = RopeLength(s);
        float dx = lx - x, dy = ly - y, d = MathF.Sqrt(dx * dx + dy * dy);
        return d <= rope ? (x, y) : (lx - dx / d * rope, ly - dy / d * rope);
    }

    private void Advance(int s, float vx, float vy, float step, float dt)
    {
        var sl = Sledges;
        // Les haleurs se tournent progressivement vers leur direction de marche.
        float turn = MathF.Atan2(sl.HeadX[s] * vy - sl.HeadY[s] * vx, sl.HeadX[s] * vx + sl.HeadY[s] * vy);
        turn = Math.Clamp(turn, -TurnRate * dt, TurnRate * dt);
        float c = MathF.Cos(turn), n = MathF.Sin(turn), hx = sl.HeadX[s], hy = sl.HeadY[s];
        sl.HeadX[s] = hx * c - hy * n;
        sl.HeadY[s] = hx * n + hy * c;
        // On se tourne d'abord, on marche ensuite : jamais de pas de côté.
        float facing = sl.HeadX[s] * vx + sl.HeadY[s] * vy;
        if (facing < 0.75f) return;
        sl.LeadX[s] += vx * step;
        sl.LeadY[s] += vy * step;

        var (x, y) = Towed(s, sl.X[s], sl.Y[s], sl.LeadX[s], sl.LeadY[s]);
        if (x != sl.X[s] || y != sl.Y[s])
        {
            (sl.X[s], sl.Y[s]) = OutOfCore(sl.X[s], sl.Y[s], (x, y));
            float dx = sl.LeadX[s] - sl.X[s], dy = sl.LeadY[s] - sl.Y[s], d = MathF.Sqrt(dx * dx + dy * dy);
            if (d > 0.01f) { sl.DirX[s] = dx / d; sl.DirY[s] = dy / d; }
            float screen = sl.DirX[s] - sl.DirY[s];
            if (MathF.Abs(screen) > 0.01f) sl.Facing[s] = (sbyte)(screen > 0 ? 1 : -1);
        }
        UpdateHeight(sl, s, dt);
    }

    /// <summary>
    /// En haut de la rampe, la place manque pour faire demi-tour : l'équipe passe de l'autre côté du traîneau et accroche
    /// la corde à l'autre bout, déjà tournée vers la voie descendante.
    /// </summary>
    private void SwapEnds(int s)
    {
        var sl = Sledges;
        var spot = Berth(s);
        float rope = RopeLength(s), ux = spot.Ux, uy = spot.Uy;
        float lanes = 2f * (spot.Column >= 0 ? Plan.Wrap!.LaneOffset : spot.Shared ? Site.LaneOffset : WideSwap / 2f);
        // Écart vers la voie descendante, à gauche quand on monte.
        float side = Math.Clamp(lanes + spot.Local(sl.X[s], sl.Y[s]).right, -0.87f * rope, 0.87f * rope);
        // Contre la butte de roche, on cherche de quel côté l'équipe tient, corde tendue.
        if (!spot.Shared)
        {
            bool Clear(float to)
            {
                float along = MathF.Sqrt(rope * rope - to * to);
                for (float t = 0.25f; t <= 1f; t += 0.25f)
                    if (InOldCore(sl.X[s] + (uy * to - ux * along) * t, sl.Y[s] - (ux * to + uy * along) * t)) return false;
                return true;
            }
            foreach (float to in new[] { side, 0f, -side, 0.87f * rope, -0.87f * rope, rope, -rope }) if (Clear(to)) { side = to; break; }
        }
        float back = MathF.Sqrt(rope * rope - side * side);
        sl.LeadX[s] = sl.X[s] - ux * back + uy * side;
        sl.LeadY[s] = sl.Y[s] - uy * back - ux * side;
        sl.HeadX[s] = -ux; sl.HeadY[s] = -uy;
        sl.DirX[s] = -ux; sl.DirY[s] = -uy;
        for (int k = 0; k + 1 < sl.CrewSize; k += 2) // chacun garde son côté, sans croiser son voisin
        {
            int left = sl.CrewOf(s, k);
            sl.SetCrew(s, k, sl.CrewOf(s, k + 1));
            sl.SetCrew(s, k + 1, left);
        }
    }

    /// <summary>L'équipe est-elle à la corde ? On ne tire pas tant qu'un haleur contourne encore le traîneau.</summary>
    public bool Assembled(int s)
    {
        for (int k = 0; k < Sledges.CrewSize; k++)
        {
            int i = Sledges.CrewOf(s, k);
            if (i < 0 || Workers.State[i] != WorkerState.InTeam) continue;
            var (fx, fy) = OutOfCore(Sledges.X[s], Sledges.Y[s], CrewSpot(s, k)); // au bord de la roche, on se serre
            if (Distance(Workers.X[i], Workers.Y[i], fx, fy) > 0.7f * Body) return false;
        }
        return true;
    }

    /// <summary>Prochain pas d'un haleur vers sa place (fx, fy) : il longe le traîneau au lieu de passer dessus.</summary>
    private (float x, float y) AroundSledge(int s, float x, float y, float fx, float fy)
    {
        float room = 0.5f * Body, margin = 0.1f * Body;
        var sl = Sledges;
        float ax = sl.X[s] - x, ay = sl.Y[s] - y, bx = fx - x, by = fy - y, length = bx * bx + by * by;
        if (length < 0.5f * Body * Body) return (fx, fy);
        float t = Math.Clamp((ax * bx + ay * by) / length, 0f, 1f);
        if (Distance(x + bx * t, y + by * t, sl.X[s], sl.Y[s]) >= room - margin / 2f) return (fx, fy);
        // En haut de la rampe, on passe du côté de la voie descendante : l'autre bord est au maçon.
        if (Site.InElevatedZone(sl.X[s], sl.Y[s])) return (sl.X[s] + sl.DirX[s] * margin - sl.DirY[s] * (room + margin), sl.Y[s] + sl.DirY[s] * margin + sl.DirX[s] * (room + margin));
        float side = MathF.CopySign(room + margin, ax * sl.DirY[s] - ay * sl.DirX[s]);
        return (sl.X[s] - sl.DirY[s] * side - sl.DirX[s] * margin, sl.Y[s] + sl.DirX[s] * side - sl.DirY[s] * margin);
    }

    private bool InOldCore(float x, float y)
    {
        if (Site.AllPlaced) return false;
        var c = Plan.Courses[Site.CurrentCourse];
        return c.HasHole && c.InHole((int)MathF.Floor(x * 2f), (int)MathF.Floor(y * 2f));
    }

    /// <summary>
    /// Place de l'haleur k : par deux, de part et d'autre de la corde. Les deux premiers sont les plus proches du traîneau,
    /// les derniers sont en tête et choisissent la direction ; les rangs intermédiaires suivent la corde.
    /// </summary>
    private (float x, float y) CrewSpot(int s, int k)
    {
        var sl = Sledges;
        float behind = RowGap * (CrewRows(s) - 1 - k / 2), side = sl.Size[s] == 1 ? 0f : k % 2 == 0 ? CrewSide : -CrewSide;
        float hx = sl.HeadX[s], hy = sl.HeadY[s];
        if (behind > 0f) (hx, hy) = RopeAxis(s);
        return (sl.LeadX[s] - hx * behind - hy * side, sl.LeadY[s] - hy * behind + hx * side);
    }

    /// <summary>Direction de la corde, du traîneau vers les haleurs de tête.</summary>
    private (float x, float y) RopeAxis(int s)
    {
        var sl = Sledges;
        float dx = sl.LeadX[s] - sl.X[s], dy = sl.LeadY[s] - sl.Y[s], d = MathF.Sqrt(dx * dx + dy * dy);
        return d > 0.01f ? (dx / d, dy / d) : (sl.HeadX[s], sl.HeadY[s]);
    }
}
