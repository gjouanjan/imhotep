using System.Text;
using Imhotep.Simulation.Excavation;

namespace Imhotep.Simulation.Tests;

/// <summary>Le Ramesséum : un temple entier, un colosse de mille tonnes et quarante-quatre magasins de brique.</summary>
public class RamesseumTests
{
    private static readonly GateShape Plan = GateShape.Ramesseum;

    private static TombSimulation Start(uint seed = 1234, Action<TombDefinition>? change = null)
    {
        var def = TombDefinition.FromJson(TestData.MonumentJson("ramesseum"));
        change?.Invoke(def);
        var sim = new TombSimulation(new TombConfig { Tomb = def, Seed = seed });
        sim.AttachSupply();
        return sim;
    }

    /// <summary>« order » répond à chaque question d'après son nom ; -1 laisse le contremaître trancher.</summary>
    private static void Until(TombSimulation sim, Func<bool> stop, Func<string, int>? order = null, Action? each = null, int seconds = 13000)
    {
        for (int t = 0; t < seconds * sim.Config.TickRate && !stop(); t++)
        {
            sim.Step();
            if (order != null && sim.RockWaiting is var i and >= 0 && order(sim.Config.Tomb.Incidents![i].Title) is var o and >= 0) sim.OrderRock(o);
            each?.Invoke();
        }
        Assert.True(stop(), "rien n'est arrivé");
    }

    [Fact]
    public void Le_temple_a_les_mesures_publiees()
    {
        Assert.InRange(2 * Plan.Half, 69, 70);
        Assert.Equal(22, Plan.High);
        Assert.InRange(-Plan.CourtEnd - GateShape.Deep, 42, 44); // première cour, 43 m de profondeur
        Assert.InRange(2 * Plan.CourtHalf, 52, 54);
        Assert.Equal(1, Plan.Monoliths.Count(m => m.Kind == MonolithKind.Giant));
        Assert.Equal(44, Plan.Magazines.Length);
        Assert.True(Plan.IsDomain && !GateShape.Louxor.IsDomain);
        // Aucun magasin sur un autre, aucun dans le temple.
        for (int a = 0; a < Plan.Magazines.Length; a++)
        {
            var m = Plan.Magazines[a];
            Assert.True(m.X > Plan.Half - 5 || m.X + m.Long < -Plan.Half + 5, $"le magasin {a} touche le temple");
            for (int b = 0; b < a; b++) Assert.False(Plan.Magazines[b] is var n && m.X < n.X + n.Long && n.X < m.X + m.Long && m.Y < n.Y + n.Wide - 0.01f && n.Y < m.Y + m.Wide - 0.01f, $"les magasins {a} et {b} se chevauchent");
        }
    }

    [Fact]
    public void Le_colosse_entre_par_l_ouverture_du_nord_quand_le_pylone_est_monte()
    {
        var sim = Start();
        int set = 0;
        var last = sim.Convoy;
        Until(sim, () => sim.IsComplete, null, () =>
        {
            var now = sim.Convoy;
            Assert.True(sim.MonolithsSet - set is 0 or 1);
            if (now.Phase != HaulPhase.Waiting) Assert.True(sim.Raised, "le contremaître attend la fin du pylône");
            if (now.Index == last.Index && now.Phase == HaulPhase.Loaded && last.Phase == HaulPhase.Loaded)
                Assert.True(MathF.Abs(now.X - last.X) + MathF.Abs(now.Y - last.Y) < 0.6f, $"la statue {now.Index} saute de {last} à {now}");
            if (sim.MonolithsSet > set)
            {
                var place = Plan.Monoliths[set];
                Assert.True(MathF.Abs(last.X - place.X) + MathF.Abs(last.Y - place.Y) < 1f, $"la statue {set} posée à {last.X:F1}, {last.Y:F1}");
            }
            (last, set) = (now, sim.MonolithsSet);
        });
        Assert.Equal((Plan.Monoliths.Length, 44), (sim.MonolithsSet, sim.MagazinesDone));
        Assert.True(sim.StoresDone && !sim.GapOpen && !sim.RearGapOpen);
        var j = Judgement.Of(sim)!;
        Assert.Equal("colosse d'un seul bloc", j.Domain);
        Assert.True(j.Gate == null && j.Hall == null && j.LitStatues == null && j.RockFalls == -1);
        Assert.Contains(j.Lines(), l => l.Name == "Colosse" && l.Good);
        Assert.DoesNotContain("bélisque", j.Speech() + j.Summary + string.Join(' ', j.Lines()));
        Assert.InRange(j.Year, 20, 23); // achevé vers l'an 21 ou 22
    }

    [Fact]
    public void La_hate_fend_le_colosse_et_couche_une_voute()
    {
        var sim = Start(7, d => { foreach (var o in d.Incidents!.SelectMany(i => i.Orders)) if (o.Risk > 0.4f) o.Risk = 1f; });
        bool early = false;
        Until(sim, () => sim.IsComplete, title => title switch { "Par où entrera le géant ?" => 0, "Tirer mille tonnes" => 1, "Couvrir les magasins" => 2, _ => 2 },
            () => early |= sim.MonolithsSet == 1 && sim.StonesLaid == 0);
        Assert.True(early, "le colosse est en place avant la première pierre");
        Assert.True(sim.GiantCracked && sim.VaultFell);
        var j = Judgement.Of(sim)!;
        Assert.True(j.ColossusBroken && j.VaultFell && j.Hurt > 0);
        Assert.Contains("fente", j.Speech());
        Assert.Contains("rouleaux copiés", j.Summary);
        Assert.Contains(j.Lines(), l => l.Name == "Colosse" && !l.Good);
        Assert.Equal(44, sim.MagazinesDone); // la voûte tombée est relevée
    }

    [Fact]
    public void Chaque_magasin_fini_agrandit_la_reserve_de_grain()
    {
        var sim = Start();
        Assert.Equal(0, sim.Supply!.ExtraMonths);
        Until(sim, () => sim.Supply.ExtraMonths > 0.35f);
        Assert.InRange(sim.MagazinesDone, 4, 8);
    }

    [Theory, InlineData(700), InlineData(3300), InlineData(5200), InlineData(7000)]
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
        for (int k = 0; k < s.Magazines.Length; k++) text.Append($"{s.MagazineShare(k):F4} ");
        for (int i = 0; i < s.Workers.Count; i++) text.Append($"{s.Workers.State[i]} {s.Workers.X[i]:F2} {s.Workers.Y[i]:F2} {s.Workers.Z[i]:F2};");
        return text.Append(s.Convoy).Append(s.MonolithsSet).Append(' ').Append(s.EarthBaskets).Append(' ').Append(s.BlocksReady).Append(' ').Append(s.StonesLaid).ToString();
    }
}
