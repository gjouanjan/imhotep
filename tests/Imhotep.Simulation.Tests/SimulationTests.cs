using Imhotep.Simulation.Construction;
using System.Diagnostics;
using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Core;
using Imhotep.Simulation.Save;
using Imhotep.Simulation.World;
using Xunit.Abstractions;

namespace Imhotep.Simulation.Tests;

public class SimulationTests
{
    private readonly ITestOutputHelper _out;
    public SimulationTests(ITestOutputHelper output) => _out = output;

    private static SimConfig Small => TestData.Small;

    /// <summary>Invariants physiques vérifiés en cours de partie.</summary>
    private static void CheckInvariants(Simulation sim)
    {
        var b = sim.Blocks;
        var site = sim.Site;
        for (int i = 0; i < b.Count; i++)
        {
            if (!b.IsInMonument(i)) continue;
            // Un bloc posé repose sur l'assise inférieure complète (pas de bloc en l'air).
            Assert.True(b.Course[i] == 0 || site.PlacedPerCourse[b.Course[i] - 1] == sim.Plan.Courses[b.Course[i] - 1].Count,
                $"bloc {i} posé à l'assise {b.Layer[i]} avant la fin de l'assise inférieure");
        }
        // Aucun emplacement n'est attribué à deux blocs.
        foreach (var arr in new[] { site.QuarrySlotBlock, site.YardSlotBlock, site.QuaySlotBlock })
            Assert.Equal(arr.Count(v => v >= 0), arr.Where(v => v >= 0).Distinct().Count());
        // Chaque traîneau en mission porte ou a réservé son bloc.
        for (int s = 0; s < sim.Sledges.Count; s++)
            if (sim.Sledges.Job[s] is SledgeJob.ToYard or SledgeJob.ToSite) Assert.Equal(s, b.Holder[sim.Sledges.Block[s]]);
    }

    [Fact]
    public void Djeser_est_construit_pierre_par_pierre_jusqu_au_bout()
    {
        var sim = new Simulation(Small);
        var seen = new HashSet<BlockState>();
        int maxRamp = 0, servedWhenCourse3 = -1, rampStage = 0;
        bool hadFill = false;
        long t = 0;
        const long limit = 20L * 60 * 300; // cinq heures de jeu au maximum, avec une équipe réduite
        while (!sim.IsComplete && t < limit)
        {
            sim.Step();
            t++;
            if (t % 20 == 0)
                foreach (int bl in sim.LooseBlocks) seen.Add(sim.Blocks.State[bl]);
            maxRamp = Math.Max(maxRamp, sim.Site.RampFillUnits());
            // Quatrième assise du deuxième projet, à son premier bloc livré.
            if (sim.Site.CurrentCourse == 5 && servedWhenCourse3 < 0 && sim.LooseBlocks.Any(bl => sim.Blocks.State[bl] == BlockState.Positioning)) servedWhenCourse3 = sim.Site.RampServedCourse();
            if (sim.Site.RampStage != rampStage)
            {
                // La rampe suivante ne commence qu'une fois la précédente entièrement démontée.
                Assert.Equal(rampStage + 1, sim.Site.RampStage);
                Assert.False(hadFill);
                rampStage++;
            }
            hadFill = sim.Site.RampHasFill();
            if (t % (20 * 60) == 0)
            {
                CheckInvariants(sim);
                _out.WriteLine($"{t / 1200} min : {sim.Blocks.PlacedCount}/{sim.Blocks.Count} posés, assise {sim.Site.CurrentCourse + 1}, rampe {sim.Site.RampFillUnits()}, phase « {sim.CurrentPhase().phase.Name} », {sim.PlacementsLastMinute}/min");
                foreach (var d in sim.Diagnostics) _out.WriteLine("   · " + d);
            }
        }
        _out.WriteLine($"Achevé en {t / 20 / 60} min {t / 20 % 60} s de jeu ; rampe au plus haut : {maxRamp} unités");
        Assert.True(sim.IsComplete, $"monument inachevé : {sim.Blocks.PlacedCount}/{sim.Blocks.Count}, rampe {sim.Site.RampFillUnits()}");
        Assert.Equal(sim.Blocks.Count, sim.Blocks.PlacedCount);
        // Tous les blocs de parement ont été dressés, la rampe a été démontée, la phase finale est atteinte.
        for (int i = 0; i < sim.Blocks.Count; i++) Assert.Equal(sim.Blocks.Casing[i] ? BlockState.Finished : BlockState.Placed, sim.Blocks.State[i]);
        Assert.False(sim.Site.RampHasFill());
        // Haleurs, maçons et traîneaux sont redescendus avant le démontage de la rampe.
        Assert.DoesNotContain(Enumerable.Range(0, sim.Workers.Count), i => sim.Workers.Role[i] != Role.RampBuilder && sim.IsWorkerOnMonument(i));
        Assert.DoesNotContain(Enumerable.Range(0, sim.Sledges.Count), s => sim.Site.InElevatedZone(sim.Sledges.X[s], sim.Sledges.Y[s]));
        Assert.Equal("acheve", sim.CurrentPhase().phase.Id);
        Assert.True(maxRamp > 10, "la rampe doit avoir été élevée");
        Assert.Equal(2, rampStage);
        Assert.True(servedWhenCourse3 >= 3, "l'assise 4 n'a pu commencer qu'avec une rampe assez haute");
        // Les blocs sont réellement passés par toutes les étapes logistiques.
        foreach (var st in new[] { BlockState.Quarrying, BlockState.Cut, BlockState.Hauling, BlockState.Stored, BlockState.Positioning })
            Assert.Contains(st, seen);
    }

    [Fact]
    public void Les_ouvriers_travaillent_tous_et_les_terrassiers_creusent()
    {
        var sim = new Simulation(Small);
        var states = new HashSet<WorkerState>();
        bool climbed = false;
        for (int t = 0; t < 20 * 1200; t++) // la rampe ne commence qu'après la première assise
        {
            sim.Step();
            for (int i = 0; i < sim.Workers.Count; i++) { states.Add(sim.Workers.State[i]); climbed |= sim.Workers.Z[i] > 0.9f; }
        }
        foreach (var s in new[] { WorkerState.Extracting, WorkerState.Dressing, WorkerState.InTeam, WorkerState.Adjusting,
                     WorkerState.Finishing, WorkerState.Filling, WorkerState.Tipping, WorkerState.Digging })
            Assert.Contains(s, states);
        Assert.True(sim.DugCells >= 3, "les terrassiers doivent avancer la galerie");
        Assert.True(sim.Blocks.PlacedCount > 30, "des blocs doivent être posés");
        // Des personnages sont montés sur la rampe ou le monument.
        Assert.True(climbed);
    }

    [Fact]
    public void Le_bateau_de_Tourah_livre_le_parement_au_quai()
    {
        var sim = new Simulation(Small);
        bool docked = false, quay = false;
        for (int t = 0; t < 20 * 90; t++)
        {
            sim.Step();
            docked |= sim.Site.Boat == Construction.BoatState.Docked;
            quay |= sim.LooseBlocks.Any(b => sim.Blocks.Where[b] == BlockSite.Quay);
        }
        Assert.True(docked && quay);
    }

    /// <summary>Tourah est au nord de Saqqarah et de Dahchour, mais au sud de Gizeh ; le bateau repart par où il est venu.</summary>
    [Theory, InlineData(null), InlineData("sud")]
    public void Le_bateau_de_pierre_vient_du_cote_de_Tourah(string? from)
    {
        var sim = new Simulation(Small);
        sim.Config.Monument.BoatsFrom = from;
        int seen = 0, side = from == "sud" ? 1 : -1;
        for (int t = 0; t < 20 * 400; t++)
        {
            sim.Step();
            if (sim.Site.Boat is not (Construction.BoatState.Arriving or Construction.BoatState.Leaving)) continue;
            seen |= sim.Site.Boat == Construction.BoatState.Arriving ? 1 : 2;
            Assert.True((sim.Site.BoatY - sim.Site.DockY) * side >= 0);
        }
        Assert.Equal(3, seen);
    }

    [Fact]
    public void Le_joueur_reaffecte_des_ouvriers_et_le_chantier_explique_les_blocages()
    {
        var sim = new Simulation(Small);
        int builders = sim.CountRole(Role.RampBuilder);
        // On renvoie tous les remblayeurs en réserve : la rampe ne monte plus et le chantier le dit.
        for (int k = 0; k < builders; k++) Assert.True(sim.RequestRoleChange(Role.RampBuilder, Role.Reserve));
        for (int t = 0; t < 20 * 1200 && sim.Site.CurrentCourse < 1; t++) sim.Step();
        for (int t = 0; t < 20 * 60; t++) sim.Step();
        Assert.Equal(0, sim.CountRole(Role.RampBuilder));
        Assert.Equal(1, sim.Site.CurrentCourse);
        Assert.Contains(sim.Diagnostics, d => d.Contains("Aucun remblayeur"));
        Assert.Contains(sim.Diagnostics, d => d.Contains("rampe n'atteint pas"));
        // On rappelle des remblayeurs : la deuxième assise démarre.
        for (int k = 0; k < 15; k++) sim.RequestRoleChange(Role.Reserve, Role.RampBuilder);
        int placed = sim.Blocks.PlacedCount;
        for (int t = 0; t < 20 * 240; t++) sim.Step();
        Assert.True(sim.Blocks.PlacedCount > placed);
    }

    [Fact]
    public void Les_haleurs_renvoyes_quittent_leur_traineau_sans_perdre_de_bloc()
    {
        var sim = new Simulation(Small);
        for (int t = 0; t < 20 * 60; t++) sim.Step();
        int haulers = sim.CountRole(Role.Hauler);
        for (int k = 0; k < haulers; k++) Assert.True(sim.RequestRoleChange(Role.Hauler, Role.Reserve));
        for (int t = 0; t < 20 * 400; t++) sim.Step(); // chaque équipe finit d'abord sa livraison
        Assert.Equal(0, sim.CountRole(Role.Hauler));
        Assert.DoesNotContain(sim.LooseBlocks, b => sim.Blocks.State[b] == BlockState.Hauling);
        Assert.All(Enumerable.Range(0, sim.Sledges.Count), s => Assert.Equal(0, sim.Sledges.CrewCount(s)));
    }

    [Fact]
    public void Meme_graine_meme_partie()
    {
        var a = new Simulation(Small);
        var b = new Simulation(Small);
        for (int t = 0; t < 1200; t++) { a.Step(); b.Step(); }
        Assert.Equal(SaveSystem.StateHash(a), SaveSystem.StateHash(b));
    }

    [Fact]
    public void Sauvegarde_puis_chargement_restitue_l_etat_exact()
    {
        var sim = new Simulation(Small);
        for (int t = 0; t < 2400; t++) sim.Step();
        var loaded = SaveSystem.Deserialize(SaveSystem.Serialize(sim));
        Assert.Equal(SaveSystem.StateHash(sim), SaveSystem.StateHash(loaded));
        Assert.Equal(sim.Blocks.PlacedCount, loaded.Blocks.PlacedCount);
        Assert.Equal(sim.Site.CurrentCourse, loaded.Site.CurrentCourse);
    }

    [Fact]
    public void Une_partie_rechargee_continue_a_l_identique()
    {
        // Sans terrassiers (leurs chemins A* sont recalculés au chargement), la suite doit être identique au bit près.
        var cfg = Small with { DiggerShare = 0f };
        var original = new Simulation(cfg);
        for (int t = 0; t < 3000; t++) original.Step();
        Assert.Contains(Enumerable.Range(0, original.Sledges.Count), s => original.Sledges.Job[s] != SledgeJob.None);
        var copy = SaveSystem.Deserialize(SaveSystem.Serialize(original));
        for (int t = 0; t < 3000; t++) { original.Step(); copy.Step(); }
        Assert.Equal(SaveSystem.StateHash(original), SaveSystem.StateHash(copy));
    }

    [Fact]
    public void Une_partie_sauvee_pendant_un_changement_de_projet_continue_a_l_identique()
    {
        var original = new Simulation(new SimConfig { Monument = TestData.Model, DiggerShare = 0f });
        for (int t = 0; t < 20 * 1200 && !(original.Site.RampRemoval && original.Site.RampHasFill()); t++) original.Step();
        Assert.True(original.Site.RampRemoval);
        var copy = SaveSystem.Deserialize(SaveSystem.Serialize(original));
        for (int t = 0; t < 4000; t++) { original.Step(); copy.Step(); }
        Assert.Equal(1, copy.Site.RampStage);
        Assert.Equal(SaveSystem.StateHash(original), SaveSystem.StateHash(copy));
    }

    [Fact]
    public void Les_ouvriers_contournent_la_pyramide_existante_au_lieu_de_l_escalader()
    {
        var sim = new Simulation(new SimConfig { Monument = TestData.Model });
        for (int t = 0; t < 20 * 1200 && (sim.Site.RampStage < 1 || sim.Site.RampRemoval); t++) sim.Step();
        int climbing = 0, seen = 0;
        for (int t = 0; t < 20 * 120; t++)
        {
            sim.Step();
            var c = sim.Plan.Courses[sim.Site.CurrentCourse];
            if (!c.HasHole) break;
            for (int i = 0; i < sim.Workers.Count; i++)
            {
                if (!sim.IsWorkerOnMonument(i)) continue;
                seen++;
                if (c.InHole((int)MathF.Floor(sim.Workers.X[i] * 2), (int)MathF.Floor(sim.Workers.Y[i] * 2))) climbing++;
            }
        }
        Assert.True(seen > 1000);
        Assert.InRange(climbing, 0, seen / 50);
    }

    [Fact]
    public void La_rampe_reste_a_hauteur_du_travail_tant_que_l_assise_n_est_pas_livree()
    {
        var sim = new Simulation(new SimConfig { Monument = TestData.Model });
        int raised = 0;
        for (int t = 0; t < 20 * 1200; t++)
        {
            sim.Step();
            var site = sim.Site;
            if (site.AllPlaced || site.RampRemoval) continue;
            int layer = sim.Plan.Courses[site.CurrentCourse].Layer;
            if (!site.CourseDelivered)
                for (int c = 0; c < site.RampColumns; c++)
                    Assert.True(site.RampTop[c] <= Math.Max(site.RampBase[c], layer), $"rampe trop haute à l'assise {layer + 1}");
            if (site.RampHasFill()) raised++;
        }
        Assert.True(raised > 0);
    }

    [Fact]
    public void Une_sauvegarde_corrompue_est_refusee()
    {
        var bytes = SaveSystem.Serialize(new Simulation(Small));
        bytes[bytes.Length / 2] ^= 0xFF;
        Assert.Throws<SaveCorruptedException>(() => SaveSystem.Deserialize(bytes));
        Assert.Throws<SaveCorruptedException>(() => SaveSystem.Deserialize(bytes.AsSpan(0, 100).ToArray()));
    }

    [Fact]
    public void Ecriture_atomique_et_rotation_des_sauvegardes_auto()
    {
        string dir = Path.Combine(Path.GetTempPath(), "imhotep_test_" + Guid.NewGuid().ToString("N"));
        var sim = new Simulation(Small);
        int slot = 0;
        for (int k = 0; k < 4; k++) SaveSystem.AutoSave(sim, dir, ref slot);
        Assert.Equal(3, Directory.GetFiles(dir, "autosave_*.imhsave").Length);
        Assert.Empty(Directory.GetFiles(dir, "*.tmp"));
        Assert.Equal(SaveSystem.StateHash(sim), SaveSystem.StateHash(SaveSystem.LoadFromFile(Path.Combine(dir, "autosave_0.imhsave"))));
        Directory.Delete(dir, true);
    }

    [Fact]
    public void Performance_cible_500_personnages_15000_blocs()
    {
        // Le budget d'un tick à 20 Hz est de 50 ms ; on vise moins de 5 ms pour laisser la place au rendu.
        var sim = new Simulation(new SimConfig { Monument = TestData.Benchmark, Workers = 500, Sledges = 60, PrebuiltFraction = 0.8f, Seed = 7 });
        Assert.True(sim.Blocks.Count > 14000);
        for (int t = 0; t < 200; t++) sim.Step(); // échauffement (JIT, champs de flux)
        var sw = Stopwatch.StartNew();
        const int ticks = 600;
        for (int t = 0; t < ticks; t++) sim.Step();
        double avg = sw.Elapsed.TotalMilliseconds / ticks;
        var bytes = SaveSystem.Serialize(sim);
        sw.Restart();
        SaveSystem.Deserialize(bytes);
        double loadMs = sw.Elapsed.TotalMilliseconds;
        _out.WriteLine($"Tick moyen : {avg:F3} ms, max : {sim.Stats.MaxTickMs:F2} ms, blocs en circulation : {sim.LooseBlocks.Count}, sauvegarde : {bytes.Length / 1024} Ko, chargement : {loadMs:F1} ms");
        Assert.True(avg < 5.0, $"tick moyen trop lent : {avg:F2} ms");
    }

    /// <summary>Les traîneaux se suivent en file sur la piste : aucun tirage ne doit finir en embouteillage définitif.</summary>
    [Theory]
    [InlineData(1u)]
    [InlineData(7u)]
    [InlineData(1234u)]
    [InlineData(2026u)]
    public void Les_files_de_traineaux_ne_se_bloquent_jamais(uint seed)
    {
        var sim = new Simulation(new SimConfig { Monument = TestData.Model, Seed = seed });
        int limit = 10800 * sim.Config.TickRate; // 3 h de jeu, pour un chantier d'environ 2 h 30
        for (int t = 0; t < limit && !sim.IsComplete; t++) sim.Step();
        _out.WriteLine($"graine {seed} : achevé en {sim.GameSeconds:F0} s");
        Assert.True(sim.IsComplete, $"{sim.Blocks.PlacedCount}/{sim.Blocks.Count} blocs posés");
    }

    /// <summary>Demande de Guillaume : aucun porteur ne glisse de côté, ne saute ni ne se superpose à une autre équipe.</summary>
    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void Les_porteurs_marchent_droit_et_ne_se_superposent_pas(int crew)
    {
        var plan = TestData.Model;
        plan.Techniques.SledgeCrew = crew;
        var sim = new Simulation(new SimConfig { Monument = plan, Seed = 7 });
        var w = sim.Workers;
        var sl = sim.Sledges;
        long steps = 0, sideways = 0, pairs = 0, seconds = 0;
        while (sim.GameSeconds < 2000)
        {
            sim.Step();
            for (int i = 0; i < w.Count; i++)
            {
                if (w.State[i] != WorkerState.InTeam) continue;
                float dx = w.X[i] - w.PrevX[i], dy = w.Y[i] - w.PrevY[i], d = MathF.Sqrt(dx * dx + dy * dy);
                Assert.True(d < 0.25f, $"saut de {d:F2} tuile à {sim.GameSeconds:F0} s");
                if (d < 0.03f) continue;
                steps++;
                if (dx * sl.HeadX[w.Task[i]] + dy * sl.HeadY[w.Task[i]] < 0.6f * d) sideways++;
            }
            if (sim.Tick % sim.Config.TickRate != 0) continue;
            seconds++;
            for (int a = 0; a < w.Count; a++)
                for (int b = a + 1; b < w.Count && w.State[a] == WorkerState.InTeam; b++)
                    if (w.State[b] == WorkerState.InTeam && w.Task[a] != w.Task[b] && MathF.Abs(w.Z[a] - w.Z[b]) < 1f
                        && (w.X[a] - w.X[b]) * (w.X[a] - w.X[b]) + (w.Y[a] - w.Y[b]) * (w.Y[a] - w.Y[b]) < 0.09f) pairs++;
        }
        _out.WriteLine($"équipes de {crew} : de côté {100.0 * sideways / steps:F2} %, superpositions {pairs / (double)seconds:F2} par seconde");
        Assert.True(sideways < 0.03 * steps, $"{sideways} pas de côté sur {steps}");
        Assert.True(pairs < 1.0 * seconds, $"{pairs} superpositions en {seconds} s");
    }

    /// <summary>Partie enregistrée avant le plan de circulation : elle se charge et le chantier continue.</summary>
    [Fact]
    public void Une_sauvegarde_de_la_version_3_se_charge_et_le_chantier_continue()
    {
        var sim = SaveSystem.LoadFromFile(Path.Combine(TestData.SavesDir, "djeser_v3.imhsave"));
        int before = sim.Blocks.PlacedCount;
        double end = sim.GameSeconds + 900;
        while (sim.GameSeconds < end) sim.Step();
        Assert.True(sim.Blocks.PlacedCount > before + 60, $"{before} blocs posés, puis {sim.Blocks.PlacedCount}");
    }

    /// <summary>Repères historiques de la règle d'effectif : essai d'Obayashi et peinture de Djéhoutihotep.</summary>
    [Fact]
    public void L_effectif_d_une_equipe_suit_le_poids_la_pente_et_le_sol()
    {
        Assert.Equal(18, Hauling.TeamSize(2.5f, 0.25f, wet: true));
        Assert.InRange(Hauling.TeamSize(60f, 0f, wet: true), 160, 190);
        Assert.Equal(2 * Hauling.TeamSize(4f, 0f, wet: true), Hauling.TeamSize(4f, 0f, wet: false));
        Assert.Equal(1f, Hauling.Pace(18, 2.5f, 0.25f, wet: true));
        Assert.InRange(Hauling.Pace(9, 2.571f, 0.25f, wet: true), 0.49f, 0.51f);
    }

    /// <summary>À l'échelle réelle, de grandes équipes calculées d'après le poids travaillent sans se traverser.</summary>
    [Fact]
    public void Les_grandes_equipes_a_l_echelle_reelle_ne_se_superposent_pas()
    {
        var sim = new Simulation(TestData.DjeserOnReadyGround(7));
        var w = sim.Workers;
        long pairs = 0, seconds = 0;
        float near = 0.3f * sim.Body;
        while (sim.GameSeconds < 1200)
        {
            sim.Step();
            if (sim.Tick % sim.Config.TickRate != 0) continue;
            seconds++;
            for (int a = 0; a < w.Count; a++)
                for (int b = a + 1; b < w.Count && w.State[a] == WorkerState.InTeam; b++)
                    if (w.State[b] == WorkerState.InTeam && w.Task[a] != w.Task[b] && MathF.Abs(w.Z[a] - w.Z[b]) < 1f
                        && (w.X[a] - w.X[b]) * (w.X[a] - w.X[b]) + (w.Y[a] - w.Y[b]) * (w.Y[a] - w.Y[b]) < near * near) pairs++;
        }
        _out.WriteLine($"{sim.Sledges.Size[0]} et {sim.Sledges.Size[1]} haleurs, superpositions {pairs / (double)seconds:F2} par seconde, {sim.Blocks.PlacedCount} blocs");
        Assert.True(sim.Sledges.Size[0] > sim.Sledges.Size[1] && sim.Sledges.Size[1] >= 8);
        Assert.True(sim.Blocks.PlacedCount > 100);
        // Sur sable sec, 530 haleurs en équipes de 26 et 18 : à peine plus d'un frôlement à la fois sur tout le chantier.
        Assert.True(pairs < 1.5 * seconds, $"{pairs} superpositions en {seconds} s");
        var copy = SaveSystem.Deserialize(SaveSystem.Serialize(sim));
        for (int t = 0; t < 400; t++) { sim.Step(); copy.Step(); }
        Assert.Equal(SaveSystem.StateHash(sim), SaveSystem.StateHash(copy));
    }

    /// <summary>À l'échelle réelle, ×1 est le temps réel : un marcheur fait 5 km/h.</summary>
    [Fact]
    public void A_l_echelle_reelle_la_vitesse_1_est_le_temps_reel()
    {
        var plan = TestData.Model;
        plan.BlockMetersOwn = 5.007f;
        var sim = new Simulation(new SimConfig { Monument = plan, Seed = 7 });
        for (int image = 0; image < 60 * 60; image++) sim.Advance(1 / 60.0);
        Assert.InRange(sim.SiteSeconds, 58, 62);                                    // une minute devant l'écran, une minute de chantier
        Assert.InRange(1.9 * 2 * 5.007 * sim.Pace, 1.3, 1.45);                      // mètres par seconde
        Assert.Contains(14, sim.SpeedLevels);
        Assert.Equal(1f, new Simulation(new SimConfig { Monument = TestData.Model, Seed = 7 }).Pace);
    }
}
