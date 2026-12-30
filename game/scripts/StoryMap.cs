using System.Text.Json;
using Godot;

namespace Imhotep.Game;

/// <summary>Lieux du récit sur la carte d'Égypte du jeu (data/campagne/carte.json), en pixels de cette carte.</summary>
public static class StoryMap
{
    private static JsonElement _map = JsonDocument.Parse(Godot.FileAccess.GetFileAsString("res://data/campagne/carte.json")).RootElement;

    private static Vector2 Pair(JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle());
    private static Vector2 Place(string kind, string id) => Pair(_map.GetProperty(kind).GetProperty(id).GetProperty("sol"));

    public static (Vector2 Saqqarah, Vector2 Tourah, Vector2 Aswan) Quarries => (Place("sites", "saqqarah"), Place("reperes", "tourah"), Place("reperes", "assouan"));

    /// <summary>Le Nil, d'Assouan à Saqqarah.</summary>
    public static Vector2[] River
    {
        get
        {
            var (saq, _, asw) = Quarries;
            var nile = _map.GetProperty("nil").EnumerateArray().Select(Pair).ToList();
            int from = nile.IndexOf(nile.MinBy(p => p.DistanceTo(asw))), to = nile.IndexOf(nile.MinBy(p => p.DistanceTo(saq)));
            return nile.Skip(Math.Min(from, to)).Take(Math.Abs(to - from) + 1).Where((_, k) => k % 3 == 0).Prepend(asw).Append(saq).ToArray();
        }
    }
}
