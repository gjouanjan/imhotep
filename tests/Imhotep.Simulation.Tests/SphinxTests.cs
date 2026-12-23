using System.Text;
using Imhotep.Simulation.Excavation;

namespace Imhotep.Simulation.Tests;

/// <summary>Le Grand Sphinx : une statue dégagée d'une butte, dont le fossé donne les pierres du temple voisin.</summary>
public class SphinxTests
{
    private static TombSimulation Start(uint seed = 1234, Action<TombDefinition>? change = null)
    {
        var def = TombDefinition.FromJson(TestData.MonumentJson("sphinx"));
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

    [Fact]
    public void Les_pierres_attendent_la_roche_et_les_traineaux_ne_se_chevauchent_pas()
    {
        var sim = Start();
        var before = Enumerable.Range(0, sim.SledgeCount).Select(sim.SledgeOf).ToArray();
        int laid = 0;
        Until(sim, () => sim.IsComplete, null, () =>
        {
            Assert.True(sim.StonesLaid >= laid);
            if (laid == 0 && sim.StonesLaid > 0) Assert.True(sim.FaceShare(FaceWork.Cut) >= sim.Carved!.FirstStoneAt, "une pierre avant la roche dont elle vient");
            laid = sim.StonesLaid;
            var now = Enumerable.Range(0, sim.SledgeCount).Select(sim.SledgeOf).ToArray();
            for (int k = 0; k < now.Length; k++)
            {
                // Tant qu'il roule, un traîneau avance d'un pas ; il ne saute pas d'un bout à l'autre du chantier.
                if (now[k].Moving && before[k].Moving && now[k].Loaded == before[k].Loaded)
                    Assert.True(MathF.Abs(now[k].X - before[k].X) + MathF.Abs(now[k].Y - before[k].Y) < 0.6f, $"traîneau {k} : de {before[k]} à {now[k]}");
                for (int j = 0; j < k; j++)
                    if (now[k] is { Moving: true, Loaded: true } && now[j] is { Moving: true, Loaded: true })
                        Assert.True(MathF.Abs(now[k].X - now[j].X) + MathF.Abs(now[k].Y - now[j].Y) > 3f, $"les traîneaux {j} et {k} se chevauchent");
            }
            before = now;
        });
        Assert.Equal(sim.Stones.Count, sim.StonesLaid);
        Assert.Equal(24, sim.Stones.Count(s => s.Pillar));
        Assert.True(sim.FacadeDone);
        var j = Judgement.Of(sim)!;
        Assert.InRange(j.Year, sim.Config.Tomb.Reign!.FirstYear + 5, 24);
        Assert.DoesNotContain("barbe divine", j.Sphinx!);
    }

    [Fact]
    public void Les_ordres_changent_le_sphinx_et_le_jugement()
    {
        var sim = Start();
        Until(sim, () => sim.IsComplete, i => sim.Config.Tomb.Incidents![i].Orders.FindIndex(o => o.Look is "barbe" or "comble" or "nu" or "granit"));
        foreach (string look in new[] { "barbe", "comble", "nu", "granit" }) Assert.True(sim.Looks(look), look);
        Assert.False(sim.Looks("habille"));
        var j = Judgement.Of(sim)!;
        Assert.Equal("barbe divine, corps en roche nue", j.Sphinx);
        Assert.Contains("la barbe des dieux", j.Speech());
        Assert.Contains(j.Lines(), l => l.Name == "Le roi remarque" && !l.Good);
    }

    [Fact]
    public void La_faille_taillee_comme_ailleurs_peut_ouvrir_la_hanche()
    {
        var sim = Start(7, d => d.Incidents![1].Orders[2].Risk = 1f);
        Until(sim, () => sim.ColossusBroken, i => i == 1 ? 2 : 0);
        var fall = Assert.Single(sim.Register, e => e.Kind == TombEventKind.RockFell);
        Assert.Equal(1, fall.Incident);
        Assert.Contains(Judgement.SoFar(sim)!.Lines(), l => l.Name == "Le Sphinx" && l.Value.EndsWith("une hanche brisée") && !l.Good);
    }

    [Theory, InlineData(500), InlineData(2300)]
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
        return text.Append(s.DugCells).Append(' ').Append(s.StonesLaid).ToString();
    }
}
