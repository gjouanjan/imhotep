using Godot;

namespace Imhotep.Game;

/// <summary>
/// Décor immobile dessiné par bandes : un seul nœud pour tous les arbres et maisons d'une même profondeur, au lieu d'un nœud chacun.
/// Des milliers de dessins ne coûtent ainsi que quelques centaines de nœuds, triés en profondeur avec les ouvriers.
/// </summary>
public partial class ScenicBatch : Node2D
{
    /// <summary>Profondeur d'une bande : 16 px, soit environ deux mètres et demi au sol.</summary>
    private const float Band = 16, Chunk = 768;

    private readonly record struct Item(Vector2 At, Rect2 Region, Vector2 Offset, float Scale, bool Flip);
    private readonly Dictionary<(int, int), List<Item>> _items = new();
    public int Count { get; private set; }

    public ScenicBatch()
    {
        YSortEnabled = true;
        UseParentMaterial = true;
    }

    public void Add(string name, Vector2 at, float scale, bool flip)
    {
        var c = SpriteBank.Get(name);
        var key = (Mathf.FloorToInt(at.Y / Band), Mathf.FloorToInt(at.X / Chunk));
        if (!_items.TryGetValue(key, out var list)) _items[key] = list = new();
        list.Add(new(at, c.Region, new Vector2(flip ? c.Anchor.X - c.Region.Size.X : -c.Anchor.X, -c.Anchor.Y), scale, flip));
        Count++;
    }

    /// <summary>À appeler une fois tout le décor posé.</summary>
    public void Build()
    {
        foreach (var ((row, _), list) in _items)
        {
            Loading.Pulse();
            list.Sort((a, b) => a.At.Y.CompareTo(b.At.Y));
            AddChild(new Strip { Position = new Vector2(list[0].At.X, (row + 0.5f) * Band), Items = list, UseParentMaterial = true });
        }
        _items.Clear();
    }

    private partial class Strip : Node2D
    {
        public List<Item> Items = null!;

        public override void _Draw()
        {
            var atlas = SpriteBank.Atlas;
            foreach (var i in Items)
            {
                var size = i.Region.Size * i.Scale;
                // Une largeur négative retourne le dessin sans déplacer son coin.
                DrawTextureRectRegion(atlas, new Rect2(i.At - Position + i.Offset * i.Scale, i.Flip ? new Vector2(-size.X, size.Y) : size), i.Region);
            }
        }
    }
}
