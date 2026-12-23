using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Save;

namespace Imhotep.Simulation.Tests;

/// <summary>Les cinq équipes de Djéser : le repos tourne, la fatigue se paie, et chaque choix a son prix.</summary>
public class PhyleTests
{
    private static Simulation Site(int resting, float prebuilt = 0.411f, uint seed = 1234)
    {
        var sim = new Simulation(TestData.DjeserSite(seed, prebuilt) with { Supplied = true });
        Assert.True(sim.HasPhyles);
        Assert.True(sim.SetResting(resting));
        return sim;
    }

    private static void RunDecades(Simulation sim, double decades, Action? each = null)
    {
        double end = sim.Supply!.Days + decades * 10;
        while (sim.Supply.Days < end) { sim.Step(); each?.Invoke(); }
    }

    [Fact]
    public void Le_repos_tourne_et_personne_n_est_oublie()
    {
        foreach (int teams in new[] { 1, 2 })
        {
            var sim = Site(teams);
            var decades = new Dictionary<int, HashSet<int>>();
            RunDecades(sim, 10, () =>
            {
                int d = (int)(sim.Supply!.Days / 10);
                if (!decades.TryGetValue(d, out var set)) decades[d] = set = new();
                for (int p = 0; p < Simulation.PhyleCount; p++) if (sim.IsResting(p)) set.Add(p);
            });
            Assert.All(decades.Values, s => Assert.Equal(teams, s.Count));
            // Dix décades entières au moins : chaque équipe s'est reposée 2 fois par équipe au repos, à une près.
            for (int p = 0; p < Simulation.PhyleCount; p++) Assert.InRange(decades.Values.Count(s => s.Contains(p)), 2 * teams, 2 * teams + 1);
        }
    }

    [Fact]
    public void La_fatigue_monte_sans_repos_ralentit_puis_retombe()
    {
        var sim = Site(0);
        RunDecades(sim, 2);
        Assert.True(sim.AverageFatigue > 0.1f);
        Assert.Equal(1f, sim.PhylePace(0)); // un coup de collier de deux décades ne ralentit personne
        RunDecades(sim, 4);
        Assert.True(sim.PhylePace(0) < 0.9f);
        Assert.Contains(sim.Diagnostics, d => d.StartsWith("Hommes à bout"));
        float tired = sim.AverageFatigue;
        sim.SetResting(2);
        RunDecades(sim, 10);
        Assert.True(sim.AverageFatigue < tired / 3f);
        Assert.Equal(1f, sim.PhylePace(0));
    }

    /// <summary>Une équipe au repos finit sa tâche, puis plus aucun de ses hommes n'en commence une autre.</summary>
    [Fact]
    public void Une_equipe_au_repos_ne_prend_plus_de_tache()
    {
        var sim = Site(1, 0.6f);
        var w = sim.Workers;
        RunDecades(sim, 3);
        int decade = (int)(sim.Supply!.Days / 10);
        var was = new WorkerState[w.Count];
        int started = 0, workingElsewhere = 0;
        while ((int)(sim.Supply.Days / 10) == decade)
        {
            for (int i = 0; i < w.Count; i++) was[i] = w.State[i];
            sim.Step();
            if ((int)(sim.Supply.Days / 10) != decade) break;
            for (int i = 0; i < w.Count; i++)
            {
                if (w.Role[i] is not (Role.Mason or Role.Quarryman) || was[i] != WorkerState.Idle || w.State[i] == WorkerState.Idle || w.Task[i] < 0) continue;
                if (sim.IsResting(i % Simulation.PhyleCount)) started++; else workingElsewhere++;
            }
        }
        Assert.Equal(0, started);
        Assert.True(workingElsewhere > 0);
    }

    [Fact]
    public void Une_partie_rechargee_garde_ses_equipes()
    {
        var sim = Site(0);
        RunDecades(sim, 5);
        sim.SetResting(2);
        var copy = SaveSystem.Deserialize(SaveSystem.Serialize(sim));
        Assert.Equal(2, copy.RestingPhyles);
        for (int p = 0; p < Simulation.PhyleCount; p++) Assert.Equal((sim.Fatigue(p), sim.PhylePace(p)), (copy.Fatigue(p), copy.PhylePace(p)));
        RunDecades(sim, 2); RunDecades(copy, 2);
        Assert.Equal(SaveSystem.StateHash(sim), SaveSystem.StateHash(copy));
    }

    /// <summary>Le troisième projet entier : une équipe au repos va le plus vite, deux épargnent les hommes, aucune ne tient pas.</summary>
    [Fact]
    public void Chaque_repos_a_son_prix()
    {
        var hours = new double[3];
        var hurt = new int[3];
        Parallel.For(0, 3, k =>
        {
            var sim = Site(k);
            int haulers = sim.CountRole(Role.Hauler), sand = sim.Skills!.Catalogue.IndexOf("sable_mouille");
            sim.Skills.Learn(sand, 1f, "");
            for (int t = 0; t < 1_600_000 && !sim.IsComplete; t++) sim.Step();
            Assert.True(sim.IsComplete, $"chantier inachevé avec {k} équipe(s) au repos");
            hours[k] = sim.SiteSeconds / 3600;
            hurt[k] = sim.Register.Sum(e => e.Kind == SiteEventKind.RampSlumped ? 0 : e.B);
            Assert.Equal(haulers, sim.CountRole(Role.Hauler)); // les blessés guéris ont repris leur métier
        });
        string all = $"{string.Join(" / ", hours.Select(h => $"{h:F0} h"))} ; blessés {string.Join(" / ", hurt)}";
        Assert.True(hours[1] < hours[2] && hours[2] < hours[0], all);
        Assert.True(hurt[2] < hurt[1] && hurt[1] < hurt[0], all);
    }

    [Fact]
    public void Un_chantier_sans_calendrier_ignore_la_fatigue()
    {
        var sim = new Simulation(TestData.DjeserSite(1));
        Assert.False(sim.HasPhyles);
        Assert.False(sim.SetResting(1));
        for (int t = 0; t < 2000; t++) sim.Step();
        Assert.Equal(0f, sim.AverageFatigue);
    }
}
