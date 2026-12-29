using System.Text.Json;
using Imhotep.Simulation.World;
using Xunit;

namespace Imhotep.Simulation.Tests;

/// <summary>Aucun dessin du jeu ne doit être faux à côté d'un ouvrier de 1,70 m : une maison trop petite fait échouer ces tests.</summary>
public class ProportionsTests
{
    private static readonly Proportions Table = Proportions.FromJson(File.ReadAllText(Path.Combine(TestData.RepoRoot, "game", "data", "proportions.json")));
    private static readonly Dictionary<string, int[]> Atlas = JsonSerializer.Deserialize<Dictionary<string, int[]>>(File.ReadAllText(Path.Combine(TestData.RepoRoot, "game", "assets", "sprites", "entites.json")))!;

    [Fact]
    public void Chaque_dessin_a_une_vraie_taille()
    {
        var unknown = Atlas.Keys.Where(n => Table.Find(n) == null).ToList();
        Assert.True(unknown.Count == 0, $"Dessins sans mesure dans data/proportions.json : {string.Join(", ", unknown.Take(12))}");
    }

    [Fact]
    public void Chaque_dessin_a_une_hauteur_plausible_pour_son_genre()
    {
        var wrong = new List<string>();
        foreach (var (name, cell) in Atlas)
        {
            if (Table.Find(name) is not { } m) continue;
            float height = cell[3] * m.MetersPerPixel;
            var (min, max) = Proportions.Heights[m.Kind];
            if (height < min || height > max) wrong.Add($"{name} : {height:F1} m, attendu de {min} à {max} m ({m.Kind})");
        }
        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
    }

    /// <summary>L'ouvrier debout est le mètre étalon : son propre dessin doit bien mesurer 1,70 m.</summary>
    [Fact]
    public void L_ouvrier_mesure_un_metre_soixante_dix()
    {
        // Du sommet du crâne au point d'appui des pieds.
        float height = Atlas["ouvrier_idle_s_0"][5] * Table.Worker.MetersPerPixel;
        Assert.InRange(height, 1.55f, 1.85f);
    }

    /// <summary>
    /// Porteurs, porteurs d'eau, haleurs, gardes, scribes : tous la taille d'un ouvrier. Dans certaines planches d'origine, l'architecte faisait
    /// 1,99 m et le contremaître 1,89 m ; outils/sprites/silhouettes.py ramène chacun à la même mesure, et ce test empêche qu'un dessin y échappe.
    /// </summary>
    [Fact]
    public void Tous_les_hommes_debout_ont_la_taille_d_un_ouvrier()
    {
        // Le garde porte une lance plus haute que lui, le porteur chargé un panier sur la tête.
        var standing = Atlas.Where(p => p.Key.EndsWith("_0") && (p.Key.Contains("_stand_") || p.Key.StartsWith("ouvrier_walk") || p.Key.StartsWith("ouvrier_idle") || p.Key.StartsWith("porteur_eau_walk") || p.Key.StartsWith("architecte_walk")))
            .Where(p => Table.Find(p.Key) is { Kind: "homme" } && !p.Key.StartsWith("garde")).ToList();
        Assert.True(standing.Count > 60);
        var wrong = standing.Select(p => (p.Key, Tall: p.Value[5] * Table.Find(p.Key)!.MetersPerPixel)).Where(p => p.Tall is < 1.52f or > 1.82f).Select(p => $"{p.Key} : {p.Tall:F2} m").ToList();
        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
    }

    [Fact]
    public void Une_maison_depasse_toujours_nettement_un_homme()
    {
        var houses = Atlas.Where(p => p.Key.StartsWith("house") || p.Key.StartsWith("storehouse")).ToList();
        Assert.NotEmpty(houses);
        foreach (var (name, cell) in houses)
        {
            var m = Table.Find(name)!;
            Assert.True(cell[3] * m.MetersPerPixel >= 1.8f * 1.7f, $"{name} n'a que {cell[3] * m.MetersPerPixel:F1} m de haut");
            Assert.True(cell[2] * m.MetersPerPixel >= 2.5f * 1.7f, $"{name} n'a que {cell[2] * m.MetersPerPixel:F1} m de large");
        }
    }
}
