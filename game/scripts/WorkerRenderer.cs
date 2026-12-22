using Godot;
using Imhotep.Simulation.Agents;
using Imhotep.Simulation.World;

namespace Imhotep.Game;

/// <summary>
/// Personnages : un Sprite2D par ouvrier ; un atlas unique, un bloc de lignes par métier.
/// Position interpolée entre deux ticks de simulation, hauteur (rampe, assises) comprise.
///
/// Tri en profondeur : la clé de tri (position Y du nœud) d'un personnage perché à la hauteur z est
/// décalée de z × 16 px, comme un bloc de l'assise z ; le sprite est remonté d'autant à l'affichage.
///
/// Niveaux de détail (§17) :
/// - hors écran : sprite masqué, aucune mise à jour ;
/// - vue éloignée (zoom &lt; 0,35) : animation mise à jour 1 image sur 3, par tiers d'ouvriers ;
/// - vue proche : animation complète à chaque image.
/// </summary>
public partial class WorkerRenderer : Node
{
    /// <summary>Décalage de tri par assise : un bloc de l'assise z se trie comme s'il était z cases plus en avant.</summary>
    public const float SortPerLayer = Iso.BlockTopH / 2f;

    private WorkerStore _workers = null!;
    private Sprite2D[] _sprites = Array.Empty<Sprite2D>();
    // Derniers états envoyés au moteur : un appel C# vers Godot n'est fait que si la valeur change.
    private bool[] _shown = Array.Empty<bool>();
    private bool[] _flipped = Array.Empty<bool>();
    private float[] _lift = Array.Empty<float>();
    private int[] _frame = Array.Empty<int>();
    private float _time;
    private long _frameIndex;
    private static readonly Vector2 BaseOffset = new(-ArtFactory.WorkerFrameW / 2f, -ArtFactory.WorkerFrameH + 4);

    public int VisibleCount { get; private set; }
    public int AnimatedCount { get; private set; }
    public bool Underground { get; set; }

    public void Init(WorkerStore workers, Texture2D atlas, Node2D ySortParent)
    {
        _workers = workers;
        _sprites = new Sprite2D[workers.Count];
        _shown = new bool[workers.Count];
        _flipped = new bool[workers.Count];
        _lift = new float[workers.Count];
        _frame = new int[workers.Count];
        for (int i = 0; i < workers.Count; i++)
        {
            var s = new Sprite2D
            {
                Texture = atlas,
                Hframes = ArtFactory.WorkerFrames,
                Vframes = EntityAtlas.Rows,
                Centered = false,
                Offset = BaseOffset,
                Visible = false,
            };
            _sprites[i] = s;
            ySortParent.AddChild(s);
        }
    }

    /// <summary>Position écran interpolée d'un ouvrier : (point au sol projeté, hauteur en assises).</summary>
    public (Vector2 ground, float z) Interpolated(int i, float alpha)
    {
        var w = _workers;
        bool same = w.Level[i] == w.PrevLevel[i];
        float x = same ? Mathf.Lerp(w.PrevX[i], w.X[i], alpha) : w.X[i];
        float y = same ? Mathf.Lerp(w.PrevY[i], w.Y[i], alpha) : w.Y[i];
        float z = same ? Mathf.Lerp(w.PrevZ[i], w.Z[i], alpha) : w.Z[i];
        return (Iso.ToScreen(x, y), z);
    }

    public void UpdateSprites(float alpha, double delta, Rect2 visibleWorldRect, float zoom)
    {
        _time += (float)delta;
        _frameIndex++;
        bool farView = zoom < 0.35f;
        int visible = 0, animated = 0;
        var w = _workers;
        var cull = visibleWorldRect.Grow(64);
        int level = Underground ? Grid.Underground : Grid.Surface;

        for (int i = 0; i < w.Count; i++)
        {
            var s = _sprites[i];
            if (w.Level[i] != level)
            {
                if (_shown[i]) { _shown[i] = false; s.Visible = false; }
                continue;
            }
            var (ground, z) = Interpolated(i, alpha);
            var feet = ground - new Vector2(0, z * Iso.BlockLayerH);
            if (!cull.HasPoint(feet))
            {
                if (_shown[i]) { _shown[i] = false; s.Visible = false; }
                continue;
            }
            if (!_shown[i]) { _shown[i] = true; s.Visible = true; }
            float lift = z * (Iso.BlockLayerH + SortPerLayer);
            s.Position = ground + new Vector2(0, z * SortPerLayer);
            if (lift != _lift[i]) { _lift[i] = lift; s.Offset = BaseOffset - new Vector2(0, lift); }
            visible++;

            if (farView && (_frameIndex + i) % 3 != 0) continue;
            animated++;

            ArtFactory.WorkerRow row;
            int frame;
            bool pulling = w.State[i] == WorkerState.InTeam;
            bool moving = w.IsMoving(i) || (pulling && (w.X[i] != w.PrevX[i] || w.Y[i] != w.PrevY[i]));
            if (pulling)
            {
                row = moving ? ArtFactory.WorkerRow.Pull : ArtFactory.WorkerRow.Idle;
                frame = (int)((_time * (moving ? 9f : 3f) + i * 0.37f) % ArtFactory.WorkerFrames);
            }
            else if (moving)
            {
                row = w.Carry[i] == -2 ? ArtFactory.WorkerRow.Carry : ArtFactory.WorkerRow.Walk;
                frame = (int)((_time * 12f + i * 0.37f) % ArtFactory.WorkerFrames);
            }
            else if (w.IsWorking(i))
            {
                row = ArtFactory.WorkerRow.Work;
                frame = (int)((_time * 10f + i * 0.53f) % ArtFactory.WorkerFrames);
            }
            else
            {
                row = ArtFactory.WorkerRow.Idle;
                frame = (int)((_time * 3f + i * 0.21f) % ArtFactory.WorkerFrames);
            }
            int cell = ((int)w.Role[i] * ArtFactory.WorkerRows + (int)row) * ArtFactory.WorkerFrames + frame;
            if (cell != _frame[i]) { _frame[i] = cell; s.Frame = cell; }
            bool flip = w.Facing[i] < 0;
            if (flip != _flipped[i]) { _flipped[i] = flip; s.FlipH = flip; }
        }
        VisibleCount = visible;
        AnimatedCount = animated;
    }
}
