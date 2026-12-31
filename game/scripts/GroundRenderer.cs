using Godot;
using Imhotep.Simulation.Construction;
using Imhotep.Simulation.Supply;
using Imhotep.Simulation.World;

namespace Imhotep.Game;

/// <summary>
/// Sol du chantier, dessiné par un seul rectangle et le shader sol.gdshader : la carte des terrains (une valeur par case)
/// choisit les tuiles, le shader mêle leurs lisières, pose la piste, anime le Nil et porte l'ombre du monument.
/// Le désert et le fleuve se prolongent au-delà de la carte. Une seconde carte sert au souterrain.
/// </summary>
public partial class GroundRenderer : Node2D
{
    // Rangées de sols.png ; les deux dernières valeurs n'existent que pour le shader (souterrain).
    private enum Tile { Sand = 0, Ripple = 1, Site = 2, Bedrock = 3, Gravel = 4, Silt = 5, Field = 6, Mud = 7, Water = 8, Shallow = 9, Paving = 10, Rock = 11, Gallery = 12 }

    private Simulation.Simulation _sim = null!;
    /// <summary>Vue « aujourd'hui » : la ville touche le désert, au lieu des champs.</summary>
    public bool City { get; init; }
    private Surroundings? _around;
    private Crops _crops = null!;
    private ShaderMaterial _material = null!;
    private ImageTexture _surface = null!, _underground = null!, _shadow = null!;
    private Image _shadowImage = null!, _surfaceImage = null!;
    private int _undergroundVersion = -1, _shadowPlaced = -1, _shadowRamp = -1, _groundVersion;
    private double _shadowTimer;
    private int _shadowCut = int.MaxValue;
    private bool _shadowButte = true;
    /// <summary>Tant que le sable couvre la butte, elle ne porte pas d'ombre.</summary>
    private bool ButteBare => !_sim.Told || _sim.Today || _sim.StoryNow.Ground > 0.35f;
    /// <summary>Rangée où le monument est ouvert : la partie retirée ne porte plus d'ombre.</summary>
    public int CutRow { get; set; } = int.MaxValue;
    /// <summary>Même chose pour une pyramide lisse, ouverte sur sa moitié est.</summary>
    public int CutColumn { get; set; } = int.MaxValue;
    private int _shadowColumn = int.MaxValue;
    private float _time;
    private Vector2? _season;
    private Rect2 _rect;
    private bool _isUnderground;
    private static Texture2DArray? _tiles;
    private static ImageTexture? _noise;

    public bool Underground
    {
        set { _isUnderground = value; _crops.Visible = !value; _material.SetShaderParameter("souterrain", value); _material.SetShaderParameter("carte", value ? _underground : _surface); }
    }

    /// <summary>Vue en coupe : ne garde que la dalle (en cases), puis s'efface quand on plonge dans le souterrain.</summary>
    public void Cut(Vector4 slab, float cut, float opacity)
    {
        _material.SetShaderParameter("dalle", slab);
        _material.SetShaderParameter("coupe", cut);
        _material.SetShaderParameter("opacite", opacity);
        _crops.Opacity = opacity * (1 - cut);
    }

    public void Init(Simulation.Simulation sim, Surroundings? around = null)
    {
        _sim = sim;
        _around = around;
        var g = sim.Grid;
        AddChild(_crops = new Crops { Name = "Cultures", ZIndex = 1, TextureFilter = TextureFilterEnum.LinearWithMipmaps });
        _surfaceImage = SurfaceMap();
        _crops.Build();
        PaintWorks();
        _surface = ImageTexture.CreateFromImage(_surfaceImage);
        _underground = ImageTexture.CreateFromImage(UndergroundMap());
        _undergroundVersion = g.LevelVersion[Grid.Underground];
        _shadowImage = Image.CreateEmpty(g.Width * 2, g.Height * 2, false, Image.Format.R8);
        _shadow = ImageTexture.CreateFromImage(_shadowImage);
        _material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/sol.gdshader") };
        _material.SetShaderParameter("sols", _tiles ??= LoadTiles());
        if (sim.Config.Monument.Id == "pyramide_rouge") _material.SetShaderParameter("carriere", new Vector3(0.96f, 0.72f, 0.58f));
        _material.SetShaderParameter("finesse", Iso.Figure < 1f ? 4f : 1f);
        _material.SetShaderParameter("pistes", SpriteBank.Mipmapped("pistes"));
        _material.SetShaderParameter("bruit", _noise ??= MakeNoise());
        _material.SetShaderParameter("carte", _surface);
        _material.SetShaderParameter("ombres", _shadow);
        _material.SetShaderParameter("taille", new Vector2(g.Width, g.Height));
        _material.SetShaderParameter("nil", sim.Today ? new Vector2(1e6f, 1e6f) : new Vector2(sim.Site.NileX0, sim.Site.NileX0 + 10));
        if (!sim.Today && sim.Site.BasinTiles is { } basin) _material.SetShaderParameter("bassin", new Vector3(basin.X0, basin.Y0, basin.Y1 + 1));
        Material = _material;
        Underground = false;
    }

    /// <summary>À appeler à chaque image : suit la caméra, fait couler le Nil, met à jour l'ombre et la galerie.</summary>
    public void Refresh(double delta, Rect2 view, float zoom, int gameSpeed)
    {
        if (gameSpeed > 0) _time += (float)delta;
        _material.SetShaderParameter("temps", _time);
        _material.SetShaderParameter("zoom", zoom);
        // Les champs suivent le calendrier : inondés, verts, puis dorés. Le changement prend quelques secondes.
        var season = _sim.Date?.Season switch { Season.Akhet => new Vector2(1, 0), Season.Shemu or Season.Epagomenal => new Vector2(0, 1), _ => Vector2.Zero };
        if (_sim.Today) season = Vector2.Zero; // l'eau du barrage arrive toute l'année
        _season = _season is { } from ? from.MoveToward(season, (float)delta * 0.25f) : season;
        _material.SetShaderParameter("saison", _season.Value);
        _crops.Refresh((float)delta, _sim.Today ? null : _sim.Date);
        var need = view.Grow(64);
        if (!_rect.Encloses(need)) { _rect = need.Grow(400 / Math.Max(zoom, 0.1f)); QueueRedraw(); }

        var grid = _sim.Grid;
        if (grid.LevelVersion[Grid.Underground] != _undergroundVersion)
        {
            _undergroundVersion = grid.LevelVersion[Grid.Underground];
            _underground.Update(UndergroundMap());
        }
        if (_groundVersion != _sim.GroundVersion) { PaintWorks(); _surface.Update(_surfaceImage); }
        _shadowTimer -= delta;
        if (_shadowTimer <= 0 && !_isUnderground && (_sim.Blocks.PlacedCount != _shadowPlaced || CutRow != _shadowCut || CutColumn != _shadowColumn || ButteBare != _shadowButte || _sim.Site.RampVersion != _shadowRamp))
        {
            _shadowTimer = 0.4;
            UpdateShadow();
        }
    }

    public override void _Draw() => DrawRect(_rect, Colors.White);

    // ------------------------------------------------------------------ cartes lues par le shader

    private static uint Hash(int x, int y) => (uint)(x * 374761393 + y * 668265263) * 2654435761u >> 8;

    /// <summary>Bruit doux entre 0 et 1, à l'échelle de quelques cases.</summary>
    private static float Smooth(float x, float y)
    {
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = Mathf.SmoothStep(0, 1, x - x0), fy = Mathf.SmoothStep(0, 1, y - y0);
        float V(int i, int j) => (Hash(i, j) & 1023) / 1023f;
        return Mathf.Lerp(Mathf.Lerp(V(x0, y0), V(x0 + 1, y0), fx), Mathf.Lerp(V(x0, y0 + 1), V(x0 + 1, y0 + 1), fx), fy);
    }

    private Image SurfaceMap()
    {
        var g = _sim.Grid;
        var img = Image.CreateEmpty(g.Width, g.Height, false, Image.Format.Rgb8);
        for (int y = 0; y < g.Height; y++)
            for (int x = 0; x < g.Width; x++)
            {
                var t = g.Get(x, y, Grid.Surface);
                var (tile, variant) = _sim.Today ? Modern(t, x, y) : Ground(t, x, y);
                if (tile == Tile.Field && _around?.At(x, y)?.District.Kind != "palmeraie") _crops.Add(x, y);
                int road = t == Terrain.Road && !_sim.Today ? 1 + RoadMask(x, y) : 0;
                img.SetPixel(x, y, Color.Color8((byte)tile, (byte)variant, (byte)road));
            }
        return img;
    }

    private (int X, int Y)[]? _butte;

    /// <summary>Emprise du monument en préparation : sable intact, sable entamé, roche mise au jour, puis roche nivelée.</summary>
    private void PaintWorks()
    {
        _groundVersion = _sim.GroundVersion;
        for (int g = 0; g < _sim.GroundSpots.Count && !_sim.Today; g++)
        {
            var s = _sim.GroundSpots[g];
            if (s.Shaft) continue;
            uint h = Hash(s.TileX, s.TileY);
            var (tile, variant) = _sim.GroundPaved[g] ? (Tile.Paving, (int)(h % 4)) : _sim.GroundLevel[g] ? (Tile.Bedrock, 0)
                : _sim.GroundBaskets[g] >= s.Baskets ? (Tile.Bedrock, 1 + (int)(h % 2))
                : _sim.GroundBaskets[g] > 0 ? (Tile.Site, 1) : (Tile.Sand, h % 100 < 85 ? 0 : 1);
            _surfaceImage.SetPixel(s.TileX, s.TileY, Color.Color8((byte)tile, (byte)variant, 0));
        }
        if (!_sim.Told || _sim.Today || _sim.Config.Monument.Bedrock == null) return;
        // Pendant un récit, la butte gardée au centre est d'abord sous le sable ; elle se dégage avec le reste.
        _butte ??= Enumerable.Range(0, _sim.Plan.TileW * _sim.Plan.TileD).Select(k => (X: _sim.Plan.TileX0 + k % _sim.Plan.TileW, Y: _sim.Plan.TileY0 + k / _sim.Plan.TileW))
            .Except(_sim.GroundSpots.Select(s => (s.TileX, s.TileY))).ToArray();
        foreach (var (x, y) in _butte)
        {
            uint h = Hash(x, y);
            bool bare = _sim.StoryNow.Ground > 0.08f + h % 100 * 0.0028f;
            _surfaceImage.SetPixel(x, y, Color.Color8((byte)(bare ? Tile.Bedrock : Tile.Sand), (byte)(bare ? 1 + (int)(h % 2) : h % 100 < 85 ? 0 : 1), 0));
        }
    }

    /// <summary>Le sol de nos jours : plus de camp, de quai ni de fleuve ; le désert, puis les champs ou les rues poussiéreuses de la ville.</summary>
    private (Tile tile, int variant) Modern(Terrain t, int x, int y)
    {
        uint h = Hash(x, y);
        int any = (int)(h % 4);
        if (t == Terrain.Monument) return (Tile.Bedrock, 1 + any % 2);
        var p = _sim.Plan;
        int near = Math.Max(Math.Max(p.TileX0 - x, x - p.TileX0 - p.TileW + 1), Math.Max(p.TileY0 - y, y - p.TileY0 - p.TileD + 1));
        if (near <= 1) return h % 3 == 0 ? (Tile.Gravel, any) : (Tile.Site, any & 2);
        if (near <= 3 && h % 3 != 0) return (Tile.Site, h % 9 == 0 ? 1 : any & 2);
        int valley = _sim.Site.NileX0 - (City ? 5 : 7) + (int)(Smooth(y / 6f, 4.2f) * 3);
        if (x >= valley)
        {
            if (City) return h % 11 == 0 ? (Tile.Gravel, any) : (Tile.Site, h % 9 == 0 ? 1 : 0);
            if (x == valley) return (Tile.Mud, any);
            return Mathf.PosMod(y, 7) == 3 || Mathf.PosMod(x, 11) == 5 ? (Tile.Mud, 0) : (Tile.Field, (int)(Hash(x / 5 + 9, Mathf.FloorToInt((y - 3) / 7f)) % 4));
        }
        bool rim = x == 0 || y == 0 || y == _sim.Grid.Height - 1;
        if (!rim && Smooth(x / 9f + 20, y / 6f) > 0.6f) return (Tile.Ripple, (int)(Smooth(x / 4f, y / 4f) * 3.99f));
        return (Tile.Sand, rim ? 0 : (h % 100) switch { < 80 => 0, < 93 => 1, < 95 => 3, _ => 0 });
    }

    private (Tile tile, int variant) Ground(Terrain t, int x, int y)
    {
        uint h = Hash(x, y);
        int any = (int)(h % 4);
        // Sable : surtout lisse, quelques cailloux ; les bords de la carte se prolongent à l'infini, ils restent donc unis.
        bool rim = x == 0 || y == 0 || x == _sim.Grid.Width - 1 || y == _sim.Grid.Height - 1;
        int sand = rim ? 0 : (h % 100) switch { < 80 => 0, < 93 => 1, < 95 => 3, _ => 0 };
        switch (t)
        {
            case Terrain.Water: return (Tile.Water, 0);
            case Terrain.Quarry: return (Tile.Bedrock, any);
            case Terrain.Dump: return (Tile.Gravel, any);
            case Terrain.Monument when _sim.GroundSpots.Count > 0: return (Tile.Bedrock, 1 + any % 2); // rocher gardé en place
            case Terrain.Yard: case Terrain.RampZone: case Terrain.Monument: case Terrain.Shaft: return (Tile.Site, h % 9 == 0 ? 1 : any == 3 ? 0 : any & 2);
            case Terrain.Building when _sim.Site.LowerEnclosure is { } e && x > e.X0 && x < e.X1 && y > e.Y0 && y < e.Y1: return (x >= e.X1 - 2 && y < e.Y0 + 3 ? Tile.Site : Tile.Silt, x >= e.X1 - 2 && y < e.Y0 + 3 ? 0 : any); // jardin du temple bas
            case Terrain.Building: return (Tile.Site, 0);
            case Terrain.Quay: return (Tile.Paving, any);
        }
        var site = _sim.Site;
        if (_around?.At(x, y) is { } place)
            switch (place.District.Kind)
            {
                case "enclos": return (Tile.Mud, any);
                case "briqueterie": return h % 6 == 0 ? (Tile.Silt, any) : (Tile.Mud, any);
                case "champs": return (Tile.Field, any);
                case "palmeraie": return h % 5 < 2 ? (Tile.Mud, any) : (Tile.Field, (int)(Hash(x / 3, y / 3) % 4));
                case "necropole": case "troupeau": return (Tile.Sand, sand);
                default: return (Tile.Site, h % 9 == 0 ? 1 : any == 3 ? 0 : any & 2);
            }
        if (_around != null && t == Terrain.Sand && NearHouse(x, y)) return (Tile.Site, h % 9 == 0 ? 1 : any == 3 ? 0 : any & 2);
        // Les deux rives du Nil : limon au bord de l'eau, puis champs irrigués en parcelles séparées par des chemins.
        int fromNile = x < site.NileX0 ? site.NileX0 - 1 - x : x - site.NileX0 - 10;
        bool west = x < site.NileX0;
        bool busy = west && Math.Abs(y - site.PortY) < 11;
        int depth = _around is { Cultivated: var c } ? (west ? c.West : c.East) - 2 + (int)(Smooth(y / 6f, west ? 9.1f : 3.7f) * 4) : west ? 5 : 9 + (int)(Smooth(y / 7f, 3.7f) * 5);
        if (fromNile == 0) return (Tile.Silt, any);
        if (!busy && fromNile < depth)
        {
            bool path = Mathf.PosMod(y, 7) == 3 || (!west && fromNile == 5);
            return path ? (Tile.Mud, 0) : (Tile.Field, (int)(Hash(x / 5 + 9, Mathf.FloorToInt((y - 3) / 7f)) % 4));
        }
        if (fromNile <= depth && !busy) return (Tile.Mud, any);
        if (t == Terrain.Road) return (Tile.Sand, 0);
        // Dunes ridées, loin des allées et venues ; sol tassé autour du chantier.
        if (NearWork(x, y)) return Trampled(x, y) ? (Tile.Site, h % 7 == 0 ? 1 : 0) : (Tile.Sand, sand);
        if (!rim && Smooth(x / 9f + 20, y / 6f) > 0.6f) return (Tile.Ripple, (int)(Smooth(x / 4f, y / 4f) * 3.99f));
        return (Tile.Sand, sand);
    }

    private bool NearWork(int x, int y)
    {
        var s = _sim.Site;
        return x > 18 && x < s.NileX0 - 5 && y > s.EntryY - 11 && y < s.YardTiles.Y1 + 11;
    }

    /// <summary>Sable tassé par les allées et venues : le long de la piste et autour des ouvrages.</summary>
    private bool Trampled(int x, int y)
    {
        for (int j = -1; j <= 1; j++)
            for (int i = -1; i <= 1; i++)
                if (_sim.Grid.InBounds(x + i, y + j) && _sim.Grid.Get(x + i, y + j, Grid.Surface) is Terrain.Road or Terrain.Yard or Terrain.RampZone or Terrain.Monument or Terrain.Dump)
                    return (i == 0 || j == 0) && Hash(x, y) % 5 != 0;
        return false;
    }

    /// <summary>Terre battue entre les maisons du village : à moins de trois cases de deux bâtiments au moins.</summary>
    private bool NearHouse(int x, int y)
    {
        int near = 0;
        foreach (var b in _sim.Camp)
            if (y > _sim.Site.YardTiles.Y1 && b.Y > _sim.Site.YardTiles.Y1 && b.X < _sim.Site.EntryX + 14)
            {
                float dx = b.X + b.Width / 2f - x - 0.5f, dy = b.Y + b.Depth / 2f - y - 0.5f;
                if (dx * dx + dy * dy < 7 + Hash(x, y) % 5 && ++near == 2) return true;
            }
        return false;
    }

    /// <summary>Raccords de la piste : bits N, E, S, O (haut-droit, bas-droit, bas-gauche, haut-gauche à l'écran).</summary>
    private int RoadMask(int x, int y)
    {
        bool Joins(int i, int j) => _sim.Grid.InBounds(i, j) && _sim.Grid.Get(i, j, Grid.Surface) is Terrain.Road or Terrain.Quay or Terrain.Yard or Terrain.Dump;
        return (Joins(x, y - 1) ? 8 : 0) | (Joins(x + 1, y) ? 4 : 0) | (Joins(x, y + 1) ? 2 : 0) | (Joins(x - 1, y) ? 1 : 0);
    }

    private Image UndergroundMap()
    {
        var g = _sim.Grid;
        var img = Image.CreateEmpty(g.Width, g.Height, false, Image.Format.Rgb8);
        for (int y = 0; y < g.Height; y++)
            for (int x = 0; x < g.Width; x++)
                img.SetPixel(x, y, Color.Color8((byte)(g.Get(x, y, Grid.Underground) is Terrain.Gallery or Terrain.Shaft ? Tile.Gallery : Tile.Rock), (byte)(Hash(x, y) % 4), 0));
        return img;
    }

    /// <summary>Ombre portée au sol : le soleil est à gauche, chaque colonne de blocs ombre les cases à sa droite (axe x).</summary>
    private void UpdateShadow()
    {
        var site = _sim.Site;
        var plan = _sim.Plan;
        _shadowCut = CutRow;
        _shadowButte = ButteBare;
        _shadowColumn = CutColumn;
        _shadowPlaced = _sim.Blocks.PlacedCount;
        _shadowRamp = site.RampVersion;
        _shadowImage.Fill(Colors.Black);
        int w = _shadowImage.GetWidth(), hgt = _shadowImage.GetHeight();
        void Cast(int bx, int by, int h)
        {
            for (int k = 0; k <= Mathf.CeilToInt(h * 1.1f) && h > 0; k++)
                if (bx + k < w && by + k / 3 < hgt) _shadowImage.SetPixel(bx + k, by + k / 3, Colors.White);
        }
        for (int by = plan.OriginBY; by < plan.OriginBY + plan.Definition.Base.Depth && by < CutRow; by++)
            for (int bx = plan.OriginBX; bx < plan.OriginBX + plan.Definition.Base.Width && bx < CutColumn; bx++) Cast(bx, by, !_shadowButte && site.HeightAt(bx, by) <= plan.BedrockAt(bx, by) ? 0 : Math.Max(site.HeightAt(bx, by), site.WrapTopAt(bx, by)));
        for (int c = 0; c < site.RampColumns; c++)
            for (int by = site.BandY0; by < site.BandY0 + site.BandWidth; by++) if (site.RampTop[c] > site.RampBase[c]) Cast(site.RampMinX + c, by, site.RampTop[c]);
        _shadow.Update(_shadowImage);
    }

    // ------------------------------------------------------------------ textures

    /// <summary>Une couche par tuile : chacune se répète et se réduit sans déborder sur sa voisine.</summary>
    private static Texture2DArray LoadTiles()
    {
        var sheet = GD.Load<Texture2D>("res://assets/sprites/sols.png").GetImage();
        sheet.Convert(Image.Format.Rgb8);
        var layers = new Godot.Collections.Array<Image>();
        for (int row = 0; row < sheet.GetHeight() / Iso.TileH; row++)
            for (int col = 0; col < 4; col++)
            {
                var tile = sheet.GetRegion(new Rect2I(col * Iso.TileW, row * Iso.TileH, Iso.TileW, Iso.TileH));
                tile.GenerateMipmaps();
                layers.Add(tile);
            }
        var array = new Texture2DArray();
        array.CreateFromImages(layers);
        return array;
    }

    private static ImageTexture MakeNoise()
    {
        var noise = new FastNoiseLite { Seed = 5, Frequency = 0.03f, FractalOctaves = 3 };
        var img = noise.GetSeamlessImage(256, 256);
        img.Convert(Image.Format.R8);
        return ImageTexture.CreateFromImage(img);
    }
}
