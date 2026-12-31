using System.Text.Json.Serialization;

namespace Imhotep.Simulation.Monuments;

/// <summary>
/// Couloirs et chambres d'une pyramide, sur la coupe nord-sud. Tout est en mètres : « y » vers le sud depuis le centre
/// de la base, « z » vers le haut depuis le sol. Le dessin les place sur la maçonnerie à leur vraie taille.
/// </summary>
public sealed class ProfileDef
{
    public static readonly string[] Kinds = { "couloir", "chambre", "chambre_chevrons", "galerie", "granit", "decharge", "brute", "puits", "conduit", "encorbellement" };

    /// <summary>Longueur d'un bloc et hauteur d'une assise, en mètres.</summary>
    [JsonPropertyName("bloc_m")] public float BlockMeters { get; set; }
    [JsonPropertyName("assise_m")] public float CourseMeters { get; set; }
    /// <summary>Profondeur de roche montrée sous le monument, en mètres.</summary>
    [JsonPropertyName("sous_sol_m")] public float Below { get; set; } = 36;
    /// <summary>Couloir creusé dans la roche par les terrassiers ; « null » quand tout est bâti dans la maçonnerie.</summary>
    [JsonPropertyName("creusement")] public DigDef? Dig { get; set; } = new();
    [JsonPropertyName("salles")] public List<RoomDef> Rooms { get; set; } = new();

    public sealed class DigDef
    {
        /// <summary>Colonne du couloir, en tuiles à l'est du centre, et distance de l'entrée au nord de la façade.</summary>
        [JsonPropertyName("x")] public int X { get; set; }
        [JsonPropertyName("distance_nord")] public int North { get; set; } = 2;
        [JsonPropertyName("longueur")] public int Length { get; set; } = 8;
        [JsonPropertyName("chambre_largeur")] public int RoomWidth { get; set; } = 3;
        [JsonPropertyName("chambre_profondeur")] public int RoomDepth { get; set; } = 2;
        /// <summary>Durée pour abattre une case : dans un boyau, un seul homme travaille de front.</summary>
        [JsonPropertyName("secondes_par_case")] public float Seconds { get; set; } = 20;
        /// <summary>Fosse ouverte avant la première pierre, parce que le monument la recouvre ; sinon les terrassiers travaillent pendant le chantier.</summary>
        [JsonPropertyName("avant_la_pierre"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool First { get; set; }
        /// <summary>Ce que l'on creuse, pour le dire au joueur : « la fosse de la chambre basse ».</summary>
        [JsonPropertyName("nom"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Name { get; set; }
    }

    public sealed class RoomDef
    {
        [JsonPropertyName("id")] public string Id { get; set; } = "";
        [JsonPropertyName("nom")] public string Name { get; set; } = "";
        [JsonPropertyName("genre")] public string Kind { get; set; } = "couloir";
        /// <summary>Sol, du premier au second bout ; la hauteur se mesure à la verticale.</summary>
        [JsonPropertyName("y0")] public float Y0 { get; set; }
        [JsonPropertyName("z0")] public float Z0 { get; set; }
        [JsonPropertyName("y1")] public float Y1 { get; set; }
        [JsonPropertyName("z1")] public float Z1 { get; set; }
        [JsonPropertyName("hauteur")] public float Height { get; set; } = 1.2f;
        [JsonPropertyName("texte")] public string Text { get; set; } = "";
        /// <summary>Creusée dans la roche (avancement des terrassiers) plutôt que bâtie avec les assises.</summary>
        [JsonPropertyName("dans_la_roche")] public bool Dug { get; set; }
        /// <summary>Poutres de cèdre en travers de la chambre.</summary>
        [JsonPropertyName("poutres"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Beams { get; set; }
        /// <summary>Salle à encorbellement coupée dans sa longueur : ses rangs avancent vers nous, ses bouts restent droits.</summary>
        [JsonPropertyName("en_long"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Along { get; set; }
        /// <summary>Un récit y montre l'escalier des visiteurs, une fois le monument rouvert.</summary>
        [JsonPropertyName("escalier"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Stairs { get; set; }
        /// <summary>Un récit y montre un sarcophage encastré dans le sol, dans le sens nord-sud.</summary>
        [JsonPropertyName("sarcophage"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool SunkCoffin { get; set; }
        /// <summary>Une herse de granit, à cette distance (en mètres) du début du couloir : elle tombe à la fermeture, et reste à demi relevée ensuite.</summary>
        [JsonPropertyName("herse"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float Portcullis { get; set; }
        /// <summary>Un récit y dépose le roi dans un cercueil de bois ; les pilleurs en arrachent ensuite le sol.</summary>
        [JsonPropertyName("cercueil"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Coffin { get; set; }
        [JsonIgnore] public float Low => Math.Min(Z0, Z1);
        [JsonIgnore] public float High => Math.Max(Z0, Z1) + Height;
    }

    internal void Validate(List<string> e, int courses)
    {
        if (BlockMeters <= 0 || CourseMeters <= 0) { e.Add("« profil » : « bloc_m » et « assise_m » doivent être positifs."); return; }
        if (Dig is { } g && (g.Length < 1 || g.RoomWidth < 1 || g.RoomDepth < 1 || g.North < 1 || g.Seconds <= 0)) e.Add("« profil.creusement » : dimensions ou durée nulles.");
        var seen = new HashSet<string>();
        foreach (var r in Rooms)
        {
            if (r.Id.Length == 0 || !seen.Add(r.Id)) e.Add($"« profil » : identifiant « {r.Id} » vide ou en double.");
            if (!Kinds.Contains(r.Kind)) e.Add($"« profil.{r.Id} » : genre « {r.Kind} » inconnu.");
            if (r.Height <= 0 || r.Y0 == r.Y1 && r.Z0 == r.Z1) e.Add($"« profil.{r.Id} » : dimensions nulles.");
            if (r.High > courses * CourseMeters || r.Low < -Below) e.Add($"« profil.{r.Id} » : sort du monument.");
            if (r.Dug && Dig == null) e.Add($"« profil.{r.Id} » : creusée dans la roche, mais « creusement » est vide.");
        }
    }
}
