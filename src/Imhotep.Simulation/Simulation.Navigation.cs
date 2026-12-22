using Imhotep.Simulation.Agents;
using Imhotep.Simulation.World;

namespace Imhotep.Simulation;

public sealed partial class Simulation
{
    /// <summary>Vitesse verticale (assises par seconde) quand un personnage monte ou descend une marche.</summary>
    private const float ClimbRate = 3.5f;

    /// <summary>
    /// Prépare un itinéraire vers (tx, ty), en tuiles. Au sol, on descend le champ de flux de la station
    /// la plus proche de la destination, puis on finit en ligne droite. Pour monter sur le monument, on passe
    /// toujours par le pied de la rampe, on suit son axe, puis on marche sur l'assise en cours.
    /// </summary>
    internal void GoTo(Movers m, int i, float tx, float ty, Station station)
    {
        m.ClearRoute(i);
        var legs = m.Legs[i];
        bool fromHigh = m.Level[i] == Grid.Surface && Site.InElevatedZone(m.X[i], m.Y[i]);
        bool toHigh = Site.InElevatedZone(tx, ty);
        if (Plan.Wrap != null && GoAroundWrap(m, i, tx, ty, station, fromHigh, toHigh)) return;
        float edge = Site.PlatformEdgeX();
        // Deux voies sur la rampe : on monte d'un côté, on redescend de l'autre.
        float up = Site.BandCenterY - Site.LaneOffset, down = Site.BandCenterY + Site.LaneOffset;

        if (fromHigh)
        {
            if (toHigh) { WalkAround(legs, m.X[i], m.Y[i], tx, ty); return; }
            // Redescendre : rejoindre l'axe de la rampe puis son pied.
            WalkAround(legs, m.X[i], m.Y[i], MathF.Min(m.X[i], edge), down);
            legs.Add(Leg.To(Site.EntryCenterX + 0.8f, down));
            legs.Add(Leg.To(Site.EntryCenterX, Site.EntryCenterY));
        }
        if (toHigh)
        {
            if (!fromHigh) legs.Add(Leg.Via(Station.RampFoot));
            legs.Add(Leg.To(Site.EntryCenterX + 0.8f, up));
            legs.Add(Leg.To(MathF.Min(tx, edge), up));
            WalkAround(legs, MathF.Min(tx, edge), up, tx, ty);
            return;
        }
        if (station != Station.None) legs.Add(Leg.Via(station));
        legs.Add(Leg.To(tx, ty));
    }

    /// <summary>
    /// Va de (ax, ay) à (bx, by) sur l'assise en cours. Quand elle enveloppe un projet plus ancien, on le contourne
    /// par les coins de la bande libre au lieu de l'escalader.
    /// </summary>
    private void WalkAround(List<Leg> legs, float ax, float ay, float bx, float by)
    {
        var c = Plan.Courses[Math.Min(Site.CurrentCourse, Plan.Courses.Count - 1)];
        // Noyau existant, en tuiles, un peu réduit : longer sa paroi est permis.
        const float eps = 0.02f;
        float hx0 = c.HX0 / 2f + eps, hy0 = c.HY0 / 2f + eps, hx1 = c.HX1 / 2f - eps, hy1 = c.HY1 / 2f - eps;
        bool Blocked(float x0, float y0, float x1, float y1)
        {
            float t0 = 0, t1 = 1;
            bool Clip(float p, float q) // Liang-Barsky
            {
                if (p == 0) return q > 0;
                float t = q / p;
                if (p < 0) t0 = MathF.Max(t0, t); else t1 = MathF.Min(t1, t);
                return t0 < t1;
            }
            float dx = x1 - x0, dy = y1 - y0;
            return Clip(-dx, x0 - hx0) && Clip(dx, hx1 - x0) && Clip(-dy, y0 - hy0) && Clip(dy, hy1 - y0);
        }
        if (c.HasHole && Blocked(ax, ay, bx, by))
        {
            float west = (c.X0 + c.HX0) / 4f, north = (c.Y0 + c.HY0) / 4f, south = (c.Y1 + c.HY1) / 4f;
            float east = c.X1 > c.HX1 ? (c.X1 + c.HX1) / 4f : c.X1 / 2f - 0.25f;
            Span<(float x, float y)> corners = stackalloc[] { (west, north), (west, south), (east, north), (east, south) };
            float best = float.MaxValue;
            int first = -1, second = -1;
            for (int i = 0; i < 4; i++)
                for (int j = 0; j < 4; j++) // j == i : un seul coin suffit
                {
                    var (p, q) = (corners[i], corners[j]);
                    if (Blocked(ax, ay, p.x, p.y) || Blocked(p.x, p.y, q.x, q.y) || Blocked(q.x, q.y, bx, by)) continue;
                    float length = Distance(ax, ay, p.x, p.y) + Distance(p.x, p.y, q.x, q.y) + Distance(q.x, q.y, bx, by);
                    if (length < best) { best = length; first = i; second = j; }
                }
            if (first >= 0)
            {
                legs.Add(Leg.To(corners[first].x, corners[first].y));
                if (second != first) legs.Add(Leg.To(corners[second].x, corners[second].y));
            }
        }
        legs.Add(Leg.To(bx, by));
    }

    private static float Distance(float x0, float y0, float x1, float y1) => MathF.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0));

    /// <summary>Avance d'un tick sur l'itinéraire. Retourne true quand il est terminé.</summary>
    internal bool Move(Movers m, int i, float speed, float dt)
    {
        float step = speed * dt;
        while (m.HasRoute(i))
        {
            var leg = m.Legs[i][m.LegPos[i]];
            if (leg.IsFlow)
            {
                if (m.StepTarget[i] < 0)
                {
                    var field = _flows[leg.Flow];
                    int cx = (int)m.X[i], cy = (int)m.Y[i];
                    if (!Grid.InBounds(cx, cy) || !field.Next(cx, cy, out int nx, out int ny))
                    {
                        // Arrivé dans la zone de la station (ou hors du réseau : on finit en ligne droite).
                        m.LegPos[i]++;
                        continue;
                    }
                    m.StepTarget[i] = Grid.Index(nx, ny, Grid.Surface);
                }
                var (sx, sy, _) = Grid.Coords(m.StepTarget[i]);
                if (StepToward(m, i, sx + 0.5f, sy + 0.5f, step)) m.StepTarget[i] = -1;
                break;
            }
            if (StepToward(m, i, leg.X, leg.Y, step)) m.LegPos[i]++;
            break;
        }
        UpdateHeight(m, i, dt);
        return !m.HasRoute(i);
    }

    /// <summary>Avance vers un point ; true quand il est atteint.</summary>
    private static bool StepToward(Movers m, int i, float gx, float gy, float step)
    {
        float dx = gx - m.X[i], dy = gy - m.Y[i];
        float dist = MathF.Sqrt(dx * dx + dy * dy);
        // Orientation écran : l'axe x de la grille va vers la droite-bas, l'axe y vers la gauche-bas.
        float screenDx = dx - dy;
        if (MathF.Abs(screenDx) > 0.01f) m.Facing[i] = (sbyte)(screenDx > 0 ? 1 : -1);
        if (m is SledgeStore s && dist > 0.001f) { s.DirX[i] = dx / dist; s.DirY[i] = dy / dist; }
        if (dist <= step)
        {
            m.X[i] = gx; m.Y[i] = gy;
            return true;
        }
        m.X[i] += dx / dist * step;
        m.Y[i] += dy / dist * step;
        return false;
    }

    /// <summary>La hauteur suit le sol praticable (sable, rampe, assises posées) avec une montée progressive.</summary>
    internal void UpdateHeight(Movers m, int i, float dt)
    {
        if (m.Level[i] != Grid.Surface) { m.Z[i] = 0; return; }
        float target = Site.SurfaceHeight(m.X[i], m.Y[i]);
        float d = target - m.Z[i];
        float max = ClimbRate * dt;
        m.Z[i] += Math.Clamp(d, -max, max);
    }

    public bool IsWorkerOnMonument(int i) => Workers.Level[i] == Grid.Surface && Site.InElevatedZone(Workers.X[i], Workers.Y[i]);
}
