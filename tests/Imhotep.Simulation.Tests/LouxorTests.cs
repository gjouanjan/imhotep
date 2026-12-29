using System.Text;
using Imhotep.Simulation.Excavation;

namespace Imhotep.Simulation.Tests;

/// <summary>L'entrée du temple de Louxor : un pylône monté avec sa rampe, puis six colosses et deux obélisques amenés par toutes les équipes.</summary>
public class LouxorTests
{
    private static TombSimulation Start(uint seed = 1234, Action<TombDefinition>? change = null)
    {
        var def = TombDefinition.FromJson(TestData.MonumentJson("louxor"));
        change?.Invoke(def);
        var sim = new TombSimulation(new TombConfig { Tomb = def, Seed = seed });
        sim.AttachSupply();
        return sim;
    }

    /// <summary>Mène le chantier jusqu'à la condition ; « order » répond à chaque question, -1 laisse le contremaître trancher.</summary>
    private static void Until(TombSimulation sim, Func<bool> stop, Func<int, int>? order = null, Action? each = null, int seconds = 9500)
    {
        for (int t = 0; t < seconds * sim.Config.TickRate && !stop(); t++)
        {
            sim.Step();
            if (order != null && sim.RockWaiting is var i and >= 0 && order(i) is var o and >= 0) sim.OrderRock(o);
            each?.Invoke();
        }
        Assert.True(stop(), "rien n'est arrivé");
    }

    [Fact]
    public void L_entree_a_les_mesures_publiees()
    {
        Assert.InRange(2 * GateShape.Louxor.Half, 64, 67);
        Assert.Equal(24, GateShape.Louxor.High);
        Assert.Equal((4, 2, 2), (Count(MonolithKind.Standing), Count(MonolithKind.Seated), Count(MonolithKind.Obelisk)));
        Assert.InRange(GateShape.ObeliskHigh, 22, 25);
        Assert.InRange(-GateShape.Louxor.CourtEnd - GateShape.Deep, 55, 59); // 57 m de cour
        Assert.All(GateShape.Louxor.Monoliths, m => Assert.True(MathF.Abs(m.X) > GateShape.GateHalf + 2, "la porte reste libre"));
        static int Count(MonolithKind kind) => GateShape.Louxor.Monoliths.Count(m => m.Kind == kind);
    }

    [Fact]
    public void Le_pylone_monte_la_rampe_descend_puis_les_geants_arrivent_un_par_un()
    {
        var sim = Start();
        int laid = 0, set = 0;
        var last = sim.Convoy;
        var before = Enumerable.Range(0, sim.SledgeCount).Select(sim.SledgeOf).ToArray();
        Until(sim, () => sim.IsComplete, i => i switch { 0 => 1, 1 => 0, 2 => 0, _ => 0 }, () =>
        {
            Assert.True(sim.StonesLaid >= laid);
            laid = sim.StonesLaid;
            Assert.True(sim.MonolithsSet - set is 0 or 1);
            var now = sim.Convoy;
            if (now.Phase != HaulPhase.Waiting) Assert.True(sim.Raised, "aucun géant avant la fin du pylône");
            if (now.Index == last.Index && now.Phase == HaulPhase.Loaded && last.Phase == HaulPhase.Loaded)
                Assert.True(MathF.Abs(now.X - last.X) + MathF.Abs(now.Y - last.Y) < 0.6f, $"le géant {now.Index} saute de {last} à {now}");
            if (sim.MonolithsSet > set)
            {
                var place = GateShape.Louxor.Monoliths[set];
                Assert.True(MathF.Abs(last.X - place.X) + MathF.Abs(last.Y - place.Y) < 1f, $"le géant {set} posé à {last.X:F1}, {last.Y:F1}");
            }
            (last, set) = (now, sim.MonolithsSet);
            var sledges = Enumerable.Range(0, sim.SledgeCount).Select(sim.SledgeOf).ToArray();
            for (int k = 0; k < sledges.Length; k++)
            {
                if (sledges[k].Moving && before[k].Moving && sledges[k].Loaded == before[k].Loaded)
                    Assert.True(MathF.Abs(sledges[k].X - before[k].X) + MathF.Abs(sledges[k].Y - before[k].Y) < 0.6f, $"traîneau {k} : de {before[k]} à {sledges[k]}");
                for (int j = 0; j < k; j++)
                    if (sledges[k] is { Moving: true, Loaded: true } && sledges[j] is { Moving: true, Loaded: true })
                        Assert.True(MathF.Abs(sledges[k].X - sledges[j].X) + MathF.Abs(sledges[k].Y - sledges[j].Y) > 3f, $"les traîneaux {j} et {k} se chevauchent");
            }
            before = sledges;
        });
        Assert.Equal(GateShape.Louxor.Monoliths.Length, sim.MonolithsSet);
        Assert.Equal(0, sim.CourtFill);
        var j = Judgement.Of(sim)!;
        Assert.Equal("la bataille de Qadech", j.Gate);
        Assert.Null(j.Hall);
        Assert.Null(j.LitStatues);
        Assert.Equal(-1, j.RockFalls);
        Assert.Contains("Thèbes", j.Speech());
        Assert.InRange(j.Year, 11, 13); // tout soigner prend du retard, pas une éternité
    }

    [Fact]
    public void La_hate_fend_l_obelisque()
    {
        var sim = Start(7, d => { d.Incidents![1].Orders[1].Risk = 1f; d.Incidents[3].Orders[2].Risk = 1f; });
        Until(sim, () => sim.IsComplete, i => i switch { 0 => 2, 1 => 1, 2 => 1, _ => 2 });
        Assert.True(sim.RampSlid && sim.ObeliskCracked);
        var j = Judgement.Of(sim)!;
        Assert.True(j.ColossusBroken && j.Hurt > 0);
        Assert.Contains("fente", j.Speech());
        Assert.Contains("un obélisque fendu", j.Summary);
        Assert.Contains("muette sur Qadech", string.Join(' ', j.WallFaults));
        Assert.Contains("anciens rois", string.Join(' ', j.WallFaults));
        Assert.Contains(j.Lines(), l => l.Name == "Obélisques" && !l.Good);
        Assert.DoesNotContain("colosse", j.Summary);
        Assert.InRange(j.Year, sim.Config.Tomb.Reign!.FirstYear + 5, sim.Config.Tomb.Reign.Judgement!.Expected); // aller vite tient au moins la date
    }

    [Theory, InlineData(500), InlineData(3300), InlineData(4700), InlineData(6400)]
    public void Une_partie_reprise_suit_le_meme_chemin(int seconds)
    {
        var a = Start(77);
        Until(a, () => a.Tick >= seconds * a.Config.TickRate, _ => 1);
        var b = Copy(a);
        b.AttachSupply();
        for (int t = 0; t < 120 * a.Config.TickRate; t++) { a.Step(); b.Step(); }
        Assert.Equal(State(a), State(b));
    }

    private static TombSimulation Copy(TombSimulation sim)
    {
        string path = Path.GetTempFileName();
        try { TombSave.SaveToFile(sim, path); return TombSave.LoadFromFile(path); }
        finally { File.Delete(path); }
    }

    private static string State(TombSimulation s)
    {
        var text = new StringBuilder();
        for (int b = 0; b < s.Bands; b++) text.Append($"{s.LineAt(b, FaceWork.Cut):F3} {s.LineAt(b, FaceWork.Carve):F3} {s.LineAt(b, FaceWork.Paint):F3} {s.ChipsAt(b)};");
        for (int k = 0; k < s.SledgeCount; k++) text.Append(s.SledgeOf(k));
        for (int i = 0; i < s.Workers.Count; i++) text.Append($"{s.Workers.State[i]} {s.Workers.X[i]:F2} {s.Workers.Y[i]:F2} {s.Workers.Z[i]:F2};");
        return text.Append(s.Convoy).Append(s.MonolithsSet).Append(' ').Append(s.EarthBaskets).Append(' ').Append(s.BlocksReady).Append(' ').Append(s.StonesLaid).ToString();
    }
}
