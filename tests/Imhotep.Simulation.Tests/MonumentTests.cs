using Imhotep.Simulation.Core;
using Imhotep.Simulation.Monuments;
using Imhotep.Simulation.World;

namespace Imhotep.Simulation.Tests;

public class MonumentTests
{
    [Fact]
    public void Les_definitions_du_jeu_sont_valides()
    {
        var dir = Path.Combine(TestData.RepoRoot, "game", "data", "monuments");
        var files = Directory.GetFiles(dir, "*.json");
        Assert.NotEmpty(files);
        foreach (var f in files)
        {
            string json = File.ReadAllText(f);
            if (MonumentGenre.Of(json) == MonumentGenre.Excavation) continue; // tombes : voir TombPlanTests
            var def = MonumentDefinition.FromJson(json); // lève une exception si invalide
            Assert.Empty(def.Validate());
        }
    }

    [Fact]
    public void Djeser_grandit_en_trois_projets_jusqu_a_six_gradins_et_1328_blocs()
    {
        var plan = new MonumentPlan(TestData.Djeser, 100, 80);
        Assert.Equal(new[] { 2, 8, 12 }, plan.Stages.Select(s => s.Count));
        Assert.Equal(22, plan.Courses.Count);
        Assert.Equal(1328, plan.TotalBlocks);
        // Forme finale : chaque gradin de deux assises recule d'un bloc de chaque côté.
        var final = plan.Stages[2];
        for (int k = 1; k < 12; k++) Assert.Equal(final[k - 1].X0 + (k % 2 == 0 ? 1 : 0), final[k].X0);

        var blocks = plan.CreateBlocks(new Rng(1));
        int casing = plan.IndexOfMaterial("calcaire_tourah");
        var height = new Dictionary<(int, int), int>();
        for (int i = 0; i < blocks.Count; i++)
        {
            var c = plan.Courses[blocks.Course[i]];
            Assert.True(i == 0 || blocks.Course[i] >= blocks.Course[i - 1]);
            Assert.Equal(c.Layer, blocks.Layer[i]);
            // Parement en calcaire de Tourah sur le contour de chaque projet, cœur en calcaire local.
            Assert.Equal(c.IsRing(blocks.BX[i], blocks.BY[i]), blocks.Casing[i]);
            Assert.Equal(blocks.Casing[i], blocks.Material[i] == casing);
            Assert.Equal(i, plan.BlockIdAt(blocks.BX[i], blocks.BY[i], blocks.Layer[i]));
            // Dans l'ordre de pose, aucun bloc n'est jamais en l'air.
            var cell = (blocks.BX[i], blocks.BY[i]);
            Assert.Equal(blocks.Layer[i], height.GetValueOrDefault(cell));
            height[cell] = blocks.Layer[i] + 1;
        }
    }

    [Fact]
    public void Un_projet_qui_deborde_du_suivant_est_refuse()
    {
        var json = TestData.MonumentJson("djeser").Replace("\"decalage_x\": 6", "\"decalage_x\": 4");
        var e = Assert.Throws<MonumentDefinitionException>(() => MonumentDefinition.FromJson(json));
        Assert.Contains(e.Errors, m => m.Contains("déborde du projet suivant"));
    }

    [Fact]
    public void Une_definition_sans_projets_reste_batie_d_un_seul_jet()
    {
        var plan = new MonumentPlan(TestData.Benchmark, 100, 80);
        Assert.Single(plan.Stages);
        Assert.DoesNotContain("projets", TestData.Benchmark.ToJson());
        Assert.All(plan.Courses, c => Assert.Equal(c.Index, c.Layer));
    }

    [Fact]
    public void Une_definition_incoherente_est_refusee_avec_des_messages_clairs()
    {
        var json = TestData.MonumentJson("djeser")
            .Replace("\"largeur\": 16", "\"largeur\": 15")
            .Replace("\"coeur\": \"calcaire_local\"", "\"coeur\": \"basalte\"");
        var e = Assert.Throws<MonumentDefinitionException>(() => MonumentDefinition.FromJson(json));
        Assert.Contains(e.Errors, m => m.Contains("paires"));
        Assert.Contains(e.Errors, m => m.Contains("basalte"));
        Assert.Throws<MonumentDefinitionException>(() => MonumentDefinition.FromJson("{ pas du json"));
    }

    [Fact]
    public void La_rampe_monte_avec_les_assises_et_s_appuie_sur_les_gradins()
    {
        var sim = new Simulation(TestData.Small);
        var site = sim.Site;
        site.SetRampStage(2); // la rampe de la forme finale, la plus longue
        Assert.True(site.RampReaches(0));
        Assert.False(site.RampReaches(1)); // pas de rampe au départ
        // Profil : la colonne du sommet est à la hauteur visée, puis on descend d'une assise tous les « pente » blocs.
        int run = TestData.Djeser.Ramp.Run;
        int xt = site.TopColumnFor(3);
        Assert.Equal(3, site.RampProfile(3, xt));
        Assert.Equal(2, site.RampProfile(3, xt - run));
        Assert.Equal(0, site.RampProfile(3, site.RampMinX - 1)); // au-delà du pied : le sol
        // La colonne du sommet de l'assise 5 repose sur les gradins inférieurs (socle > 0).
        Assert.True(site.RampBase[site.TopColumnFor(5) - site.RampMinX] > 0);
        // Une fois chaque colonne montée au profil, l'assise est desservie.
        for (int x = site.RampMinX; x <= site.RampMaxX; x++) site.RampTop[x - site.RampMinX] = (short)site.RampProfile(2, x);
        Assert.True(site.RampReaches(2));
        Assert.False(site.RampReaches(3));
    }

    [Fact]
    public void La_pente_dessinee_monte_sans_marche_jusqu_au_sommet()
    {
        var site = new Simulation(TestData.Small).Site;
        site.SetRampStage(2);
        for (int x = site.RampMinX; x <= site.RampMaxX; x++) site.RampTop[x - site.RampMinX] = (short)site.RampProfile(2, x);
        float y = site.BandCenterY, last = 0;
        for (float x = site.RampMinX / 2f; x < (site.TopColumnFor(2) + 1) / 2f; x += 0.05f)
        {
            float h = site.RampSlope(x, y) ?? 0;
            Assert.InRange(h - last, -0.001f, 0.1f);
            last = h;
        }
        Assert.Equal(2, last, 0.05f);
        Assert.Null(site.RampSlope(site.RampMinX / 2f - 1, y));
    }

    [Fact]
    public void Le_camp_ne_recouvre_ni_la_piste_ni_les_ouvrages()
    {
        var sim = new Simulation(TestData.Small);
        Assert.True(sim.Camp.Count > 10);
        var used = new HashSet<(int, int)>();
        foreach (var b in sim.Camp)
            for (int j = 0; j < b.Depth; j++)
                for (int i = 0; i < b.Width; i++)
                {
                    Assert.True(used.Add((b.X + i, b.Y + j)), $"{b.Kind} recouvre un autre bâtiment");
                    Assert.Equal(World.Terrain.Building, sim.Grid.Get(b.X + i, b.Y + j, World.Grid.Surface));
                }
    }
}
