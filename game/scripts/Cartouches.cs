using System.Text.Json;
using Godot;
using Imhotep.Simulation.Knowledge;

namespace Imhotep.Game;

/// <summary>Où sont les cartouches des monuments, et ce qu'ils disent (outils/hieroglyphes/noms.py et data/cartouches.json).</summary>
public static class Cartouches
{
    /// <summary>Un cartouche sur une paroi, en mètres : gauche, bas, droite, haut, et sa clé « roi:1 » ou « roi:2 ».</summary>
    public readonly record struct Place(float Left, float Low, float Right, float High, string Name);

    private const string Dir = "res://assets/cartouches/";
    private static Dictionary<string, RoyalName>? _names;
    private static Dictionary<string, Place[]>? _places;

    public static RoyalName? Of(string key) => (_names ??= RoyalName.FromJson(Godot.FileAccess.GetFileAsString("res://data/cartouches.json"))).GetValueOrDefault(key);
    /// <summary>Le cartouche dessiné en grand ; Séthi Ier s'écrit autrement dans sa tombe.</summary>
    public static Texture2D Image(string key, string monument) => GD.Load<Texture2D>($"{Dir}{key.Replace(':', '_')}{(key == "sethi_ier:2" && monument == "kv17" ? "_tombe" : "")}.webp");

    /// <summary>Le nom écrit à cet endroit d'une façade ou d'une colonne ; null s'il n'y a pas de cartouche.</summary>
    public static string? On(string face, float x, float z, float slack) => (_places ??= ReadPlaces(Dir + "places.json")).TryGetValue(face, out var here) ? In(here, x, z, slack) : null;

    internal static string? In(Place[] here, float x, float z, float slack)
    {
        foreach (var p in here) if (x > p.Left - slack && x < p.Right + slack && z > p.Low - slack && z < p.High + slack) return p.Name;
        return null;
    }

    internal static Dictionary<string, Place[]> ReadPlaces(string path)
    {
        if (!Godot.FileAccess.FileExists(path)) return new();
        using var json = JsonDocument.Parse(Godot.FileAccess.GetFileAsString(path));
        return json.RootElement.EnumerateObject().ToDictionary(f => f.Name, f => f.Value.EnumerateArray().Select(q => new Place(q[0].GetSingle(), q[1].GetSingle(), q[2].GetSingle(), q[3].GetSingle(), q[4].GetString()!)).ToArray());
    }
}
