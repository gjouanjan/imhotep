using Imhotep.Simulation.Save;

namespace Imhotep.Simulation.Tests;

public sealed class GameSlotsTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "imhotep_" + Guid.NewGuid().ToString("N"));
    private readonly string _saves, _pantheon;
    private readonly GameSlots _slots;

    public GameSlotsTests()
    {
        _saves = Path.Combine(_root, "saves");
        _pantheon = Path.Combine(_root, "pantheon.json");
        Directory.CreateDirectory(_saves);
        _slots = new GameSlots(_saves, _pantheon);
    }

    public void Dispose() => Directory.Delete(_root, true);

    private void Write(string name, string text, int minutesAgo = 0)
    {
        string path = Path.Combine(_saves, name);
        File.WriteAllText(path, text);
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(-minutesAgo));
    }

    [Fact]
    public void Sans_sauvegarde_il_n_y_a_ni_partie_en_cours_ni_rien_a_ranger()
    {
        Assert.Null(_slots.Current);
        Assert.Null(_slots.Shelve());
        Assert.Empty(_slots.Shelved);
    }

    [Fact]
    public void Le_dernier_chantier_joue_vient_en_premier()
    {
        Write("campagne.json", "{}", 90);
        Write("chantier_djeser.imhsave", "d", 60);
        Write("chantier_kheops.imhsave", "k", 5);
        Write("chantier_kv62.precedent.imhsave", "vieux");
        Assert.Equal(new[] { "kheops", "djeser" }, _slots.Current!.Sites);
    }

    [Fact]
    public void Une_nouvelle_partie_range_l_ancienne_sans_rien_perdre()
    {
        Write("campagne.json", "A"); Write("chantier_djeser.imhsave", "dA"); Write("autosave_0.imhsave", "auto");
        File.WriteAllText(_pantheon, "pA");
        _slots.Shelve();
        Assert.Null(_slots.Current);
        Assert.False(File.Exists(_pantheon));
        Assert.True(File.Exists(Path.Combine(_saves, "autosave_0.imhsave")));
        Assert.Equal("djeser", Assert.Single(Assert.Single(_slots.Shelved).Sites));
    }

    [Fact]
    public void Rouvrir_une_partie_echange_les_deux()
    {
        Write("campagne.json", "A"); File.WriteAllText(_pantheon, "pA");
        _slots.Shelve();
        Write("campagne.json", "B"); Write("chantier_kheops.imhsave", "kB");
        _slots.Open(_slots.Shelved.Single());
        Assert.Equal("A", File.ReadAllText(Path.Combine(_saves, "campagne.json")));
        Assert.Equal("pA", File.ReadAllText(_pantheon));
        Assert.Empty(_slots.Current!.Sites);
        Assert.Equal("B", File.ReadAllText(Path.Combine(_slots.Shelved.Single().Folder, "campagne.json")));
    }

    [Fact]
    public void Deux_parties_rangees_a_la_meme_seconde_restent_distinctes()
    {
        var when = DateTime.UtcNow;
        foreach (var t in new[] { "A", "B" })
        {
            Write("campagne.json", t);
            File.SetLastWriteTimeUtc(Path.Combine(_saves, "campagne.json"), when);
            _slots.Shelve();
        }
        Assert.Equal(2, _slots.Shelved.Count);
    }
}
