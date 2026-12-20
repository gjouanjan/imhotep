using Godot;
using Imhotep.Simulation.World;

namespace Imhotep.Game;

/// <summary>
/// Dessine les blocs posés par lots : un MultiMeshInstance2D par chunk de 8 × 8 blocs.
/// 15 000 blocs = quelques dizaines d'appels de dessin au lieu de 15 000.
/// Un chunk n'est reconstruit que lorsqu'un de ses blocs change d'état.
/// Chaque chunk est un nœud du parent trié en Y : les personnages passent devant ou derrière.
/// </summary>
public partial class BlockRenderer : Node
{
    private BlockStore _blocks = null!;
    private Node2D _ySortParent = null!;
    private readonly Dictionary<int, MultiMeshInstance2D> _chunks = new();
    private readonly List<int> _dirty = new();
    private ArrayMesh _quad = null!;
    private Texture2D _texture = null!;

    public int ChunkCount => _chunks.Count;
    public int LastRebuiltChunks { get; private set; }

    private static readonly Color[] StoneTint =
    {
        new("e8dcc0"), // calcaire
        new("fffaf0"), // calcaire fin de parement
        new("c98f7a"), // granit rose
    };

    public void Init(BlockStore blocks, Node2D ySortParent)
    {
        _blocks = blocks;
        _ySortParent = ySortParent;
        _texture = ArtFactory.Block();
        _quad = MakeQuad(Iso.BlockW, Iso.BlockSpriteH);

        foreach (int key in blocks.ChunkKeys)
        {
            var list = blocks.BlocksInChunk(key);
            // Position du nœud = point au sol le plus en avant du chunk (sert au tri en Y avec les personnages).
            float frontY = float.MinValue;
            foreach (int id in list) frontY = Mathf.Max(frontY, Iso.BlockGround(blocks.BX[id], blocks.BY[id]).Y + Iso.BlockTopH / 2f);
            var first = Iso.BlockGround(blocks.BX[list[0]], blocks.BY[list[0]]);

            var mm = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform2D,
                UseColors = true,
                Mesh = _quad,
                InstanceCount = list.Count,
                VisibleInstanceCount = 0,
            };
            var node = new MultiMeshInstance2D
            {
                Multimesh = mm,
                Texture = _texture,
                Position = new Vector2(first.X, frontY),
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
        if (!_blocks.TakeDirtyChunks(_dirty)) return;
        foreach (int key in _dirty)
        {
            if (!_chunks.TryGetValue(key, out var node)) continue;
            var mm = node.Multimesh;
            int n = 0;
            foreach (int id in _blocks.BlocksInChunk(key)) // déjà triés de l'arrière vers l'avant
            {
                if (_blocks.State[id] != BlockState.Placed) continue;
                var topLeft = Iso.BlockSpriteTopLeft(_blocks.BX[id], _blocks.BY[id], _blocks.Layer[id]) - node.Position;
                mm.SetInstanceTransform2D(n, new Transform2D(0f, topLeft));
                float q = _blocks.Quality[id] / 255f;
                mm.SetInstanceColor(n, StoneTint[(int)_blocks.Stone[id]].Darkened((1f - q) * 0.25f));
                n++;
            }
            mm.VisibleInstanceCount = n;
            LastRebuiltChunks++;
        }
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
