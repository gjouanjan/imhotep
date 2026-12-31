using Godot;

namespace Imhotep.Game;

/// <summary>
/// Le cortège du roi : des prêtres, le traîneau qui porte le corps enveloppé de lin, ses haleurs, puis les porteurs d'offrandes.
/// Tout se déduit de l'avancement de l'étape : on peut l'arrêter ou le remonter. Il va toujours vers l'ouest.
/// </summary>
public partial class Funeral : Node
{
    private const float Meter = 0.1f, Pace = 0.30f; // tuiles de 10 m ; tuiles par seconde

    private sealed record Walker(Sprite2D Sprite, Clip Clip, float Back, float Side, float Beat);

    private readonly List<Walker> _all = new();
    private Sprite2D _sledge = null!;
    private Node2D _rope = null!;
    private bool _shown;

    public void Init(Node2D entities)
    {
        void Man(string clip, float back, float side)
        {
            var s = SpriteBank.NewSprite();
            s.Visible = false;
            entities.AddChild(s);
            _all.Add(new Walker(s, SpriteBank.Clip(clip), back * Meter, side * Meter, _all.Count * 0.37f));
        }
        // En tête, quatre prêtres ; puis douze haleurs sur deux rangs ; le traîneau est au point 0.
        for (int k = 0; k < 4; k++) Man("architecte_walk", -15.5f - k / 2 * 1.9f, k % 2 == 0 ? 0.5f : -0.5f);
        for (int k = 0; k < 12; k++) Man("tireur_pull", -3.6f - k / 2 * 1.7f, k % 2 == 0 ? 0.5f : -0.5f);
        // Derrière, la cour, puis ce que le roi emporte.
        Man("architecte_walk", 3.4f, 0);
        for (int k = 0; k < 4; k++) Man("ouvrier_walk", 5.4f + k / 2 * 1.8f, k % 2 == 0 ? 0.9f : -0.9f);
        for (int k = 0; k < 16; k++) Man(k / 2 % 2 == 0 ? "porteur_carry" : "porteur_eau_walk", 9.6f + k / 2 * 2.1f, k % 2 == 0 ? 1.0f : -1.0f);
        _sledge = new Sprite2D { Texture = GD.Load<Texture2D>("res://assets/recit/djeser/traineau_roi.webp"), Centered = false, Offset = new Vector2(-128, -97), Scale = Vector2.One / 9f, TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps, Visible = false };
        entities.AddChild(_sledge);
        _rope = new Node2D { Visible = false };
        _rope.Draw += () =>
        {
            var tone = new Color("6d4b28");
            foreach (float side in new[] { 0.32f, -0.32f })
            {
                Vector2 At(float ahead, float high) => Iso.ToScreen(-ahead * Meter, side * Meter) - new Vector2(0, high * (Iso.PxPerMeter ?? 40));
                _rope.DrawPolyline(new[] { At(1.6f, 0.2f), At(3.4f, 0.95f), At(Mathf.Clamp(_free, 3.5f, 12.2f), 1.05f) }, tone, 0.5f, true);
            }
        };
        entities.AddChild(_rope);
    }

    /// <summary>Place du traîneau à l'écran du chantier.</summary>
    public Vector2 Here { get; private set; }

    private float _free = 12.2f;

    /// <param name="wall">Face de l'enceinte, en tuiles : ce qui l'a passée est dans la porte et ne se voit plus.</param>
    /// <param name="seconds">Seconde du passage.</param>
    /// <param name="start">Place du traîneau au début du passage, en pixels du chantier.</param>
    public void Tell(bool shown, float seconds = 0, Vector2 start = default, float wall = float.MinValue)
    {
        if (_shown != shown)
        {
            _shown = _sledge.Visible = _rope.Visible = shown;
            foreach (var w in _all) w.Sprite.Visible = shown;
        }
        if (!shown) return;
        Here = start + Iso.ToScreen(-seconds * Pace, 0);
        // Trié sur son milieu ; la corde passe avec lui.
        _sledge.Position = _rope.Position = Here;
        float x = Iso.ToGrid(Here).X, ahead = Math.Min(12.2f, (x - wall) / Meter);
        _sledge.Visible = x > wall;
        _rope.Visible = ahead > 3.5f;
        if (ahead != _free) { _free = ahead; _rope.QueueRedraw(); }
        int west = Clip.Direction(-1, 0);
        foreach (var w in _all)
        {
            if (w.Sprite.Visible != x + w.Back > wall) w.Sprite.Visible = !w.Sprite.Visible;
            w.Sprite.Position = Here + Iso.ToScreen(w.Back, w.Side);
            SpriteBank.Show(w.Sprite, w.Clip.Frame(west, (int)(seconds * 8 + w.Beat * w.Clip.Length)), Clip.Mirrored(west));
        }
    }
}
