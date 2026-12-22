using Godot;
using Imhotep.Simulation.Construction;
using Imhotep.Simulation.Monuments;
using Imhotep.Simulation.World;

namespace Imhotep.Game;

/// <summary>
/// Dessine les blocs posés ET la rampe par lots : un MultiMeshInstance2D par chunk de 4 × 4 cases bloc.
/// Blocs et gravats de la rampe partagent les mêmes chunks, triés ensemble par l'algorithme du peintre
/// (x + y + assise), pour que la rampe s'appuie correctement sur les gradins.
/// Un chunk n'est reconstruit que lorsqu'un de ses blocs change d'état ou que la rampe bouge.
/// Chaque chunk est un nœud du parent trié en Y : les personnages passent devant ou derrière.
/// </summary>
public partial class BlockRenderer : Node
{
    private BlockStore _blocks = null!;
    private ConstructionSite _site = null!;
    private Node2D _ySortParent = null!;
    private readonly Dictionary<int, MultiMeshInstance2D> _chunks = new();
    private readonly HashSet<int> _rampChunks = new();
    private readonly List<int> _dirty = new();
    private readonly List<(int depth, int layer, Vector2 pos, Color color)> _voxels = new();
    private int _rampVersion = -1;
    private ArrayMesh _quad = null!;
    private Texture2D _texture = null!;
    private Color[] _materialTint = Array.Empty<Color>();
    private static readonly Color RampColor = new("b39467");

    public int ChunkCount => _chunks.Count;
    public int LastRebuiltChunks { get; private set; }

    public void Init(BlockStore blocks, ConstructionSite site, MonumentPlan plan, Node2D ySortParent)
    {
        _blocks = blocks;
        _site = site;
        _ySortParent = ySortParent;
        _texture = ArtFactory.Block();
        _quad = MakeQuad(Iso.BlockW, Iso.BlockSpriteH);
        _materialTint = plan.MaterialKeys.Select(k => Color.FromHtml(plan.Definition.Materials[k].Color)).ToArray();

        var keys = new HashSet<int>(blocks.ChunkKeys);
        for (int x = site.RampMinX; x <= site.RampMaxX; x++)
            for (int y = site.BandY0; y < site.BandY0 + site.BandWidth; y++)
            {
                int k = BlockStore.ChunkKey(x, y);
                keys.Add(k);
                _rampChunks.Add(k);
            }
        foreach (int key in keys.OrderBy(k => k))
        {
            var (cx, cy) = BlockStore.ChunkCoords(key);
            int s = BlockStore.ChunkSizeBlocks;
            // Position du nœud = point au sol le plus en avant du chunk (tri en Y avec les personnages).
            var front = Iso.BlockGround(cx * s + s - 1, cy * s + s - 1);
            var mm = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform2D,
                UseColors = true,
                Mesh = _quad,
                InstanceCount = 0,
            };
            var node = new MultiMeshInstance2D
            {
                Multimesh = mm,
                Texture = _texture,
                Position = new Vector2(front.X, front.Y + Iso.BlockTopH / 2f),
                Name = $"Chunk_{key}",
            };
            _chunks[key] = node;
            _ySortParent.AddChild(node);
        }
        blocks.MarkAllDirty();
        Refresh();
    }

    /// <summary>Reconstruit les chunks modifiés. À appeler une fois par image.</summary>
    public void Refresh()
    {
        LastRebuiltChunks = 0;
        _blocks.TakeDirtyChunks(_dirty);
        if (_site.RampVersion != _rampVersion)
        {
            _rampVersion = _site.RampVersion;
            foreach (int k in _rampChunks) if (!_dirty.Contains(k)) _dirty.Add(k);
        }
        foreach (int key in _dirty) Rebuild(key);
    }

    private void Rebuild(int key)
    {
        if (!_chunks.TryGetValue(key, out var node)) return;
        _voxels.Clear();
        foreach (int id in _blocks.BlocksInChunk(key))
        {
            if (!_blocks.IsInMonument(id)) continue;
            float q = _blocks.Quality[id] / 255f;
            var tint = _materialTint[_blocks.Material[id]].Darkened((1f - q) * 0.25f);
            // Parement encore brut : légèrement plus sombre tant qu'il n'est pas dressé.
            if (_blocks.Casing[id] && _blocks.State[id] != BlockState.Finished) tint = tint.Darkened(0.12f);
            int bx = _blocks.BX[id], by = _blocks.BY[id], layer = _blocks.Layer[id];
            _voxels.Add((bx + by + layer, layer, Iso.BlockSpriteTopLeft(bx, by, layer), tint));
        }
        if (_rampChunks.Contains(key))
        {
            var (cx, cy) = BlockStore.ChunkCoords(key);
            int s = BlockStore.ChunkSizeBlocks;
            for (int bx = cx * s; bx < cx * s + s; bx++)
            {
                int c = bx - _site.RampMinX;
                if (c < 0 || c >= _site.RampColumns) continue;
                for (int by = cy * s; by < cy * s + s; by++)
                {
                    if (by < _site.BandY0 || by >= _site.BandY0 + _site.BandWidth) continue;
                    for (int layer = _site.RampBase[c]; layer < _site.RampTop[c]; layer++)
                    {
                        float n = ((bx * 73 + by * 151 + layer * 31) % 17) / 17f;
                        _voxels.Add((bx + by + layer, layer, Iso.BlockSpriteTopLeft(bx, by, layer), RampColor.Darkened(n * 0.12f)));
                    }
                }
            }
        }
        _voxels.Sort((a, b) => a.depth != b.depth ? a.depth.CompareTo(b.depth) : a.layer.CompareTo(b.layer));

        var mm = node.Multimesh;
        if (mm.InstanceCount < _voxels.Count) mm.InstanceCount = Math.Max(_voxels.Count, 16);
        for (int n = 0; n < _voxels.Count; n++)
        {
            mm.SetInstanceTransform2D(n, new Transform2D(0f, _voxels[n].pos - node.Position));
            mm.SetInstanceColor(n, _voxels[n].color);
        }
        mm.VisibleInstanceCount = _voxels.Count;
        LastRebuiltChunks++;
    }

    public void SetVisible(bool visible)
    {
        foreach (var node in _chunks.Values) node.Visible = visible;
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
