using Imhotep.Simulation.Core;
using Imhotep.Simulation.Monuments;

namespace Imhotep.Simulation.Tests;

/// <summary>Accès aux vrais fichiers de données du jeu (game/data) depuis les tests.</summary>
public static class TestData
{
    private static string? _root;

    public static string RepoRoot
    {
        get
        {
            if (_root != null) return _root;
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Imhotep.sln"))) dir = dir.Parent;
            return _root = dir?.FullName ?? throw new InvalidOperationException("Racine du dépôt introuvable.");
        }
    }

    public static string MonumentJson(string id) => File.ReadAllText(Path.Combine(RepoRoot, "game", "data", "monuments", id + ".json"));

    public static MonumentDefinition Djeser => MonumentDefinition.FromJson(MonumentJson("djeser"));
    public static MonumentDefinition Benchmark => MonumentDefinition.FromJson(MonumentJson("djeser_benchmark"));

    public static SimConfig Small => new() { Monument = Djeser, Workers = 120, Seed = 42 };
}
