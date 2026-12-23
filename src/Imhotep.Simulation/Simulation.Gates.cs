using Imhotep.Simulation.Agents;

namespace Imhotep.Simulation;

/// <summary>
/// Carrefours au sol, aux deux bouts de l'entrepôt : à l'ouest se coupent les routes de la carrière, de l'entrepôt et du
/// stationnement ; à l'est, celles de la rampe, du quai et du retour. Un chef d'équipe ne s'y engage que si son trajet ne coupe
/// celui d'aucune équipe déjà engagée ; sinon il attend au bord. On peut se suivre, et passer ensemble quand les routes s'évitent.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>Les grands personnages d'un monument sans échelle n'ont pas la place d'attendre entre deux carrefours.</summary>
    private bool GatesKept => Plan.Definition.BlockMeters != null;

    /// <summary>Entre deux rangs de blocs, on ne double pas : l'allée est à sens unique et celui qui charge repart devant.</summary>
    private bool QueueInYard(int s) => GatesKept && Sledges.Waited[s] < HeldLimit && PlaceOf(Sledges.LeadX[s], Sledges.LeadY[s]) == Place.Yard;

    private const int GateCount = 4;

    /// <summary>1 : ouest de l'entrepôt ; 2 : est ; 3 et 3 et 4 : front de carrière, au nord et au sud, où l'on fait demi-tour une fois chargé. Leurs limites tombent entre deux postes de chargement. de carrière, au nord et au sud, où l'on fait demi-tour une fois chargé.</summary>
    private (float X0, float Y0, float X1, float Y1) GateArea(int gate) => gate switch
    {
        1 => (LoadingLane - 0.8f, NorthAlley - 3.7f, WestGate + 0.5f, SouthAlley + 1.9f),
        2 => (EastGate - 0.7f, NorthAlley - 0.7f, EastGate + 2.2f, SouthAlley + 0.7f),
        3 => (LoadingLane - 0.8f, 0f, QuarryRoad + 0.15f, NorthAlley - 3.7f),
        _ => (LoadingLane - 0.8f, SouthAlley + 1.9f, QuarryRoad + 0.15f, Grid.Height),
    };

    private bool InGate(int gate, float x, float y)
    {
        var a = GateArea(gate);
        return x > a.X0 && x < a.X1 && y > a.Y0 && y < a.Y1;
    }

    private int GateAt(float x, float y)
    {
        for (int g = 1; g <= GateCount; g++) if (InGate(g, x, y)) return g;
        return 0;
    }

    /// <summary>L'attelage s peut-il faire un pas de plus vers (gx, gy) ? Toujours, sauf pour entrer dans un carrefour pris.</summary>
    private bool MayEnterGate(int s, float gx, float gy, float dt)
    {
        var sl = Sledges;
        float lx = sl.LeadX[s], ly = sl.LeadY[s], dx = gx - lx, dy = gy - ly;
        float near = MathF.Min(1f, 0.35f / MathF.Max(0.01f, MathF.Sqrt(dx * dx + dy * dy)));
        int gate = GateAt(lx + dx * near, ly + dy * near); // d'un carrefour au suivant, on demande avant d'y mettre le pied
        if (gate == 0) gate = GateAt(lx, ly);
        if (gate == 0)
        {
            if (sl.Gate[s] != 0 && !InGate(sl.Gate[s], sl.X[s], sl.Y[s])) sl.Gate[s] = 0;
            return true;
        }
        if (sl.Gate[s] == gate) { sl.Held[s] = 0f; return true; }
        if (sl.Held[s] < HeldLimit && !GateFree(s, gate)) { sl.Held[s] += dt; return false; }
        sl.Gate[s] = (byte)gate;
        sl.Held[s] = 0f;
        return true;
    }

    private bool GateFree(int s, int gate)
    {
        var sl = Sledges;
        PathInGate(_mine, s, gate);
        for (int o = 0; o < sl.Count; o++)
        {
            if (o == s || sl.CrewCount(o) == 0) continue;
            sl.HeldBy[s] = o;
            if (Behind(o, s)) continue; // elle attend derrière nous : c'est à nous de dégager
            // Engagée au carrefour voisin, elle compte aussi : son trajet déborde sur le nôtre. Sauf si elle attend d'entrer dans un autre, sinon on s'attendrait l'un l'autre.
            bool engaged = sl.HasRoute(o) && sl.Gate[o] != 0 && sl.Held[o] == 0f;
            if (!engaged)
            {
                if (!InGate(gate, sl.X[o], sl.Y[o]) && !InGate(gate, sl.LeadX[o], sl.LeadY[o])) continue;
                // Équipe à l'arrêt : on ne s'en approche pas plus qu'on ne l'est déjà.
                float room = SegmentGap(_mine[0], _mine[1], (sl.X[o], sl.Y[o]), (sl.LeadX[o], sl.LeadY[o]));
                if (Touches(_mine, sl.X[o], sl.Y[o], sl.LeadX[o], sl.LeadY[o], MathF.Min(PassGap, room - 0.01f))) return false;
                // Elle attend depuis longtemps : elle passe d'abord, sauf si c'est nous qui la gênons.
                if (!sl.HasRoute(o) || sl.HeldBy[o] == s || sl.Held[o] <= HeldLong || sl.Held[o] <= sl.Held[s]) continue;
            }
            PathInGate(_theirs, o, engaged ? sl.Gate[o] : gate);
            bool rolling = engaged && sl.Waited[o] < 0.5f;
            float mine = 0f;
            for (int i = 0; i + 1 < _mine.Count; mine += Distance(_mine[i].x, _mine[i].y, _mine[i + 1].x, _mine[i + 1].y), i++)
            {
                float theirs = 0f;
                for (int k = 0; k + 1 < _theirs.Count; theirs += Distance(_theirs[k].x, _theirs[k].y, _theirs[k + 1].x, _theirs[k + 1].y), k++)
                {
                    var (a, b, c, d) = (_mine[i], _mine[i + 1], _theirs[k], _theirs[k + 1]);
                    float ux = b.x - a.x, uy = b.y - a.y, vx = d.x - c.x, vy = d.y - c.y;
                    if (ux * vx + uy * vy > 0.8f * MathF.Sqrt((ux * ux + uy * uy) * (vx * vx + vy * vy))) continue; // dans le même sens, on suit
                    if (SegmentGap(a, b, c, d) >= PassGap) continue;
                    // Elle roule et sera passée bien avant que nos premiers haleurs n'y soient : inutile d'attendre.
                    if (!rolling || mine + PassageAt(a, b, c, d, first: true) - RopeLength(s) < 1.5f * (theirs + PassageAt(c, d, a, b, first: false)) + 0.4f) return false;
                }
            }
        }
        return true;
    }

    /// <summary>À quelle distance de a le segment ab entre-t-il dans le passage de cd (ou en sort-il, si « first » est faux) ?</summary>
    private float PassageAt((float x, float y) a, (float x, float y) b, (float x, float y) c, (float x, float y) d, bool first)
    {
        float length = Distance(a.x, a.y, b.x, b.y), found = first ? length : 0f;
        for (float t = 0f; t <= length; t += 0.1f)
        {
            var p = (a.x + (b.x - a.x) * t / length, a.y + (b.y - a.y) * t / length);
            if (SegmentGap(p, p, c, d) >= PassGap) continue;
            if (first) return t;
            found = t + 0.1f;
        }
        return found;
    }

    /// <summary>L'attelage o est-il arrêté, de proche en proche, derrière l'attelage s ?</summary>
    private bool Behind(int o, int s)
    {
        for (int n = 0; n < Sledges.Count && o >= 0; n++, o = Sledges.Blocker[o]) if (Sledges.Blocker[o] == s) return true;
        return false;
    }

    /// <summary>Trajet qui reste à l'attelage s jusqu'à la sortie du carrefour.</summary>
    private void PathInGate(List<(float x, float y)> path, int s, int gate)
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
            if (d < 0.05f) continue;
            if (InGate(gate, legs[k].X, legs[k].Y)) { path.Add((legs[k].X, legs[k].Y)); continue; }
            // Première étape au-delà : on s'arrête au bord, une longueur de corde plus loin.
            float t = 0f;
            while (t < d && (t < 0.4f || InGate(gate, x + dx * t / d, y + dy * t / d))) t += 0.2f;
            t = MathF.Min(d, t + RopeLength(s));
            path.Add((x + dx * t / d, y + dy * t / d));
            return;
        }
    }
}
