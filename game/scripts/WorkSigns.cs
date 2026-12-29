using Godot;

namespace Imhotep.Game;

/// <summary>
/// Écriteaux au-dessus des travaux en cours : ce qui se fait, une jauge et la mesure (« 12 m sur 28 »). Ils gardent la même
/// taille à l'écran à tous les zooms, et disparaissent avec l'interface.
/// </summary>
public partial class WorkSigns : Node2D
{
    /// <summary>« At » : pied de l'écriteau dans le monde ; « Read » : titre, avancement de 0 à 1 et mesure, ou null quand il n'y a rien à montrer.</summary>
    public sealed record Sign(Func<Vector2> At, Func<(string Title, float Done, string Measure)?> Read);

    private const float Wide = 214, High = 62, Stem = 26;
    private readonly List<(Sign Sign, Plate Node)> _signs = new();
    private IsoCamera _camera = null!;
    private Func<bool> _shown = () => true;

    public void Init(IsoCamera camera, Func<bool> shown, List<Sign> signs)
    {
        (_camera, _shown, ZIndex, TextureFilter) = (camera, shown, 60, TextureFilterEnum.Linear);
        foreach (var s in signs)
        {
            var plate = new Plate { Visible = false };
            AddChild(plate);
            _signs.Add((s, plate));
        }
    }

    public override void _Process(double delta)
    {
        bool shown = _shown();
        float scale = HudFrame.Factor(GetViewportRect().Size) / _camera.Zoom.X;
        foreach (var (sign, plate) in _signs)
        {
            var read = shown ? sign.Read() : null;
            plate.Visible = read != null;
            if (read is not { } r) continue;
            plate.Position = sign.At();
            plate.Scale = Vector2.One * scale;
            var next = (r.Title, Mathf.Clamp(r.Done, 0, 1), r.Measure);
            if (plate.Shown == next) continue;
            plate.Shown = next;
            plate.QueueRedraw();
        }
    }

    private sealed partial class Plate : Node2D
    {
        public (string Title, float Done, string Measure) Shown;
        private static readonly StyleBox Board = WoodStyle.Panel(false, 6);

        public override void _Draw()
        {
            var box = new Rect2(-Wide / 2, -High - Stem, Wide, High);
            DrawLine(new Vector2(0, 0), new Vector2(0, -Stem), WoodStyle.Dark, 5);
            DrawLine(new Vector2(0, -1), new Vector2(0, -Stem), WoodStyle.Border, 2);
            DrawCircle(Vector2.Zero, 4, WoodStyle.Border);
            DrawStyleBox(Board, box);
            var font = WoodStyle.Heading;
            DrawString(font, box.Position + new Vector2(0, 25), Shown.Title, HorizontalAlignment.Center, Wide, 17, WoodStyle.Title);
            var bar = new Rect2(box.Position + new Vector2(14, 33), new Vector2(Wide - 28, 18));
            DrawRect(bar, new Color("2a170b"));
            DrawRect(new Rect2(bar.Position, new Vector2(bar.Size.X * Shown.Done, bar.Size.Y)), new Color("d79a34"));
            DrawRect(new Rect2(bar.Position, new Vector2(bar.Size.X * Shown.Done, 5)), new Color("f4c65a"));
            DrawRect(bar, WoodStyle.Border, false, 2);
            DrawStringOutline(font, bar.Position + new Vector2(0, 14.5f), Shown.Measure, HorizontalAlignment.Center, bar.Size.X, 14, 5, WoodStyle.Dark);
            DrawString(font, bar.Position + new Vector2(0, 14.5f), Shown.Measure, HorizontalAlignment.Center, bar.Size.X, 14, new Color("fff6df"));
        }
    }
}
