using Imhotep.Simulation.Construction;
using Imhotep.Simulation.Core;
using Imhotep.Simulation.Monuments;
using Imhotep.Simulation.World;
using Xunit;

namespace Imhotep.Simulation.Tests;

/// <summary>Le décor vivant ne doit jamais gêner le chantier, et tout grand monument doit en avoir un, même sans fichier à lui.</summary>
public class SurroundingsTests
{
    private static string Data(params string[] path) => Path.Combine(new[] { TestData.RepoRoot, "game", "data" }.Concat(path).ToArray());

    /// <summary>Chantiers à l'échelle réelle ; les tombes et les bancs d'essai n'ont pas d'abords.</summary>
    public static IEnumerable<object[]> Sites() => Directory.GetFiles(Data("monuments"), "*.json").Select(f => Path.GetFileNameWithoutExtension(f)!)
        .Where(id => File.ReadAllText(Data("monuments", id + ".json")).Contains("\"bloc_m\"")).Select(id => new object[] { id });

    private static Simulation Site(string id) => new(new SimConfig { Monument = MonumentDefinition.FromJson(File.ReadAllText(Data("monuments", id + ".json"))) }.WithMonumentCrew());

    private static void Check(Surroundings s, Simulation sim)
    {
        var wrong = new List<string>();
        foreach (var p in s.Places)
        {
            for (int y = p.Y0; y <= p.Y1; y++)
                for (int x = p.X0; x <= p.X1; x++)
                    if (!s.CanBuild(x, y)) { wrong.Add($"{p.District.Name} : case {x},{y} ({(sim.Grid.InBounds(x, y) ? sim.Grid.Get(x, y, Grid.Surface) : "hors carte")})"); goto next; }
            next:
            foreach (var o in s.Places) if (!ReferenceEquals(o.District, p.District) && o.Overlaps(p)) wrong.Add($"{p.District.Name} recouvre {o.District.Name}");
        }
        foreach (var n in s.Neighbours)
        {
            float h = n.BaseMeters / 20f, cx = sim.Plan.TileX0 + sim.Plan.TileW / 2f + n.X, cy = sim.Plan.TileY0 + sim.Plan.TileD / 2f + n.Y;
            for (float y = cy - h; y <= cy + h; y++)
                for (float x = cx - h; x <= cx + h; x++)
                    if (!s.CanBuild((int)x, (int)y) || s.At((int)x, (int)y) != null) { wrong.Add($"{n.Name} : case {x:F0},{y:F0} déjà prise"); goto following; }
            following:;
        }
        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
        Assert.All(s.Districts, d => Assert.False(string.IsNullOrWhiteSpace(d.Source), $"{d.Name} : source manquante"));
        // Un chantier se voit de tous les côtés : il faut de la vie au nord, au sud et sur l'autre rive.
        Assert.Contains(s.Places, p => p.Y1 < sim.Plan.TileY0);
        Assert.Contains(s.Places, p => p.Y0 > sim.Plan.TileY0 + sim.Plan.TileD);
        Assert.Contains(s.Places, p => p.X0 >= sim.Site.NileX0 + 10);
    }

    [Theory]
    [MemberData(nameof(Sites))]
    public void Les_quartiers_laissent_le_chantier_libre(string id)
    {
        var sim = Site(id);
        string own = Data("abords", id + ".json");
        Check(Surroundings.FromJson(File.ReadAllText(File.Exists(own) ? own : Data("abords", "defaut.json")), sim), sim);
    }

    /// <summary>Le décor par défaut convient à tous les plans : un nouveau monument n'est jamais entouré de vide.</summary>
    [Theory]
    [MemberData(nameof(Sites))]
    public void Le_decor_par_defaut_convient_a_tous(string id)
    {
        var sim = Site(id);
        Check(Surroundings.FromJson(File.ReadAllText(Data("abords", "defaut.json")), sim), sim);
    }

    /// <summary>Une partie commencée avant que le Nil soit éloigné garde son fleuve : aucun quartier du fichier du jour ne tombe dans l'eau.</summary>
    [Theory, InlineData("djeser", 14), InlineData("rhomboidale", 24), InlineData("pyramide_rouge", 24), InlineData("kheops", 21), InlineData("khephren", 50), InlineData("mykerinos", 80)]
    public void Les_quartiers_s_adaptent_a_une_partie_deja_commencee(string id, int gap)
    {
        var def = MonumentDefinition.FromJson(File.ReadAllText(Data("monuments", id + ".json")));
        (def.RiverGap, def.Basin) = (gap, null); // le bassin de Dahchour est venu après
        var sim = new Simulation(new SimConfig { Monument = def }.WithMonumentCrew());
        var s = Surroundings.FromJson(File.ReadAllText(Data("abords", id + ".json")), sim).Fitted();
        Assert.True(s.Places.Count >= 12, $"{s.Places.Count} quartiers");
        foreach (var p in s.Places)
            for (int y = p.Y0; y <= p.Y1; y++) for (int x = p.X0; x <= p.X1; x++) Assert.True(s.CanBuild(x, y), $"{p.District.Name} : {x},{y}");
        Assert.All(s.Places, p => Assert.DoesNotContain(s.Places, o => o != p && o.Overlaps(p)));
    }

    [Fact]
    public void Djeser_et_Kheops_ont_leurs_propres_abords()
    {
        Assert.True(File.Exists(Data("abords", "djeser.json")));
        Assert.True(File.Exists(Data("abords", "kheops.json")));
    }
}
