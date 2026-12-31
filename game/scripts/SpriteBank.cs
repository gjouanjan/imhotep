using System.Text.Json;
using Godot;
using Imhotep.Simulation.World;

namespace Imhotep.Game;

/// <summary>Image rognée dans l'atlas, avec son point d'appui au sol (en pixels depuis son coin haut-gauche).</summary>
public readonly record struct SpriteCell(Rect2 Region, Vector2 Anchor);

/// <summary>Animation dessinée dans cinq directions (s, se, e, ne, n) ; les trois autres s'obtiennent par miroir.</summary>
public sealed class Clip
{
    private static readonly string[] Names = { "s", "se", "e", "ne", "n" };
    // Huit directions, dans l'ordre s, se, e, ne, n, nw, w, sw → image dessinée et miroir éventuel.
    private static readonly int[] Source = { 0, 1, 2, 3, 4, 3, 2, 1 };
    private readonly SpriteCell[][] _frames = new SpriteCell[5][];
    public int Length { get; }

    public Clip(string name)
    {
        for (int d = 0; d < 5; d++) _frames[d] = SpriteBank.Frames($"{name}_{Names[d]}");
        // Direction non dessinée : la plus proche qui existe.
        for (int d = 0; d < 5; d++)
            if (_frames[d].Length == 0) _frames[d] = Enumerable.Range(0, 5).Where(k => _frames[k].Length > 0).OrderBy(k => Math.Abs(k - d)).Select(k => _frames[k]).First();
        Length = _frames.Max(f => f.Length);
    }

    public SpriteCell Frame(int dir, int frame) => _frames[Source[dir]][frame % _frames[Source[dir]].Length];
    public static bool Mirrored(int dir) => dir > 4;

    /// <summary>Direction de marche (0 à 7) pour un déplacement sur la grille ; l'axe x va vers le bas-droit de l'écran.</summary>
    public static int Direction(float dx, float dy)
    {
        // (1, 1) = bas de l'écran = 0, puis on tourne dans le sens s → se → e.
        float turns = (Mathf.Pi / 4f - Mathf.Atan2(dy, dx)) / (Mathf.Pi / 4f);
        return Mathf.PosMod(Mathf.RoundToInt(turns), 8);
    }

    /// <summary>Vrai si le déplacement s'écarte assez de la direction affichée pour tourner le personnage (évite le papillonnement).</summary>
    public static bool ShouldTurn(int dir, float dx, float dy)
    {
        float turns = (Mathf.Pi / 4f - Mathf.Atan2(dy, dx)) / (Mathf.Pi / 4f);
        float gap = Mathf.Abs(Mathf.PosMod(turns - dir + 4f, 8f) - 4f);
        return gap > 0.68f;
    }
}

/// <summary>
/// Sprites de la bible graphique, assemblés par outils/sprites/assembler.py. Une seule texture pour tout ce qui se mêle
/// au tri en profondeur (personnages, traîneaux, bâtiments, arbres, effets) : le moteur les dessine en très peu d'appels.
/// </summary>
public static class SpriteBank
{
    private const string Dir = "res://assets/sprites/";
    private static Dictionary<string, SpriteCell>? _cells;
    private static readonly Dictionary<string, Clip> Clips = new();
    private static readonly Dictionary<string, SpriteCell[]> Sequences = new();
    private static readonly Dictionary<string, Texture2D> Textures = new();

    public static Texture2D Atlas => Mipmapped("entites");

    /// <summary>
    /// Texture avec ses réductions successives, pour rester nette et stable en vue éloignée. Elles sont calculées à l'import
    /// (fichiers « .import » versionnés, voir .gitignore) : les refaire ici obligeait à relire l'image depuis la carte
    /// graphique, ce qui échouait sur un PC à court de mémoire.
    /// </summary>
    public static Texture2D Mipmapped(string name) =>
        Textures.TryGetValue(name, out var t) ? t : Textures[name] = GD.Load<Texture2D>($"{Dir}{name}.png");

    /// <summary>Rend les images propres à un genre de chantier (blocs, pistes, pyramides de reines) ; l'atlas commun reste. La scène suivante relit ce qu'il lui faut.</summary>
    public static void Release()
    {
        foreach (string name in Textures.Keys.Where(n => n != "entites").ToList()) Textures.Remove(name);
    }

    private static Dictionary<string, SpriteCell> Cells
    {
        get
        {
            if (_cells != null) return _cells;
            var raw = JsonSerializer.Deserialize<Dictionary<string, int[]>>(Godot.FileAccess.GetFileAsString(Dir + "entites.json"))!;
            return _cells = raw.ToDictionary(p => p.Key, p => new SpriteCell(new Rect2(p.Value[0], p.Value[1], p.Value[2], p.Value[3]), new Vector2(p.Value[4], p.Value[5])));
        }
    }

    private static Proportions? _proportions;
    /// <summary>Vraie taille de chaque dessin (data/proportions.json).</summary>
    public static Proportions Proportions => _proportions ??= Proportions.FromJson(Godot.FileAccess.GetFileAsString("res://data/proportions.json"));

    /// <summary>
    /// Échelle d'un dessin dans la scène, d'après sa vraie taille à côté d'un ouvrier de 1,70 m. Sans échelle réelle
    /// (anciens bancs d'essai, appartements dessinés au pixel près), tout reste tel qu'il a été dessiné.
    /// </summary>
    public static float ScaleOf(string name) => Iso.PxPerMeter == null ? 1f : Iso.Figure * Proportions.RelativeToWorker(name);

    public static SpriteCell Get(string name) => Cells.TryGetValue(name, out var c) ? c : throw new KeyNotFoundException($"Sprite absent de l'atlas : {name}");

    /// <summary>Suite d'images « nom_0 », « nom_1 »… (vide si elle n'existe pas).</summary>
    public static SpriteCell[] Frames(string name)
    {
        if (Sequences.TryGetValue(name, out var s)) return s;
        var list = new List<SpriteCell>();
        while (Cells.TryGetValue($"{name}_{list.Count}", out var c)) list.Add(c);
        return Sequences[name] = list.ToArray();
    }

    public static Clip Clip(string name) => Clips.TryGetValue(name, out var c) ? c : Clips[name] = new Clip(name);

    /// <summary>Sprite à l'échelle des personnages (voir <see cref="Iso.Figure"/>).</summary>
    public static Sprite2D NewSprite()
    {
        Loading.Pulse(); // les décors se posent par centaines à l'ouverture d'un chantier
        return new() { Scale = Vector2.One * Iso.Figure, Texture = Atlas, RegionEnabled = true, Centered = false, UseParentMaterial = true };
    }

    public static Sprite2D NewSprite(string name, Vector2 position, bool flip = false)
    {
        var s = NewSprite();
        s.Scale = Vector2.One * ScaleOf(name);
        s.Position = position;
        Show(s, Get(name), flip);
        return s;
    }

    /// <summary>Affiche une image, son point d'appui posé sur la position du nœud, « lift » pixels de l'écran plus haut.</summary>
    public static void Show(Sprite2D s, in SpriteCell c, bool flip = false, float lift = 0)
    {
        s.RegionRect = c.Region;
        s.FlipH = flip;
        s.Offset = new Vector2(flip ? c.Anchor.X - c.Region.Size.X : -c.Anchor.X, -c.Anchor.Y - lift / s.Scale.Y);
    }

    /// <summary>
    /// Torche tenue par une applique : la plaque touche la paroi, au milieu de la case, et la flamme avance vers la salle.
    /// « north » : paroi du fond, à droite de l'écran ; sinon, paroi de gauche. « foot » : pied de la paroi, à l'écran, sous la plaque.
    /// Sur une paroi du fond, le dessin est retourné : sans cela, la plaque pend dans le vide.
    /// </summary>
    public static void HangTorch(Sprite2D s, in SpriteCell c, bool north, Vector2 foot, float high)
    {
        // Un peu devant la paroi, pour l'ordre d'affichage ; « lift » remonte d'autant.
        s.Position = foot + TorchOffset(north, s.Scale.X);
        Show(s, c, north, high + TorchFront - PlateY * s.Scale.Y);
    }

    public static Vector2 TorchOffset(bool north, float scale) => new((north ? -PlateX : PlateX) * scale, TorchFront);

    /// <summary>Milieu de la plaque, à partir du point d'appui du dessin.</summary>
    private const float PlateX = 10, PlateY = 18, TorchFront = 5;

    /// <summary>Filtre d'affichage : pixels nets en vue rapprochée, réduction douce en vue éloignée.</summary>
    public static CanvasItem.TextureFilterEnum FilterFor(float zoom) =>
        zoom >= 0.999f ? CanvasItem.TextureFilterEnum.Nearest : CanvasItem.TextureFilterEnum.LinearWithMipmaps;
}
