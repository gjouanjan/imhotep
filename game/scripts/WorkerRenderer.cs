using Godot;
using Imhotep.Simulation.Agents;
using Imhotep.Simulation.World;

namespace Imhotep.Game;

/// <summary>
/// Personnages : un Sprite2D par ouvrier, tous sur la même texture (Godot les regroupe en lots).
/// Position interpolée entre deux ticks de simulation.
///
/// Niveaux de détail (§17) :
/// - hors écran : sprite masqué, aucune mise à jour ;
/// - vue éloignée (zoom &lt; 0,35) : animation mise à jour 1 image sur 3, par tiers d'ouvriers ;
/// - vue proche : animation complète à chaque image.
/// </summary>
public partial class WorkerRenderer : Node
{
    private WorkerStore _workers = null!;
    private Sprite2D[] _sprites = Array.Empty<Sprite2D>();
    private float _time;
    private long _frameIndex;

    public int VisibleCount { get; private set; }
    public int AnimatedCount { get; private set; }
    public bool Underground { get; set; }

    public void Init(WorkerStore workers, Node2D ySortParent)
    {
        _workers = workers;
        var sheet = ArtFactory.WorkerSheet();
        _sprites = new Sprite2D[workers.Count];
        for (int i = 0; i < workers.Count; i++)
        {
            var s = new Sprite2D
            {
                Texture = sheet,
                Hframes = ArtFactory.WorkerFrames,
                Vframes = 4,
                Centered = false,
                Offset = new Vector2(-ArtFactory.WorkerFrameW / 2f, -ArtFactory.WorkerFrameH + 4),
                // Les creuseurs portent un pagne légèrement teinté pour les distinguer.
                SelfModulate = workers.Kind[i] == WorkerKind.Digger ? new Color("e6d3b0") : Colors.White,
            };
            _sprites[i] = s;
            ySortParent.AddChild(s);
        }
    }

    public void UpdateSprites(float alpha, double delta, Rect2 visibleWorldRect, float zoom)
    {
        _time += (float)delta;
        _frameIndex++;
        bool farView = zoom < 0.35f;
        int visible = 0, animated = 0;
        var w = _workers;
        var cull = visibleWorldRect.Grow(64);

        for (int i = 0; i < w.Count; i++)
        {
            var s = _sprites[i];
            int level = Underground ? Grid.Underground : Grid.Surface;
            if (w.Level[i] != level)
            {
                if (s.Visible) s.Visible = false;
                continue;
            }
            float x = w.Level[i] == w.PrevLevel[i] ? Mathf.Lerp(w.PrevX[i], w.X[i], alpha) : w.X[i];
            float y = w.Level[i] == w.PrevLevel[i] ? Mathf.Lerp(w.PrevY[i], w.Y[i], alpha) : w.Y[i];
            var pos = Iso.ToScreen(x, y);
            if (!cull.HasPoint(pos))
            {
                if (s.Visible) s.Visible = false;
                continue;
            }
            if (!s.Visible) s.Visible = true;
            s.Position = pos;
            visible++;

            if (farView && (_frameIndex + i) % 3 != 0) continue;
            animated++;

            ArtFactory.WorkerRow row;
            int frame;
            if (w.IsMoving(i))
            {
                row = w.Carry[i] >= 0 || w.Carry[i] == -2 ? ArtFactory.WorkerRow.Carry : ArtFactory.WorkerRow.Walk;
                frame = (int)((_time * 12f + i * 0.37f) % ArtFactory.WorkerFrames);
            }
            else if (w.State[i] is WorkerState.Loading or WorkerState.Placing or WorkerState.Digging or WorkerState.Dumping)
            {
                row = ArtFactory.WorkerRow.Work;
                frame = (int)((_time * 10f + i * 0.53f) % ArtFactory.WorkerFrames);
            }
            else
            {
                row = ArtFactory.WorkerRow.Idle;
                frame = (int)((_time * 3f + i * 0.21f) % ArtFactory.WorkerFrames);
            }
            s.Frame = (int)row * ArtFactory.WorkerFrames + frame;
            s.FlipH = w.Facing[i] < 0;
        }
        VisibleCount = visible;
        AnimatedCount = animated;
    }
}
