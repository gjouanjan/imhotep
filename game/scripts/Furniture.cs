using System.Text.Json;
using Godot;

namespace Imhotep.Game;

/// <summary>Le mobilier funéraire des planches de Guillaume, à sa taille réelle (outils/decors_tombes/mobilier.py).</summary>
internal static class Furniture
{
    private const string Dir = "res://assets/tombes/mobilier";
    private static Dictionary<string, float[]>? _plan; // x, y, largeur, hauteur, appui x et y, échelle
    private static Texture2D? _sheet;

    private static Dictionary<string, float[]> Plan => _plan ??= JsonSerializer.Deserialize<Dictionary<string, float[]>>(Godot.FileAccess.GetFileAsString(Dir + ".json"))!;
    public static bool Has(string name) => Plan.ContainsKey(name);
    /// <summary>Rend l'image quand on quitte le chantier.</summary>
    public static void Release() => _sheet = null;

    /// <summary>Une pièce posée au sol d'une salle, triée en profondeur avec les ouvriers.</summary>
    public static Sprite2D New(string name, float x, float y, float depth, float lift, bool flip)
    {
        if (_sheet == null || !GodotObject.IsInstanceValid(_sheet)) _sheet = GD.Load<Texture2D>(Dir + ".webp");
        var p = Plan[name];
        return new Sprite2D
        {
            Texture = _sheet, RegionEnabled = true, RegionRect = new Rect2(p[0], p[1], p[2], p[3]), Centered = false, FlipH = flip, Scale = Vector2.One * p[6],
            TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps,
            Position = Iso.ToScreen(x, y) - new Vector2(0, depth * WorkerRenderer.SortPerLayer),
            Offset = new Vector2(flip ? p[4] - p[2] : -p[4], -p[5] - lift / p[6]),
        };
    }
}
