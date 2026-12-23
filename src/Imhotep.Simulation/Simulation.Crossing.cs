using Imhotep.Simulation.Agents;
using Imhotep.Simulation.World;

namespace Imhotep.Simulation;

/// <summary>
/// Passage sur une assise vaste, où les attelages vont jusqu'à leur bloc. Un chef d'équipe ne s'y engage qu'une fois le trajet
/// libre d'un bout à l'autre : celui qui arrive attend en haut de la rampe, celui qui repart attend à son poste. Deux équipes ne
/// se coupent donc jamais la route. On peut se suivre dans le même sens ; se croiser, seulement à distance.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>Écart entre les axes de deux attelages, en tuiles.</summary>
    private float PassGap => 1.3f * Body;
    private const float HeldLimit = 45f, HeldLong = 12f;

    private readonly List<(float x, float y)> _mine = new(), _theirs = new();

    /// <summary>Point de l'assise en cours, hors des rampes.</summary>
    private bool OnCourse(float x, float y)
    {
        var c = Plan.Courses[Math.Clamp(Site.CurrentCourse - 1, 0, Plan.Courses.Count - 1)]; // celle qu'on vient de finir : on peut encore s'y trouver
        return x * 2f >= c.X0 && x * 2f < c.X1 && y * 2f >= c.Y0 && y * 2f < c.Y1 && !OnRampWay(x, y);
    }

    /// <summary>L'attelage s peut-il poursuivre ? Toujours en dehors de l'assise ; dessus, s'il a réservé son trajet.</summary>
    private bool MayCross(int s, float dt)
    {
        var sl = Sledges;
        bool onTop = OnCourse(sl.X[s], sl.Y[s]) || OnCourse(sl.LeadX[s], sl.LeadY[s]);
        bool entering = sl.State[s] == SledgeState.ToDrop && sl.Block[s] >= 0 && sl.Job[s] == SledgeJob.ToSite;
        if (entering)
        {
            if (sl.Pass[s] == Passage.In) return true;
            var leg = sl.Legs[s][sl.LegPos[s]];
            if (!onTop)
            {
                // On attend au bord de l'assise, pas au pied de la rampe ; sur la rampe enroulée, dans sa voie, sans gêner ceux qui sortent.
                float dx = leg.X - sl.LeadX[s], dy = leg.Y - sl.LeadY[s], near = MathF.Min(1f, 0.35f / MathF.Max(0.01f, MathF.Sqrt(dx * dx + dy * dy)));
                if (leg.IsFlow || !OnCourse(leg.X, leg.Y) || Berth(s).Shared) return true;
                if (!OnWrapWay(sl.LeadX[s], sl.LeadY[s]) && !OnCourse(sl.LeadX[s] + dx * near, sl.LeadY[s] + dy * near)) return true;
            }
        }
        else
        {
            // Une fois sur la rampe, on est sorti, même si un virage affleure l'assise.
            if (!onTop) { sl.Pass[s] = Passage.Gone; return true; }
            if (sl.Pass[s] is Passage.Out or Passage.Gone) return true;
        }
        if (sl.Held[s] < HeldLimit && !PathFree(s, entering)) { sl.Held[s] += dt; return false; }
        sl.Pass[s] = entering ? Passage.In : Passage.Out;
        sl.Held[s] = 0f;
        return true;
    }

    private bool PathFree(int s, bool entering)
    {
        var sl = Sledges;
        PathOnCourse(_mine, s, entering);
        if (entering) _mine.Add(AfterSwap(s)); // l'équipe change de bout une fois arrivée
        for (int o = 0; o < sl.Count; o++)
        {
            if (o == s || sl.CrewCount(o) == 0) continue;
            sl.HeldBy[s] = o;
            bool moving = sl.Pass[o] != Passage.None && sl.HasRoute(o);
            if ((!moving || sl.Pass[o] == Passage.Gone) && !OnCourse(sl.X[o], sl.Y[o])) continue;
            if (!moving)
            {
                // Voisins de poste déjà serrés : il suffit de ne pas s'approcher davantage.
                float room = SegmentGap(_mine[0], _mine[1], (sl.X[o], sl.Y[o]), (sl.LeadX[o], sl.LeadY[o]));
                if (Touches(_mine, sl.X[o], sl.Y[o], sl.LeadX[o], sl.LeadY[o], MathF.Min(PassGap, room - 0.01f))) return false;
                // L'équipe fait encore le tour du traîneau : on lui laisse aussi l'autre côté.
                if (!Assembled(o) && Touches(_mine, sl.X[o], sl.Y[o], 2f * sl.X[o] - sl.LeadX[o], 2f * sl.Y[o] - sl.LeadY[o], PassGap)) return false;
            }
            bool incoming = sl.Pass[o] == Passage.In;
            // Celui qui attend de repartir depuis longtemps passe avant ceux qui arrivent.
            if (!moving && !(entering && sl.Held[o] > HeldLong && sl.HasRoute(o))) continue;
            PathOnCourse(_theirs, o, moving && incoming);
            if (moving && incoming)
            {
                var (ax, ay) = Berth(o) is var at ? (at.X, at.Y) : default;
                var (bx, by) = AfterSwap(o);
                if (Touches(_mine, ax, ay, bx, by, PassGap)) return false;
            }
            for (int i = 0; i + 1 < _mine.Count; i++)
                for (int k = 0; k + 1 < _theirs.Count; k++)
                {
                    var (a, b, c, d) = (_mine[i], _mine[i + 1], _theirs[k], _theirs[k + 1]);
                    float ux = b.x - a.x, uy = b.y - a.y, vx = d.x - c.x, vy = d.y - c.y;
                    bool same = ux * vx + uy * vy > 0.8f * MathF.Sqrt((ux * ux + uy * uy) * (vx * vx + vy * vy));
                    // Dans le même sens, on suit ; sauf si l'autre s'arrête là, au bout de son trajet.
                    if (same && !(incoming && k == _theirs.Count - 2)) continue;
                    if (SegmentGap(a, b, same ? _stop : c, d) < PassGap) return false;
                }
        }
        return true;
    }

    private (float x, float y) _stop;

    /// <summary>Place des haleurs de tête de l'attelage s, une fois passés de l'autre côté du traîneau à son poste.</summary>
    private (float x, float y) AfterSwap(int s)
    {
        var spot = Berth(s);
        return spot.At(-RopeLength(s), -WideSwap);
    }
    /// <summary>Écart latéral de l'équipe quand elle repart : la place du maçon derrière le bloc.</summary>
    private const float WideSwap = 0.2f;

    /// <summary>Trajet qui reste à l'attelage s sur l'assise ; à l'arrivée, l'équipe dépasse le poste de la longueur de la corde.</summary>
    private void PathOnCourse(List<(float x, float y)> path, int s, bool entering)
    {
        var sl = Sledges;
        path.Clear();
        path.Add((sl.X[s], sl.Y[s]));
        path.Add((sl.LeadX[s], sl.LeadY[s]));
        var legs = sl.Legs[s];
        for (int k = sl.LegPos[s]; k < legs.Count && !legs[k].IsFlow; k++)
        {
            var (x, y) = path[^1];
            float dx = legs[k].X - x, dy = legs[k].Y - y, d = MathF.Sqrt(dx * dx + dy * dy);
            if (entering && k == legs.Count - 1)
            {
                // Les deux dernières étapes sont confondues : la direction est celle du trajet qui y mène.
                if (d < 0.05f && path.Count > 1) { (dx, dy) = (x - path[^2].x, y - path[^2].y); d = MathF.Max(0.01f, MathF.Sqrt(dx * dx + dy * dy)); }
                _stop = (legs[k].X - dx / d * 0.2f, legs[k].Y - dy / d * 0.2f);
                path.Add((legs[k].X + dx / d * RopeLength(s), legs[k].Y + dy / d * RopeLength(s)));
                return;
            }
            if (d < 0.05f) continue;
            if (!entering && !OnCourse(legs[k].X, legs[k].Y))
            {
                float t = MathF.Min(1f, 1.2f / d); // les premiers pas sur la rampe suffisent
                path.Add((x + dx * t, y + dy * t));
                return;
            }
            path.Add((legs[k].X, legs[k].Y));
        }
    }

    private static bool Touches(List<(float x, float y)> path, float ax, float ay, float bx, float by, float gap)
    {
        for (int i = 0; i + 1 < path.Count; i++) if (SegmentGap(path[i], path[i + 1], (ax, ay), (bx, by)) < gap) return true;
        return false;
    }

    /// <summary>Distance entre deux segments ; 0 s'ils se coupent.</summary>
    internal static float SegmentGap((float x, float y) a, (float x, float y) b, (float x, float y) c, (float x, float y) d)
    {
        static float Side((float x, float y) p, (float x, float y) q, (float x, float y) r) => (q.x - p.x) * (r.y - p.y) - (q.y - p.y) * (r.x - p.x);
        static float To((float x, float y) p, (float x, float y) q, (float x, float y) r)
        {
            float dx = q.x - p.x, dy = q.y - p.y, n = dx * dx + dy * dy;
            float t = n < 1e-9f ? 0f : Math.Clamp(((r.x - p.x) * dx + (r.y - p.y) * dy) / n, 0f, 1f);
            return Distance(p.x + dx * t, p.y + dy * t, r.x, r.y);
        }
        if (Side(a, b, c) * Side(a, b, d) < 0f && Side(c, d, a) * Side(c, d, b) < 0f) return 0f;
        return MathF.Min(MathF.Min(To(a, b, c), To(a, b, d)), MathF.Min(To(c, d, a), To(c, d, b)));
    }
}
