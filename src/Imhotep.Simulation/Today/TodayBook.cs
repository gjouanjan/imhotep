using System.Text.Json;
using System.Text.Json.Serialization;

namespace Imhotep.Simulation.Today;

/// <summary>Ce qui a changé depuis l'achèvement, avec sa certitude et sa source.</summary>
public sealed class Change
{
    [JsonPropertyName("titre")] public string Title { get; set; } = "";
    [JsonPropertyName("texte")] public string Text { get; set; } = "";
    [JsonPropertyName("certitude")] public string Certainty { get; set; } = "";
    [JsonPropertyName("source")] public string Source { get; set; } = "";
}

/// <summary>Un étage du parement encore en place, en mètres au-dessus du sol.</summary>
public sealed class Kept
{
    [JsonPropertyName("de")] public float From { get; set; }
    [JsonPropertyName("a")] public float To { get; set; }
    /// <summary>Irrégularité du bord, en mètres.</summary>
    [JsonPropertyName("bord")] public float Ragged { get; set; } = 5;
    /// <summary>Largeur arrachée le long des arêtes, en blocs.</summary>
    [JsonPropertyName("aretes")] public float Corners { get; set; }
    /// <summary>Part des pierres arrachées au milieu des faces.</summary>
    [JsonPropertyName("trous")] public float Holes { get; set; }
}

/// <summary>L'usure d'une pyramide.</summary>
public sealed class Wear
{
    [JsonPropertyName("parement")] public List<Kept> Casing { get; set; } = new();
    /// <summary>Hauteur perdue au sommet, en mètres.</summary>
    [JsonPropertyName("sommet_perdu_m")] public float TopLost { get; set; }
    /// <summary>Part des pierres du bord tombées, le long des faces puis des arêtes.</summary>
    [JsonPropertyName("faces")] public float Faces { get; set; }
    [JsonPropertyName("aretes")] public float Edges { get; set; }
}

/// <summary>L'usure d'une tombe : ce qu'on y voit encore.</summary>
public sealed class TombWear
{
    /// <summary>Part du décor des parois disparue.</summary>
    [JsonPropertyName("decor_perdu")] public float Lost { get; set; }
    /// <summary>« en_place », « brise » ou « absent ».</summary>
    [JsonPropertyName("sarcophage")] public string Coffin { get; set; } = "en_place";
    /// <summary>Ouverte aux visiteurs, du moins par périodes.</summary>
    [JsonPropertyName("visite")] public bool Open { get; set; } = true;
    /// <summary>Part des cases encombrées de débris.</summary>
    [JsonPropertyName("debris")] public float Rubble { get; set; }
}

public sealed class TodayEntry
{
    /// <summary>Époque de l'achèvement, écrite du côté d'autrefois.</summary>
    [JsonPropertyName("autrefois")] public string Then { get; set; } = "";
    [JsonPropertyName("resume")] public string Summary { get; set; } = "";
    [JsonPropertyName("changements")] public List<Change> Changes { get; set; } = new();
    /// <summary>Ce que l'image simplifie ou suppose.</summary>
    [JsonPropertyName("limite")] public string Limits { get; set; } = "";
    /// <summary>Pyramides que l'on voit aujourd'hui à côté, et qui n'existaient pas encore à l'achèvement.</summary>
    [JsonPropertyName("voisins")] public List<World.Surroundings.Neighbour> Neighbours { get; set; } = new();
    [JsonPropertyName("pyramide")] public Wear? Pyramid { get; set; }
    /// <summary>Hauteur restante de chacune des seize tranches du pylône, en mètres.</summary>
    [JsonPropertyName("pylone")] public List<int> Pylon { get; set; } = new();
    [JsonPropertyName("tombe")] public TombWear? Tomb { get; set; }
}

/// <summary>L'état actuel de chaque monument (data/aujourdhui.json).</summary>
public sealed class TodayBook
{
    private readonly Dictionary<string, TodayEntry> _entries;
    private TodayBook(Dictionary<string, TodayEntry> entries) => _entries = entries;
    public IReadOnlyDictionary<string, TodayEntry> Entries => _entries;
    public TodayEntry? Of(string monument) => _entries.GetValueOrDefault(monument);

    public static TodayBook FromJson(string json)
    {
        var all = JsonSerializer.Deserialize<Dictionary<string, TodayEntry>>(json, new JsonSerializerOptions { ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true })
            ?? throw new InvalidDataException("Aujourd'hui : fichier vide.");
        foreach (var (id, e) in all)
        {
            if (e.Then.Length == 0 || e.Summary.Length == 0 || e.Changes.Count == 0) throw new InvalidDataException($"Aujourd'hui, « {id} » : époque, résumé ou changements manquants.");
            foreach (var c in e.Changes)
            {
                if (c.Certainty is not ("atteste" or "discute" or "hypothese")) throw new InvalidDataException($"Aujourd'hui, « {id} », « {c.Title} » : certitude « {c.Certainty} » inconnue.");
                if (c.Title.Length == 0 || c.Text.Length == 0 || c.Source.Length == 0) throw new InvalidDataException($"Aujourd'hui, « {id} » : titre, texte ou source manquant.");
            }
        }
        return new TodayBook(all);
    }
}
