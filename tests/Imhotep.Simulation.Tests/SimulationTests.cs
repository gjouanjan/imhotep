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

    private static SimConfig Small => new() { Workers = 60, Blocks = 800, PlacedFraction = 0.2f, Seed = 42 };

    [Fact]
    public void La_pyramide_contient_le_bon_nombre_de_blocs_tries_par_assise()
    {
        var blocks = PyramidBuilder.Build(15000, 0, 0, 0f, new Rng(1));
        Assert.Equal(15000, blocks.Count);
        for (int i = 1; i < blocks.Count; i++) Assert.True(blocks.Layer[i] >= blocks.Layer[i - 1]);
        Assert.Equal(15000, blocks.ChunkKeys.Sum(k => blocks.BlocksInChunk(k).Count));
    }

    [Fact]
    public void Les_porteurs_posent_des_blocs_et_les_creuseurs_creusent()
    {
        var sim = new Simulation(Small);
        int placedBefore = sim.Blocks.PlacedCount;
        for (int t = 0; t < 20 * 120; t++) sim.Step(); // 2 minutes de jeu
        _out.WriteLine($"Blocs posés : {placedBefore} -> {sim.Blocks.PlacedCount}, cases creusées : {sim.DugCells}");
        Assert.True(sim.Blocks.PlacedCount > placedBefore + 20, "les porteurs doivent poser des blocs");
        Assert.True(sim.DugCells >= 3, "les creuseurs doivent avancer la galerie");
        Assert.Contains(Enumerable.Range(0, sim.Workers.Count), i => sim.Workers.Level[i] == Grid.Underground);
    }

    [Fact]
    public void Meme_graine_meme_partie()
    {
        var a = new Simulation(Small);
        var b = new Simulation(Small);
        for (int t = 0; t < 400; t++) { a.Step(); b.Step(); }
        Assert.Equal(SaveSystem.StateHash(a), SaveSystem.StateHash(b));
    }

    [Fact]
    public void Sauvegarde_puis_chargement_restitue_l_etat_exact()
    {
        var sim = new Simulation(Small);
        for (int t = 0; t < 300; t++) sim.Step();
        var loaded = SaveSystem.Deserialize(SaveSystem.Serialize(sim));
        Assert.Equal(SaveSystem.StateHash(sim), SaveSystem.StateHash(loaded));
        Assert.Equal(sim.Blocks.PlacedCount, loaded.Blocks.PlacedCount);
    }

    [Fact]
    public void Une_partie_rechargee_continue_a_l_identique()
    {
        // Porteurs seuls : tout leur état est sauvegardé, la suite doit être identique au bit près.
        var cfg = Small with { DiggerRatio = 0f };
        var original = new Simulation(cfg);
        for (int t = 0; t < 200; t++) original.Step();
        var copy = SaveSystem.Deserialize(SaveSystem.Serialize(original));
        for (int t = 0; t < 400; t++) { original.Step(); copy.Step(); }
        Assert.Equal(SaveSystem.StateHash(original), SaveSystem.StateHash(copy));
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
        // Mesure indicative sur la machine de test ; le budget d'un tick à 20 Hz est de 50 ms,
        // on vise moins de 5 ms pour laisser la place au rendu.
        var sim = new Simulation(new SimConfig { Workers = 500, Blocks = 15000, PlacedFraction = 0.8f, Seed = 7 });
        for (int t = 0; t < 40; t++) sim.Step(); // échauffement (JIT, champs de flux)
        var sw = Stopwatch.StartNew();
        const int ticks = 400;
        for (int t = 0; t < ticks; t++) sim.Step();
        double avg = sw.Elapsed.TotalMilliseconds / ticks;
        var bytes = SaveSystem.Serialize(sim);
        sw.Restart();
        SaveSystem.Deserialize(bytes);
        double loadMs = sw.Elapsed.TotalMilliseconds;
        _out.WriteLine($"Tick moyen : {avg:F3} ms, max : {sim.Stats.MaxTickMs:F2} ms, chemins A* : {sim.Stats.PathsTotal}, sauvegarde : {bytes.Length / 1024} Ko, chargement : {loadMs:F1} ms");
        Assert.True(avg < 5.0, $"tick moyen trop lent : {avg:F2} ms");
    }
}
