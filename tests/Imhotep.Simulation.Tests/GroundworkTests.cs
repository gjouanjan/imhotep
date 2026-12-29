using System.Text.Json.Nodes;
using Imhotep.Simulation.Core;
using Imhotep.Simulation.Monuments;
using Imhotep.Simulation.Save;

namespace Imhotep.Simulation.Tests;

/// <summary>Terrain, grand puits et puits de l'est : ce qui se fait avant la pierre qui les recouvre.</summary>
public class GroundworkTests
{
    /// <summary>Djéser avec des travaux abrégés : l'ordre est le même, l'attente plus courte.</summary>
    private static SimConfig Quick(uint seed = 42, float prebuilt = 0)
    {
        var def = TestData.Djeser;
        def.Groundwork!.Baskets = 2;
        def.Groundwork.BasketSeconds = 10;
        def.Groundwork.LevelSeconds = 20;
        def.Groundwork.Shafts!.Baskets = 4;
        def.Substructure!.DigSeconds = 20;
        def.Substructure.VaultSeconds = 20;
        return TestData.DjeserSite(seed, prebuilt) with { Monument = def };
    }

    private static void Until(Simulation sim, Func<bool> done, double limit)
    {
        double end = sim.GameSeconds + limit;
        while (!done())
        {
            sim.Step();
            Assert.True(sim.GameSeconds < end, $"rien au bout de {limit} s : terrain {sim.GroundProgress(sim.Site.CurrentStage):P0}, puits {sim.PitProgress:P0}, {sim.Blocks.PlacedCount} blocs");
        }
    }

    [Fact]
    public void Le_terrain_puis_le_puits_precedent_la_premiere_pierre()
    {
        var sim = new Simulation(Quick());
        Assert.Equal("terrain", sim.CurrentPhase().phase.Id);
        Until(sim, () =>
        {
            if (!sim.GroundReady(0)) Assert.Equal(0f, sim.PitProgress);     // on ne creuse pas dans le sable
            if (!sim.PitDug) Assert.Equal(0, sim.VaultBuilt);               // le caveau se bâtit au fond
            if (!sim.FoundationsReady) Assert.Equal(0, sim.Blocks.PlacedCount);
            return sim.Blocks.PlacedCount > 0;
        }, 6000);
        Assert.Equal(1f, sim.GroundProgress(0));
        Assert.Equal(sim.VaultStones, sim.VaultBuilt);
        Assert.Equal("assises", sim.CurrentPhase().phase.Type);
        Assert.True(sim.DugCells < sim.DigPlan.Count, "les galeries se creusent encore pendant que le mastaba monte");
    }

    /// <summary>Retour de Guillaume (28 décembre) : un seul homme creusait, les autres attendaient en tas au fond.</summary>
    [Fact]
    public void Le_grand_puits_occupe_toute_l_equipe()
    {
        var sim = new Simulation(Quick());
        Until(sim, () => sim.PitSinking, 3000);
        int seen = 0, floor = 0, rope = 0, waiting = 0, crew = sim.CountRole(Agents.Role.Digger);
        float depth = 0;
        double start = sim.GameSeconds;
        Until(sim, () =>
        {
            Assert.True(sim.PitDepth >= depth, "le fond ne remonte jamais");
            depth = sim.PitDepth;
            if (sim.Tick % 100 != 0 || sim.GameSeconds < start + 60 || depth >= 1) return sim.PitDug;
            seen++;
            var w = sim.Workers;
            var men = Enumerable.Range(0, w.Count).Where(i => w.Role[i] == Agents.Role.Digger).ToList();
            floor += men.Count(i => w.State[i] == Agents.WorkerState.Sinking);
            rope += men.Count(i => w.State[i] == Agents.WorkerState.Hoisting);
            waiting += men.Count(i => w.State[i] is Agents.WorkerState.PitRest or Agents.WorkerState.Idle);
            var spots = men.Where(i => w.State[i] == Agents.WorkerState.Sinking && w.StepTarget[i] < 0).Select(i => ((int)w.X[i], (int)w.Y[i])).ToList();
            Assert.Equal(spots.Count, spots.Distinct().Count()); // chacun sa case
            return false;
        }, 6000);
        Assert.True(seen > 10);
        Assert.True(floor >= seen * 6, $"{floor / (float)seen:F1} piqueurs au fond");
        Assert.True(rope >= seen * 4, $"{rope / (float)seen:F1} hommes aux cordes");
        Assert.True(waiting <= seen * crew / 3, $"{waiting / (float)seen:F1} hommes attendent sur {crew}");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(9)]
    public void Une_petite_equipe_finit_aussi_le_puits(int crew)
    {
        var sim = new Simulation(Quick());
        for (int k = sim.CountRole(Agents.Role.Digger); k > crew; k--) sim.RequestRoleChange(Agents.Role.Digger, Agents.Role.Reserve);
        Until(sim, () => sim.PitDug, 40000);
        Assert.Equal(crew, sim.CountRole(Agents.Role.Digger));
        Until(sim, () => sim.PitReady, 20000);
    }

    [Fact]
    public void Un_terrassier_du_puits_peut_changer_de_metier_puis_revenir()
    {
        var sim = new Simulation(Quick());
        Until(sim, () => sim.PitSinking, 3000);
        for (int t = 0; t < 200 * sim.Config.TickRate; t++) sim.Step();
        int crew = sim.CountRole(Agents.Role.Digger);
        for (int k = 0; k < crew; k++) sim.RequestRoleChange(Agents.Role.Digger, Agents.Role.Reserve);
        Until(sim, () => sim.CountRole(Agents.Role.Digger) == 0, 600);
        Assert.All(Enumerable.Range(0, sim.Workers.Count), i => Assert.Equal(World.Grid.Surface, sim.Workers.Level[i]));
        for (int k = 0; k < crew; k++) sim.RequestRoleChange(Agents.Role.Reserve, Agents.Role.Digger);
        Until(sim, () => sim.PitReady, 8000);
    }

    /// <summary>Partie enregistrée au milieu du puits avant l'équipe (version 16) : rien n'est perdu, personne ne reste au pied de la descenderie.</summary>
    [Fact]
    public void Une_partie_d_avant_l_equipe_du_puits_reprend()
    {
        var sim = SaveSystem.LoadFromFile(Path.Combine(TestData.SavesDir, "djeser_v16_puits.imhsave"));
        Assert.True(sim.PitSinking);
        Assert.InRange(sim.PitProgress, 0.25f, 0.35f);
        Until(sim, () => sim.PitReady, 6000);
    }

    /// <summary>Dans une galerie, ceux qui ne peuvent pas creuser s'échelonnent au lieu de s'empiler.</summary>
    [Fact]
    public void Les_terrassiers_font_la_chaine_dans_les_galeries()
    {
        var sim = new Simulation(Quick());
        Until(sim, () => sim.PitReady, 6000);
        int most = 0;
        for (int t = 0; t < 600 * sim.Config.TickRate; t++)
        {
            sim.Step();
            var w = sim.Workers;
            if (t % 200 == 0) most = Math.Max(most, Enumerable.Range(0, w.Count).Where(i => w.Role[i] == Agents.Role.Digger && w.State[i] == Agents.WorkerState.Idle && w.Level[i] == World.Grid.Underground).GroupBy(i => ((int)w.X[i], (int)w.Y[i])).Select(g => g.Count()).DefaultIfEmpty().Max());
        }
        Assert.True(most <= 4, $"{most} hommes sur la même case");
    }

    [Fact]
    public void Les_puits_de_l_est_precedent_les_quatre_gradins()
    {
        var sim = new Simulation(Quick(7, 0.05f));
        Assert.Equal(11, sim.GroundSpots.Count(s => s.Shaft));
        int first = sim.Plan.Stages[0].Sum(c => c.Count); // premier bloc des quatre gradins
        Assert.True(sim.Blocks.PlacedCount < first);
        Until(sim, () =>
        {
            if (!sim.GroundReady(1)) Assert.True(sim.Blocks.PlacedCount <= first);
            if (sim.GroundProgress(1) < 1f) Assert.Equal(0f, sim.ShaftProgress(1)); // la bande neuve d'abord
            return sim.Blocks.PlacedCount > first;
        }, 20000);
        Assert.Equal(1f, sim.ShaftProgress(1));
    }

    [Theory]
    [InlineData(60)]
    [InlineData(300)]
    [InlineData(900)]
    public void Une_partie_reprend_a_l_identique_au_milieu_des_travaux(int seconds)
    {
        var sim = new Simulation(Quick());
        for (int t = 0; t < seconds * sim.Config.TickRate; t++) sim.Step();
        var again = SaveSystem.Deserialize(SaveSystem.Serialize(sim));
        Assert.Equal(sim.GroundBaskets, again.GroundBaskets);
        Assert.Equal(sim.VaultBuilt, again.VaultBuilt);
        for (int t = 0; t < 120 * sim.Config.TickRate; t++) { sim.Step(); again.Step(); }
        Assert.Equal(SaveSystem.StateHash(sim), SaveSystem.StateHash(again));
    }

    [Fact]
    public void Le_plateau_de_Kheops_est_nivele_puis_dalle_avant_la_premiere_assise()
    {
        var def = TestData.Kheops;
        (def.Groundwork!.Baskets, def.Groundwork.BasketSeconds, def.Groundwork.LevelSeconds, def.Groundwork.Pavement!.Seconds) = (1, 10, 20, 20);
        var sim = new Simulation(TestData.KheopsSite with { Monument = def });
        Assert.All(sim.GroundSpots, s => Assert.True(sim.Plan.BedrockAt(s.TileX * 2, s.TileY * 2) == 0)); // la butte reste en place
        Assert.Contains(sim.GroundSpots, s => !s.Paved);
        Simulation? copy = null;
        Until(sim, () =>
        {
            int paved = sim.GroundPaved.Count(p => p);
            if (sim.GroundLevel.Contains(false)) Assert.Equal(0, paved);
            else if (copy == null && paved > 20) copy = SaveSystem.Deserialize(SaveSystem.Serialize(sim)); // reprise au milieu du dallage
            if (!sim.FoundationsReady) Assert.Equal(0, sim.Blocks.PlacedCount);
            return sim.Blocks.PlacedCount > 0;
        }, 8000);
        Assert.Equal(sim.GroundSpots.Count(s => s.Paved), sim.GroundPaved.Count(p => p));
        while (copy!.Tick < sim.Tick) copy.Step();
        Assert.Equal(SaveSystem.StateHash(sim), SaveSystem.StateHash(copy));
    }

    /// <summary>Un maçon qui a fini sa case repart au travail : aucun ne reste en marche pour toujours.</summary>
    [Fact]
    public void Les_macons_reprennent_leur_poste_apres_le_nivellement()
    {
        var sim = new Simulation(Quick());
        Until(sim, () => sim.GroundReady(0), 3000);
        for (int t = 0; t < 400 * sim.Config.TickRate; t++) sim.Step();
        Assert.DoesNotContain(Enumerable.Range(0, sim.Workers.Count), i => sim.Workers.Role[i] == Agents.Role.Mason && sim.Workers.State[i] == Agents.WorkerState.Walking);
    }

    [Fact]
    public void Un_monument_deja_monte_a_ses_fondations()
    {
        var sim = new Simulation(TestData.DjeserSite(42, 0.5f));
        for (int s = 0; s <= sim.Site.CurrentStage; s++) Assert.True(sim.GroundReady(s) || s == sim.Site.CurrentStage && sim.Site.PlacedPerCourse[sim.Site.CurrentCourse] == 0);
        Assert.True(sim.PitReady);
    }

    [Fact]
    public void Sans_bloc_terrain_la_pierre_se_pose_tout_de_suite()
    {
        var sim = new Simulation(TestData.Small);
        Assert.Empty(sim.GroundSpots);
        Assert.True(sim.FoundationsReady);
    }

    [Theory]
    [InlineData("puits", "projet", 0)]
    [InlineData("puits", "projet", 3)]
    [InlineData("puits", "x", 15)]
    [InlineData("puits", "nombre", 0)]
    [InlineData(null, "paniers_par_case", 0)]
    [InlineData(null, "secondes_de_nivellement", 0)]
    public void Un_terrain_incoherent_est_refuse(string? block, string key, int value)
    {
        var options = new System.Text.Json.JsonDocumentOptions { CommentHandling = System.Text.Json.JsonCommentHandling.Skip, AllowTrailingCommas = true };
        var json = JsonNode.Parse(TestData.MonumentJson("djeser"), null, options)!;
        var target = block == null ? json["terrain"]! : json["terrain"]![block]!;
        target[key] = value;
        var error = Assert.ThrowsAny<Exception>(() => MonumentDefinition.FromJson(json.ToJsonString()));
        Assert.Contains("terrain", error.Message);
    }
}
