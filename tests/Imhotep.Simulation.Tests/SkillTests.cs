using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Core;
using Imhotep.Simulation.Monuments;
using Imhotep.Simulation.Save;
using Imhotep.Simulation.Skills;
using Imhotep.Simulation.World;
using Xunit.Abstractions;

namespace Imhotep.Simulation.Tests;

public class SkillTests
{
    private readonly ITestOutputHelper _out;
    public SkillTests(ITestOutputHelper output) => _out = output;

    private static Simulation Fresh() => new(TestData.Small);
    private static int K(Simulation sim, string id) => sim.Skills!.Catalogue.IndexOf(id);
    private static void Run(Simulation sim, float seconds, Func<bool>? stop = null)
    {
        for (int t = 0; t < seconds * 20 && stop?.Invoke() != true; t++) sim.Step();
    }

    [Fact]
    public void Les_phases_de_Djeser_exigent_des_connaissances_du_catalogue()
    {
        var known = TestData.Skills.Skills.Select(s => s.Id).ToHashSet();
        var asked = TestData.Djeser.Phases.SelectMany(p => p.Requires).Concat(TestData.Djeser.Substructure!.Rooms.Select(r => r.Requires).Where(r => r.Length > 0)).ToList();
        Assert.NotEmpty(asked);
        Assert.All(asked, id => Assert.Contains(id, known));
        // Les quatre familles sont représentées (§9.1).
        Assert.Equal(SkillCatalogue.Families.Order(), TestData.Skills.Skills.Select(s => s.Family).Distinct().Order());
    }

    [Fact]
    public void Un_essai_mobilise_la_reserve_coute_des_gravats_et_apprend()
    {
        var sim = Fresh();
        int k = K(sim, "leviers");
        sim.Site.Rubble = 50;
        int ramp = K(sim, "rampe_gravats");
        Assert.True(sim.StartTrial(ramp));
        Assert.Equal(35, sim.Site.Rubble);
        Assert.False(sim.StartTrial(k)); // un seul essai à la fois
        Run(sim, 60, () => Enumerable.Range(0, sim.Workers.Count).Count(i => sim.Workers.State[i] == WorkerState.Trial) == 6);
        Assert.Equal(6, Enumerable.Range(0, sim.Workers.Count).Count(i => sim.Workers.State[i] == WorkerState.Trial));
        Run(sim, 60, () => sim.Skills!.Trial < 0);
        Assert.True(sim.Skills!.Progress[ramp] >= SkillState.FailureLesson);
        Assert.DoesNotContain(Enumerable.Range(0, sim.Workers.Count), i => sim.Workers.State[i] is WorkerState.Trial or WorkerState.ToTrial);
        Assert.NotEmpty(sim.Skills.News);
    }

    [Fact]
    public void Une_phase_attend_sa_connaissance_puis_se_debloque_meme_sans_essai()
    {
        var sim = Fresh();
        // On retire l'observation : il ne reste que le tâtonnement.
        foreach (var s in sim.Skills!.Catalogue.Skills) s.Observation = null;
        Run(sim, 1500, () => sim.BlockingSkill >= 0);
        Assert.Equal(K(sim, "rampe_gravats"), sim.BlockingSkill);
        int course = sim.Site.CurrentCourse;
        int fill = sim.Site.RampFillUnits();
        Run(sim, 20);
        Assert.Contains(sim.Diagnostics, d => d.StartsWith("Phase bloquée"));
        Assert.InRange(sim.Site.RampFillUnits(), fill, fill + 1); // la rampe n'est plus élevée
        Run(sim, 100);
        Assert.Equal(0, sim.Site.PlacedPerCourse[course]);
        Run(sim, 60);
        Assert.Equal(K(sim, "lits_inclines"), sim.BlockingSkill); // la phase en exige deux
        Run(sim, 150);
        Assert.Equal(-1, sim.BlockingSkill);
        Run(sim, 240);
        Assert.True(sim.Site.PlacedPerCourse[course] > 0);
    }

    [Fact]
    public void Une_innovation_accelere_vraiment_le_travail()
    {
        // Trois chantiers différents : sur un seul, le hasard des files d'attente pèse autant que le gain.
        int Placed(string? id) => new uint[] { 42, 1, 2 }.AsParallel().Sum(seed =>
        {
            var sim = new Simulation(new SimConfig { Monument = TestData.Djeser, Skills = TestData.Skills, Workers = 120, Seed = seed });
            if (id != null) sim.Skills!.Learn(K(sim, id), 1f, "");
            Run(sim, 720);
            return sim.Blocks.PlacedCount;
        });
        int without = Placed(null), with = Placed("sable_mouille");
        _out.WriteLine($"{without} blocs sans, {with} avec le sable mouillé");
        Assert.True(with > without * 1.05);
    }

    [Fact]
    public void La_sauvegarde_garde_les_connaissances_et_l_essai_en_cours()
    {
        var sim = Fresh();
        Run(sim, 120);
        Assert.True(sim.StartTrial(K(sim, "leviers")));
        Run(sim, 15);
        var copy = SaveSystem.Deserialize(SaveSystem.Serialize(sim));
        Assert.Equal(SaveSystem.StateHash(sim), SaveSystem.StateHash(copy));
        Run(sim, 60); Run(copy, 60);
        Assert.Equal(SaveSystem.StateHash(sim), SaveSystem.StateHash(copy));
    }

    [Fact]
    public void Les_appartements_souterrains_se_creusent_puis_se_parent()
    {
        var sim = Fresh();
        for (int m = 0; m < 60 && !sim.SubstructureComplete; m++)
        {
            Run(sim, 60);
            if (sim.TrialObstacle(K(sim, "faience_bleue")) == null) sim.StartTrial(K(sim, "faience_bleue"));
            if (m % 4 == 0) _out.WriteLine($"{m + 1} min : {sim.DugCells}/{sim.DigPlan.Count} creusées, {sim.FinishNext}/{sim.FinishPlan.Count} parées");
        }
        _out.WriteLine($"fini à {sim.GameSeconds / 60:F0} min");
        Assert.True(sim.SubstructureComplete);
        Run(sim, 120);
        // Le travail fini, les terrassiers remontent et peuvent changer de métier.
        Assert.DoesNotContain(Enumerable.Range(0, sim.Workers.Count), i => sim.Workers.Level[i] == Grid.Underground);
        Assert.All(sim.VaultCells, c => Assert.Equal(Terrain.Building, sim.Grid.Cells[c]));
        int diggers = sim.CountRole(Role.Digger);
        Assert.True(sim.RequestRoleChange(Role.Digger, Role.Reserve));
        Run(sim, 5);
        Assert.Equal(diggers - 1, sim.CountRole(Role.Digger));
    }

    [Fact]
    public void Un_souterrain_ou_un_catalogue_incoherent_est_refuse()
    {
        var def = TestData.Djeser;
        def.Substructure!.Rooms[2].X = 30;
        Assert.Contains(def.Validate(), e => e.Contains("ne touche aucune salle"));
        var c = TestData.Skills;
        c.Skills[1].Requires.Add("inconnue");
        Assert.NotEmpty(c.Validate());
    }
}
