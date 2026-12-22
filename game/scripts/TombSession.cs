using Godot;

namespace Imhotep.Game;

/// <summary>Passage de la vallée au chantier d'une tombe. Progression et sauvegardes sont celles de la campagne.</summary>
public static class TombSession
{
    /// <summary>Vrai pour commencer un chantier neuf au lieu de reprendre la sauvegarde de la tombe.</summary>
    public static bool Fresh { get; set; }

    public static bool IsCompleted(string id) => CampaignSession.Progress.IsCompleted(id);

    /// <summary>Monuments à achever avant cette tombe, vide si elle est ouverte. L'option --libre lève l'ordre de la campagne.</summary>
    public static IReadOnlyList<string> Missing(string id)
    {
        if (OS.GetCmdlineUserArgs().Contains("--libre") || IsCompleted(id) || !CampaignSession.Definition.Has(id)) return Array.Empty<string>();
        return CampaignSession.Progress.MissingFor(id);
    }
}
