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
        float edge = Site.PlatformEdgeX();
        // Deux voies sur la rampe : on monte d'un côté, on redescend de l'autre.
        float up = Site.BandCenterY - Site.LaneOffset, down = Site.BandCenterY + Site.LaneOffset;

        if (fromHigh)
        {
            if (toHigh) { legs.Add(Leg.To(tx, ty)); return; }
            // Redescendre : rejoindre l'axe de la rampe puis son pied.
            legs.Add(Leg.To(MathF.Min(m.X[i], edge), down));
            legs.Add(Leg.To(Site.EntryCenterX + 0.8f, down));
            legs.Add(Leg.To(Site.EntryCenterX, Site.EntryCenterY));
        }
        if (toHigh)
        {
            if (!fromHigh) legs.Add(Leg.Via(Station.RampFoot));
            legs.Add(Leg.To(Site.EntryCenterX + 0.8f, up));
            legs.Add(Leg.To(MathF.Min(tx, edge), up));
            legs.Add(Leg.To(tx, ty));
            return;
        }
        if (station != Station.None) legs.Add(Leg.Via(station));
        legs.Add(Leg.To(tx, ty));
    }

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
