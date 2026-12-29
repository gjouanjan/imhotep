using Imhotep.Simulation.Agents;
using Imhotep.Simulation.World;

namespace Imhotep.Simulation;

/// <summary>
/// Plan de circulation des attelages, déduit de l'implantation du chantier (<see cref="Construction.ConstructionSite"/>).
/// Chaque lieu se traverse à sens unique, pour que deux files ne se trouvent jamais face à face :
///
/// - entrepôt : entrée à l'ouest, trois allées vers l'est, sortie du côté de la rampe ; retour par l'allée nord ;
/// - carrière : on remonte la piste à l'est, on charge en redescendant le long du front ;
/// - quai : on entre au sud, on charge en remontant entre les deux rangs de blocs, on sort au nord ;
/// - rampe : montée du côté de l'entrepôt, descente de l'autre côté ;
/// - stationnement : rangs au sud de l'entrepôt ; on y vient par l'ouest, on en sort par l'est.
/// </summary>
public sealed partial class Simulation
{
    private const float LoadingLane = 20f;                 // le long du front de carrière, vers le sud
    private const float QuarryRoad = 21.1f;                // piste de la carrière, vers le nord
    private float ParkPitch => (GatesKept ? 1.6f : 3.05f) + ShortRope + RowGap * (Sledges.CrewSize / 2f - 1f); // d'un rang de stationnement au suivant

    private float WestGate => Site.YardTiles.X0 - 1f;
    private float ParkRoad => WestGate - 1.6f;              // vers le stationnement, du nord au sud
    private float ParkEast => GatesKept ? EastGate : ParkEnd + 1.5f;
    private float ParkEnd => ParkSpot(ParkPerRow - 1).x + 1.3f;
    /// <summary>Entre l'allée sud et le premier rang : à l'échelle réelle, ceux qui viennent se garer ne la partagent pas avec le quai.</summary>
    private float ParkMargin => GatesKept ? 2f : 1.1f;
    private float ParkStep => GatesKept ? 1.15f : 1.35f;
    private float EastGate => Site.YardTiles.X1 + 1.9f;
    /// <summary>Où l'on tourne dans l'allée nord : à l'échelle réelle, au large des équipes arrêtées au bout de l'entrepôt.</summary>
    private float ReturnTurn => GatesKept ? EastGate : EastGate - 1f;
    /// <summary>Voie de passage de la carrière, à côté de celles et ceux qui chargent.</summary>
    private float ThroughLane => GatesKept ? LoadingLane + 0.55f : LoadingLane;
    private float NorthAlley => Site.YardTiles.Y0 - 0.9f;
    private float SouthAlley => Site.YardTiles.Y1 + 1.7f;
    private int RoadRow => Site.EntryY + 6;

    /// <summary>Allée qui dessert un emplacement de l'entrepôt : une pour deux rangs de blocs.</summary>
    private float YardLane(float slotY) => Site.YardTiles.Y0 + 1f + 2f * MathF.Floor((slotY - Site.YardTiles.Y0) / 2f);

    private int ParkPerRow => GatesKept ? 8 : 12;

    /// <summary>Place de stationnement d'un attelage, tourné vers le sud.</summary>
    private (float x, float y) ParkSpot(int k) => (Site.YardTiles.X0 + 0.3f + k % ParkPerRow * ParkStep, SouthAlley + ParkMargin + k / ParkPerRow * ParkPitch);

    /// <summary>Attelage encore à sa place de stationnement, avec une mission.</summary>
    private bool Parked(int s)
    {
        var sl = Sledges;
        if (sl.LegPos[s] != 0 || !sl.HasRoute(s)) return false;
        var (x, y) = ParkSpot(s);
        return Distance(sl.X[s], sl.Y[s], x, y) < 0.5f && Distance(sl.LeadX[s], sl.LeadY[s], sl.X[s], sl.Y[s] + RopeLength(s)) < 0.3f;
    }

    /// <summary>Les attelages garés partent un par un, à intervalle régulier, et seulement dans une allée libre.</summary>
    private bool MayDepart(int s)
    {
        if (Tick % (Config.TickRate * 2) != 0 || !AlleyFree(s)) return false;
        for (int o = 0; o < s; o++) if (Parked(o) && AlleyFree(o)) return false;
        return true;
    }

    private bool AlleyFree(int s)
    {
        var sl = Sledges;
        float x = sl.X[s], y = sl.Y[s];
        for (int o = 0; o < sl.Count; o++)
            if (o != s && sl.HasRoute(o) && !Parked(o) && sl.Waited[o] < 5f
                && sl.LeadX[o] > x - 3f && sl.X[o] < x + 1.6f && sl.Y[o] > y - 0.5f && sl.Y[o] < y + ParkPitch - 0.4f) return false;
        return true;
    }

    private enum Place { Elsewhere, Quarry, Quay, Yard, Park, High }

    private Place PlaceOf(float x, float y)
    {
        if (Site.InElevatedZone(x, y)) return Place.High;
        if (x < QuarryRoad + 0.9f) return Place.Quarry;
        var q = Site.QuayTiles;
        if (x >= q.X0 - 1.2f && y >= q.Y0 - 1 && y <= q.Y1 + 1) return Place.Quay;
        if (y > SouthAlley + 0.5f && x > WestGate - 0.4f && x < ParkEnd) return Place.Park;
        if (x < WestGate - 0.4f || x > EastGate + 0.7f) return Place.Elsewhere;
        return y >= Site.YardTiles.Y0 && y <= Site.YardTiles.Y1 + 1 ? Place.Yard : Place.Elsewhere;
    }

    /// <summary>Itinéraire d'un attelage jusqu'à (tx, ty), par les sens de circulation du chantier.</summary>
    private void Drive(int s, float tx, float ty)
    {
        var sl = Sledges;
        sl.ClearRoute(s);
        sl.Waited[s] = 0f;
        sl.Held[s] = 0f;
        sl.Gate[s] = 0; // nouveau trajet : il se réserve de nouveau
        var legs = sl.Legs[s];
        void To(float x, float y) => legs.Add(Leg.To(x, y));
        float x = sl.X[s], y = sl.Y[s];
        Place from = PlaceOf(x, y), to = PlaceOf(tx, ty);
        var q = Site.QuayTiles;
        float up = Site.BandCenterY + Site.LaneOffset, down = Site.BandCenterY - Site.LaneOffset;
        float roadWest = Math.Max(RoadRow, Plan.TileY0 + Plan.TileD + 2), roadEast = roadWest + 1f;   // piste du quai, un sens par bord
        if (GatesKept) (roadWest, roadEast) = (roadEast, roadWest);

        // 1. Quitter le lieu où l'on est ; « hub » dit de quel côté de l'entrepôt on débouche.
        bool west = false;
        switch (from)
        {
            case Place.High:
                DescendWrap(s, legs);
                To(Site.EntryCenterX + 0.8f, down);
                To(Site.EntryCenterX - 1.2f, down);
                break;
            case Place.Quarry when to != Place.Quarry:
                if (y < RoadRow - 1f)
                {
                    if (GatesKept && y < RoadRow - 3f) To(ThroughLane, y + 2f);
                    To(ThroughLane, RoadRow - 0.6f);
                }
                else if (y > RoadRow + 1f || GatesKept)
                {
                    To(LoadingLane, y + 1.6f); // demi-tour au bout du front, puis on remonte par la piste
                    To(QuarryRoad, y + 1.6f);
                    To(QuarryRoad, RoadRow + 1.6f);
                }
                To(WestGate - 0.6f, RoadRow);
                west = true;
                break;
            case Place.Quay when to != Place.Quay && GatesKept:
                To(QuayLane, q.Y1 + 0.2f);
                if (Site.BasinTiles != null)
                {
                    // Une seule porte dans le mur du bassin : on sort par sa moitié sud, on entre par sa moitié nord.
                    To(q.X0 + 1.2f, q.Y1 + 0.2f);
                    To(q.X0 + 1.2f, Site.BasinGate.Last + 0.2f);
                    To(q.X0 - 1.7f, Site.BasinGate.Last + 0.2f);
                    To(q.X0 - 1.7f, roadWest);
                }
                else
                {
                    To(q.X0, q.Y1 + 1.2f);
                    To(q.X0 - 0.4f, roadWest);
                }
                To(EastGate + 0.9f, roadWest);
                To(EastGate + 0.9f, SouthAlley + 0.4f);
                To(EastGate + 0.4f, SouthAlley);
                To(WestGate, SouthAlley);
                west = true;
                break;
            case Place.Quay when to != Place.Quay:
                To(QuayLane, q.Y0 + 0.4f);
                To(q.X0 - 1.6f, q.Y0 + 0.4f);
                To(q.X0 - 2f, q.Y0 + 2.5f);
                if (roadWest > q.Y0 + 4f) To(q.X0 - 2f, roadWest);
                To(EastGate + 2f, roadWest);
                To(EastGate + 0.4f, SouthAlley);
                To(WestGate, SouthAlley);
                west = true;
                break;
            case Place.Park:
                float front = SouthAlley + ParkMargin - 1.1f, alley = front + (MathF.Floor((y - front) / ParkPitch) + 1f) * ParkPitch;
                if (Distance(x, y, ParkSpot(s).x, ParkSpot(s).y) < 0.5f) To(x, y);
                To(x, alley - 0.2f);
                To(ParkEast, alley);
                To(ParkEast, SouthAlley - 1f);
                break;
            case Place.Yard:
                if (to == Place.Yard && ty == ParkSpot(s).y) break;
                if (to == Place.Yard && tx > x + 1f && YardLane(ty) == YardLane(y)) { To(tx, ty); To(tx, ty); return; } // plus loin dans la même allée
                To(EastGate, YardLane(y));
                break;
        }

        // 2. Rejoindre le lieu où l'on va.
        switch (to)
        {
            case Place.High:
                To(Site.EntryCenterX - 0.4f, up + 1.6f);
                To(Site.EntryCenterX + 0.8f, up);
                ClimbWrap(s, legs);
                To(tx, ty);
                break;
            case Place.Yard:
                if (!west) { To(ReturnTurn, NorthAlley); To(WestGate, NorthAlley); }
                To(WestGate, YardLane(ty));
                To(tx, ty);
                break;
            case Place.Quarry:
                if (west) To(WestGate - 0.6f, NorthAlley);
                else { To(ReturnTurn, NorthAlley); To(WestGate, NorthAlley); }
                if (ty - 1.6f > NorthAlley)
                {
                    To(ThroughLane, NorthAlley);
                    if (GatesKept && ty - 2.6f > NorthAlley) To(ThroughLane, ty - 2.4f);
                    if (GatesKept) To(LoadingLane, ty - 1.4f);
                }
                else
                {
                    To(QuarryRoad, NorthAlley - 1f);
                    To(QuarryRoad, ty - 1.6f);
                    To(LoadingLane, ty - 1.6f);
                }
                To(tx, ty);
                break;
            case Place.Quay when GatesKept:
                if (west) { To(WestGate, RoadRow); To(EastGate, RoadRow); }
                if (from == Place.Park) To(EastGate, SouthAlley - 1f);
                To(EastGate + 1.7f, MathF.Min(SouthAlley, roadEast - 0.5f));
                To(EastGate + 2f, roadEast);
                if (Site.BasinTiles != null)
                {
                    To(q.X0 - 2.65f, roadEast);
                    To(q.X0 - 2.65f, Site.BasinGate.First + 0.45f);
                    To(q.X0 + 1.2f, Site.BasinGate.First + 0.45f);
                    To(q.X0 + 1.2f, q.Y0 + 0.2f);
                }
                else
                {
                    To(q.X0 - 2f, roadEast);
                    To(q.X0 - 1.6f, q.Y0 + 0.2f);
                }
                To(QuayLane, q.Y0 + 0.2f);
                To(tx, ty);
                break;
            case Place.Quay:
                if (west) { To(WestGate, RoadRow); To(EastGate, RoadRow); }
                if (from != Place.Park) To(EastGate + 2f, roadEast);
                else if (roadEast > Plan.TileY0 + Plan.TileD) To(Plan.TileX0 - 2f, roadEast); // sans couper l'angle du monument
                To(q.X0 - 1f, roadEast);
                To(q.X0 - 0.6f, q.Y1 + 0.2f);
                To(QuayLane, q.Y1 + 0.2f);
                To(tx, ty);
                break;
            case Place.Park:
                float row = ty - 1.1f;
                if (!west) { To(ReturnTurn, NorthAlley); To(ParkRoad, NorthAlley); }
                To(ParkRoad, row);
                To(tx, row);
                To(tx, ty);
                break;
            default:
                To(tx, ty);
                break;
        }
        To(tx, ty); // l'attelage passe par le but, puis tire le traîneau dessus (voir MoveTeam)
    }

    /// <summary>
    /// Ancienne sauvegarde : ses attelages, plus nombreux, se croisaient n'importe où, parfois l'un sur l'autre. Leurs charges
    /// sont rangées à l'entrepôt, ils retournent au stationnement, et le travail reprend par le nouveau plan de circulation.
    /// </summary>
    private void RestartTraffic()
    {
        var sl = Sledges;
        for (int s = 0; s < sl.Count; s++)
        {
            Repark(s);
            int b = sl.Block[s];
            if (b >= 0 && Blocks.State[b] == BlockState.Hauling) continue;
            if (b >= 0) Blocks.Holder[b] = -1;                                             // le bloc n'était pas encore chargé
            if (b >= 0 && sl.Job[s] == SledgeJob.ToYard) Site.YardSlotBlock[sl.DropSlot[s]] = -1;
            EndMission(s);
        }
        for (int s = 0; s < sl.Count; s++)
        {
            int b = sl.Block[s];
            if (b < 0) continue;
            int slot = sl.Job[s] == SledgeJob.ToYard ? sl.DropSlot[s] : FreeYardSlot();
            if (slot < 0) // entrepôt plein : la livraison repart du stationnement
            {
                sl.State[s] = SledgeState.ToDrop;
                Drive(s, Berth(s).X, Berth(s).Y);
                continue;
            }
            Site.YardSlotBlock[slot] = b;
            Blocks.State[b] = BlockState.Stored;
            Blocks.Where[b] = BlockSite.Yard;
            Blocks.Slot[b] = (short)slot;
            Blocks.Holder[b] = -1;
            EndMission(s);
        }
    }

    private void EndMission(int s)
    {
        var sl = Sledges;
        sl.State[s] = SledgeState.Idle;
        sl.Job[s] = SledgeJob.None;
        sl.Block[s] = sl.DropSlot[s] = -1;
        sl.Timer[s] = 0f;
        sl.ClearRoute(s);
    }

    /// <summary>Remet un attelage et ses haleurs à leur place de stationnement.</summary>
    private void Repark(int s)
    {
        var sl = Sledges;
        var (x, y) = ParkSpot(s);
        sl.X[s] = sl.PrevX[s] = x; sl.Y[s] = sl.PrevY[s] = y; sl.Z[s] = sl.PrevZ[s] = 0f;
        sl.DirX[s] = 0f; sl.DirY[s] = 1f;
        sl.Straighten(s, RopeLength(s));
        for (int k = 0; k < sl.CrewSize; k++)
        {
            int i = sl.CrewOf(s, k);
            if (i < 0 || Workers.State[i] != WorkerState.InTeam) continue;
            var (cx, cy) = CrewSpot(s, k);
            Workers.X[i] = Workers.PrevX[i] = cx; Workers.Y[i] = Workers.PrevY[i] = cy; Workers.Z[i] = Workers.PrevZ[i] = 0f;
        }
    }

    /// <summary>Allée du quai, entre les deux rangs de blocs débarqués.</summary>
    private float QuayLane => Site.QuayTiles.X1 - 1.25f;
}
