using Godot;
using Imhotep.Simulation.Construction;
using Imhotep.Simulation.Monuments;
using Imhotep.Simulation.World;

namespace Imhotep.Game;

/// <summary>
/// Dessine les blocs posés ET la rampe par lots : un MultiMeshInstance2D par tranche de profondeur
/// (même x + y + assise). Le tri est exact : la rampe s'appuie sur les gradins et les personnages
/// s'intercalent entre les tranches, devant ou derrière chaque bloc.
/// Une tranche n'est reconstruite que lorsqu'un de ses blocs change d'état ou que la rampe bouge.
/// Un bloc dont les trois faces visibles sont couvertes par ses voisins n'est pas dessiné.
/// </summary>
public partial class BlockRenderer : Node
{
    private BlockStore _blocks = null!;
    private ConstructionSite _site = null!;
    private MonumentPlan _plan = null!;
    private Node2D _ySortParent = null!;
    private readonly Dictionary<int, MultiMeshInstance2D> _slices = new();
    private readonly Dictionary<int, List<(Vector2 pos, Color color)>> _ramp = new();
    private readonly List<int> _dirty = new();
    private readonly HashSet<int> _toRebuild = new();
    private readonly List<(Vector2 pos, Color color)> _voxels = new();
    private int _rampVersion = -1;
    private ArrayMesh _quad = null!;
    private Texture2D _texture = null!;
    private Color[] _materialTint = Array.Empty<Color>();
    private static readonly Color RampColor = new("b39467");

    public int SliceCount => _slices.Count;
    public int LastRebuiltSlices { get; private set; }
    /// <summary>Blocs et tronçons de rampe réellement dessinés (les blocs enfouis sont exclus).</summary>
    public int DrawnVoxels => _slices.Values.Sum(s => s.Multimesh.VisibleInstanceCount);

    public void Init(BlockStore blocks, ConstructionSite site, MonumentPlan plan, Node2D ySortParent)
    {
        _blocks = blocks;
        _site = site;
        _plan = plan;
        _ySortParent = ySortParent;
        _texture = ArtFactory.Block();
        _quad = MakeQuad(Iso.BlockW, Iso.BlockSpriteH);
        _materialTint = plan.MaterialKeys.Select(k => Color.FromHtml(plan.Definition.Materials[k].Color)).ToArray();
        blocks.MarkAllDirty();
        Refresh();
    }

    /// <summary>Reconstruit les tranches modifiées. À appeler une fois par image.</summary>
    public void Refresh()
    {
        LastRebuiltSlices = 0;
        _blocks.TakeDirtySlices(_dirty);
        if (_site.RampVersion != _rampVersion)
        {
            _rampVersion = _site.RampVersion;
            RebuildRamp();
            _dirty.AddRange(_ramp.Keys);
        }
        if (_dirty.Count == 0) return;
        // Un bloc posé peut en enfouir d'autres, toujours dans la tranche juste derrière la sienne.
        _toRebuild.Clear();
        foreach (int key in _dirty) { _toRebuild.Add(key); _toRebuild.Add(key - 1); }
        foreach (int key in _toRebuild) Rebuild(key);
    }

    private bool IsSolid(int bx, int by, int layer)
    {
        int c = bx - _site.RampMinX;
        if (c >= 0 && c < _site.RampColumns && by >= _site.BandY0 && by < _site.BandY0 + _site.BandWidth
            && layer >= _site.RampBase[c] && layer < _site.RampTop[c]) return true;
        if (layer >= _plan.Courses.Count) return false;
        int id = _plan.BlockIdAt(bx, by, layer);
        return id >= 0 && _blocks.IsInMonument(id);
    }

    /// <summary>Vrai si le dessus et les deux faces tournées vers la caméra sont couverts.</summary>
    private bool IsBuried(int bx, int by, int layer) =>
        IsSolid(bx + 1, by, layer) && IsSolid(bx, by + 1, layer) && IsSolid(bx, by, layer + 1);

    private void RebuildRamp()
    {
        foreach (var l in _ramp.Values) l.Clear(); // on garde les clés : une tranche vidée doit être redessinée
        for (int c = 0; c < _site.RampColumns; c++)
        {
            int bx = _site.RampMinX + c;
            for (int by = _site.BandY0; by < _site.BandY0 + _site.BandWidth; by++)
                for (int layer = _site.RampBase[c]; layer < _site.RampTop[c]; layer++)
                {
                    int key = BlockStore.SliceKey(bx, by, layer);
                    if (!_ramp.TryGetValue(key, out var list)) _ramp[key] = list = new();
                    if (IsBuried(bx, by, layer)) continue;
                    float n = ((bx * 73 + by * 151 + layer * 31) % 17) / 17f;
                    list.Add((Iso.BlockSpriteTopLeft(bx, by, layer), RampColor.Darkened(n * 0.12f)));
                }
        }
    }

    private MultiMeshInstance2D NodeFor(int key)
    {
        if (_slices.TryGetValue(key, out var node)) return node;
        node = new MultiMeshInstance2D
        {
            Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform2D, UseColors = true, Mesh = _quad },
            Texture = _texture,
            // Même clé de tri que les personnages : (x + y + hauteur) × 16 px, au centre du bloc.
            Position = new Vector2(0, (key + 1) * Iso.BlockTopH / 2f),
            Name = $"Tranche_{key}",
            Visible = _visible,
        };
        _slices[key] = node;
        _ySortParent.AddChild(node);
        return node;
    }

    private void Rebuild(int key)
    {
        _voxels.Clear();
        foreach (int id in _blocks.BlocksInSlice(key))
        {
            if (!_blocks.IsInMonument(id) || IsBuried(_blocks.BX[id], _blocks.BY[id], _blocks.Layer[id])) continue;
            float q = _blocks.Quality[id] / 255f;
            var tint = _materialTint[_blocks.Material[id]].Darkened((1f - q) * 0.25f);
            // Parement encore brut : légèrement plus sombre tant qu'il n'est pas dressé.
            if (_blocks.Casing[id] && _blocks.State[id] != BlockState.Finished) tint = tint.Darkened(0.12f);
            _voxels.Add((Iso.BlockSpriteTopLeft(_blocks.BX[id], _blocks.BY[id], _blocks.Layer[id]), tint));
        }
        if (_ramp.TryGetValue(key, out var ramp)) _voxels.AddRange(ramp);
        if (_voxels.Count == 0 && !_slices.ContainsKey(key)) return;

        var node = NodeFor(key);
        var mm = node.Multimesh;
        if (mm.InstanceCount < _voxels.Count) mm.InstanceCount = Math.Max(_voxels.Count, _blocks.BlocksInSlice(key).Count);
        for (int n = 0; n < _voxels.Count; n++)
        {
            mm.SetInstanceTransform2D(n, new Transform2D(0f, _voxels[n].pos - node.Position));
            mm.SetInstanceColor(n, _voxels[n].color);
        }
        mm.VisibleInstanceCount = _voxels.Count;
        node.Visible = _visible && _voxels.Count > 0;
        LastRebuiltSlices++;
    }

    private bool _visible = true;

    public void SetVisible(bool visible)
    {
        _visible = visible;
        foreach (var node in _slices.Values) node.Visible = visible && node.Multimesh.VisibleInstanceCount > 0;
    }

    private static ArrayMesh MakeQuad(float w, float h)
    {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = new[] { new Vector2(0, 0), new Vector2(w, 0), new Vector2(w, h), new Vector2(0, h) };
        arrays[(int)Mesh.ArrayType.TexUV] = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
        arrays[(int)Mesh.ArrayType.Index] = new[] { 0, 1, 2, 0, 2, 3 };
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
