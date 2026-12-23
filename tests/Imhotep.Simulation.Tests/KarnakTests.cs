using System.Text;
using Imhotep.Simulation.Excavation;

namespace Imhotep.Simulation.Tests;

/// <summary>La grande salle hypostyle de Karnak : on hausse le sol avec les pierres, puis on vide la salle et on la sculpte.</summary>
public class KarnakTests
{
    private static TombSimulation Start(uint seed = 1234, Action<TombDefinition>? change = null)
    {
        var def = TombDefinition.FromJson(TestData.MonumentJson("karnak_hypostyle"));
        change?.Invoke(def);
        var sim = new TombSimulation(new TombConfig { Tomb = def, Seed = seed });
        sim.AttachSupply();
        return sim;
    }

    /// <summary>Mène le chantier jusqu'à la condition ; « order » répond à chaque question, -1 laisse le contremaître trancher.</summary>
    private static void Until(TombSimulation sim, Func<bool> stop, Func<int, int>? order = null, Action? each = null, int seconds = 9000)
    {
        for (int t = 0; t < seconds * sim.Config.TickRate && !stop(); t++)
        {
            sim.Step();
            if (order != null && sim.RockWaiting is var i and >= 0 && order(i) is var o and >= 0) sim.OrderRock(o);
            each?.Invoke();
        }
        Assert.True(stop(), "rien n'est arrivé");
    }

    private static Func<int, int> Look(TombSimulation sim, params string[] looks) =>
        i => Math.Max(0, sim.Config.Tomb.Incidents![i].Orders.FindIndex(o => looks.Contains(o.Look)));

    [Fact]
    public void La_salle_a_les_colonnes_du_releve()
    {
        Assert.Equal(134, Enumerable.Range(0, HallShape.Rows).Sum(r => HallShape.ColumnsY(r).Count()));
        Assert.Equal(12, Enumerable.Range(0, HallShape.Rows).Where(HallShape.Nave).Sum(r => HallShape.ColumnsY(r).Count()));
        Assert.True(HallShape.GreatColumn > HallShape.SmallColumn);
        Assert.InRange(2 * HallShape.HalfWidth, 100, 106); // 103 m du nord au sud
        Assert.InRange(HallShape.Deep, 50, 54); // 52 m d'ouest en est
    }

    [Fact]
    public void Les_pierres_montent_avec_la_terre_puis_la_terre_descend_en_gradins()
    {
        var sim = Start();
        var before = Enumerable.Range(0, sim.SledgeCount).Select(sim.SledgeOf).ToArray();
        int laid = 0;
        float fill = 0;
        bool raised = false;
        Until(sim, () => sim.IsComplete, Look(sim, "dalles", "caissons", "leve"), () =>
        {
            Assert.True(sim.StonesLaid >= laid);
            if (!sim.Raised)
            {
                Assert.True(sim.FillZ >= fill, "la terre ne redescend pas avant le toit");
                if (sim.StonesLaid > laid)
                {
                    int load = sim.Hall!.StonesPerTrip, level = sim.Courses[(sim.StonesLaid - 1) / load * load].Level;
                    // On ne lève jamais une charge : le sol est à sa portée, à une assise près.
                    Assert.True(sim.FillZ >= Math.Min(level, HallShape.NaveTop - 1) - 1.6f, $"assise {level} posée sur {sim.FillZ:F1} m de terre");
                }
                Assert.Equal(0, sim.FaceShare(FaceWork.Cut));
                fill = sim.FillZ;
            }
            else
            {
                raised = true;
                for (int r = 1; r < HallShape.Rows; r++)
                    if (!HallShape.Nave(r) && !HallShape.Nave(r - 1)) Assert.True(sim.FillAt(r - 1) - sim.FillAt(r) is >= -1.01f and <= 4.01f, $"rangées {r - 1} et {r} : une marche trop haute");
            }
            laid = sim.StonesLaid;
            var now = Enumerable.Range(0, sim.SledgeCount).Select(sim.SledgeOf).ToArray();
            for (int k = 0; k < now.Length; k++)
            {
                if (now[k].Moving && before[k].Moving && now[k].Loaded == before[k].Loaded)
                    Assert.True(MathF.Abs(now[k].X - before[k].X) + MathF.Abs(now[k].Y - before[k].Y) < 0.6f, $"traîneau {k} : de {before[k]} à {now[k]}");
                for (int j = 0; j < k; j++)
                    if (now[k] is { Moving: true, Loaded: true } && now[j] is { Moving: true, Loaded: true })
                        Assert.True(MathF.Abs(now[k].X - now[j].X) + MathF.Abs(now[k].Y - now[j].Y) > 3f, $"les traîneaux {j} et {k} se chevauchent");
            }
            before = now;
        });
        Assert.True(raised);
        Assert.Equal(sim.Courses.Count, sim.StonesLaid);
        Assert.False(sim.ColumnFell || sim.RampSlid);
        var j = Judgement.Of(sim)!;
        Assert.Equal(("relief levé du nord au sud", 0, false), (j.Hall, j.Hurt, j.ColossusBroken));
        Assert.Contains("d'un bout à l'autre", j.Speech(), StringComparison.OrdinalIgnoreCase);
        Assert.Null(j.LitStatues);
        Assert.Equal(-1, j.RockFalls);
    }

    [Fact]
    public void La_hate_se_voit_sur_la_pierre()
    {
        var sim = Start(7, d => { d.Incidents![0].Orders[0].Risk = 1f; d.Incidents[1].Orders[2].Risk = 1f; });
        Until(sim, () => sim.IsComplete, i => i switch { 0 => 0, 1 => 2, 2 => 1, _ => 2 });
        Assert.True(sim.ColumnFell && sim.RampSlid);
        Assert.Equal(2, sim.Register.Count(e => e.Kind == TombEventKind.RockFell));
        var j = Judgement.Of(sim)!;
        Assert.True(j.ColossusBroken && j.Hurt > 0);
        Assert.Contains("une bague de maçon", j.Speech());
        Assert.Contains("ternies par la poussière", j.WallFaults);
        Assert.Contains("sans dieux", j.WallFaults);
        Assert.Contains(j.Lines(), l => l.Name == "Colonnes" && !l.Good);
        Assert.DoesNotContain("colosse", j.Summary);
        Assert.InRange(j.Year, sim.Config.Tomb.Reign!.FirstYear + 5, sim.Config.Tomb.Reign.Judgement!.Expected); // aller vite tient au moins la date
    }

    [Theory, InlineData(500), InlineData(2300), InlineData(4200)]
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
        return text.Append(s.EarthBaskets).Append(' ').Append(s.BlocksReady).Append(' ').Append(s.StonesLaid).ToString();
    }
}
