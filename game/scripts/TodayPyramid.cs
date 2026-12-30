using Godot;
using Imhotep.Simulation.Today;
using Imhotep.Simulation.World;

namespace Imhotep.Game;

/// <summary>
/// Une pyramide de nos jours : la pyramide bâtie par le joueur, usée par quarante-cinq siècles, au bord de la ville (Gizeh) ou des
/// palmeraies (Saqqarah, Dahchour). Le Nil a changé de lit : à sa place, des champs et des immeubles.
/// </summary>
public partial class TodayPyramid : TodayWorld
{
    private Simulation.Simulation _sim = null!;
    private GroundRenderer _ground = null!;
    private Node2D _entities = null!;
    private Visitors _visitors = null!;
    private ScenicBatch _still = null!;
    private bool _giza, _walled;
    private TodayEntry _entry = null!;
    private readonly HashSet<(int, int)> _taken = new();

    public void Init(Simulation.Simulation built, Surroundings? around)
    {
        var id = built.Plan.Definition.Id;
        _giza = id is "kheops" or "khephren" or "mykerinos";
        _walled = id == "djeser";
        _entry = Book.Of(id) ?? new TodayEntry();
        _sim = Weathering.Of(built, _entry.Pyramid ?? new Wear());
        _ground = new GroundRenderer { Name = "Sol", ZIndex = -10, City = _giza };
        AddChild(_ground);
        _ground.Init(_sim);
        _entities = new Node2D { Name = "Entites", YSortEnabled = true };
        AddChild(_entities);
        if (_sim.Plan.Definition.Smooth) Monument(id);
        else
        {
            var blocks = new BlockRenderer { Name = "Blocs", Patina = new Color("e6d3b4") };
            AddChild(blocks);
            blocks.Init(_sim.Blocks, _sim.Site, _sim.Plan, _entities);
        }
        _still = new ScenicBatch { Name = "Abords" };
        _entities.AddChild(_still);
        var solids = new Solids { Name = "Volumes" };
        _entities.AddChild(solids);
        _visitors = new Visitors { Name = "Visiteurs" };
        _entities.AddChild(_visitors);
        Neighbours(around);
        if (_walled) Enclosure.Ruins(_entities, _ground, Take);
        Terrace();
        Rubble();
        Roads(solids);
        Valley(solids);
        Tombs(solids, around);
        Desert();
        solids.Build();
        _still.Build();
    }

    /// <summary>La pyramide du joueur, à la forme qu'il lui a donnée.</summary>
    private void Monument(string id)
    {
        var plan = _sim.Plan;
        var def = plan.Definition;
        float block = def.BlockMeters ?? 5.007f, course = def.Profile?.CourseMeters ?? 3.187f;
        var n = new Surroundings.Neighbour { Name = "Monument", BaseMeters = def.Base.Width * block, HeightMeters = plan.Layers * course };
        if (def.Faces is { } faces) (n.BaseMeters, n.HeightMeters) = ((def.Base.Width - 2f * faces.Start / faces.Grain) * block, faces.HeightFor(def.Base.Width, faces.Bend) * course);
        if (def.Faces is { Bend: > 0 } f) (n.BendMeters, n.BendWidth) = (f.Bend * course, (def.Base.Width - 2f * f.Steep * f.Bend / f.Grain) * block);
        RuinPyramid.Add(n, id, new Vector2(plan.TileX0 + plan.TileW / 2f, plan.TileY0 + plan.TileD / 2f), _entities, this, false);
    }

    private int X0 => _sim.Plan.TileX0;
    private int Y0 => _sim.Plan.TileY0;
    private int X1 => X0 + _sim.Plan.TileW;
    private int Y1 => Y0 + _sim.Plan.TileD;
    private int ValleyX => _sim.Site.NileX0 - (_giza ? 5 : 7);

    private void Still(string name, float x, float y, bool flip = false) => _still.Add(name, Iso.ToScreen(x, y), Scenery.SizeOf(name), flip);

    private void Take(float x, float y, float wide, float deep)
    {
        for (int j = Mathf.FloorToInt(y); j <= Mathf.FloorToInt(y + deep); j++) for (int i = Mathf.FloorToInt(x); i <= Mathf.FloorToInt(x + wide); i++) _taken.Add((i, j));
    }

    /// <summary>Les autres pyramides du plateau et celles des reines, dans leur état actuel.</summary>
    private void Neighbours(Surroundings? around)
    {
        void Ruin(Surroundings.Neighbour n, Vector2 at)
        {
            float half = n.BaseMeters / 20;
            Take(at.X - half - 1, at.Y - half - 1, half * 2 + 2, half * 2 + 2);
            RuinPyramid.Add(n, n.Monument, at, _entities, this, true);
        }
        var centre = new Vector2(X0 + _sim.Plan.TileW / 2f, Y0 + _sim.Plan.TileD / 2f);
        foreach (var n in (around?.Neighbours ?? new()).Concat(_entry.Neighbours)) Ruin(n, centre + new Vector2(n.X, n.Y));
        foreach (var b in _sim.Camp.Where(b => b.Kind.StartsWith("pyramide")))
        {
            Take(b.X, b.Y, b.Width, b.Depth);
            Ruin(new Surroundings.Neighbour { Name = "Pyramide secondaire", BaseMeters = Math.Min(b.Width, b.Depth) * 10 * 0.94f, HeightMeters = b.Width * 6 }, new Vector2(b.X + b.Width / 2f, b.Y + b.Depth / 2f));
        }
    }

    /// <summary>La paroi taillée au nord et à l'ouest de Khéphren n'a pas bougé.</summary>
    private void Terrace()
    {
        if (_sim.Config.Monument.Groundwork?.Terrace is not { } t) return;
        bool Rock(int x, int y) => _sim.Grid.InBounds(x, y) && _sim.Grid.Get(x, y, Grid.Surface) == Terrain.Rock;
        int x0 = X0 - t.Gap, y0 = Y0 - t.Gap, east = 0, south = 0;
        while (Rock(x0 + 1 + east, y0)) east++;
        while (Rock(x0, y0 + 1 + south)) south++;
        var rock = new RockTerrace();
        rock.Init(x0, y0, east, south);
        _entities.AddChild(rock);
        Take(x0 - 2, y0 - 2, east + 2, 2);
        Take(x0 - 2, y0 - 2, 2, south + 2);
    }

    /// <summary>Pierres tombées au pied des faces, et murs arasés du temple, à l'est.</summary>
    private void Rubble()
    {
        int side = (X1 - X0) * 9;
        for (int k = 0; k < side; k++)
        {
            float along = Roll(k, 1), away = 0.12f + Roll(k, 2) * Roll(k, 3) * 1.7f;
            bool south = k % 2 == 0;
            float x = south ? Mathf.Lerp(X0 - 0.5f, X1 + 0.5f, along) : X1 + away, y = south ? Y1 + away : Mathf.Lerp(Y0 - 0.5f, Y1 + 0.5f, along);
            float what = Roll(k, 4);
            Still(what < 0.5f ? "rock_small" : what < 0.8f ? "rock_medium" : what < 0.93f ? "rock_large" : "quarry_1x1_rubble", x, y, Roll(k, 5) < 0.5f);
        }
    }

    /// <summary>La route qui monte de la vallée, le parking des cars, l'allée des visiteurs.</summary>
    private void Roads(Solids s)
    {
        float parkX = X1 + 6, parkY = Math.Max(Y1 + 4.5f, _sim.Camp.Where(b => b.Kind.StartsWith("pyramide") && b.X < X1 + 2).Select(b => b.Y + b.Depth + 2.5f).DefaultIfEmpty(0).Max());
        // À Saqqarah, on arrive devant l'entrée de l'enceinte relevée par Lauer, au sud-est.
        if (_walled) (parkX, parkY) = (Surroundings.Precinct.X1 + 4, Enclosure.Gate + 1);
        var asphalt = new Color("6f675e");
        Road(this, new[] { new Vector2(ValleyX + 26, parkY + 2), new Vector2(parkX + 6, parkY + 2), new Vector2(parkX, parkY + 2), new Vector2(_walled ? parkX - 1 : X0 - 5, parkY + 2), new Vector2(_walled ? parkX - 1.2f : X0 - 60, parkY + 2) }, 0.75f, asphalt, true);
        Road(this, new[] { new Vector2(parkX + 0.4f, parkY), new Vector2(parkX + 7.5f, parkY) }, 2.9f, asphalt.Lightened(0.05f), false);
        Take(_walled ? parkX - 2 : X0 - 60, parkY + 1, ValleyX + 86 - X0, 2);
        Take(parkX - 2, parkY - 2, 11, 4);
        // Allée dallée au pied de la face sud et de la face est.
        var walk = _walled ? new[] { new Vector2(parkX - 1, parkY - 0.6f), new Vector2(parkX - 2.5f, Enclosure.Gate), new Vector2(X1 - 1, Enclosure.Gate), new Vector2(X1 - 1, Y1 + 2.2f), new Vector2(X0 + 1, Y1 + 2.2f) }
            : new[] { new Vector2(parkX - 1, parkY - 0.6f), new Vector2(X1 + 2.2f, Y1 + 2.2f), new Vector2(X0 + 1, Y1 + 2.2f) };
        Road(this, walk, 0.42f, new Color("dcc79c"), false);
        Road(this, new[] { new Vector2(X1 + 2.2f, Y1 + 2.2f), new Vector2(X1 + 2.2f, Y0 + 2) }, 0.42f, new Color("dcc79c"), false);
        Color[] bands = { new("2f7f8f"), new("c0532f"), new("d8a23a"), new("4d7a4a"), new("8a3f55") };
        for (int k = 0; k < 11; k++) if (k != 6) s.Bus(parkX - 0.2f + k * 0.62f, parkY - 1.15f, false, bands[k % 5]);
        Color[] paints = { new("e8e6e0"), new("a9adb0"), new("7f2f28"), new("e8e6e0"), new("3f5f7a"), new("d9d2c0") };
        for (int k = 0; k < 20; k++) if (Roll(k, 9) < 0.8f) s.Car(parkX - 0.3f + k * 0.36f, parkY + 0.65f, false, paints[k * 7 % 6]);
        for (int k = 0; k < 7; k++) { float x = Mathf.Lerp(_walled ? parkX + 8 : X0 - 3, ValleyX + 8, Roll(k, 12)); if (k % 3 == 0) s.Bus(x, parkY + 1.72f, true, bands[k % 5]); else s.Car(x, parkY + (k % 2 == 0 ? 1.76f : 2.1f), true, paints[k % 6]); }
        s.Booth(parkX - 1.9f, parkY - 0.9f, 0.6f, 0.45f, 3, new Color("dccfae"), new Color("b9a27a"));
        s.Booth(X0 - 0.8f, Y1 + 3f, 0.4f, 0.4f, 2.8f, new Color("dccfae"), new Color("b9a27a"));
        for (int k = 0; k < 4; k++) s.Awning(X1 + 3.2f, Y1 - 6f + k * 0.8f, 0.45f, 0.45f, 2.6f, new Color(k % 2 == 0 ? "efe3c6" : "c98b52"));
        for (int k = 0; k < 9; k++) s.Spotlight(Mathf.Lerp(X0 + 1, X1 - 1, k / 8f), Y1 + 2.7f);
        for (int k = 0; k < 3; k++) s.Panel(X0 + (k + 0.5f) * (X1 - X0) / 3f, Y1 + 1.8f);
        s.Rope(X0 + 1, Y1 + 1.5f, X1 - 0.5f, Y1 + 1.5f, 0.5f, new Color("6b5a48"), new Color("e8dcc0"));

        _visitors.Stroll(walk, 90, 2.4f, 3);
        _visitors.Stroll(new[] { new Vector2(X1 + 2.2f, Y1 + 2f), new Vector2(X1 + 2.2f, Y0 + 3) }, 36, 2.4f, 6);
        _visitors.Stroll(new[] { new Vector2(parkX, parkY - 0.2f), new Vector2(parkX + 6.5f, parkY - 0.2f), new Vector2(parkX - 1, parkY - 0.6f) }, 40, 3, 5);
        for (int k = 0; k < 26; k++) _visitors.Stand(Mathf.Lerp(X0 + 1, X1 + 2, Roll(k, 21)), Y1 + 1.7f + Roll(k, 22) * 1.6f, 4);
        for (int k = 0; k < 6; k++) _visitors.Stand(Mathf.Lerp(X0 + 1, X1 - 1, k / 5f), Y1 + 1.35f, 0, true);
        Take(X0 - 2, Y1, X1 - X0 + 6, 4);
        Take(X1, Y0 - 1, 4, Y1 - Y0 + 4);
    }

    /// <summary>La vallée : à Gizeh, la ville jusqu'au bord du plateau ; ailleurs, des champs, des palmeraies et des villages.</summary>
    private void Valley(Solids s)
    {
        int high = _sim.Grid.Height;
        if (_giza)
        {
            const float lot = 1.75f;
            for (int j = 0; j < (high + 90) / lot; j++)
                for (int i = 0; i < 26; i++)
                {
                    if (i % 5 == 4 || j % 7 == 6) continue; // une rue
                    float x = ValleyX + 0.8f + i * lot + (j / 7 % 2) * 0.6f, y = -45 + j * lot;
                    if (Math.Abs(y - (Y1 + 6.5f)) < 2.2f || Roll(i, j) < 0.05f + (i == 0 ? 0.35f : 0)) continue;
                    float wide = 1.05f + Roll(i, j + 900) * 0.6f, deep = 1.05f + Roll(i + 900, j) * 0.6f;
                    int floors = 2 + (int)(Roll(i + 77, j) * (i < 3 ? 3 : 6));
                    s.Building(x, y, wide, deep, floors, i * 131 + j);
                }
            return;
        }
        for (int y = -40; y < high + 40; y++)
            for (int x = ValleyX - 2; x < ValleyX + 34; x++)
            {
                float grove = Mathf.Sin(x * 0.31f + 2) + Mathf.Sin(y * 0.23f) + Roll(x / 5, y / 6) * 1.4f;
                bool edge = x < ValleyX + 1;
                if (_taken.Contains((x, y))) continue;
                int palms = grove > 1.35f ? 6 : edge && Roll(x, y) < 0.45f ? 3 : Mathf.PosMod(y, 7) == 3 && Roll(x, y) < 0.3f ? 1 : 0;
                for (int k = 0; k < palms; k++)
                {
                    float r = Roll(x * 16 + k, y * 16 + 3);
                    Still($"palm_{(r < 0.25f ? "small" : r < 0.5f ? "large" : "medium")}_f0{1 + (int)(r * 97) % 3}", x + Roll(x * 8 + k, y), y + Roll(x, y * 8 + k), r * 53 % 1 < 0.5f);
                }
            }
        // Trois villages de brique et de béton, bas, serrés.
        foreach (var (cx, cy, size) in new[] { (ValleyX + 9f, Y1 + 16f, 6), (ValleyX + 12f, Y0 - 8f, 7), (ValleyX + 20f, Y1 + 36f, 6), (ValleyX + 16f, Y0 - 34f, 6) })
            for (int j = 0; j < size; j++) for (int i = 0; i < size; i++)
            {
                if (Roll(i + (int)cx, j + (int)cy) < 0.2f) continue;
                s.Building(cx + i * 1.5f, cy + j * 1.5f, 0.85f + Roll(i, j) * 0.4f, 0.85f + Roll(j, i + 40) * 0.4f, 1 + (int)(Roll(i + 5, j + (int)cy) * 3.4f), i * 71 + j * 13 + (int)cy);
            }
    }

    /// <summary>Les cimetières de l'époque, là où ils étaient : des mastabas arasés, à demi ensablés.</summary>
    private void Tombs(Solids s, Surroundings? around)
    {
        foreach (var p in (around?.Places ?? Array.Empty<Surroundings.Placed>()).Where(p => p.District.Kind == "necropole"))
            for (float y = p.Y0 + 0.6f; y < p.Y1; y += 2.1f)
                for (float x = p.X0 + 0.6f; x < p.X1; x += 3.2f)
                {
                    int k = (int)(x * 10), j = (int)(y * 10);
                    if (Roll(k, j) < 0.14f || _taken.Contains((Mathf.FloorToInt(x), Mathf.FloorToInt(y)))) continue;
                    float wide = 1.9f + Roll(j, k) * 0.7f, deep = 0.95f + Roll(k, j + 3) * 0.3f, tall = 1.2f + Roll(k + 1, j) * 3;
                    var stone = new Color("c7a572").Lerp(new Color("ae8b5e"), Roll(k + 2, j));
                    s.At(x + wide / 2, y + deep / 2);
                    // Murs de pierre, cœur de gravats effondré.
                    s.Box(x, y, wide, deep, 0, tall, stone);
                    s.Box(x + 0.12f, y + 0.12f, wide - 0.24f, deep - 0.24f, tall, tall + 0.02f, stone, stone.Darkened(0.22f));
                    if (Roll(k + 4, j) < 0.5f) s.Box(x + wide * 0.55f, y + 0.04f, wide * 0.4f, deep * 0.7f, tall, tall + 1.1f, stone);
                    if (Roll(k + 5, j) < 0.5f) Still("rock_medium", x + wide + 0.2f, y + deep * 0.7f);
                    Take(x, y, wide, deep);
                }
    }

    /// <summary>Le désert tel qu'il est : dunes, cailloux, quelques touffes, tombes effondrées.</summary>
    private void Desert()
    {
        string[] outcrops = { "bible_dune_rochers", "bible_plateau_pierreux", "bible_dalle_calcaire_fendue", "bible_dune_croissant", "bible_plateau_silex", "bible_gradins_calcaire" };
        for (int y = -30; y < _sim.Grid.Height + 30; y++)
            for (int x = -30; x < ValleyX - 2; x++)
            {
                if (_taken.Contains((x, y)) || x >= X0 - 2 && x < X1 + 4 && y >= Y0 - 2 && y < Y1 + 5) continue;
                float r = Roll(x + 500, y + 500);
                if (r < 0.006f) Still(outcrops[(int)(r * 1e6f) % outcrops.Length], x + 0.5f, y + 0.5f, r * 1e5f % 2 < 1);
                else if (r < 0.03f) Still(r < 0.015f ? "rock_large" : r < 0.022f ? "rock_medium" : "rock_small", x + Roll(x, y), y + Roll(y, x));
                else if (r < 0.036f) Still($"scrub_f0{1 + (int)(r * 1e4f) % 3}", x + 0.5f, y + 0.5f);
            }
    }

    public override void Refresh(float delta, Rect2 view, float zoom)
    {
        _entities.TextureFilter = SpriteBank.FilterFor(zoom * Iso.Figure);
        _ground.Refresh(delta, view, zoom, 1);
        _visitors.Refresh(delta, view);
    }
}
