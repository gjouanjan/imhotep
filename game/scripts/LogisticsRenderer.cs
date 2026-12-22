using Godot;
using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Construction;
using Imhotep.Simulation.World;

namespace Imhotep.Game;

/// <summary>
/// Tout ce qui circule entre la carrière et le monument : blocs en taille, en attente, sur traîneau ou en pose,
/// traîneaux avec leurs cordes, et bateau de Tourah. Quelques dizaines d'objets : un Sprite2D chacun, triés en Y
/// avec les personnages et les tranches du monument.
/// </summary>
public partial class LogisticsRenderer : Node
{
    private Simulation.Simulation _sim = null!;
    private WorkerRenderer _workers = null!;
    private Node2D _ySort = null!;
    private Color[] _materialTint = Array.Empty<Color>();
    private readonly List<Sprite2D> _blockPool = new();
    private Sprite2D[] _sledges = Array.Empty<Sprite2D>();
    private Sprite2D[][] _ropes = Array.Empty<Sprite2D[]>();
    private Sprite2D _boat = null!;
    private SpriteCell _sledgeEmpty, _sledgeLoaded;
    private Rect2 _rope;
    private SpriteCell[] _rough = Array.Empty<SpriteCell>(), _dressed = Array.Empty<SpriteCell>();
    private Sprite2D[] _pits = Array.Empty<Sprite2D>();
    private Sprite2D _selection = null!;
    private static readonly Vector2 BlockOffset = new(-Iso.BlockW / 2f, -(Iso.BlockTopH / 2f + Iso.BlockLayerH));

    public int SelectedBlock { get; set; } = -1;
    public bool Underground { get; set; }

    public void Init(Simulation.Simulation sim, WorkerRenderer workers, Node2D ySortParent)
    {
        _sim = sim;
        _workers = workers;
        _ySort = ySortParent;
        // La pierre dessinée est déjà ocre : on réchauffe le calcaire local et on éclaircit celui de Tourah.
        _materialTint = sim.Plan.MaterialKeys.Select(k => sim.Plan.Definition.Materials[k].Origin == "bateau" ? new Color(1.07f, 1.07f, 1.06f) : new Color(0.97f, 0.91f, 0.82f)).ToArray();
        _sledgeEmpty = SpriteBank.Get("sledge_empty");
        _sledgeLoaded = SpriteBank.Get("sledge_block");
        _rope = SpriteBank.Get("corde").Region;
        _rough = SpriteBank.Frames("block_rough");
        _dressed = SpriteBank.Frames("block_dressed");

        var sl = sim.Sledges;
        _sledges = new Sprite2D[sl.Count];
        _ropes = new Sprite2D[sl.Count][];
        for (int s = 0; s < sl.Count; s++)
        {
            var sp = SpriteBank.NewSprite();
            _ropes[s] = new Sprite2D[sl.CrewSize];
            for (int k = 0; k < sl.CrewSize; k++)
            {
                var rope = SpriteBank.NewSprite();
                rope.Offset = new Vector2(0, -_rope.Size.Y / 2f);
                rope.Visible = false;
                sp.AddChild(rope);
                _ropes[s][k] = rope;
            }
            _sledges[s] = sp;
            _ySort.AddChild(sp);
        }

        _boat = SpriteBank.NewSprite();
        _boat.Visible = false;
        _ySort.AddChild(_boat);

        // Fronts de carrière : le tracé, les tranchées, les coins de bois puis le trou laissé par le bloc.
        _pits = sim.Site.QuarrySlots.Select(q => SpriteBank.NewSprite("quarry_1x1_extract01", Iso.ToScreen(q.X, q.Y))).ToArray();
        foreach (var p in _pits) { p.ZIndex = -5; AddChild(p); }

        _selection = new Sprite2D
        {
            Texture = SpriteBank.Mipmapped("blocs"), Centered = false, ZIndex = 100, Visible = false, RegionEnabled = true,
            RegionRect = new Rect2(BlockArt.Selection % BlockArt.Columns * BlockArt.Pitch + 1, BlockArt.Selection / BlockArt.Columns * BlockArt.Pitch + 1, Iso.BlockW, Iso.BlockSpriteH),
        };
        AddChild(_selection);
    }

    private static Vector2 Lerp(float px, float py, float x, float y, float a) => Iso.ToScreen(Mathf.Lerp(px, x, a), Mathf.Lerp(py, y, a));

    public void UpdateSprites(float alpha, Rect2 visibleWorldRect, float zoom)
    {
        var cull = visibleWorldRect.Grow(96);
        var sl = _sim.Sledges;
        bool surface = !Underground;
        bool showRopes = zoom >= 0.35f; // en vue éloignée, une corde fait moins d'un pixel

        // Traîneaux et cordes.
        for (int s = 0; s < sl.Count; s++)
        {
            var sp = _sledges[s];
            var (ground, z) = SledgeAt(s, alpha);
            bool vis = surface && cull.HasPoint(ground);
            sp.Visible = vis;
            if (!vis) continue;
            sp.Position = ground + new Vector2(0, z * WorkerRenderer.SortPerLayer);
            // Le traîneau n'est dessiné que dans l'axe x de la grille : l'axe y est son miroir.
            bool flip = Mathf.Abs(sl.DirY[s]) > Mathf.Abs(sl.DirX[s]);
            int b = sl.Block[s];
            bool loaded = b >= 0 && _sim.Blocks.State[b] == BlockState.Hauling;
            SpriteBank.Show(sp, loaded ? _sledgeLoaded : _sledgeEmpty, flip, z * (Iso.BlockLayerH + WorkerRenderer.SortPerLayer));
            sp.SelfModulate = loaded ? _materialTint[_sim.Blocks.Material[b]] : Colors.White;
            DrawRopes(s, alpha, ground - new Vector2(0, z * Iso.BlockLayerH), flip, loaded, showRopes);
        }

        // Blocs en circulation.
        int n = 0;
        if (surface)
            foreach (int b in _sim.LooseBlocks)
            {
                // Sur un traîneau ou sous le ciseau du carrier, le bloc fait partie de l'image du traîneau ou de l'ouvrier.
                if (_sim.Blocks.State[b] is BlockState.Hauling or BlockState.Quarrying) continue;
                var (ground, z, _) = BlockScreen(b, alpha);
                if (!cull.HasPoint(ground)) continue;
                if (n == _blockPool.Count)
                {
                    var spr = SpriteBank.NewSprite();
                    _blockPool.Add(spr);
                    _ySort.AddChild(spr);
                }
                var p = _blockPool[n++];
                p.Visible = true;
                p.Position = ground + new Vector2(0, z * WorkerRenderer.SortPerLayer);
                var looks = _sim.Blocks.Where[b] == BlockSite.Quarry ? _rough : _dressed;
                SpriteBank.Show(p, looks[b % looks.Length], false, z * (Iso.BlockLayerH + WorkerRenderer.SortPerLayer));
                p.Modulate = BlockTint(b);
            }
        for (int k = n; k < _blockPool.Count; k++) if (_blockPool[k].Visible) _blockPool[k].Visible = false;

        // Bateau de Tourah.
        var site = _sim.Site;
        bool boatVis = surface && site.Boat != BoatState.Away;
        _boat.Visible = boatVis;
        if (boatVis)
        {
            _boat.Position = Lerp(site.PrevBoatX, site.PrevBoatY, site.BoatX, site.BoatY, alpha);
            // Le bateau descend le fleuve (axe y) : c'est l'image sud-est en miroir. À vide, il repart à la voile.
            _boat.Position += new Vector2(0, 2f * Mathf.Sin(Time.GetTicksMsec() / 700f));
            SpriteBank.Show(_boat, SpriteBank.Get(site.BoatCargo.Count > 0 ? "boat_barge_stone_se" : "boat_cargo_sail_se"), true);
        }

        for (int k = 0; k < _pits.Length; k++)
        {
            _pits[k].Visible = surface;
            int b = site.QuarrySlotBlock[k];
            int step = b < 0 ? 1 : _sim.Blocks.State[b] != BlockState.Quarrying ? 4 : _sim.Blocks.Progress[b] < 0.3f ? 2 : 3;
            if (surface) SpriteBank.Show(_pits[k], SpriteBank.Get($"quarry_1x1_extract0{step}"));
        }

        // Bloc sélectionné.
        _selection.Visible = surface && SelectedBlock >= 0;
        if (_selection.Visible)
        {
            var (ground, z, onSledge) = BlockScreen(SelectedBlock, alpha);
            _selection.Position = ground + BlockOffset - new Vector2(0, z * Iso.BlockLayerH + (onSledge ? 9f : 0f));
        }
    }

    /// <summary>
    /// Deux cordes par attelage, une de chaque côté. Chacune part de la traverse du traîneau, au pied de la pierre,
    /// passe sur l'épaule du premier haleur puis rejoint celle du suivant.
    /// </summary>
    private void DrawRopes(int s, float alpha, Vector2 sledge, bool flip, bool loaded, bool show)
    {
        var sl = _sim.Sledges;
        // Vers le haut de l'écran, l'attelage s'éloigne : la corde part de la traverse arrière du dessin, cachée par la pierre.
        bool away = sl.DirX[s] + sl.DirY[s] < 0;
        var bar = (away, loaded) switch
        {
            (false, false) => new Vector2(20, 8), (false, true) => new Vector2(22, 7),
            (true, false) => new Vector2(-24, -12), _ => new Vector2(-25, -14),
        };
        if (flip) bar.X = -bar.X;
        var across = Iso.ToScreen(-sl.DirY[s], sl.DirX[s]) * (sl.CrewSize == 1 ? 0f : 0.13f);
        for (int k = 0; k < sl.CrewSize; k++)
        {
            int i = sl.CrewOf(s, k);
            var rope = _ropes[s][k];
            rope.Visible = show && i >= 0 && _sim.Workers.State[i] == WorkerState.InTeam;
            if (!rope.Visible) continue;
            int ahead = k >= 2 ? sl.CrewOf(s, k - 2) : -1;
            bool chained = ahead >= 0 && _sim.Workers.State[ahead] == WorkerState.InTeam;
            var from = chained ? _workers.RopeShoulder(ahead, alpha) : sledge + bar + (k % 2 == 0 ? across : -across);
            var d = _workers.RopeShoulder(i, alpha) - from;
            float length = d.Length();
            rope.Position = from - _sledges[s].Position;
            rope.Rotation = d.Angle();
            // La torsade garde sa taille : on découpe la longueur voulue, on n'étire qu'au-delà de l'image.
            float cut = Mathf.Min(length, _rope.Size.X);
            rope.RegionRect = new Rect2(_rope.Position, cut, _rope.Size.Y);
            rope.Scale = new Vector2(cut > 0 ? length / cut : 1f, 1f);
            rope.ShowBehindParent = away;
        }
    }

    /// <summary>Traîneau à l'écran : écarté de ses voisins, et posé sur la pente de la rampe.</summary>
    private (Vector2 ground, float z) SledgeAt(int s, float alpha)
    {
        var sl = _sim.Sledges;
        var o = _workers.Crowd.SledgeOffset(s);
        float x = Mathf.Lerp(sl.PrevX[s], sl.X[s], alpha) + o.X, y = Mathf.Lerp(sl.PrevY[s], sl.Y[s], alpha) + o.Y;
        return (Iso.ToScreen(x, y), _sim.Site.RampSlope(x, y) ?? Mathf.Lerp(sl.PrevZ[s], sl.Z[s], alpha));
    }

    /// <summary>Point au sol (écran), hauteur et présence sur un traîneau d'un bloc.</summary>
    public (Vector2 ground, float z, bool onSledge) BlockScreen(int b, float alpha)
    {
        var blocks = _sim.Blocks;
        if (blocks.State[b] == BlockState.Hauling)
        {
            int s = blocks.Holder[b];
            return (SledgeAt(s, alpha).ground, SledgeAt(s, alpha).z, true);
        }
        var (x, y, z) = _sim.BlockPosition(b);
        return (Iso.ToScreen(x, y), z, false);
    }

    private Color BlockTint(int b)
    {
        var blocks = _sim.Blocks;
        var c = _materialTint[blocks.Material[b]];
        if (blocks.State[b] == BlockState.Positioning) return c.Lightened(0.08f * Mathf.Sin(Time.GetTicksMsec() / 200f));
        return c.Darkened((1f - blocks.Quality[b] / 255f) * 0.25f);
    }
}
