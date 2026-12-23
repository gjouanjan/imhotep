using System.Text.Json.Serialization;

namespace Imhotep.Simulation.Monuments;

/// <summary>
/// Préparation du terrain avant la première pierre de chaque projet : le sable est dégagé, puis la roche nivelée.
/// Sans ce bloc, le monument se pose directement sur le sol (maquettes et parties plus anciennes).
/// </summary>
public sealed class GroundworkDef
{
    /// <summary>Bande préparée autour du premier projet, en blocs.</summary>
    [JsonPropertyName("marge")] public int Margin { get; set; } = 1;
    /// <summary>Paniers de sable et de pierraille à sortir de chaque case.</summary>
    [JsonPropertyName("paniers_par_case")] public int Baskets { get; set; } = 8;
    /// <summary>Temps de remplissage d'un panier, puis de nivellement d'une case, en secondes de simulation.</summary>
    [JsonPropertyName("secondes_par_panier")] public float BasketSeconds { get; set; } = 60f;
    [JsonPropertyName("secondes_de_nivellement")] public float LevelSeconds { get; set; } = 240f;
    /// <summary>Dallage posé sur la roche nivelée, au pourtour ; null = les blocs reposent sur la roche.</summary>
    [JsonPropertyName("socle"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public PavementDef? Pavement { get; set; }
    /// <summary>Paroi laissée par le nivellement d'un plateau en pente, au nord et à l'ouest de la base ; null = terrain déjà presque plat.</summary>
    [JsonPropertyName("entaille"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public TerraceDef? Terrace { get; set; }
    /// <summary>Puits secondaires creusés avant un agrandissement, qui les recouvre ; null = aucun.</summary>
    [JsonPropertyName("puits"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public SideShaftsDef? Shafts { get; set; }

    public sealed class PavementDef
    {
        /// <summary>Largeur de la bande dallée depuis le bord de la base, en blocs.</summary>
        [JsonPropertyName("largeur")] public int Width { get; set; } = 4;
        /// <summary>Temps de pose et de dressage des dalles d'une case, en secondes de simulation.</summary>
        [JsonPropertyName("secondes_par_case")] public float Seconds { get; set; } = 600f;
        /// <summary>Ce travail, dit au joueur.</summary>
        [JsonPropertyName("travail")] public string Work { get; set; } = "Le socle de calcaire fin se pose sur la roche nivelée";
    }

    public sealed class TerraceDef
    {
        /// <summary>Distance entre la base et la paroi, en tuiles.</summary>
        [JsonPropertyName("recul")] public int Gap { get; set; } = 3;
    }

    public sealed class SideShaftsDef
    {
        [JsonPropertyName("nombre")] public int Count { get; set; } = 1;
        /// <summary>Projet qui les recouvre, compté à partir de 0.</summary>
        [JsonPropertyName("projet")] public int Stage { get; set; }
        /// <summary>Alignement nord-sud, en blocs depuis le coin nord-ouest de l'emprise finale.</summary>
        [JsonPropertyName("x")] public float X { get; set; }
        [JsonPropertyName("y")] public float Y { get; set; }
        [JsonPropertyName("longueur")] public float Length { get; set; } = 1f;
        /// <summary>Paniers à sortir de chaque puits.</summary>
        [JsonPropertyName("paniers")] public int Baskets { get; set; } = 40;
    }

    internal void Validate(List<string> e, MonumentDefinition def)
    {
        if (Margin < 0 || Baskets is < 1 or > 200 || BasketSeconds <= 0 || LevelSeconds <= 0) e.Add("« terrain » : marge positive ou nulle, 1 à 200 paniers par case, durées positives.");
        if (Pavement is { } s && (s.Width < 1 || s.Seconds <= 0)) e.Add("« terrain.socle » : largeur d'au moins un bloc et durée positive.");
        if (Terrace is { Gap: < 3 or > 8 }) e.Add("« terrain.entaille » : entre 3 et 8 tuiles de la base, pour laisser le puits et les hommes au pied.");
        if (Shafts is not { } p) return;
        int stages = (def.Projects?.Count ?? 0) + 1;
        if (p.Count is < 1 or > 40 || p.Baskets is < 1 or > 200 || p.Length <= 0) e.Add("« terrain.puits » : 1 à 40 puits, 1 à 200 paniers chacun, longueur positive.");
        if (p.Stage < 1 || p.Stage >= stages) { e.Add("« terrain.puits.projet » : un agrandissement du monument, à partir de 1."); return; }
        // Le puits s'ouvre sur la bande neuve : hors du projet précédent, sous le nouveau.
        var old = def.Projects![p.Stage - 1];
        bool last = p.Stage == stages - 1;
        var (ox, oy, b) = last ? (0, 0, def.Base) : (def.Projects[p.Stage].OffsetX, def.Projects[p.Stage].OffsetY, def.Projects[p.Stage].Base);
        bool inside = p.X > ox && p.X < ox + b.Width && p.Y >= oy && p.Y + p.Length <= oy + b.Depth;
        bool clear = p.X >= old.OffsetX + old.Base.Width || p.X <= old.OffsetX;
        if (!inside || !clear) e.Add("« terrain.puits » : l'alignement doit tenir dans la bande ajoutée par ce projet, à l'est ou à l'ouest du précédent.");
    }
}
