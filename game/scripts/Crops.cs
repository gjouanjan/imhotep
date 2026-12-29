using Godot;
using Imhotep.Simulation.Supply;

namespace Imhotep.Game;

/// <summary>
/// Les cultures posées sur les champs du sol : rien pendant la crue, puis semailles, pousses, épis mûrs, gerbes et terre qui se fend.
/// Une parcelle garde sa culture d'une année à l'autre. Une case fait dix mètres, comme la dalle dessinée.
/// </summary>
public partial class Crops : Node2D
{
    public enum Work { Flood, Sowing, Shoots, Green, Ripe, Stubble, Fallow }

    /// <summary>Ce qui se fait aux champs, d'après le calendrier : crue en Akhet, semailles à la décrue, moisson au début de Chémou.</summary>
    public static Work At(ReignDate? date) => date switch
    {
        null => Work.Green,
        { Season: Season.Akhet } => Work.Flood,
        { Season: Season.Peret, Month: var m } => m == 1 ? Work.Sowing : m == 2 ? Work.Shoots : Work.Green,
        { Season: Season.Shemu, Month: var m } => m <= 2 ? Work.Ripe : m == 3 ? Work.Stubble : Work.Fallow,
        _ => Work.Fallow,
    };

    private const int Side = 12;
    private readonly Dictionary<(int X, int Y), Plot> _plots = new();
    private Work _shown = Work.Flood, _next = Work.Flood;
    private float _ink, _opacity = 1;

    public float Opacity { set { _opacity = value; Modulate = new Color(1, 1, 1, _ink * _opacity); } }

    public void Add(int x, int y)
    {
        var key = (x / Side, y / Side);
        if (!_plots.TryGetValue(key, out var p)) _plots[key] = p = new Plot { UseParentMaterial = false };
        p.Cells.Add((x, y));
    }

    public void Build()
    {
        foreach (var (_, p) in _plots.OrderBy(p => p.Key.X + p.Key.Y))
        {
            p.Cells.Sort((a, b) => (a.X + a.Y).CompareTo(b.X + b.Y));
            AddChild(p);
        }
        Opacity = 1;
    }

    public void Refresh(float delta, ReignDate? date)
    {
        _next = At(date);
        if (_next != _shown)
        {
            // La culture s'efface, puis la suivante apparaît.
            _ink = Mathf.MoveToward(_ink, 0, delta * 1.5f);
            if (_ink <= 0) { _shown = _next; foreach (var p in _plots.Values) { p.Work = _shown; p.QueueRedraw(); } }
        }
        else if (_ink < 1 && _shown != Work.Flood) _ink = Mathf.MoveToward(_ink, 1, delta * 1.5f);
        else return;
        Opacity = _opacity;
    }

    private static uint Hash(int x, int y) => (uint)(x * 374761393 + y * 668265263) * 2654435761u >> 8;

    /// <summary>Le dessin d'une parcelle : blé amidonnier, orge, lin, et quelques jardins qu'on arrose toute l'année sèche.</summary>
    private static string Drawing(uint crop, Work work) => work switch
    {
        _ when crop >= 91 => crop < 95 ? "vigne_rangs" : crop < 98 ? "potager_carres" : "melons",
        Work.Sowing => "ble_seme",
        Work.Shoots => "ble_pousse",
        Work.Green => crop < 62 ? "ble_pousse" : crop < 80 ? "lin_vert" : "lin_fleur",
        Work.Ripe => crop < 34 ? "ble_mur" : crop < 62 ? "orge_mure" : "chaume_gerbes",   // le lin s'arrache avant le blé
        Work.Stubble => "chaume_gerbes",
        _ => "jachere",
    };

    private partial class Plot : Node2D
    {
        public readonly List<(int X, int Y)> Cells = new();
        public Work Work = Work.Flood;

        public override void _Draw()
        {
            if (Work == Work.Flood) return;
            foreach (var (x, y) in Cells)
            {
                int px = x / 5 + 9, py = Mathf.FloorToInt((y - 3) / 7f);
                uint crop = Hash(px, py) % 100;
                var c = SpriteBank.Get("bible_" + Drawing(crop, Work));
                float k = Scenery.SizeOf("bible_ble_mur");
                bool flip = (Hash(py, px) & 1) == 0;
                var at = Iso.ToScreen(x + 0.5f, y + 0.5f);
                var size = c.Region.Size * k;
                DrawTextureRectRegion(SpriteBank.Atlas, new Rect2(at + new Vector2(flip ? c.Anchor.X - c.Region.Size.X : -c.Anchor.X, -c.Anchor.Y) * k, flip ? new Vector2(-size.X, size.Y) : size), c.Region);
            }
        }
    }
}
