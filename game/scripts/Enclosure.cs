using System.Text.Json;
using Godot;
using Imhotep.Simulation.World;

namespace Imhotep.Game;

/// <summary>
/// L'enceinte de Djéser : 10,50 m de haut, 544 m sur 277 m, quatorze fausses portes et une seule vraie, la colonnade, les cours et
/// les deux maisons. Morceaux de 10 m calculés par outils/recit/enceinte3d.py ; elle s'élève de part et d'autre de l'entrée.
/// </summary>
public partial class Enclosure : Node
{
    private const string Folder = "res://assets/recit/djeser/enceinte/";
    private static readonly (int X0, int Y0, int X1, int Y1) Box = Surroundings.Precinct;
    /// <summary>Rangée de l'entrée, près de l'angle sud-est.</summary>
    public const float Gate = 91.5f;

    /// <summary>Le rendu 3D tire vers le gris : ramené au blanc chaud des pierres du jeu.</summary>
    private static readonly Color Lime = new(1.22f, 1.11f, 0.94f);

    private sealed class Piece { public required Sprite2D Sprite; public required string Name; public required float Order; public int Stage = -1; public float Rise; }

    private static Dictionary<string, float[]>? _cuts;
    private readonly List<Piece> _pieces = new();
    private Node2D _courts = null!;
    private float _part = -1, _seen = 1;

    public float MidX => (Box.X0 + Box.X1) / 2f;
    public float MidY => (Box.Y0 + Box.Y1) / 2f;
    public float X1 => Box.X1;
    public float GateY => Gate;

    /// <summary>Tous les morceaux : nom sans hauteur, place, rang de construction (de 0, l'entrée, à 1, l'angle opposé).</summary>
    private static IEnumerable<(string Name, float X, float Y, float Order)> Layout()
    {
        int wide = Box.X1 - Box.X0, deep = Box.Y1 - Box.Y0;
        float half = wide + deep;
        for (int k = 0; k < deep; k++)
        {
            float y = Box.Y0 + k + 0.5f, from = Math.Abs(y - Gate);
            // Face est, de l'entrée vers les deux angles ; face ouest en dernier.
            yield return (y == Gate ? "entree_e" : k is 6 or 17 or 28 or 39 ? "porte_e" : "plein_e", Box.X1 - 0.25f, y, from / half);
            yield return ("plein_o", Box.X0 + 0.25f, y, Math.Min(half - 1, (y > Gate ? 0 : 0) + wide + Math.Abs(y - Box.Y1) * 0.7f + 4) / half);
        }
        for (int k = 0; k < wide; k++)
        {
            float x = Box.X0 + k + 0.5f;
            yield return (k is 5 or 13 or 21 ? "porte_s" : "plein_s", x, Box.Y1 - 0.25f, (Box.X1 - x + 5) / half);
            yield return ("plein_n", x, Box.Y0 + 0.25f, Math.Min(half - 1, deep + (Box.X1 - x) * 0.9f) / half);
        }
        for (int k = 0; k < 6; k++) yield return ("colonnade", Box.X1 - 1.1f - k, Gate, 0.12f + k * 0.03f);
        yield return ("maison", 87.6f, 57.5f, 0.55f);
        yield return ("maison", 87.6f, 50.5f, 0.68f);
    }

    private static Sprite2D Sprite(float x, float y)
    {
        // Trié sur le milieu du morceau ; un mur au sud ou à l'est passe devant ce qu'il entoure.
        return new Sprite2D { Position = Iso.ToScreen(x, y), Centered = false, Scale = Vector2.One / 3f, Modulate = Lime, TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps };
    }

    private static void Show(Sprite2D s, string name)
    {
        _cuts ??= JsonSerializer.Deserialize<Dictionary<string, float[]>>(Godot.FileAccess.GetFileAsString("res://data/recit/enceinte.json"))!;
        s.Texture = GD.Load<Texture2D>($"{Folder}{name}.webp");
        s.Offset = new Vector2(_cuts[name][0], _cuts[name][1]);
    }

    /// <summary>Le sol des cours, plus clair, et l'ombre des murs.</summary>
    private static Node2D Ground(float alpha, Grid? grid = null)
    {
        var g = new Node2D { Name = "Cours", ZIndex = 1, Modulate = new Color(1, 1, 1, alpha) };
        Vector2 P(float x, float y) => Iso.ToScreen(x, y);
        void Quad(float x0, float y0, float x1, float y1, Color c) => g.DrawColoredPolygon(new[] { P(x0, y0), P(x1, y0), P(x1, y1), P(x0, y1) }, c);
        g.Draw += () =>
        {
            // Les pistes du chantier disparaissent sous le sable des cours.
            if (grid != null)
                for (int y = Box.Y0; y < Box.Y1; y++)
                    for (int x = Box.X0; x < Box.X1; x++)
                        if (grid.Get(x, y, Grid.Surface) == Terrain.Road) for (int k = 0; k < 3; k++) Quad(x - 0.3f + k * 0.1f, y - 0.3f + k * 0.1f, x + 1.3f - k * 0.1f, y + 1.3f - k * 0.1f, new Color("dcb87c", 0.7f));
            Quad(Box.X0, Box.Y0, Box.X1, Box.Y1, new Color("e6d0a2", 0.38f));
            Quad(Box.X0 + 9, Box.Y0 + 29, Box.X1 - 7, Box.Y1 - 6, new Color("efdcb4", 0.5f)); // grande cour du sud
            Quad(Box.X1 - 7, Box.Y0 + 21, Box.X1 - 2, Box.Y1 - 12, new Color("efdcb4", 0.42f)); // cour du heb-sed
            // Ombres portées, vers le nord-est comme le reste du chantier.
            var shade = new Color(0.30f, 0.19f, 0.10f, 0.28f);
            Quad(Box.X0 + 0.5f, Box.Y0 - 0.2f, Box.X0 + 1.25f, Box.Y1 - 0.5f, shade);
            Quad(Box.X1, Box.Y0 - 0.2f, Box.X1 + 0.75f, Box.Y1 - 0.4f, shade);
            Quad(Box.X0 + 1, Box.Y1 - 1.2f, Box.X1 - 0.5f, Box.Y1 - 0.5f, shade);
        };
        return g;
    }

    public void Init(Node2D entities, Node2D ground, Grid grid)
    {
        _courts = Ground(0, grid);
        ground.AddChild(_courts);
        foreach (var (name, x, y, order) in Layout())
        {
            var s = Sprite(x, y);
            s.Visible = false;
            entities.AddChild(s);
            _pieces.Add(new Piece { Sprite = s, Name = name, Order = order });
        }
    }

    /// <param name="part">Avancement des travaux, de 0 à 1.</param>
    /// <param name="seen">0 dans la vue en coupe : les murs cacheraient les salles souterraines.</param>
    public void Refresh(float part, float seen, Rect2 view, float zoom)
    {
        if (part == _part && seen == _seen) return;
        _courts.Modulate = new Color(1, 1, 1, Mathf.Clamp(part * 2, 0, 1) * seen);
        if (seen != _seen) foreach (var p in _pieces) (p.Sprite.Modulate, p.Sprite.Visible) = (new Color(Lime, seen), seen > 0 && p.Stage > 0);
        _seen = seen;
        if (part == _part) return;
        _part = part;
        const float Each = 0.14f; // part du chantier que demande un morceau
        foreach (var p in _pieces)
        {
            float done = part >= 1 ? 1 : Mathf.Clamp((part - p.Order * (1 - Each)) / Each, 0, 1);
            int stage = done <= 0.02f ? 0 : done < 0.4f ? 1 : done < 0.8f ? 2 : 3;
            if (stage == p.Stage) continue;
            p.Stage = stage;
            p.Sprite.Visible = stage > 0 && seen > 0;
            if (stage > 0) Show(p.Sprite, p.Name + stage);
        }
    }

    /// <summary>De nos jours : murs arasés, sauf l'entrée, ses abords et la colonnade, relevés par Jean-Philippe Lauer.</summary>
    public static void Ruins(Node2D entities, Node2D ground, Action<float, float, float, float> take)
    {
        ground.AddChild(Ground(0.6f));
        foreach (var (name, x, y, _) in Layout())
        {
            if (name == "maison" && y < 55) continue;
            bool raised = name is "colonnade" or "entree_e" || name == "maison" || name.EndsWith("_e") && Math.Abs(y - Gate) < 3.6f || name.EndsWith("_s") && x > Box.X1 - 5;
            // Le mur se perd par endroits sous le sable.
            if (!raised && ((int)(x * 7 + y * 13) % 11) < 3) continue;
            var s = Sprite(x, y);
            string side = name[(name.IndexOf('_') + 1)..];
            Show(s, name == "maison" ? "maison2" : raised ? name + "3" : $"ruine_{side}");
            s.Modulate = new Color(1.0f, 0.86f, 0.66f);
            entities.AddChild(s);
            take(x - 1, y - 1, 2, 2);
        }
    }
}
