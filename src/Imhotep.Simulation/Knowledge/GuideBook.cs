using System.Text.Json;
using System.Text.Json.Serialization;

namespace Imhotep.Simulation.Knowledge;

/// <summary>Un métier du chantier : à quoi il sert, et quand lui donner des hommes.</summary>
public sealed record GuideTrade
{
    [JsonPropertyName("nom")] public required string Name { get; init; }
    /// <summary>Sa tâche en quelques mots.</summary>
    [JsonPropertyName("bref")] public required string Short { get; init; }
    [JsonPropertyName("role")] public required string Purpose { get; init; }
    [JsonPropertyName("quand")] public required string When { get; init; }
}

/// <summary>Une chose à faire pour franchir une étape ; <see cref="Id"/> est une condition connue de la scène.</summary>
public sealed record GuideTask
{
    [JsonPropertyName("id")] public required string Id { get; init; }
    [JsonPropertyName("texte")] public required string Text { get; init; }
}

/// <summary>Une bulle d'Imhotep : ce qu'il montre du doigt, ce qu'il en dit, et ce qu'il demande de faire.</summary>
public sealed record GuideStep
{
    [JsonPropertyName("id")] public required string Id { get; init; }
    [JsonPropertyName("titre")] public required string Title { get; init; }
    [JsonPropertyName("texte")] public required string Text { get; init; }
    /// <summary>Élément de l'interface mis en lumière ; vide pour parler du chantier entier.</summary>
    [JsonPropertyName("cible")] public string Target { get; init; } = "";
    [JsonPropertyName("image")] public string Image { get; init; } = "";
    /// <summary>Métiers présentés côte à côte sous le texte.</summary>
    [JsonPropertyName("metiers")] public List<string> Trades { get; init; } = new();
    [JsonPropertyName("taches")] public List<GuideTask> Tasks { get; init; } = new();
    /// <summary>Condition sans laquelle l'étape est sautée ; pour un conseil, ce qui le déclenche.</summary>
    [JsonPropertyName("si")] public string When { get; init; } = "";
    /// <summary>Écran ou page que la scène ouvre en arrivant à l'étape.</summary>
    [JsonPropertyName("ouvre")] public string Opens { get; init; } = "";
    /// <summary>Lieu du chantier vers lequel la caméra glisse.</summary>
    [JsonPropertyName("regarde")] public string LooksAt { get; init; } = "";
    [JsonPropertyName("zoom")] public float Zoom { get; init; }
    [JsonPropertyName("bouton")] public string Button { get; init; } = "Suivant";
}

/// <summary>Numéro posé sur l'image d'une page, en fraction de sa largeur et de sa hauteur.</summary>
public sealed record GuideMark
{
    [JsonPropertyName("x")] public required float X { get; init; }
    [JsonPropertyName("y")] public required float Y { get; init; }
    [JsonPropertyName("texte")] public required string Text { get; init; }
}

/// <summary>Une page du guide, relue quand on veut.</summary>
public sealed record GuidePage
{
    [JsonPropertyName("id")] public required string Id { get; init; }
    [JsonPropertyName("titre")] public required string Title { get; init; }
    [JsonPropertyName("image")] public string Image { get; init; } = "";
    [JsonPropertyName("texte")] public string Text { get; init; } = "";
    /// <summary>Métiers présentés en fiches, à la place de l'image et du texte.</summary>
    [JsonPropertyName("metiers")] public List<string> Trades { get; init; } = new();
    [JsonPropertyName("reperes")] public List<GuideMark> Marks { get; init; } = new();
}

/// <summary>Tutoriel et guide du joueur (data/tutoriel.json) : visites, conseils donnés au bon moment, premiers objectifs, pages.</summary>
public sealed record GuideBook
{
    [JsonPropertyName("metiers")] public required Dictionary<string, GuideTrade> Trades { get; init; }
    /// <summary>Visites guidées, une par genre d'écran.</summary>
    [JsonPropertyName("visites")] public required Dictionary<string, List<GuideStep>> Tours { get; init; }
    /// <summary>Conseils donnés une seule fois, la première fois que leur condition est vraie.</summary>
    [JsonPropertyName("conseils")] public required Dictionary<string, List<GuideStep>> Tips { get; init; }
    /// <summary>Premiers objectifs d'un monument, cochés à mesure.</summary>
    [JsonPropertyName("objectifs")] public required Dictionary<string, List<GuideTask>> Goals { get; init; }
    [JsonPropertyName("guide")] public required List<GuidePage> Pages { get; init; }

    private static readonly JsonSerializerOptions Options = new()
    {
        ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    public static GuideBook FromJson(string json) => JsonSerializer.Deserialize<GuideBook>(json, Options) ?? throw new JsonException("tutoriel.json est vide.");

    /// <summary>Toutes les images citées, sans doublon.</summary>
    public IEnumerable<string> Images => Tours.Values.Concat(Tips.Values).SelectMany(s => s).Select(s => s.Image).Concat(Pages.Select(p => p.Image)).Where(i => i.Length > 0).Distinct();
}
