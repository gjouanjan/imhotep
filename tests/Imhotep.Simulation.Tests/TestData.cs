using Imhotep.Simulation.Core;
using Imhotep.Simulation.Monuments;
using Imhotep.Simulation.Skills;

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

    /// <summary>Parties enregistrées par d'anciennes versions du jeu.</summary>
    public static string SavesDir => Path.Combine(RepoRoot, "tests", "Imhotep.Simulation.Tests", "sauvegardes");

    public static string MonumentJson(string id) => File.ReadAllText(Path.Combine(RepoRoot, "game", "data", "monuments", id + ".json"));

    /// <summary>Monuments de la campagne qui ont un chantier : ceux dont la définition existe.</summary>
    public static IEnumerable<string> PlayableMonuments => Campaign.CampaignDefinition.FromJson(File.ReadAllText(Path.Combine(RepoRoot, "game", "data", "campagne", "egypte.json")))
        .Monuments.Select(m => m.Id).Where(id => File.Exists(Path.Combine(RepoRoot, "game", "data", "monuments", id + ".json")));

    public static MonumentDefinition Djeser => MonumentDefinition.FromJson(MonumentJson("djeser"));
    /// <summary>Première maquette de Djéser (1 328 blocs, sans échelle) : rapide à bâtir, elle sert aux règles générales du chantier.</summary>
    public static string ModelJson => File.ReadAllText(Path.Combine(RepoRoot, "tests", "Imhotep.Simulation.Tests", "maquettes", "djeser_maquette.json"));
    public static MonumentDefinition Model => MonumentDefinition.FromJson(ModelJson);
    public static MonumentDefinition Benchmark => MonumentDefinition.FromJson(MonumentJson("djeser_benchmark"));

    public static SkillCatalogue Skills => SkillCatalogue.FromJson(File.ReadAllText(Path.Combine(RepoRoot, "game", "data", "connaissances.json")));

    public static MonumentDefinition Kheops => MonumentDefinition.FromJson(MonumentJson("kheops"));
    public static SkillCatalogue KheopsSkills => SkillCatalogue.FromJson(File.ReadAllText(Path.Combine(RepoRoot, "game", "data", "connaissances_kheops.json")));
    public static SimConfig KheopsSite => new SimConfig { Monument = Kheops, Skills = KheopsSkills, Seed = 42 }.WithMonumentCrew();

    public static MonumentDefinition Bent => MonumentDefinition.FromJson(MonumentJson("rhomboidale"));
    public static SkillCatalogue BentSkills => SkillCatalogue.FromJson(File.ReadAllText(Path.Combine(RepoRoot, "game", "data", "connaissances_rhomboidale.json")));
    public static SimConfig BentSite => new SimConfig { Monument = Bent, Skills = BentSkills, Seed = 42 }.WithMonumentCrew();

    public static MonumentDefinition Red => MonumentDefinition.FromJson(MonumentJson("pyramide_rouge"));
    public static SkillCatalogue RedSkills => SkillCatalogue.FromJson(File.ReadAllText(Path.Combine(RepoRoot, "game", "data", "connaissances_pyramide_rouge.json")));
    public static SimConfig RedSite => new SimConfig { Monument = Red, Skills = RedSkills, Seed = 42 }.WithMonumentCrew();

    public static MonumentDefinition Khephren => MonumentDefinition.FromJson(MonumentJson("khephren"));
    public static SkillCatalogue KhephrenSkills => SkillCatalogue.FromJson(File.ReadAllText(Path.Combine(RepoRoot, "game", "data", "connaissances_khephren.json")));
    public static SimConfig KhephrenSite => new SimConfig { Monument = Khephren, Skills = KhephrenSkills, Seed = 42 }.WithMonumentCrew();

    public static MonumentDefinition Mykerinos => MonumentDefinition.FromJson(MonumentJson("mykerinos"));
    public static SkillCatalogue MykerinosSkills => SkillCatalogue.FromJson(File.ReadAllText(Path.Combine(RepoRoot, "game", "data", "connaissances_mykerinos.json")));
    public static SimConfig MykerinosSite => new SimConfig { Monument = Mykerinos, Skills = MykerinosSkills, Seed = 42 }.WithMonumentCrew();

    /// <summary>Le Djéser du jeu, à l'échelle réelle, avec ses effectifs.</summary>
    public static SimConfig DjeserSite(uint seed, float prebuilt = 0) => new SimConfig { Monument = Djeser, Skills = Skills, Seed = seed, PrebuiltFraction = prebuilt }.WithMonumentCrew();

    /// <summary>Le même chantier dont le sol est déjà prêt : la première pierre part tout de suite, pour les essais de halage.</summary>
    public static SimConfig DjeserOnReadyGround(uint seed)
    {
        var def = Djeser;
        def.Groundwork = null;
        def.Substructure!.PitFirst = false;
        return DjeserSite(seed) with { Monument = def };
    }

    public static SimConfig Small => new() { Monument = Model, Skills = Skills, Workers = 120, Seed = 42 };
}
