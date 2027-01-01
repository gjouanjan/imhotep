using System.Text.Json;
using System.Text.Json.Serialization;

namespace Imhotep.Simulation.Story;

/// <summary>Récit d'un monument (data/recit/&lt;monument&gt;.json) : chapitres, étapes, images à montrer et trouvailles du carnet.</summary>
public sealed class StoryBook
{
    public sealed class Chapter
    {
        [JsonPropertyName("titre")] public string Title { get; set; } = "";
        [JsonPropertyName("etapes")] public List<Step> Steps { get; set; } = new();
    }

    public sealed class Step
    {
        [JsonPropertyName("titre")] public string Title { get; set; } = "";
        [JsonPropertyName("voix")] public string Voice { get; set; } = "";
        [JsonPropertyName("duree")] public float Seconds { get; set; }
        /// <summary>Phrases du sous-titre et seconde où chacune commence.</summary>
        [JsonPropertyName("phrases")] public List<Line> Lines { get; set; } = new();
        /// <summary>dehors, coupe ou interieur.</summary>
        [JsonPropertyName("vue")] public string View { get; set; } = "dehors";
        /// <summary>État du chantier à la fin de l'étape ; ce qui n'est pas dit ne change pas.</summary>
        [JsonPropertyName("etat")] public Dictionary<string, float> Ends { get; set; } = new();
        /// <summary>Part de l'étape pendant laquelle l'état change.</summary>
        [JsonPropertyName("pendant")] public float[] During { get; set; } = { 0f, 1f };
        [JsonPropertyName("acteurs")] public List<string> Cast { get; set; } = new();
        [JsonPropertyName("saison")] public string Season { get; set; } = "peret";
        /// <summary>Pyramide ouverte en son milieu.</summary>
        [JsonPropertyName("ouverte")] public bool Opened { get; set; }
        [JsonPropertyName("plans")] public List<Shot> Shots { get; set; } = new();
        [JsonPropertyName("croquis")] public List<Sketch> Sketches { get; set; } = new();
        /// <summary>État imposé au début de l'étape (une rampe rebâtie plus loin, par exemple).</summary>
        [JsonPropertyName("debut")] public Dictionary<string, float> Begins { get; set; } = new();
        /// <summary>Travaux qui se suivent dans la même étape : à chacun sa part de l'étape.</summary>
        [JsonPropertyName("enchaine")] public Dictionary<string, float[]> Relay { get; set; } = new();
        /// <summary>Part de l'étape où l'on quitte l'extérieur pour la vue demandée.</summary>
        [JsonPropertyName("bascule")] public float Switch { get; set; }
        /// <summary>Lumière dans les salles, de 0 (nuit) à 1 ; 0 : éclairage ordinaire.</summary>
        [JsonPropertyName("lampe")] public float Lamp { get; set; }
        /// <summary>Tableau peint ou dessiné par-dessus la scène.</summary>
        [JsonPropertyName("tableau")] public string Tableau { get; set; } = "";
        /// <summary>1 : le lieu de nos jours.</summary>
        [JsonPropertyName("epoque")] public int Era { get; set; }
        /// <summary>Rideau du temps : [part de l'étape, part de l'écran laissée à autrefois].</summary>
        [JsonPropertyName("rideau")] public List<float[]> Curtain { get; set; } = new();

        /// <summary>Noms posés sur la scène, avec un trait jusqu'à ce qu'ils désignent.</summary>
        [JsonPropertyName("reperes")] public List<Mark> Marks { get; set; } = new();
        /// <summary>Passages du cortège funéraire : à cette part de l'étape, le traîneau se trouve à ce lieu.</summary>
        [JsonPropertyName("cortege")] public List<Shot> Procession { get; set; } = new();
        /// <summary>Lumière du cortège : aube, couchant ou torches ; rien : le plein jour.</summary>
        [JsonPropertyName("lumiere")] public string Light { get; set; } = "";

        [JsonIgnore] public int Chapter { get; internal set; }
        [JsonIgnore] public int Index { get; internal set; }
        /// <summary>Seconde du récit où commence l'étape.</summary>
        [JsonIgnore] public float Start { get; internal set; }
        [JsonIgnore] public StoryState From { get; internal set; }
        [JsonIgnore] public StoryState To { get; internal set; }
        [JsonIgnore] public StoryCast Players { get; internal set; }

        public StoryState At(float seconds)
        {
            float now = Seconds <= 0 ? 1 : seconds / Seconds;
            float Part(float[] w) => Math.Clamp((now - w[0]) / Math.Max(1e-3f, w[1] - w[0]), 0f, 1f);
            if (Relay.Count == 0) return StoryState.Lerp(From, To, Part(During));
            var (a, b) = (From.Values, To.Values);
            for (int k = 0; k < a.Length; k++) a[k] += (b[k] - a[k]) * Part(Relay.GetValueOrDefault(StoryState.Names[k], During));
            return StoryState.From(a);
        }

        /// <summary>Phrase dite à cette seconde ; -1 avant la première.</summary>
        public int LineAt(float seconds)
        {
            int k = -1;
            while (k + 1 < Lines.Count && Lines[k + 1].At <= seconds) k++;
            return k;
        }
    }

    public sealed class Line
    {
        [JsonPropertyName("a")] public float At { get; set; }
        [JsonPropertyName("texte")] public string Text { get; set; } = "";
    }

    /// <summary>Position de la caméra à un instant (part de l'étape). Entre deux plans, elle glisse ; « coupe » : elle saute.</summary>
    public sealed class Shot
    {
        [JsonPropertyName("t")] public float At { get; set; }
        [JsonPropertyName("lieu")] public string Place { get; set; } = "monument";
        [JsonPropertyName("zoom")] public float Zoom { get; set; } = 0.4f;
        [JsonPropertyName("coupe")] public bool Cut { get; set; }
        /// <summary>Cortège : ouest, nord, sud, ou « barque » (elle accoste).</summary>
        [JsonPropertyName("vers")] public string Toward { get; set; } = "ouest";
    }

    public sealed class Mark
    {
        [JsonPropertyName("de")] public float From { get; set; }
        [JsonPropertyName("a")] public float To { get; set; } = 1f;
        [JsonPropertyName("lieu")] public string Place { get; set; } = "";
        [JsonPropertyName("texte")] public string Text { get; set; } = "";
        /// <summary>Où va l'étiquette, en pixels depuis le lieu.</summary>
        [JsonPropertyName("vers")] public float[] Toward { get; set; } = { 180, -90 };
    }

    public sealed class Sketch
    {
        [JsonPropertyName("id")] public string Id { get; set; } = "";
        [JsonPropertyName("de")] public float From { get; set; }
        [JsonPropertyName("a")] public float To { get; set; } = 1f;
    }

    /// <summary>Une découverte du carnet : ce qui brille dans la scène, et sa fiche.</summary>
    public sealed class Find
    {
        [JsonPropertyName("id")] public string Id { get; set; } = "";
        [JsonPropertyName("nom")] public string Name { get; set; } = "";
        [JsonPropertyName("famille")] public string Family { get; set; } = "";
        [JsonPropertyName("image")] public string Picture { get; set; } = "";
        [JsonPropertyName("texte")] public string Text { get; set; } = "";
        [JsonPropertyName("voir")] public string Where { get; set; } = "";
        /// <summary>« chapitre.étape » à partir de 0.</summary>
        [JsonPropertyName("etape")] public string StepKey { get; set; } = "";
        [JsonPropertyName("lieu")] public string Place { get; set; } = "";
        /// <summary>Place à l'écran, de 0 à 1, dans un tableau ou sur un croquis.</summary>
        [JsonPropertyName("ecran")] public float[]? Screen { get; set; }
        [JsonIgnore] public (int Chapter, int Step) At { get; internal set; }
    }

    /// <summary>Une vue du monument achevé, après la visite.</summary>
    public sealed class Look
    {
        [JsonPropertyName("lieu")] public string Place { get; set; } = "monument";
        [JsonPropertyName("zoom")] public float Zoom { get; set; } = 0.4f;
        [JsonPropertyName("nom")] public string Name { get; set; } = "";
        [JsonPropertyName("bulle")] public string Tip { get; set; } = "";
    }

    /// <summary>Le monument achevé : ses trois vues (dehors, coupe, intérieur) et les noms posés sur les deux dernières.</summary>
    public sealed class Finale
    {
        [JsonPropertyName("vues")] public List<Look> Looks { get; set; } = new();
        [JsonPropertyName("reperes")] public List<Mark> Marks { get; set; } = new();
    }

    [JsonPropertyName("acheve")] public Finale End { get; set; } = new();

    public static readonly string[] Families = { "Objets", "Métiers", "Personnes", "Lieux" };

    [JsonPropertyName("monument")] public string Monument { get; set; } = "";
    [JsonPropertyName("titre")] public string Title { get; set; } = "";
    [JsonPropertyName("chapitres")] public List<Chapter> Chapters { get; set; } = new();
    [JsonPropertyName("trouvailles")] public List<Find> Finds { get; set; } = new();
    [JsonIgnore] public IReadOnlyList<Step> Steps { get; private set; } = Array.Empty<Step>();
    [JsonIgnore] public float Seconds { get; private set; }

    public static StoryBook FromJson(string json)
    {
        var book = JsonSerializer.Deserialize<StoryBook>(json, new JsonSerializerOptions { ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true })
            ?? throw new InvalidDataException("Récit : fichier vide.");
        book.Link();
        return book;
    }

    private void Link()
    {
        var steps = new List<Step>();
        var state = default(StoryState);
        for (int c = 0; c < Chapters.Count; c++)
            for (int k = 0; k < Chapters[c].Steps.Count; k++)
            {
                var s = Chapters[c].Steps[k];
                (s.Chapter, s.Index, s.Start) = (c, k, Seconds);
                StoryState With(StoryState from, Dictionary<string, float> changes)
                {
                    var v = from.Values;
                    foreach (var (name, to) in changes)
                    {
                        int at = Array.IndexOf(StoryState.Names, name);
                        if (at < 0) throw new InvalidDataException($"Récit, « {s.Title} » : état « {name} » inconnu.");
                        v[at] = to;
                    }
                    return StoryState.From(v);
                }
                s.From = With(state, s.Begins);
                s.To = state = With(s.From, s.Ends);
                foreach (string who in s.Cast)
                    s.Players |= who switch
                    {
                        "traineaux" => StoryCast.Sledges, "carriere" => StoryCast.Quarry, "bateaux" => StoryCast.Boats, "fete" => StoryCast.Party,
                        _ => throw new InvalidDataException($"Récit, « {s.Title} » : acteurs « {who} » inconnus."),
                    };
                Seconds += s.Seconds;
                steps.Add(s);
            }
        Steps = steps;
        if (Steps.Count > 0 && End.Looks.Count != 3) throw new InvalidDataException("Récit, « acheve » : trois vues attendues (dehors, coupe, intérieur).");
        foreach (var f in Finds)
        {
            var at = f.StepKey.Split('.');
            f.At = (int.Parse(at[0]), int.Parse(at[1]));
            if (f.At.Chapter >= Chapters.Count || f.At.Step >= Chapters[f.At.Chapter].Steps.Count) throw new InvalidDataException($"Récit, trouvaille « {f.Name} » : étape {f.StepKey} inconnue.");
        }
    }

    /// <summary>Rang d'une étape dans tout le récit.</summary>
    public int IndexOf(int chapter, int step) => Chapters.Take(chapter).Sum(c => c.Steps.Count) + step;
}
