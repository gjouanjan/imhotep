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
    private Sprite2D[] _trial = Array.Empty<Sprite2D>();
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
    private static Vector2 BlockOffset => new(-Iso.BlockW / 2f, -(Iso.BlockTopH / 2f + Iso.BlockLayerH));

    public int SelectedBlock { get; set; } = -1;
    public bool Underground { get; set; }

    public void Init(Simulation.Simulation sim, WorkerRenderer workers, Node2D ySortParent)
    {
        _sim = sim;
        _workers = workers;
        _ySort = ySortParent;
        // La pierre dessinée est déjà ocre : on réchauffe le calcaire local et on éclaircit celui de Tourah.
        _materialTint = sim.Plan.MaterialKeys.Select(k => k.StartsWith("granit") ? new Color(1f, 0.74f, 0.66f) : sim.Plan.Definition.Materials[k].Tint is { } t ? new Color(t) : sim.Plan.Definition.Materials[k].Origin == "bateau" ? new Color(1.07f, 1.07f, 1.06f) : new Color(0.97f, 0.91f, 0.82f)).ToArray();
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
                rope.Scale = Vector2.One;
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
        _boat.Scale = Vector2.One * Scenery.SizeOf("boat_barge_stone_se");
        _ySort.AddChild(_boat);

        // Fronts de carrière : le tracé, les tranchées, les coins de bois puis le trou laissé par le bloc.
        _pits = sim.Site.QuarrySlots.Select(q => SpriteBank.NewSprite("quarry_1x1_extract01", Iso.ToScreen(q.X, q.Y))).ToArray();
        foreach (var p in _pits) { p.UseParentMaterial = false; p.ZIndex = -5; if (sim.Config.Monument.Id == "pyramide_rouge") p.SelfModulate = new Color("f5b894"); AddChild(p); }

        // Aire d'essai : traîneau chargé, levier, gravats et contremaître, le temps d'un essai.
        if (sim.Skills != null)
        {
            var (tx, ty) = sim.TrialGround;
            (string name, float x, float y)[] set = { ("sledge_block", 0, 0), ("stock_rubble_1x1_lvl2", -1.6f, 0.9f), ("stock_rope_1x1_lvl2", 0.9f, -1.5f), ("tool_water_jar", 1.4f, 1.3f), ("contremaitre_order_s_0", 1.9f, 0.1f) };
            _trial = set.Select(p => SpriteBank.NewSprite(p.name, Iso.ToScreen(tx + p.x, ty + p.y))).ToArray();
            foreach (var p in _trial) { p.Visible = false; _ySort.AddChild(p); }
        }

        _selection = new Sprite2D
        {
            Texture = SpriteBank.Mipmapped("blocs"), Centered = false, ZIndex = 100, Visible = false, RegionEnabled = true,
            RegionRect = new Rect2(BlockArt.Selection % BlockArt.Columns * BlockArt.Pitch + 1, BlockArt.Selection / BlockArt.Columns * BlockArt.Pitch + 1, Iso.BlockW, Iso.BlockSpriteH),
        };
        AddChild(_selection);
    }

    /// <summary>Voir <see cref="WorkerRenderer.Hidden"/>.</summary>
    public Func<float, float, float, bool>? Hidden { get; set; }

    /// <summary>Matériau des fronts de carrière, qui ne sont pas triés avec le reste (vue en coupe).</summary>
    public Material? GroundMaterial { set { foreach (var p in _pits) p.Material = value; } }

    private static Vector2 Lerp(float px, float py, float x, float y, float a) => Iso.ToScreen(Mathf.Lerp(px, x, a), Mathf.Lerp(py, y, a));

    public void UpdateSprites(float alpha, Rect2 visibleWorldRect, float zoom)
    {
        var cull = visibleWorldRect.Grow(96);
        var sl = _sim.Sledges;
        bool surface = !Underground;
        bool showRopes = zoom * Iso.Figure >= (Iso.Figure < 1f ? 0.18f : 0.35f); // en vue éloignée, une corde fait moins d'un pixel

        // Traîneaux et cordes.
        for (int s = 0; s < sl.Count; s++)
        {
            var sp = _sledges[s];
            var (ground, z) = SledgeAt(s, alpha);
            bool vis = surface && cull.HasPoint(ground - new Vector2(0, z * Iso.BlockLayerH)) && !(Hidden != null && Hidden(sl.X[s], sl.Y[s], z));
            sp.Visible = vis;
            if (!vis) continue;
            sp.Position = ground + new Vector2(0, z * WorkerRenderer.SortPerLayer);
            // Le traîneau n'est dessiné que dans l'axe x de la grille : l'axe y est son miroir.
            bool flip = Mathf.Abs(sl.DirY[s]) > Mathf.Abs(sl.DirX[s]);
            int b = sl.Block[s];
            bool loaded = b >= 0 && _sim.OnSledge(b);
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
                if (_sim.OnSledge(b) || _sim.Blocks.State[b] == BlockState.Quarrying) continue;
                var (ground, z, _) = BlockScreen(b, alpha);
                if (!cull.HasPoint(ground - new Vector2(0, z * Iso.BlockLayerH)) || Hidden != null && Iso.ToGrid(ground) is var at && Hidden(at.X, at.Y, z)) continue;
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
            bool north = _sim.Config.Monument.BoatsFrom == "sud";
            _boat.Position = Lerp(site.PrevBoatX, site.PrevBoatY, site.BoatX, site.BoatY, alpha);
            // Chargé et cap au nord : l'image nord-est. Cap au sud : l'image sud-est en miroir. À vide, la coque est la même par les deux bouts.
            _boat.Position += new Vector2(0, 2f * Mathf.Sin(Time.GetTicksMsec() / 700f));
            SpriteBank.Show(_boat, SpriteBank.Get(site.BoatLoad == 0 ? "boat_barge_empty_se" : north ? "boat_barge_stone_ne" : "boat_barge_stone_se"), site.BoatLoad == 0 || !north);
        }

        for (int k = 0; k < _pits.Length; k++)
        {
            _pits[k].Visible = surface;
            int b = site.QuarrySlotBlock[k];
            int step = b < 0 ? 1 : _sim.Blocks.State[b] != BlockState.Quarrying ? 4 : _sim.Blocks.Progress[b] < 0.3f ? 2 : 3;
            if (surface) SpriteBank.Show(_pits[k], SpriteBank.Get($"quarry_1x1_extract0{step}"));
        }

        if (_trial.Length > 0)
        {
            bool on = surface && _sim.Skills is { Trial: >= 0 };
            foreach (var p in _trial) p.Visible = on;
            var order = SpriteBank.Frames("contremaitre_order_s");
            if (on) SpriteBank.Show(_trial[^1], order[(int)(_sim.GameSeconds * 5) % order.Length]);
        }

        // Bloc sélectionné.
        _selection.Visible = surface && SelectedBlock >= 0;
        if (_selection.Visible)
        {
            var (ground, z, onSledge) = BlockScreen(SelectedBlock, alpha);
            // Une pierre en chemin est à la taille des hommes ; posée, elle fait partie du bloc entier.
            float size = _sim.Blocks.State[SelectedBlock] is BlockState.Placed or BlockState.Finished ? 1f : Iso.Figure;
            _selection.Scale = Vector2.One * size;
            _selection.Position = ground + (BlockOffset - new Vector2(0, onSledge ? 9f : 0f)) * size - new Vector2(0, z * Iso.BlockLayerH);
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
        bar *= Iso.Figure;
        var across = Iso.ToScreen(-sl.DirY[s], sl.DirX[s]) * (sl.CrewSize == 1 ? 0f : 0.13f * Iso.Figure);
        bool taut = _sim.Assembled(s); // la corde est posée tant que l'équipe n'a pas repris sa place
        for (int k = 0; k < sl.CrewSize; k++)
        {
            int i = sl.CrewOf(s, k);
            var rope = _ropes[s][k];
            rope.Visible = show && taut && i >= 0 && _sim.Workers.State[i] == WorkerState.InTeam;
            if (!rope.Visible) continue;
            int ahead = k >= 2 ? sl.CrewOf(s, k - 2) : -1;
            bool chained = ahead >= 0 && _sim.Workers.State[ahead] == WorkerState.InTeam;
            var from = chained ? _workers.RopeShoulder(ahead, alpha) : sledge + bar + (k % 2 == 0 ? across : -across);
            var d = _workers.RopeShoulder(i, alpha) - from;
            float length = d.Length() / Iso.Figure; // la corde hérite de la taille du traîneau
            rope.Position = (from - _sledges[s].Position) / Iso.Figure;
            rope.Rotation = d.Angle();
            // La torsade garde sa taille : on découpe la longueur voulue, on n'étire qu'au-delà de l'image.
            float cut = Mathf.Min(length, _rope.Size.X);
            rope.RegionRect = new Rect2(_rope.Position, cut, _rope.Size.Y);
            rope.Scale = new Vector2(cut > 0 ? length / cut : 1f, 1f);
            rope.ShowBehindParent = away;
        }
    }

    /// <summary>Traîneau à l'écran : posé sur la pente de la rampe.</summary>
    private (Vector2 ground, float z) SledgeAt(int s, float alpha)
    {
        var sl = _sim.Sledges;
        float x = Mathf.Lerp(sl.PrevX[s], sl.X[s], alpha), y = Mathf.Lerp(sl.PrevY[s], sl.Y[s], alpha);
        return (Iso.ToScreen(x, y), _sim.Site.RampSlope(x, y) ?? Mathf.Lerp(sl.PrevZ[s], sl.Z[s], alpha));
    }

    /// <summary>Point au sol (écran), hauteur et présence sur un traîneau d'un bloc.</summary>
    public (Vector2 ground, float z, bool onSledge) BlockScreen(int b, float alpha)
    {
        var blocks = _sim.Blocks;
        if (_sim.OnSledge(b))
        {
            int s = blocks.Holder[b];
            return (SledgeAt(s, alpha).ground, SledgeAt(s, alpha).z, true);
        }
        var (x, y, z) = _sim.BlockPosition(b);
        if (_sim.IsPushed(b))
        {
            x = Mathf.Lerp(blocks.PrevMX[b], x, alpha); y = Mathf.Lerp(blocks.PrevMY[b], y, alpha);
            z = _sim.Site.RampSlope(x, y) ?? z;
        }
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
