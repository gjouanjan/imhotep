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
    private float _time;
    private long _frameIndex;
    private static readonly Vector2 BaseOffset = new(-ArtFactory.WorkerFrameW / 2f, -ArtFactory.WorkerFrameH + 4);

    public int VisibleCount { get; private set; }
    public int AnimatedCount { get; private set; }
    public bool Underground { get; set; }

    private static ImageTexture SheetFor(Role r) => r switch
    {
        Role.Quarryman => ArtFactory.WorkerSheet(new Color("d9d4c8"), new Color("9c3b2a"), new Color("7a7a7a")),
        Role.Hauler => ArtFactory.WorkerSheet(new Color("f4efe2"), new Color("2f5f9e"), new Color("6b6b6b")),
        Role.Mason => ArtFactory.WorkerSheet(new Color("fbf6ea"), new Color("e7c64a"), new Color("8b5e34")),
        Role.RampBuilder => ArtFactory.WorkerSheet(new Color("d8c39a"), new Color("4f7d3a"), new Color("6b6b6b")),
        Role.RubblePorter => ArtFactory.WorkerSheet(new Color("e2cfa4"), new Color("b5533a"), new Color("8a6a3a")),
        Role.WallDresser => ArtFactory.WorkerSheet(new Color("f1e8d2"), new Color("7a7f86"), new Color("c07a3a")),
        Role.Plasterer => ArtFactory.WorkerSheet(new Color("ffffff"), new Color("e9e2d0"), new Color("f4efe2")),
        Role.Painter => ArtFactory.WorkerSheet(new Color("fbf6ea"), new Color("2f8a86"), new Color("a83a22")),
        Role.Digger => ArtFactory.WorkerSheet(new Color("bfae8a"), new Color("5a4632"), new Color("6b6b6b")),
        _ => ArtFactory.WorkerSheet(new Color("e9dfc7"), new Color("1d1410"), new Color("6b6b6b")),
    };

    /// <summary>Un seul atlas pour tous les métiers : les ouvriers partagent la même texture et se dessinent par lots.</summary>
    private static ImageTexture BuildAtlas()
    {
        int w = ArtFactory.WorkerFrameW * ArtFactory.WorkerFrames, h = ArtFactory.WorkerFrameH * ArtFactory.WorkerRows;
        var roles = Enum.GetValues<Role>();
        var atlas = Image.CreateEmpty(w, h * roles.Length, false, Image.Format.Rgba8);
        foreach (var r in roles) atlas.BlitRect(SheetFor(r).GetImage(), new Rect2I(0, 0, w, h), new Vector2I(0, (int)r * h));
        return ImageTexture.CreateFromImage(atlas);
    }

    public void Init(WorkerStore workers, Node2D ySortParent)
    {
        _workers = workers;
        var atlas = BuildAtlas();
        _sprites = new Sprite2D[workers.Count];
        for (int i = 0; i < workers.Count; i++)
        {
            var s = new Sprite2D
            {
                Texture = atlas,
                Hframes = ArtFactory.WorkerFrames,
                Vframes = ArtFactory.WorkerRows * Enum.GetValues<Role>().Length,
                Centered = false,
                Offset = BaseOffset,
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
                if (s.Visible) s.Visible = false;
                continue;
            }
            var (ground, z) = Interpolated(i, alpha);
            var feet = ground - new Vector2(0, z * Iso.BlockLayerH);
            if (!cull.HasPoint(feet))
            {
                if (s.Visible) s.Visible = false;
                continue;
            }
            if (!s.Visible) s.Visible = true;
            float lift = z * (Iso.BlockLayerH + SortPerLayer);
            s.Position = ground + new Vector2(0, z * SortPerLayer);
            s.Offset = BaseOffset - new Vector2(0, lift);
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
            s.Frame = ((int)w.Role[i] * ArtFactory.WorkerRows + (int)row) * ArtFactory.WorkerFrames + frame;
            s.FlipH = w.Facing[i] < 0;
        }
        VisibleCount = visible;
        AnimatedCount = animated;
    }
}
