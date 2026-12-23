using System.Text.Json.Serialization;

namespace Imhotep.Simulation.Monuments;

/// <summary>
/// Appartements souterrains d'un monument. Tout est placé par rapport au centre de l'emprise, en tuiles
/// (x vers l'est, y vers le sud) : le plan reste valable quelle que soit la forme de la superstructure.
/// </summary>
public sealed class SubstructureDef
{
    /// <summary>Temps de creusement d'une case, en secondes de simulation.</summary>
    [JsonPropertyName("secondes_par_case")] public float DigSeconds { get; set; } = 2.5f;

    /// <summary>Le puits est creusé et son caveau bâti avant la première pierre du monument, qui les recouvre.</summary>
    [JsonPropertyName("puits_avant_la_pierre"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool PitFirst { get; set; }
    /// <summary>Temps de pose d'une pierre du caveau, en secondes de simulation (seulement si le puits passe d'abord).</summary>
    [JsonPropertyName("secondes_par_pierre_du_caveau"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float VaultSeconds { get; set; }

    public static readonly string[] Kinds = { "puits", "couloir", "faience", "steles", "vases", "magasin" };

    [JsonPropertyName("entree")] public EntranceDef Entrance { get; set; } = new();
    /// <summary>Salles dans l'ordre du creusement ; la première reçoit la descenderie.</summary>
    [JsonPropertyName("salles")] public List<RoomDef> Rooms { get; set; } = new();

    public sealed class EntranceDef
    {
        [JsonPropertyName("x")] public int X { get; set; }
        /// <summary>Distance, en tuiles, au nord de la façade du monument.</summary>
        [JsonPropertyName("distance_nord")] public int North { get; set; } = 5;
        [JsonPropertyName("nom")] public string Name { get; set; } = "Descenderie";
        [JsonPropertyName("texte")] public string Text { get; set; } = "";
    }

    public sealed class RoomDef
    {
        [JsonPropertyName("id")] public string Id { get; set; } = "";
        [JsonPropertyName("nom")] public string Name { get; set; } = "";
        [JsonPropertyName("genre")] public string Kind { get; set; } = "couloir";
        [JsonPropertyName("x")] public int X { get; set; }
        [JsonPropertyName("y")] public int Y { get; set; }
        [JsonPropertyName("largeur")] public int Width { get; set; } = 1;
        [JsonPropertyName("profondeur")] public int Depth { get; set; } = 1;
        /// <summary>Connaissance nécessaire pour parer la salle ; vide = parure libre. Sans effet si « paree » est faux.</summary>
        [JsonPropertyName("exige")] public string Requires { get; set; } = "";
        /// <summary>La salle reçoit un décor ou un aménagement une fois creusée.</summary>
        [JsonPropertyName("paree")] public bool Adorned { get; set; }
        [JsonPropertyName("texte")] public string Text { get; set; } = "";
    }

    internal void Validate(List<string> e)
    {
        if (Rooms.Count == 0 || Rooms[0].Kind != "puits") { e.Add("« souterrain » : la première salle doit être le puits."); return; }
        if (PitFirst && (VaultSeconds <= 0 || Rooms[0].Width < 4 || Rooms[0].Depth < 4)) e.Add("« souterrain » : un puits creusé d'abord demande au moins 4 cases de côté et « secondes_par_pierre_du_caveau ».");
        if (Entrance.North < 1) e.Add("« souterrain.entree » : elle doit être hors du monument.");
        if (Entrance.X < Rooms[0].X || Entrance.X >= Rooms[0].X + Rooms[0].Width) e.Add("« souterrain.entree » : la descenderie doit déboucher dans le puits.");
        var cells = new HashSet<(int, int)>();
        foreach (var r in Rooms)
        {
            if (!Kinds.Contains(r.Kind)) e.Add($"salle « {r.Id} » : genre « {r.Kind} » inconnu.");
            if (r.Width < 1 || r.Depth < 1) { e.Add($"salle « {r.Id} » : dimensions nulles."); continue; }
            bool joined = cells.Count == 0;
            var mine = new List<(int, int)>();
            for (int y = r.Y; y < r.Y + r.Depth; y++)
                for (int x = r.X; x < r.X + r.Width; x++)
                {
                    if (cells.Contains((x, y))) e.Add($"salle « {r.Id} » : elle empiète sur une autre salle en ({x}, {y}).");
                    joined |= cells.Contains((x + 1, y)) || cells.Contains((x - 1, y)) || cells.Contains((x, y + 1)) || cells.Contains((x, y - 1));
                    mine.Add((x, y));
                }
            if (!joined) e.Add($"salle « {r.Id} » : elle ne touche aucune salle déclarée avant elle.");
            cells.UnionWith(mine);
        }
    }
}
