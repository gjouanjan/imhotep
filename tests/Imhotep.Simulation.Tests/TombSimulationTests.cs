using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Excavation;
using Imhotep.Simulation.Save;
using Xunit.Abstractions;

namespace Imhotep.Simulation.Tests;

public class TombSimulationTests
{
    private readonly ITestOutputHelper _out;
    public TombSimulationTests(ITestOutputHelper output) => _out = output;

    private static TombSimulation Start(string id, uint seed = 42) =>
        new(new TombConfig { Tomb = TombDefinition.FromJson(TestData.MonumentJson(id)), Seed = seed });

    private static void Run(TombSimulation sim, int seconds)
    {
        for (int t = 0; t < seconds * 20 && !sim.IsComplete; t++) sim.Step();
    }

    [Theory, MemberData(nameof(TombPlanTests.AllTombs), MemberType = typeof(TombPlanTests))]
    public void Chaque_tombe_se_creuse_se_decore_et_recoit_son_sarcophage(string id)
    {
        var sim = Start(id);
        int bare = Enumerable.Range(0, sim.Bands).Sum(b => sim.RowsDone(b, FaceWork.Cut)); // au-dessus de la crête d'une butte, il n'y a rien à abattre
        Run(sim, 3 * 3600);
        _out.WriteLine($"{id} : {sim.Workers.Count} ouvriers, {sim.Tick / 20 / 60.0:F0} min de jeu, tick moyen {sim.Stats.AvgTickMs:F3} ms, max {sim.Stats.MaxTickMs:F1} ms");
        Assert.True(sim.IsComplete, $"{id} bloquée à {sim.Progress:P0} : {string.Join(" / ", sim.Blockers())}");
        Assert.All(sim.Rubble, r => Assert.Equal(0, r));
        for (int k = 0; k < sim.Stage.Length; k++) Assert.Equal(sim.TargetOf(sim.Plan.Cells[k].Room), sim.Stage[k]);
        // Toute la roche abattue est passée par le tas de déblais.
        int expected = sim.Plan.Cells.Sum(c => Math.Max(1, (int)Math.Round(c.Height / 2.2f, MidpointRounding.AwayFromZero)));
        // Dans une salle à colonnes ou devant un pylône, la terre des tranchées ressert aussitôt : il ne sort que celle qui a porté les pierres, et les gravats d'une colonne reprise.
        if (sim.IsBuilt) expected = sim.ColumnFell ? 15 : 0;
        // Un temple y ajoute les éclats de sa façade ; l'allée devant sa porte est taillée avec elle.
        if (sim.IsTemple) expected += 3 * (sim.Bands * sim.Front!.Height - bare) - (sim.IsStatue || sim.IsBuilt ? 0 : sim.Plan.RoomCells[0].Count);
        Assert.Equal(expected, sim.DumpedBaskets);
    }

    [Theory]
    [InlineData("kv20"), InlineData("kv34"), InlineData("kv35"), InlineData("wv22")]
    public void Les_depots_de_fondation_precedent_le_premier_coup_de_pic(string id)
    {
        var sim = Start(id);
        int count = sim.Config.Tomb.Deposits!.Count;
        while (sim.Founding) { Assert.Equal(0, sim.DugCells); Assert.Equal("Dépôts de fondation", sim.Phase.Name); sim.Step(); }
        Assert.Equal(count, sim.DepositsBuried);
        Run(sim, 120);
        Assert.True(sim.DugCells > 0);
        Assert.False(Start("kv62").Founding); // aucun dépôt n'y est connu
    }

    [Fact]
    public void On_ne_creuse_que_depuis_une_case_ouverte_et_on_ne_decore_qu_une_salle_degagee()
    {
        var sim = Start("kv62");
        for (int t = 0; t < 20 * 60 * 20 && !sim.IsComplete; t++)
        {
            var before = sim.Stage.ToArray();
            sim.Step();
            for (int k = 0; k < before.Length; k++)
            {
                if (before[k] == sim.Stage[k]) continue;
                Assert.Equal(before[k] + 1, sim.Stage[k]); // jamais d'étape sautée
                int room = sim.Plan.Cells[k].Room;
                if (sim.Stage[k] >= CellStage.Dressed) Assert.True(sim.RoomReached(room, CellStage.Cut) && sim.RoomRubble(room) == 0);
            }
        }
        Assert.True(sim.IsComplete);
    }

    [Fact]
    public void Sans_porteurs_le_chantier_s_etouffe_et_le_dit()
    {
        var sim = Start("kv62");
        sim.AutoAssign = false;
        while (sim.Reassign(Role.RubblePorter, Role.Digger)) { }
        Run(sim, 600);
        Assert.False(sim.IsComplete);
        Assert.Equal(0, sim.DumpedBaskets);
        Assert.Contains(sim.Blockers(), b => b.Contains("Porteurs") || b.Contains("porteurs"));
    }

    [Fact]
    public void Sans_huile_le_travail_souterrain_ralentit()
    {
        var sim = Start("kv62");
        int deep = sim.Plan.RoomCells[sim.Plan.BurialRoom][0];
        float lit = sim.WorkRate(deep);
        sim.Oil = 0;
        Assert.InRange(sim.WorkRate(deep), 0.01f, lit * 0.4f);
        Assert.Equal(1f, sim.WorkRate(sim.Plan.RoomCells[0][0])); // l'entrée est à ciel ouvert
    }

    [Theory, InlineData(90), InlineData(400), InlineData(1000)]
    public void Une_partie_rechargee_continue_a_l_identique(int seconds)
    {
        var a = Start("kv62");
        Run(a, seconds);
        var b = TombSave.Deserialize(TombSave.Serialize(a));
        Assert.Equal(TombSave.StateHash(a), TombSave.StateHash(b));
        for (int t = 0; t < 2000; t++) { a.Step(); b.Step(); }
        Assert.Equal(TombSave.StateHash(a), TombSave.StateHash(b));
    }

    [Fact]
    public void Les_ouvriers_marchent_a_5_km_h_meme_dans_une_ancienne_sauvegarde()
    {
        var sim = Start("kv62");
        Assert.InRange(sim.Workers.Speed.Average() * 3.6f, 4.8f, 5.2f);
        Assert.Equal(1, TombSimulation.SpeedLevels[0]);
        for (int i = 0; i < sim.Workers.Count; i++) sim.Workers.Speed[i] = 2f + i % 7 * 0.1f; // pas des premières versions
        var loaded = TombSave.Deserialize(TombSave.Serialize(sim));
        Assert.All(loaded.Workers.Speed, v => Assert.InRange(v, 1.24f, 1.54f));
    }

    [Fact]
    public void Une_sauvegarde_abimee_ou_d_un_autre_chantier_est_refusee()
    {
        var bytes = TombSave.Serialize(Start("kv62"));
        Assert.Throws<SaveCorruptedException>(() => SaveSystem.Deserialize(bytes));
        bytes[^3] ^= 0xFF;
        Assert.Throws<SaveCorruptedException>(() => TombSave.Deserialize(bytes));
    }
}
