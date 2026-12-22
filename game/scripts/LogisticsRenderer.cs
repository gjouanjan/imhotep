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
    private Texture2D _atlas = null!;
    private Color[] _materialTint = Array.Empty<Color>();
    private readonly List<Sprite2D> _blockPool = new();
    private Sprite2D[] _sledges = Array.Empty<Sprite2D>();
    private Sprite2D[][] _ropes = Array.Empty<Sprite2D[]>();
    private Sprite2D _boat = null!;
    private readonly List<Sprite2D> _boatCargo = new();
    private Sprite2D _selection = null!;
    private static readonly Vector2 BlockOffset = new(-Iso.BlockW / 2f, -(Iso.BlockTopH / 2f + Iso.BlockLayerH));

    public int SelectedBlock { get; set; } = -1;
    public bool Underground { get; set; }

    public void Init(Simulation.Simulation sim, WorkerRenderer workers, Texture2D atlas, Node2D ySortParent)
    {
        _sim = sim;
        _workers = workers;
        _ySort = ySortParent;
        _atlas = atlas;
        _materialTint = sim.Plan.MaterialKeys.Select(k => Color.FromHtml(sim.Plan.Definition.Materials[k].Color)).ToArray();

        var sl = sim.Sledges;
        _sledges = new Sprite2D[sl.Count];
        _ropes = new Sprite2D[sl.Count][];
        for (int s = 0; s < sl.Count; s++)
        {
            var sp = new Sprite2D { Texture = _atlas, RegionEnabled = true, RegionRect = EntityAtlas.SledgeRegion, Centered = false, Offset = new Vector2(-32, -28) };
            _ropes[s] = new Sprite2D[sl.CrewSize];
            for (int k = 0; k < sl.CrewSize; k++)
            {
                var rope = new Sprite2D { Texture = _atlas, RegionEnabled = true, RegionRect = EntityAtlas.PixelRegion,
                    Centered = false, SelfModulate = new Color("6e5532"), Visible = false };
                sp.AddChild(rope);
                _ropes[s][k] = rope;
            }
            _sledges[s] = sp;
            _ySort.AddChild(sp);
        }

        _boat = new Sprite2D { Texture = ArtFactory.Boat(), Centered = false, Offset = new Vector2(-80, -92), Visible = false };
        for (int k = 0; k < 6; k++)
        {
            var c = new Sprite2D { Texture = _atlas, RegionEnabled = true, RegionRect = EntityAtlas.BlockRegion, Centered = false, Scale = new Vector2(0.45f, 0.45f), Visible = false,
                Position = new Vector2(-44 + (k % 3) * 30, -36 + (k / 3) * 8), Modulate = new Color("f4ecd8") };
            _boat.AddChild(c);
            _boatCargo.Add(c);
        }
        _ySort.AddChild(_boat);

        _selection = new Sprite2D { Texture = ArtFactory.BlockOutline(), Centered = false, ZIndex = 100, Visible = false };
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
            var ground = Lerp(sl.PrevX[s], sl.PrevY[s], sl.X[s], sl.Y[s], alpha);
            float z = Mathf.Lerp(sl.PrevZ[s], sl.Z[s], alpha);
            bool vis = surface && cull.HasPoint(ground);
            sp.Visible = vis;
            if (!vis) continue;
            sp.Position = ground + new Vector2(0, z * WorkerRenderer.SortPerLayer);
            sp.Offset = new Vector2(-32, -28) - new Vector2(0, z * (Iso.BlockLayerH + WorkerRenderer.SortPerLayer));
            var front = ground - new Vector2(0, z * Iso.BlockLayerH + 8) - sp.Position;
            for (int k = 0; k < sl.CrewSize; k++)
            {
                int i = sl.CrewOf(s, k);
                var rope = _ropes[s][k];
                bool show = showRopes && i >= 0 && _sim.Workers.State[i] == WorkerState.InTeam;
                rope.Visible = show;
                if (!show) continue;
                var (cg, cz) = _workers.Interpolated(i, alpha);
                var hands = cg - new Vector2(0, cz * Iso.BlockLayerH + 24) - sp.Position;
                var d = hands - front;
                rope.Position = front;
                rope.Rotation = d.Angle();
                rope.Scale = new Vector2(d.Length(), 1.5f);
            }
        }

        // Blocs en circulation.
        int n = 0;
        if (surface)
            foreach (int b in _sim.LooseBlocks)
            {
                var (ground, z, onSledge) = BlockScreen(b, alpha);
                if (!cull.HasPoint(ground)) continue;
                if (n == _blockPool.Count)
                {
                    var spr = new Sprite2D { Texture = _atlas, RegionEnabled = true, RegionRect = EntityAtlas.BlockRegion, Centered = false };
                    _blockPool.Add(spr);
                    _ySort.AddChild(spr);
                }
                var p = _blockPool[n++];
                p.Visible = true;
                float sortZ = z + (onSledge ? 0.2f : 0f);
                p.Position = ground + new Vector2(0, sortZ * WorkerRenderer.SortPerLayer);
                float raise = onSledge ? 9f : 0f;
                p.Offset = BlockOffset - new Vector2(0, z * Iso.BlockLayerH + raise) - (p.Position - ground);
                p.Modulate = BlockTint(b);
                p.Scale = Vector2.One;
            }
        for (int k = n; k < _blockPool.Count; k++) if (_blockPool[k].Visible) _blockPool[k].Visible = false;

        // Bateau de Tourah.
        var site = _sim.Site;
        bool boatVis = surface && site.Boat != BoatState.Away;
        _boat.Visible = boatVis;
        if (boatVis)
        {
            _boat.Position = Lerp(site.PrevBoatX, site.PrevBoatY, site.BoatX, site.BoatY, alpha);
            int cargo = site.BoatCargo.Count;
            for (int k = 0; k < _boatCargo.Count; k++) _boatCargo[k].Visible = k < (cargo + 1) / 2;
        }

        // Bloc sélectionné.
        _selection.Visible = surface && SelectedBlock >= 0;
        if (_selection.Visible)
        {
            var (ground, z, onSledge) = BlockScreen(SelectedBlock, alpha);
            _selection.Position = ground + BlockOffset - new Vector2(0, z * Iso.BlockLayerH + (onSledge ? 9f : 0f));
        }
    }

    /// <summary>Point au sol (écran), hauteur et présence sur un traîneau d'un bloc.</summary>
    public (Vector2 ground, float z, bool onSledge) BlockScreen(int b, float alpha)
    {
        var blocks = _sim.Blocks;
        if (blocks.State[b] == BlockState.Hauling)
        {
            int s = blocks.Holder[b];
            var sl = _sim.Sledges;
            return (Lerp(sl.PrevX[s], sl.PrevY[s], sl.X[s], sl.Y[s], alpha), Mathf.Lerp(sl.PrevZ[s], sl.Z[s], alpha), true);
        }
        var (x, y, z) = _sim.BlockPosition(b);
        return (Iso.ToScreen(x, y), z, false);
    }

    private Color BlockTint(int b)
    {
        var blocks = _sim.Blocks;
        var c = _materialTint[blocks.Material[b]];
        if (blocks.State[b] == BlockState.Quarrying)
            return c.Darkened(0.35f - 0.25f * blocks.Progress[b]) with { A = 0.55f + 0.45f * blocks.Progress[b] };
        if (blocks.State[b] == BlockState.Positioning) return c.Lightened(0.08f * Mathf.Sin(Time.GetTicksMsec() / 200f));
        return c.Darkened((1f - blocks.Quality[b] / 255f) * 0.25f);
    }
}
