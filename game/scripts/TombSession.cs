using System.Text.Json;
using Godot;

namespace Imhotep.Game;

/// <summary>Lien entre la carte de la vallée et le chantier : tombe demandée, tombes achevées, sauvegardes.</summary>
public static class TombSession
{
    /// <summary>Tombe à ouvrir par la scène de chantier ; null si elle est lancée seule.</summary>
    public static string? Current { get; set; }
    /// <summary>Vrai pour reprendre la sauvegarde de la tombe au lieu de recommencer.</summary>
    public static bool Resume { get; set; }

    private static HashSet<string>? _completed;
    private static string ProgressPath => ProjectSettings.GlobalizePath("user://vallee_des_rois.json");

    public static string SavePath(string id) => ProjectSettings.GlobalizePath($"user://saves/tombe_{id}.imhsave");
    public static bool HasSave(string id) => File.Exists(SavePath(id));

    public static IReadOnlySet<string> Completed
    {
        get
        {
            if (_completed != null) return _completed;
            _completed = new HashSet<string>();
            try { if (File.Exists(ProgressPath)) _completed = JsonSerializer.Deserialize<HashSet<string>>(File.ReadAllText(ProgressPath)) ?? _completed; }
            catch (Exception e) when (e is JsonException or IOException) { GD.PushWarning($"Progression de la vallée illisible : {e.Message}"); }
            return _completed;
        }
    }

    public static void MarkCompleted(string id)
    {
        _ = Completed;
        if (_completed!.Add(id)) Simulation.Save.SaveSystem.WriteAtomic(JsonSerializer.SerializeToUtf8Bytes(_completed), ProgressPath);
    }
}
