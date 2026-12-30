using System.Text.Json;
using Godot;

namespace Imhotep.Game;

/// <summary>
/// Les parois peintes d'une tombe, composées d'avance avec de vrais hiéroglyphes (outils/decors_tombes) : l'image peinte, le dessin
/// préparatoire au trait rouge, et la place de chaque paroi. « g » est la paroi de gauche d'une salle, « d » celle de droite, p0 à p3 les faces de ses piliers.
/// </summary>
public sealed class TombWalls
{
    private const string Dir = "res://assets/tombes/";
    /// <summary>Pixels par mètre dans l'image peinte ; le dessin est à demi-taille.</summary>
    private const float Wide = 96, Tall = 118;

    private readonly Dictionary<string, Dictionary<string, float[]>> _places;
    private readonly Texture2D _painted, _drafted;
    private readonly Vector2 _size;
    /// <summary>Les cartouches de chaque paroi, en mètres depuis sa gauche et son sol. Clé : « salle/côté ».</summary>
    private readonly Dictionary<string, Cartouches.Place[]> _names;

    private TombWalls(string id)
    {
        _places = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, float[]>>>(Godot.FileAccess.GetFileAsString($"{Dir}{id}.json"))!;
        _painted = GD.Load<Texture2D>($"{Dir}{id}.webp");
        _drafted = GD.Load<Texture2D>($"{Dir}{id}_trait.webp");
        _size = _painted.GetSize();
        _names = Cartouches.ReadPlaces($"{Dir}{id}_noms.json");
    }

    /// <summary>Null pour un monument sans parois composées : TombArt les dessine alors.</summary>
    public static TombWalls? Of(string id) => Godot.FileAccess.FileExists($"{Dir}{id}.json") && ResourceLoader.Exists($"{Dir}{id}.webp") ? new(id) : null;

    public bool HasNames => _names.Count > 0;

    /// <summary>Le nom écrit à cet endroit d'une paroi ; null s'il n'y a pas de cartouche.</summary>
    public string? NameAt(string room, string side, float x, float z) => _names.TryGetValue($"{room}/{side}", out var here) ? Cartouches.In(here, x, z, 0.05f) : null;

    public Texture2D Sheet(bool painted) => painted ? _painted : _drafted;

    /// <summary>Toute une paroi dans l'image peinte, en points ; null si elle n'y est pas.</summary>
    public Rect2? Area(string room, string side) => _places.TryGetValue(room, out var sides) && sides.TryGetValue(side, out var r) ? new Rect2(r[0], r[1], r[2], r[3]) : null;

    /// <summary>
    /// Où se trouve, dans l'image, le mètre n° « along » d'une paroi compté depuis la gauche de l'écran : rend le coin haut gauche et le coin
    /// bas droit, entre deux hauteurs en mètres au-dessus du sol. Null si la paroi n'est pas dans l'image.
    /// </summary>
    public (Vector2 Top, Vector2 Bottom)? Metre(string room, string side, int along, float low, float high)
    {
        if (!_places.TryGetValue(room, out var sides) || !sides.TryGetValue(side, out var r) || along < 0 || (along + 1) * Wide > r[2] + 1) return null;
        float V(float z) => r[1] + r[3] - Mathf.Clamp(z * Tall, 0, r[3]);
        return (new Vector2(r[0] + along * Wide, V(high)) / _size, new Vector2(r[0] + (along + 1) * Wide, V(low)) / _size);
    }
}
