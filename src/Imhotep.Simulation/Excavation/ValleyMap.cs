using System.Text.Json;
using System.Text.Json.Serialization;
using Imhotep.Simulation.Monuments;

namespace Imhotep.Simulation.Excavation;

/// <summary>Carte de la Vallée des Rois : image du relief et position de toutes les tombes (data/vallee_des_rois.json).</summary>
public sealed class ValleyMap
{
    [JsonPropertyName("nom")] public string Name { get; set; } = "";
    [JsonPropertyName("image")] public string Image { get; set; } = "";
    [JsonPropertyName("echelle")] public ScaleDef Scale { get; set; } = new();
    [JsonPropertyName("sources")] public List<string> Sources { get; set; } = new();
    [JsonPropertyName("precision")] public string Accuracy { get; set; } = "";
    [JsonPropertyName("tombes")] public List<Entry> Tombs { get; set; } = new();

    public sealed class ScaleDef
    {
        [JsonPropertyName("px_par_m_x")] public float X { get; set; }
        [JsonPropertyName("px_par_m_y")] public float Y { get; set; }
        [JsonPropertyName("px_par_m_z")] public float Z { get; set; }
    }

    public sealed class Entry
    {
        [JsonPropertyName("id")] public string Id { get; set; } = "";
        [JsonPropertyName("numero")] public string Number { get; set; } = "";
        [JsonPropertyName("occupant")] public string Occupant { get; set; } = "";
        [JsonPropertyName("dynastie")] public string Dynasty { get; set; } = "";
        [JsonPropertyName("note")] public string Note { get; set; } = "";
        [JsonPropertyName("lat")] public double Lat { get; set; }
        [JsonPropertyName("lon")] public double Lon { get; set; }
        [JsonPropertyName("altitude_m")] public float Altitude { get; set; }
        /// <summary>« releve », « corrige », « approchee » ou « douteuse ».</summary>
        [JsonPropertyName("position")] public string Accuracy { get; set; } = "releve";
        /// <summary>Position dans l'image du relief, en pixels.</summary>
        [JsonPropertyName("ecran")] public float[] Screen { get; set; } = { 0, 0 };
        /// <summary>Direction réelle de l'entrée vers le fond, en degrés depuis le nord.</summary>
        [JsonPropertyName("azimut")] public float Azimuth { get; set; }
        [JsonPropertyName("constructible")] public bool Buildable { get; set; }

        [JsonIgnore] public string AccuracyLabel => Accuracy switch
        {
            "corrige" => "Position corrigée d'une faute de frappe dans la source.",
            "approchee" => "Position approchée, d'après les tombes voisines.",
            "douteuse" => "Position douteuse : les sources la situent mal.",
            _ => "",
        };
    }

    public static ValleyMap FromJson(string json)
    {
        try { return JsonSerializer.Deserialize<ValleyMap>(json) ?? throw new MonumentDefinitionException(new[] { "Fichier vide." }); }
        catch (JsonException e) { throw new MonumentDefinitionException(new[] { $"JSON illisible : {e.Message}" }); }
    }

    /// <summary>Décalage, en pixels de l'image, d'un point situé à (nord, est, bas) mètres d'une entrée de tombe.</summary>
    public (float x, float y) Project(double north, double east, double down) =>
        ((float)((north - east) * Scale.X), (float)((north + east) * Scale.Y + down * Scale.Z));
}

/// <summary>
/// Contour d'une tombe à ses vrais angles, en mètres (nord, est, profondeur) depuis l'entrée. Sert à la vue
/// « radiographie » de la vallée ; le chantier, lui, utilise la grille de <see cref="TombPlan"/>.
/// </summary>
public static class TombOutline
{
    public readonly record struct Point(double North, double East, double Down);

    public static List<Point[]> Rooms(TombDefinition def, double azimuthDeg)
    {
        var result = new List<Point[]>();
        var frames = new Dictionary<string, (double x, double y, double angle, TombDefinition.RoomDef room, double z)>();
        foreach (var r in def.Rooms)
        {
            double x = 0, y = 0, angle = azimuthDeg * Math.PI / 180, z = 0;
            if (r.Parent != "")
            {
                var (px, py, pa, parent, pz) = frames[r.Parent];
                double sign = r.Side == "droite" ? 1 : -1;
                double u = r.Side == "avant" ? parent.Length : r.DoorPosition ?? parent.Length / 2;
                double v = r.Side == "avant" ? r.DoorOffset : sign * parent.Width / 2;
                (x, y) = At(px, py, pa, u, v);
                z = pz + parent.Drop * Math.Clamp(u / parent.Length, 0, 1);
                angle = pa + (r.Side == "avant" ? 0 : sign * Math.PI / 2) + r.Angle * Math.PI / 180;
                (x, y) = At(x, y, angle, 1, r.AxisOffset); // porte : un mètre de roche
                if (r.EnterBy == "flanc")
                {
                    (x, y) = At(x, y, angle, r.Width / 2, 0);
                    angle += (r.Turn == "droite" ? 1 : -1) * Math.PI / 2;
                    (x, y) = At(x, y, angle, -r.EnterAt, 0);
                }
            }
            frames[r.Id] = (x, y, angle, r, z);
            Point Corner(double u, double v) { var (a, b) = At(x, y, angle, u, v); return new Point(a, b, z + (u > 0 ? r.Drop : 0)); }
            double w = r.Width / 2;
            result.Add(new[] { Corner(0, -w), Corner(r.Length, -w), Corner(r.Length, w), Corner(0, w) });
        }
        return result;
    }

    private static (double, double) At(double x, double y, double a, double u, double v) =>
        (x + Math.Cos(a) * u - Math.Sin(a) * v, y + Math.Sin(a) * u + Math.Cos(a) * v);
}
