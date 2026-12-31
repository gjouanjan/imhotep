using System.Text.Json;
using System.Text.Json.Serialization;
using Imhotep.Simulation.Construction;

namespace Imhotep.Simulation.World;

/// <summary>
/// Ce qui entoure un chantier : quartiers, port, champs, nécropole et pyramides déjà bâties, lus dans data/abords/&lt;monument&gt;.json
/// (ou defaut.json). Les positions partent d'un repère du chantier (« ancre »), jamais d'une case absolue : le même fichier
/// convient à un autre plan. Rien ici n'agit sur la simulation ; ouvriers et traîneaux gardent leur couloir libre.
/// </summary>
public sealed class Surroundings
{
    public static readonly string[] Kinds =
        { "maisons", "baraquements", "boulangeries", "ateliers", "enclos", "briqueterie", "necropole", "palmeraie", "troupeau", "halte", "port", "champs" };

    public sealed class District
    {
        [JsonPropertyName("nom")] public string Name { get; set; } = "";
        [JsonPropertyName("genre")] public string Kind { get; set; } = "";
        /// <summary>Repère de départ : monument (coin nord), sud (sous la piste du quai et les monuments secondaires), village, rive_ouest ou rive_est (à hauteur de l'entrée).</summary>
        [JsonPropertyName("ancre")] public string Anchor { get; set; } = "";
        [JsonPropertyName("x")] public int X { get; set; }
        [JsonPropertyName("y")] public int Y { get; set; }
        [JsonPropertyName("largeur")] public int Width { get; set; }
        [JsonPropertyName("profondeur")] public int Depth { get; set; }
        /// <summary>« attesté » par les fouilles, ou « supposé ».</summary>
        [JsonPropertyName("certitude")] public string Certainty { get; set; } = "";
        [JsonPropertyName("source")] public string Source { get; set; } = "";
        /// <summary>Mastabas de pierre plutôt que de brique, grandes maisons plutôt que modestes…</summary>
        [JsonPropertyName("variante")] public string Variant { get; set; } = "";
        /// <summary>Part des emplacements occupés.</summary>
        [JsonPropertyName("densite")] public float Density { get; set; } = 0.85f;
    }

    /// <summary>Pyramide lisse déjà achevée, à sa vraie taille : Khéops vue du chantier de Khéphren, par exemple. Deux pentes si elle a un coude.</summary>
    public sealed class Neighbour
    {
        [JsonPropertyName("nom")] public string Name { get; set; } = "";
        /// <summary>Distance du centre à celui du monument en chantier, en cases de 10 m (x vers l'est, y vers le sud).</summary>
        [JsonPropertyName("x")] public float X { get; set; }
        [JsonPropertyName("y")] public float Y { get; set; }
        [JsonPropertyName("base_m")] public float BaseMeters { get; set; }
        [JsonPropertyName("hauteur_m")] public float HeightMeters { get; set; }
        /// <summary>Hauteur du changement de pente, et côté de la pyramide à cet endroit ; 0 : une seule pente.</summary>
        [JsonPropertyName("coude_m")] public float BendMeters { get; set; }
        [JsonPropertyName("coude_largeur_m")] public float BendWidth { get; set; }
        /// <summary>Hauteur du pied de granit rose, en mètres ; 0 : tout est blanc.</summary>
        [JsonPropertyName("granit_m")] public float GraniteMeters { get; set; }
        /// <summary>Monument de la campagne : s'il a déjà été bâti par le joueur, il prend la forme que celui-ci lui a donnée.</summary>
        [JsonPropertyName("monument")] public string Monument { get; set; } = "";

        /// <summary>Demi-côté et hauteur, en mètres, de la base à la pointe.</summary>
        [JsonIgnore] public IReadOnlyList<(float Half, float Height)> Outline => BendMeters > 0
            ? new[] { (BaseMeters / 2, 0f), (BendWidth / 2, BendMeters), (0f, HeightMeters) } : new[] { (BaseMeters / 2, 0f), (0f, HeightMeters) };

        /// <summary>Prend la hauteur et la pente choisies par le joueur sur ce monument.</summary>
        public void Take(Monuments.MonumentDefinition def, Judgement built)
        {
            if (built.Height == 0 || def is not { Faces: { } f, Profile: { } p, BlockMeters: { } block }) return;
            int bend = built.Bent ? f.Checks.FirstOrDefault(c => (int)Math.Round(f.HeightFor(def.Base.Width, c) * p.CourseMeters) == built.Height) : 0;
            if (built.Bent && bend == 0) return; // bilan d'une version antérieure : on garde la vraie forme
            (HeightMeters, BendMeters) = (built.Height, bend * p.CourseMeters);
            BendWidth = (def.Base.Width - 2f * f.Steep * bend / f.Grain) * block;
        }
    }

    public sealed class Fields
    {
        [JsonPropertyName("ouest")] public int West { get; set; } = 7;
        [JsonPropertyName("est")] public int East { get; set; } = 11;
    }

    [JsonPropertyName("cultures")] public Fields Cultivated { get; set; } = new();
    [JsonPropertyName("quartiers")] public List<District> Districts { get; set; } = new();
    [JsonPropertyName("voisins")] public List<Neighbour> Neighbours { get; set; } = new();

    /// <summary>Quartier posé sur la carte ; bords compris.</summary>
    public readonly record struct Placed(District District, int X0, int Y0, int X1, int Y1)
    {
        public bool Contains(int x, int y) => x >= X0 && x <= X1 && y >= Y0 && y <= Y1;
        /// <summary>
        /// Vrai si ce point est dans le quartier tel qu'il a poussé : coins arrondis et bords irréguliers, au lieu d'un rectangle de géomètre.
        /// Les ouvrages tracés au cordeau (dortoirs, enclos, nécropole, port) gardent leurs angles.
        /// </summary>
        public bool Covers(float x, float y)
        {
            if (x < X0 || x > X1 + 1 || y < Y0 || y > Y1 + 1) return false;
            if (District.Kind is "baraquements" or "enclos" or "necropole" or "port" or "champs") return true;
            float u = (x - X0) / (X1 + 1 - X0) * 2 - 1, v = (y - Y0) / (Y1 + 1 - Y0) * 2 - 1, turn = MathF.Atan2(v, u) + X0 * 0.7f + Y0;
            float edge = 1.02f + 0.13f * MathF.Sin(turn * 3) + 0.09f * MathF.Sin(turn * 7 + 1);
            return u * u * u * u + v * v * v * v < edge;
        }
        public bool Overlaps(in Placed o) => X0 <= o.X1 && o.X0 <= X1 && Y0 <= o.Y1 && o.Y0 <= Y1;
    }

    [JsonIgnore] public IReadOnlyList<Placed> Places { get; private set; } = Array.Empty<Placed>();
    private Simulation _sim = null!;

    public static Surroundings FromJson(string json, Simulation sim)
    {
        var s = JsonSerializer.Deserialize<Surroundings>(json, new JsonSerializerOptions { ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true })
            ?? throw new InvalidDataException("Abords : fichier vide.");
        foreach (var d in s.Districts)
        {
            if (!Kinds.Contains(d.Kind)) throw new InvalidDataException($"Abords, « {d.Name} » : genre « {d.Kind} » inconnu.");
            if (d.Certainty is not ("attesté" or "supposé")) throw new InvalidDataException($"Abords, « {d.Name} » : certitude attendue « attesté » ou « supposé ».");
            if (d.Width <= 0 || d.Depth <= 0) throw new InvalidDataException($"Abords, « {d.Name} » : dimensions manquantes.");
        }
        s._sim = sim;
        s.Places = s.Districts.Select(d => { var (x, y) = s.Origin(d.Anchor); return new Placed(d, x + d.X, y + d.Y, x + d.X + d.Width - 1, y + d.Y + d.Depth - 1); }).ToList();
        return s;
    }

    /// <summary>
    /// Retire les quartiers qui n'ont pas leur place sur ce plan. Une partie commencée garde le Nil là où il était ; les quartiers, eux, sont
    /// relus dans le fichier du jour et tomberaient dans l'eau, ou l'un sur l'autre.
    /// </summary>
    public Surroundings Fitted()
    {
        var kept = new List<Placed>();
        if (_sim.StoryPrecinct) Places = Places.Select(p => p.District.Kind == "necropole" && Crosses(p) ? p with { Y0 = p.Y0 - (p.Y1 - Precinct.Y0) - 3, Y1 = Precinct.Y0 - 3 } : p).Where(p => !Crosses(p)).ToList();
        foreach (var p in Places)
            if (!kept.Any(k => k.Overlaps(p)) && Enumerable.Range(p.Y0, p.Y1 - p.Y0 + 1).All(y => Enumerable.Range(p.X0, p.X1 - p.X0 + 1).All(x => CanBuild(x, y)))) kept.Add(p);
        Places = kept;
        return this;
    }

    /// <summary>Emprise de l'enceinte que le récit de Djéser élève autour de la pyramide (544 m sur 277 m) : les quartiers lui laissent la place.</summary>
    public static readonly (int X0, int Y0, int X1, int Y1) Precinct = (63, 42, 91, 96);

    private static bool Crosses(Placed p) => p.X0 <= Precinct.X1 + 1 && p.X1 >= Precinct.X0 - 2 && p.Y0 <= Precinct.Y1 + 1 && p.Y1 >= Precinct.Y0 - 2;

    private (int X, int Y) Origin(string anchor) => anchor switch
    {
        "monument" => (_sim.Plan.TileX0, _sim.Plan.TileY0),
        "sud" => (_sim.Plan.TileX0, Math.Max(SouthLimit(_sim), SouthAnnexes(_sim)) + 1),
        "village" => (_sim.Site.EntryX - 11, _sim.Site.YardTiles.Y1 + 13),
        "rive_ouest" => (_sim.Site.NileX0, _sim.Site.EntryY),
        "rive_est" => (_sim.Site.NileX0 + 10, _sim.Site.EntryY),
        _ => throw new InvalidDataException($"Abords : ancre « {anchor} » inconnue."),
    };

    /// <summary>Dernière rangée où passent traîneaux et porteurs au sud du monument (piste du quai et son accotement).</summary>
    public static int SouthLimit(Simulation sim) => Math.Max(sim.Site.EntryY + 9, sim.Plan.TileY0 + sim.Plan.TileD + 5);

    /// <summary>Dernière rangée des monuments secondaires bâtis au sud : la ville commence après eux.</summary>
    private static int SouthAnnexes(Simulation sim) => (sim.Plan.Definition.Annexes ?? new()).Where(a => a.Y >= sim.Plan.TileD).Select(a => sim.Plan.TileY0 + a.Y + a.Depth).DefaultIfEmpty(0).Max();

    /// <summary>Couloir de travail du chantier : aucun quartier n'y entre.</summary>
    public static bool InWorkCorridor(Simulation sim, int x, int y)
    {
        var s = sim.Site;
        if (x < 19 || x >= s.NileX0) return false;
        // Un port décalé vers le nord : la piste qui y monte, et de quoi tourner devant sa porte.
        if (s.PortY < s.EntryY && x >= s.QuayTiles.X0 - 4 && x < s.QuayTiles.X0 && y >= s.PortY - 1 && y < s.EntryY) return true;
        return y >= s.EntryY - 11 && y <= (x <= s.EntryX + 9 ? s.YardTiles.Y1 + 10 : SouthLimit(sim));
    }

    /// <summary>Case où un quartier peut bâtir : du sable libre, hors du couloir et des bâtiments du chantier.</summary>
    public bool CanBuild(int x, int y) => _sim.Grid.InBounds(x, y) && _sim.Grid.Get(x, y, Grid.Surface) == Terrain.Sand && !InWorkCorridor(_sim, x, y);

    public Placed? At(int x, int y)
    {
        foreach (var p in Places) if (p.Covers(x + 0.5f, y + 0.5f)) return p;
        return null;
    }
}
