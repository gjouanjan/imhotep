using Godot;
using Imhotep.Simulation.Agents;

namespace Imhotep.Game;

/// <summary>
/// Texture unique de tout ce qui bouge : ouvriers (un bloc de lignes par métier), traîneau, bloc et corde.
/// Des sprites qui partagent la même texture sont dessinés en un seul appel, même entremêlés par le tri en Y.
/// </summary>
public static class EntityAtlas
{
    private static readonly int RoleCount = Enum.GetValues<Role>().Length;
    private static readonly int WorkerH = ArtFactory.WorkerFrameH * ArtFactory.WorkerRows * RoleCount;
    /// <summary>Lignes de 48 px : celles des ouvriers, plus deux pour les objets.</summary>
    public static readonly int Rows = ArtFactory.WorkerRows * RoleCount + 2;

    public static readonly Rect2 SledgeRegion = new(0, WorkerH, 64, 40);
    public static readonly Rect2 BlockRegion = new(64, WorkerH, Iso.BlockW, Iso.BlockSpriteH);
    /// <summary>Un pixel blanc, étiré et teinté pour tracer les cordes.</summary>
    public static readonly Rect2 PixelRegion = new(137, WorkerH + 5, 1, 1);

    public static ImageTexture Build()
    {
        int w = ArtFactory.WorkerFrameW * ArtFactory.WorkerFrames, h = ArtFactory.WorkerFrameH * ArtFactory.WorkerRows;
        var atlas = Image.CreateEmpty(w, Rows * ArtFactory.WorkerFrameH, false, Image.Format.Rgba8);
        foreach (var r in Enum.GetValues<Role>())
            atlas.BlitRect(SheetFor(r).GetImage(), new Rect2I(0, 0, w, h), new Vector2I(0, (int)r * h));
        atlas.BlitRect(ArtFactory.Sledge().GetImage(), new Rect2I(0, 0, 64, 40), (Vector2I)SledgeRegion.Position);
        atlas.BlitRect(ArtFactory.Block().GetImage(), new Rect2I(0, 0, Iso.BlockW, Iso.BlockSpriteH), (Vector2I)BlockRegion.Position);
        atlas.FillRect(new Rect2I(132, WorkerH, 11, 11), Colors.White);
        return ImageTexture.CreateFromImage(atlas);
    }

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
}
