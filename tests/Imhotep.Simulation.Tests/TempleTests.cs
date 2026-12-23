using System.Text;
using Imhotep.Simulation.Excavation;

namespace Imhotep.Simulation.Tests;

/// <summary>Le grand temple d'Abou Simbel : une falaise sculptée du haut vers le bas, puis un temple creusé droit vers le soleil.</summary>
public class TempleTests
{
    private static TombSimulation Start(uint seed = 1234, Action<TombDefinition>? change = null)
    {
        var def = TombDefinition.FromJson(TestData.MonumentJson("abou_simbel"));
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
            if (t % 20 == 0) each?.Invoke();
        }
        Assert.True(stop(), "rien n'est arrivé");
    }

    [Fact]
    public void La_falaise_descend_du_haut_vers_le_bas_et_personne_ne_travaille_sous_personne()
    {
        var sim = Start();
        bool entered = false;
        Until(sim, () => sim.TempleOpen, _ => 0, () =>
        {
            for (int b = 0; b < sim.Bands; b++)
            {
                int cut = sim.RowsDone(b, FaceWork.Cut), carved = sim.RowsDone(b, FaceWork.Carve), painted = sim.RowsDone(b, FaceWork.Paint);
                Assert.True(cut >= carved && carved >= painted);
                if (b > 0) Assert.True(Math.Abs(cut - sim.RowsDone(b - 1, FaceWork.Cut)) <= 1, "une terrasse sans marche dangereuse");
            }
            entered |= !sim.TempleOpen && sim.Stage.Any(s => s != CellStage.Rock);
        });
        Assert.False(entered); // on n'entre pas dans la montagne avant que la taille touche le sol
        Assert.True(sim.FaceShare(FaceWork.Carve) > 0.2f);
    }

    [Theory, InlineData(0, 3), InlineData(2, 0)]
    public void Le_soleil_juge_les_visees(int order, int statues)
    {
        var sim = Start();
        Until(sim, () => sim.IsComplete, i => order);
        Assert.Equal(statues, sim.LitStatues);
        var j = Judgement.Of(sim)!;
        Assert.Equal(statues, j.LitStatues);
        Assert.Contains(j.Lines(), l => l.Name == "Dieux éclairés par le soleil" && l.Good == statues >= 2);
        Assert.Contains(sim.Mornings!, j.Speech());
        Assert.True(sim.FacadeDone);
        for (int i = 0; i < sim.Workers.Count; i++) Assert.True(sim.Workers.Z[i] >= 0);
    }

    [Theory, InlineData(1), InlineData(7), InlineData(77), InlineData(2024)]
    public void Viser_a_l_oeil_ne_paie_jamais_par_chance(int seed)
    {
        var sim = Start((uint)seed);
        Until(sim, () => sim.IsComplete, i => sim.Config.Tomb.Incidents![i].Orders.Any(o => o.Drift > 0) ? 2 : 0);
        Assert.InRange(sim.LitStatues, 0, 2);
        Assert.True(sim.AxisGap >= MathF.Abs(sim.AxisDrift));
    }

    [Fact]
    public void Une_fissure_ignoree_peut_briser_le_colosse_pour_toujours()
    {
        var sim = Start(7, d => d.Incidents!.Single(i => i.OnFacade && !i.Aim).Orders[2].Risk = 1f);
        Until(sim, () => sim.ColossusBroken, i => sim.PlaceOf(i) == "La façade" && i > 0 ? 2 : 0);
        var fall = Assert.Single(sim.Register, e => e.Kind == TombEventKind.RockFell);
        Assert.Equal(-1, sim.IncidentRoom(fall.Incident));
        var j = Judgement.SoFar(sim)!;
        Assert.True(j.ColossusBroken);
        Assert.Equal(0, j.RockFalls); // un colosse n'est pas un plafond
        Assert.Equal(fall.B, j.Hurt);
    }

    [Theory, InlineData(500), InlineData(1900)]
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
        for (int i = 0; i < s.Workers.Count; i++) text.Append($"{s.Workers.State[i]} {s.Workers.X[i]:F2} {s.Workers.Y[i]:F2} {s.Workers.Z[i]:F2};");
        return text.Append(s.DugCells).ToString();
    }
}
