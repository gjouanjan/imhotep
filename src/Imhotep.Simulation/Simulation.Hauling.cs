using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Construction;

namespace Imhotep.Simulation;

/// <summary>
/// Effectif des équipes d'après le poids des pierres (« techniques.equipes_selon_poids »). Deux sortes d'attelages :
/// de petites équipes amènent les blocs à l'entrepôt, à plat ; de grandes équipes les montent par la rampe. Quand le
/// chantier apprend à mouiller le sable, il faut moins de bras : les haleurs en trop quittent l'équipe entre deux voyages.
/// </summary>
public sealed partial class Simulation
{
    private const float CourseRatio = 0.6365f;   // hauteur d'une assise pour un bloc de côté 1

    private bool ByWeight => Config.Monument.Techniques.TeamsByWeight;
    /// <summary>Sable mouillé devant les traîneaux.</summary>
    public bool WetTrack => Skills?.Has("sable_mouille") ?? true;
    /// <summary>Pente de la rampe : mètres montés par mètre parcouru.</summary>
    public float RampSlope => CourseRatio / Config.Monument.Ramp.Run;

    /// <summary>Attelage de rampe ; les autres roulent à plat, vers l'entrepôt.</summary>
    private static bool ClimbsRamp(int s) => s % 2 == 0;

    /// <summary>Haleurs qu'il faut à l'attelage s pour la plus lourde des pierres courantes, dans la limite de l'équipage maximal.</summary>
    private int WantedSize(int s)
    {
        if (!ByWeight) return Sledges.CrewSize;
        float heaviest = 0f;
        foreach (var m in Config.Monument.Materials.Values) heaviest = MathF.Max(heaviest, m.WeightMax / m.Helpers); // les pierres hors norme reçoivent du renfort
        return Math.Min(Sledges.CrewSize, Hauling.TeamSize(heaviest, ClimbsRamp(s) ? RampSlope : 0f, WetTrack));
    }

    /// <summary>Entre deux voyages, l'équipe prend l'effectif voulu ; ceux qui restent se resserrent à pied autour de la corde.</summary>
    private void ResizeTeam(int s)
    {
        var sl = Sledges;
        int size = WantedSize(s);
        if (size == sl.Size[s]) return;
        for (int k = size; k < sl.CrewSize; k++)
        {
            int i = sl.CrewOf(s, k);
            if (i < 0) continue;
            if (Workers.State[i] != WorkerState.InTeam) return; // il arrive : on attend qu'il soit là
        }
        for (int k = size; k < sl.CrewSize; k++)
        {
            int i = sl.CrewOf(s, k);
            if (i < 0) continue;
            sl.SetCrew(s, k, -1);
            BecomeIdle(i);
        }
        var (ax, ay) = RopeAxis(s);
        sl.Size[s] = size;
        sl.LeadX[s] = sl.X[s] + ax * RopeLength(s);
        sl.LeadY[s] = sl.Y[s] + ay * RopeLength(s);
    }

    /// <summary>Allure d'un traîneau chargé, de 0 à 1, selon l'équipe, la pierre, la pente et le sol.</summary>
    private float LoadedPace(int s, int b, bool uphill)
    {
        var tech = Config.Monument.Techniques;
        float climb = uphill ? tech.UphillFactor * Boost("montee") : 1f;
        float helpers = Plan.Material(Blocks.Material[b]).Helpers;
        if (ByWeight) return climb * Hauling.Pace((int)(Sledges.CrewCount(s) * helpers), Blocks.WeightTons[b], uphill ? RampSlope : 0f, WetTrack);
        return climb * Boost("traineau") * MathF.Min(1f, Sledges.CrewSize * tech.TonsPerHauler * helpers / MathF.Max(0.1f, Blocks.WeightTons[b]));
    }
}
