using Godot;
using Imhotep.Simulation;
using Imhotep.Simulation.World;

namespace Imhotep.Game;

/// <summary>
/// Sol en TileMapLayer isométrique (tuile 128 × 64) : un calque par niveau (surface, souterrain).
/// Le calque souterrain est mis à jour quand la galerie avance.
/// </summary>
public partial class GroundRenderer : Node2D
{
    public TileMapLayer SurfaceLayer { get; private set; } = null!;
    public TileMapLayer UndergroundLayer { get; private set; } = null!;
    private Simulation.Simulation _sim = null!;
    private int _undergroundVersion = -1;

    public void Init(Simulation.Simulation sim)
    {
        _sim = sim;
        var tileSet = new TileSet
        {
            TileShape = TileSet.TileShapeEnum.Isometric,
            TileLayout = TileSet.TileLayoutEnum.DiamondDown,
            TileSize = new Vector2I(Iso.TileW, Iso.TileH),
        };
        var source = new TileSetAtlasSource
        {
            Texture = ArtFactory.GroundAtlas(),
            TextureRegionSize = new Vector2I(Iso.TileW, Iso.TileH),
        };
        for (int i = 0; i < ArtFactory.GroundTileCount; i++) source.CreateTile(new Vector2I(i, 0));
        tileSet.AddSource(source, 0);

        SurfaceLayer = new TileMapLayer { TileSet = tileSet, Name = "Surface" };
        UndergroundLayer = new TileMapLayer { TileSet = tileSet, Name = "Souterrain", Visible = false };
        AddChild(SurfaceLayer);
        AddChild(UndergroundLayer);

        // Aligne la TileMapLayer sur notre projection (centre de la case (0,0) = Iso.ToScreen(0.5, 0.5)).
        Vector2 offset = Iso.ToScreen(0.5f, 0.5f) - SurfaceLayer.MapToLocal(Vector2I.Zero);
        SurfaceLayer.Position = offset;
        UndergroundLayer.Position = offset;
        Vector2 ax = SurfaceLayer.MapToLocal(new Vector2I(1, 0)) - SurfaceLayer.MapToLocal(Vector2I.Zero);
        Vector2 ay = SurfaceLayer.MapToLocal(new Vector2I(0, 1)) - SurfaceLayer.MapToLocal(Vector2I.Zero);
        if (!ax.IsEqualApprox(new Vector2(64, 32)) || !ay.IsEqualApprox(new Vector2(-64, 32)))
            GD.PushWarning($"Axes de la TileMapLayer inattendus : x={ax}, y={ay}. Vérifier TileLayout.");

        var g = sim.Grid;
        for (int y = 0; y < g.Height; y++)
            for (int x = 0; x < g.Width; x++)
            {
                SurfaceLayer.SetCell(new Vector2I(x, y), 0, new Vector2I((int)TileFor(g.Get(x, y, Grid.Surface)), 0));
                UndergroundLayer.SetCell(new Vector2I(x, y), 0, new Vector2I((int)TileFor(g.Get(x, y, Grid.Underground)), 0));
            }
        _undergroundVersion = g.LevelVersion[Grid.Underground];
    }

    public override void _Process(double delta)
    {
        var g = _sim.Grid;
        if (g.LevelVersion[Grid.Underground] == _undergroundVersion) return;
        _undergroundVersion = g.LevelVersion[Grid.Underground];
        foreach (int cell in _sim.DigPlan)
        {
            var (x, y, l) = g.Coords(cell);
            UndergroundLayer.SetCell(new Vector2I(x, y), 0, new Vector2I((int)TileFor(g.Get(x, y, l)), 0));
        }
    }

    private static ArtFactory.GroundTile TileFor(Terrain t) => t switch
    {
        Terrain.Sand => ArtFactory.GroundTile.Sand,
        Terrain.Water => ArtFactory.GroundTile.Water,
        Terrain.Quarry => ArtFactory.GroundTile.Quarry,
        Terrain.Rock => ArtFactory.GroundTile.Rock,
        Terrain.Gallery => ArtFactory.GroundTile.Gallery,
        Terrain.Dump => ArtFactory.GroundTile.Dump,
        Terrain.Monument => ArtFactory.GroundTile.Monument,
        Terrain.Shaft => ArtFactory.GroundTile.Shaft,
        Terrain.Yard => ArtFactory.GroundTile.Yard,
        Terrain.Quay => ArtFactory.GroundTile.Quay,
        Terrain.RampZone => ArtFactory.GroundTile.RampZone,
        _ => ArtFactory.GroundTile.Sand,
    };
}
