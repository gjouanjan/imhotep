using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Save;

namespace Imhotep.Simulation.Tests;

/// <summary>Le joueur dessine la rampe de Djéser : le chantier l'attend, et ses choix ont des suites.</summary>
public class RampDecisionTests
{
    /// <summary>Début du troisième projet : l'ancienne rampe a disparu, la nouvelle n'est pas commencée.</summary>
    private static Simulation ThirdProject(uint seed = 1234)
    {
        var sim = new Simulation(TestData.DjeserSite(seed, 0.411f));
        Assert.Equal(2, sim.Site.RampStage);
        sim.LetPlayerDecide();
        return sim;
    }

    private static void Run(Simulation sim, float seconds, Func<bool>? stop = null)
    {
        for (int t = 0; t < seconds * 20 && stop?.Invoke() != true; t++) sim.Step();
    }

    [Fact]
    public void Le_chantier_attend_le_projet_de_rampe_du_joueur()
    {
        // Les fondations sont faites et les premières pierres posées : la rampe ne sert qu'à partir de la deuxième assise.
        var sim = new Simulation(TestData.DjeserSite(1234, 0.005f));
        sim.LetPlayerDecide();
        Run(sim, 4000, () => sim.RampAwaitsOrders);
        Assert.True(sim.RampAwaitsOrders);
        Run(sim, 120);
        Assert.False(sim.Site.RampHasFill());
        Assert.Contains(sim.Diagnostics, d => d.Contains("attend ton projet"));

        Assert.False(sim.DesignRamp(0, 7, 4, false)); // pente qui n'est pas offerte
        Assert.True(sim.DesignRamp(0, 2, 2, false));
        Assert.Equal((2, 2), (sim.Site.RampRun, sim.Site.BandWidth));
        Run(sim, 1500, () => sim.Site.CurrentCourse >= 1 && sim.Site.CurrentCourseServed);
        Assert.True(sim.Site.CurrentCourseServed);
        Assert.False(sim.DesignRamp(0, 3, 4, false)); // la rampe est commencée
        Assert.True(sim.DesignRamp(1, 4, 4, true));   // celle du projet suivant, non
    }

    [Fact]
    public void Sans_joueur_le_projet_du_fichier_s_applique()
    {
        var sim = new Simulation(TestData.DjeserSite(1));
        Assert.True(sim.Site.Design.Decided);
        Assert.False(sim.RampAwaitsOrders);
        Assert.Equal((3, 4), (sim.Site.RampRun, sim.Site.BandWidth));
    }

    [Fact]
    public void Les_cordes_cedent_sur_une_pente_raide_les_poteaux_protegent()
    {
        var sim = ThirdProject();
        float Chance(int run, bool posts) => sim.RopeBreakChance(sim.Preview(2, run, 4), posts);
        Assert.False(sim.WetTrack); // sur sable sec, un traîneau lâché s'arrête
        Assert.Equal(0f, Chance(2, false));
        sim.Skills!.Learn(sim.Skills.Catalogue.IndexOf("sable_mouille"), 1f, "");
        Assert.True(Chance(2, false) > Chance(3, false) && Chance(3, false) > 0f);
        Assert.Equal(0f, Chance(4, false));
        Assert.True(Chance(2, true) < Chance(2, false) / 3f);
    }

    [Fact]
    public void Seule_une_rampe_haute_et_etroite_s_affaisse()
    {
        var sim = ThirdProject();
        Assert.Equal(0f, sim.SlumpChance(2, 2));     // mastaba
        Assert.Equal(0f, sim.SlumpChance(19, 4));    // six gradins, rampe large
        Assert.True(sim.SlumpChance(19, 2) > sim.SlumpChance(12, 2) && sim.SlumpChance(12, 2) > 0f);
    }

    [Fact]
    public void Un_eboulement_rend_ses_gravats_et_la_rampe_se_rebatit()
    {
        var sim = ThirdProject();
        sim.DesignRamp(2, 2, 2, false);
        var site = sim.Site;
        for (int c = 0; c < site.RampColumns; c++) site.RampTop[c] = (short)site.RampProfile(12, site.RampMinX + c);
        int before = site.RampFillUnits();
        int lost = site.Slump(5);
        Assert.True(site.RampReaches(5));
        Assert.False(site.RampReaches(6));
        Assert.Equal((before - site.RampFillUnits()) * site.RampLoads, lost);
    }

    [Fact]
    public void Une_partie_rechargee_garde_ses_decisions_et_son_destin()
    {
        var sim = ThirdProject();
        sim.DesignRamp(2, 2, 2, true);
        Run(sim, 700);
        var copy = SaveSystem.Deserialize(SaveSystem.Serialize(sim));
        Assert.Equal(sim.Site.Design, copy.Site.Design);
        Assert.Equal(sim.Register, copy.Register);
        Run(sim, 200); Run(copy, 200);
        Assert.Equal(SaveSystem.StateHash(sim), SaveSystem.StateHash(copy));
    }

    /// <summary>Le prix de chaque choix, sur le troisième projet entier : la prudence coûte du temps, l'audace des hommes.</summary>
    [Fact]
    public void Chaque_rampe_a_son_prix()
    {
        (int Run, int Width, bool Posts)[] choices = { (2, 4, false), (4, 4, false), (2, 4, true), (3, 2, false) };
        var hours = new double[choices.Length];
        var broken = new int[choices.Length];
        var slumps = new int[choices.Length];
        Parallel.For(0, choices.Length, k =>
        {
            var sim = ThirdProject();
            Assert.True(sim.DesignRamp(2, choices[k].Run, choices[k].Width, choices[k].Posts));
            Run(sim, 60000, () => sim.IsComplete);
            Assert.True(sim.IsComplete, $"chantier inachevé : {choices[k]}");
            hours[k] = sim.SiteSeconds / 3600;
            broken[k] = sim.Register.Count(e => e.Kind == SiteEventKind.RopeBroken);
            slumps[k] = sim.Register.Count(e => e.Kind == SiteEventKind.RampSlumped);
        });
        Assert.True(hours[0] < hours[1], $"la rampe raide devrait aller plus vite : {hours[0]:F0} h contre {hours[1]:F0} h");
        Assert.Equal(0, broken[1]);
        Assert.True(broken[2] < broken[0]);
        Assert.Equal(0, slumps[0] + slumps[1] + slumps[2]);
        Assert.True(slumps[3] > 0);
    }

    /// <summary>Quand le sable mouillé allège les équipes, les haleurs en trop redescendent au lieu de rester plantés sur la rampe.</summary>
    [Fact]
    public void Aucun_haleur_libre_ne_reste_sur_la_rampe()
    {
        var sim = new Simulation(TestData.DjeserSite(7) with { PrebuiltFraction = 0.6f });
        var w = sim.Workers;
        var still = new int[w.Count];
        int worst = 0;
        for (int second = 0; second < 1500; second++)
        {
            if (second == 300 && sim.Skills is { } skills) skills.Learn(skills.Catalogue.IndexOf("sable_mouille"), 1f, "");
            for (int t = 0; t < sim.Config.TickRate; t++) sim.Step();
            for (int i = 0; i < w.Count; i++)
            {
                still[i] = w.Role[i] == Role.Hauler && w.State[i] == WorkerState.Idle && sim.IsWorkerOnMonument(i) ? still[i] + 1 : 0;
                worst = Math.Max(worst, still[i]);
            }
        }
        Assert.True(sim.WetTrack);
        Assert.True(worst <= 2, $"un haleur libre est resté {worst} s sur la rampe");
    }
}
