using Imhotep.Simulation.Excavation;
using Imhotep.Simulation.Save;
using Imhotep.Simulation.World;

namespace Imhotep.Simulation.Today;

/// <summary>
/// Quarante-cinq siècles sur une pyramide : une copie du chantier perd son parement, son sommet et une part de ses arêtes.
/// La partie du joueur n'est jamais touchée. Le même chantier donne toujours la même ruine.
/// </summary>
public static class Weathering
{
    public static Simulation Of(Simulation built, Wear wear)
    {
        var sim = SaveSystem.Deserialize(SaveSystem.Serialize(built));
        sim.Today = true;
        Apply(sim, wear);
        return sim;
    }

    /// <summary>Une tombe ou un temple : copie du chantier, encombrée de débris là où l'on ne va plus. Ce qui manque aux murs se voit au dessin.</summary>
    public static TombSimulation Of(TombSimulation built, TodayEntry? now)
    {
        var wear = now?.Tomb;
        var sim = TombSave.Deserialize(TombSave.Serialize(built));
        sim.Today = true;
        sim.Ruined = now?.Pylon ?? new();
        for (int k = 0; k < sim.Rubble.Length; k++)
            sim.Rubble[k] = (byte)(wear != null && Roll(sim.Plan.Cells[k].X, sim.Plan.Cells[k].Y) < wear.Rubble ? 1 + (int)(Roll(k, 5) * 4) : 0);
        return sim;
    }

    private static float Roll(int a, int b) => ((uint)(a * 374761393 + b * 668265263) * 2654435761u >> 8) % 10007 / 10007f;

    private static void Apply(Simulation sim, Wear wear)
    {
        var (blocks, plan) = (sim.Blocks, sim.Plan);
        float layer = plan.Definition.Profile?.CourseMeters ?? 3.187f;
        int top = 0;
        for (int b = 0; b < blocks.Count; b++) if (blocks.IsInMonument(b)) top = Math.Max(top, blocks.Layer[b] + 1);
        float summit = top * layer - wear.TopLost;

        // D'abord le parement, puis ce qui n'est plus tenu : de haut en bas, une pierre ne tombe que si rien ne repose sur elle.
        foreach (int id in Enumerable.Range(0, blocks.Count).Where(blocks.IsInMonument).OrderByDescending(b => blocks.Layer[b]).ThenBy(b => b))
        {
            int bx = blocks.BX[id], by = blocks.BY[id], z = blocks.Layer[id];
            float low = z * layer, high = low + layer;
            if (high > summit + layer * 0.5f) { blocks.Lose(id); continue; }
            var c = plan.Courses[blocks.Course[id]];
            int side = Math.Min(Math.Min(bx - c.X0, c.X1 - 1 - bx), Math.Min(by - c.Y0, c.Y1 - 1 - by));
            // Distance à l'arête la plus proche, le long de la face.
            int edge = Math.Max(Math.Min(bx - c.X0, c.X1 - 1 - bx), Math.Min(by - c.Y0, c.Y1 - 1 - by));
            bool smooth = plan.Definition.Smooth;
            if (blocks.Casing[id] && smooth)
            {
                int along = side == Math.Min(bx - c.X0, c.X1 - 1 - bx) ? by : bx;
                float wave = Roll(along / 3, 7) * 0.7f + Roll(along, 8) * 0.3f;
                bool kept = wear.Casing.Any(k => low >= k.From - 0.1f + (k.From > 0 ? wave * k.Ragged : 0) && low < k.To - (k.To < summit - layer ? wave * k.Ragged : 0)
                    && edge >= k.Corners * (0.6f + 0.8f * Roll(z / 2, along % 2)) && Roll(id, 11) >= k.Holes);
                if (kept) continue;
                blocks.Lose(id);
                continue;
            }
            bool bare = plan.BlockIdAt(bx, by, z + 1) is var up && (up < 0 || !blocks.IsInMonument(up));
            if (!bare) continue;
            // Le bord d'une assise : à une pierre de l'extérieur, parement compris.
            int depth = smooth ? 1 : 0;
            if (side > depth) continue;
            float chance = edge <= depth + 1 ? wear.Edges : wear.Faces;
            if (Roll(id, 23) < chance) blocks.Lose(id);
        }
        for (int id = 0; id < blocks.Count; id++)
            if (blocks.IsInMonument(id) && (!plan.Definition.Smooth || !blocks.Casing[id])) blocks.Wear(id, (byte)(70 + 90 * Roll(id, 31)));
        sim.Site.Measure(blocks);
    }
}
