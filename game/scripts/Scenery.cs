using Godot;
using Imhotep.Simulation.Supply;
using Imhotep.Simulation.Construction;
using Imhotep.Simulation.World;

namespace Imhotep.Game;

/// <summary>
/// Décor vivant du chantier : camp et annexes, gradins de la carrière, palmeraies, champs, accessoires, animaux,
/// oiseaux, barques et figurants (contremaître, scribe, architecte, porteurs d'eau). Rien ici n'agit sur la simulation.
/// </summary>
public partial class Scenery : Node
{
    private Simulation.Simulation _sim = null!;
    private RockTerrace? _rock;
    private Node2D _entities = null!, _sky = null!, _deep = null!;
    private readonly List<Sprite2D> _all = new();
    private readonly List<Loop> _loops = new();
    private readonly List<Stroller> _strollers = new();
    private readonly List<Bird> _birds = new();
    private readonly List<Drifter> _boats = new();
    private readonly List<(Sprite2D sprite, string name)> _annexes = new();
    private readonly List<Sprite2D> _heap = new(), _queens = new(), _sparkles = new();
    private readonly HashSet<(int, int)> _taken = new();
    private readonly List<Sprite2D> _water = new();
    private int _heapLevel = -1, _annexStage = -1, _lit = -1;
    private ValleyTemple? _valley;
    private List<Node2D> _covered = new();
    private float _time;
    private bool _underground;

    /// <summary>Animation sur place.</summary>
    private sealed record Loop(Sprite2D Sprite, SpriteCell[] Frames, float Fps, float Phase, bool Flip) { public int Shown = -1; }

    /// <summary>Figurant qui parcourt une boucle de points, avec une pause animée à chaque étape.</summary>
    private sealed class Stroller
    {
        public Sprite2D Sprite = null!;
        public Clip Walk = null!, Rest = null!;
        public Vector2[] Path = Array.Empty<Vector2>();
        public Vector2 At;
        public int Next, Dir, RestDir = -1;
        public float Speed = 1.2f, Pause, PauseTime = 3f, Phase;
        public (Clip? clip, int dir, int frame) Shown;
    }

    private sealed class Bird { public Sprite2D Sprite = null!; public SpriteCell[] Frames = Array.Empty<SpriteCell>(); public Vector2 At, Velocity; public float Phase; }
    private sealed class Drifter { public Sprite2D Sprite = null!; public float X, Y, Speed; public string Name = ""; public bool Flip; }

    public bool Underground
    {
        set
        {
            _underground = value;
            foreach (var s in _all) s.Visible = !value;
            _still.Visible = !value;
            if (_rock != null) _rock.Visible = !value;
            if (_valley != null) _valley.Visible = !value;
            _sky.Visible = !value;
            _deep.Visible = value;
        }
    }

    /// <summary>Opacité des oiseaux, qui passent au-dessus de tout, et des abords : la coupe ne garde que le monument.</summary>
    public float Sky { set { _sky.Modulate = _still.Modulate = new Color(1, 1, 1, value); if (_rock != null) _rock.Modulate = _still.Modulate; } }

    public void Init(Simulation.Simulation sim, Node2D entities, Surroundings? around = null)
    {
        _sim = sim;
        _entities = entities;
        _around = around;
        _still = new ScenicBatch { Name = "Abords" };
        entities.AddChild(_still);
        _sky = new Node2D { Name = "Ciel", ZIndex = 50, TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps };
        AddChild(_sky);
        _deep = new Node2D { Name = "Torches", ZIndex = 1, Visible = false };
        AddChild(_deep);
        Camp();
        Quarry();
        Terrace();
        Props();
        Districts();
        _covered = HarbourBasin.Add(_sim, _entities);
        _valley = ValleyTemple.Add(_sim, _entities);
        if (_around != null) { QuayLife(); LowerTemple(); Fields(); }
        Plants();
        Animals();
        People();
        _still.Build();
        Refresh(0, new Rect2(), 1, 1f);
    }

    // ------------------------------------------------------------------ pose

    private static uint Hash(int x, int y) => (uint)(x * 668265263 + y * 374761393) * 2246822519u >> 7;

    /// <summary>Les fronts de carrière et les temples occupent leurs cases entières ; le reste a la taille que donne data/proportions.json.</summary>
    internal static float SizeOf(string name) => name.StartsWith("quarry_1x1_wall") || name.StartsWith("djoser_") && !name.Contains("serdab") ? 1f : SpriteBank.ScaleOf(name);

    private Sprite2D Place(string name, float x, float y, bool flip = false)
    {
        var s = SpriteBank.NewSprite(name, Iso.ToScreen(x, y), flip);
        s.Scale = Vector2.One * SizeOf(name);
        _entities.AddChild(s);
        _all.Add(s);
        _taken.Add((Mathf.FloorToInt(x), Mathf.FloorToInt(y)));
        return s;
    }

    private void Animate(string name, float x, float y, float fps, bool flip = false, float lift = 0)
    {
        var frames = SpriteBank.Frames(name);
        var s = Place(name + "_0", x, y, flip);
        if (lift != 0) { s.Position += new Vector2(0, 1); s.Offset -= new Vector2(0, lift); return; }
        _loops.Add(new Loop(s, frames, fps, Hash((int)(x * 10), (int)(y * 10)) % 97 / 10f, flip));
    }

    private Terrain At(int x, int y) => _sim.Grid.InBounds(x, y) ? _sim.Grid.Get(x, y, Grid.Surface) : Terrain.Sand;

    private void Camp()
    {
        foreach (var b in _sim.Camp)
        {
            float cx = b.X + b.Width / 2f, cy = b.Y + b.Depth / 2f;
            if (b.Kind is "temple_north" or "serdab" or "south_tomb" or "hebsed_chapels")
            {
                var s = Place($"djoser_{b.Kind}_build02", cx, cy);
                _annexes.Add((s, b.Kind));
                continue;
            }
            if (b.Kind == Simulation.Simulation.TempleKind) { _temple = Place("djoser_temple_north_build02", cx, cy); continue; }
            if (b.Kind == "pyramide") { Queen(cx, cy); continue; }
            if (b.Kind == "pyramide_degres") { _stepped.Add(SteppedPyramid.Add(_entities, _still, cx, cy)); continue; }
            string name = b.Kind switch
            {
                "carpentry" => "carpentry_2x2_active", "ropewalk" => "ropewalk_3x1_active", "stone_workshop" => "stone_workshop_2x2_active",
                "scribes_office" => "scribes_office_2x2_idle", "rest_shelter" => "rest_shelter_2x2_idle", "physician_tent" => "physician_tent_2x2_idle",
                "bakery" => "bakery_2x2_active", "granary" => "granary_2x2_idle", "brewery" => "brewery_2x2_active", "kitchen" => "kitchen_2x2_active",
                "house3" => "house_lvl3_2x2_idle1",
                _ => $"house_lvl{b.Kind[5]}_{(b.Kind[5] == '1' ? "1x1" : "2x2")}_idle{b.Kind[^1]}",
            };
            if (Iso.Figure < 1f && b.Kind.StartsWith("house")) Quarter(b);
            else Place(name, cx, cy);
            for (int j = 0; j < b.Depth; j++) for (int i = 0; i < b.Width; i++) _taken.Add((b.X + i, b.Y + j));
        }
    }

    /// <summary>À l'échelle réelle, l'emprise d'une maison du jeu (10 ou 20 m) devient un quartier de plusieurs maisons, serrées le long de ruelles.</summary>
    private readonly HashSet<(int, int)> _lots = new();
    private void Quarter(Simulation.Simulation.CampBuilding b)
    {
        const float lot = 0.5f;
        for (float y = lot / 2 - 1; y < b.Depth + 1; y += lot)
            for (float x = lot / 2 - 1; x < b.Width + 1; x += lot)
            {
                uint h = Hash((int)((b.X + x) * 8), (int)((b.Y + y) * 8));
                bool outside = x < 0 || y < 0 || x > b.Width || y > b.Depth;
                if (h % (outside ? 3u : 9u) == 0) continue; // une cour
                int tx = Mathf.FloorToInt(b.X + x), ty = Mathf.FloorToInt(b.Y + y);
                if (outside && (At(tx, ty) != Terrain.Sand || !_lots.Add((tx * 2 + (int)((b.X + x - tx) * 2), ty * 2 + (int)((b.Y + y - ty) * 2))))) continue;
                string kind = h % 11 == 1 ? "house_lvl2_2x2" : "house_lvl1_1x1";
                int look = 1 + (int)(h / 16 % (kind.Contains("lvl2") ? 3 : 4));
                Still($"{kind}_idle{look}", b.X + x + (h / 64 % 9 - 4) / 80f, b.Y + y + (h / 640 % 9 - 4) / 80f, (h & 1) == 0);
            }
    }

    /// <summary>Petite pyramide lisse d'une reine : quatre dessins, de la première assise à l'achèvement.</summary>
    private void Queen(float x, float y)
    {
        var texture = SpriteBank.Mipmapped("pyramides_reines");
        var s = new Sprite2D
        {
            Texture = texture, Hframes = 4, Centered = false, UseParentMaterial = true, Position = Iso.ToScreen(x, y),
            // Dessinée deux fois plus fine ; le point d'appui est le centre de sa base de 10 × 10 blocs.
            Scale = Vector2.One * 0.5f, Offset = new Vector2(-texture.GetWidth() / 8f, 10 * Iso.BlockTopH - texture.GetHeight()),
        };
        _entities.AddChild(s);
        _all.Add(s);
        _queens.Add(s);
    }

    /// <summary>Le soir de la scène de fin : plus de soleil à accrocher.</summary>
    public bool Dusk { get; set; }

    /// <summary>Le calcaire de Tourah fraîchement poli accroche le soleil.</summary>
    private void Sparkles()
    {
        if (!_sim.Config.Monument.Smooth || !_sim.IsComplete || _sim.Told) return; // rien ne brille pendant un récit
        if (Dusk) { foreach (var s in _sparkles) s.Visible = false; return; }
        var frames = SpriteBank.Frames("fx_sparkle");
        if (_sparkles.Count == 0)
            for (int k = 0; k < 14; k++) { var s = SpriteBank.NewSprite(); _sky.AddChild(s); _sparkles.Add(s); }
        var plan = _sim.Plan;
        for (int k = 0; k < _sparkles.Count; k++)
        {
            // Un éclat bref, puis un long silence, et toujours ailleurs sur la face éclairée.
            float t = _time * 0.45f + k * 0.37f;
            int turn = Mathf.FloorToInt(t);
            float life = (t - turn) * 3.2f;
            _sparkles[k].Visible = life < 1;
            if (life >= 1) continue;
            uint h = Hash(k * 31 + turn, turn * 17 + k);
            float up = k == 0 ? 1 : h % 97 / 97f, along = (h / 97 % 101 / 101f - 0.5f) * (1 - up);
            float x = plan.TileX0 + plan.TileW * (0.5f + along), y = plan.TileY0 + plan.TileD * (1 - up / 2);
            _sparkles[k].Position = Iso.ToScreen(x, y) - new Vector2(0, up * plan.Layers * Iso.BlockLayerH);
            _sparkles[k].Scale = Vector2.One * (k == 0 ? 2.4f : 1.6f) * (Iso.Figure < 1f ? 0.7f : 1f);
            SpriteBank.Show(_sparkles[k], frames[(int)(life * frames.Length)]);
        }
    }

    private readonly List<SteppedPyramid> _stepped = new();

    /// <summary>Les reines suivent le roi avec du retard, l'une après l'autre.</summary>
    private void Queens()
    {
        float done = _sim.Blocks.PlacedCount / (float)_sim.Blocks.Count;
        for (int k = 0; k < _queens.Count; k++)
        {
            int frame = _sim.IsComplete ? 3 : Mathf.FloorToInt((done - 0.5f - k * 0.11f) / 0.12f);
            _queens[k].SelfModulate = frame < 0 ? Colors.Transparent : Colors.White;
            _queens[k].Frame = Math.Clamp(frame, 0, 3);
        }
        for (int k = 0; k < _stepped.Count; k++) _stepped[k].Built = _sim.IsComplete ? 1 : (done - 0.5f - (_queens.Count + k) * 0.11f) / 0.3f;
    }

    private void Quarry()
    {
        int h = _sim.Config.MapHeight, y0 = h / 2 - 24, y1 = h / 2 + 24;
        // Gradins taillés sur les deux bords du fond, éboulis à leur pied.
        for (int y = y0 + 1; y <= y1; y++) Still("quarry_1x1_wall_straight", 6.5f, y + 0.5f, flip: true);
        for (int x = 7; x <= 18; x++) Still("quarry_1x1_wall_straight", x + 0.5f, y0 + 0.5f);
        Still("quarry_1x1_wall_corner", 6.5f, y0 + 0.5f);
        for (int y = y0 + 3; y < y1; y += 4)
        {
            uint n = Hash(3, y);
            float x = 8.5f + n % 5;
            if (n % 3 == 0) Still("quarry_1x1_rubble", x, y + 0.5f);
            else if (n % 3 == 1) Still($"stock_limestone_1x1_lvl{1 + n % 4}", x, y + 0.5f);
            else Still(n % 2 == 0 ? "rock_large" : "rock_medium", x, y + 0.5f);
        }
    }

    /// <summary>La paroi laissée au nord et à l'ouest par la taille du plateau, et des éclats à son pied.</summary>
    private void Terrace()
    {
        if (_sim.Config.Monument.Groundwork?.Terrace is not { } t) return;
        int x0 = _sim.Plan.TileX0 - t.Gap, y0 = _sim.Plan.TileY0 - t.Gap, east = 0, south = 0;
        while (At(x0 + 1 + east, y0) == Terrain.Rock) east++;
        while (At(x0, y0 + 1 + south) == Terrain.Rock) south++;
        _rock = new RockTerrace();
        _rock.Init(x0, y0, east, south);
        _entities.AddChild(_rock);
        // Rien ne pousse sur la paroi ; quelques éclats sont restés à son pied.
        for (int k = -2; k <= east; k++) for (int d = -2; d <= 0; d++) _taken.Add((x0 + k, y0 + d));
        for (int k = -2; k <= south; k++) for (int d = -2; d <= 0; d++) _taken.Add((x0 + d, y0 + k));
        for (int k = 1; k < east; k++) if (Hash(x0 + k, 11) % 3 == 0) Still(Hash(k, 12) % 2 == 0 ? "quarry_1x1_rubble" : "rock_medium", x0 + k + 0.5f, y0 + 1.5f);
        for (int k = 2; k < south; k += 3) Still("rock_medium", x0 + 1.5f, y0 + k + 0.5f);
    }

    private void Props()
    {
        var site = _sim.Site;
        var yd = site.YardTiles; var q = site.QuayTiles; var hp = site.HeapTiles;
        // Au nord de l'entrepôt, hors des allées des traîneaux (Simulation.Traffic.cs) : bois, cordages, outils.
        Place("stock_cedar_1x1_lvl4", yd.X0 - 0.8f, yd.Y0 - 4f); Place("stock_rope_1x1_lvl3", yd.X0 + 7.4f, yd.Y0 - 4f);
        Place("beams_lashed", yd.X0 + 2f, yd.Y0 - 4.4f); Place("wedges", yd.X0 + 5f, yd.Y0 - 4.1f);
        Place("packing_stones", yd.X0 + 0.6f, yd.Y0 - 5.6f); Place("rope_coils", yd.X1 + 7f, yd.Y0 + 0.4f);
        // Quai : marchandises du Nil, palan et appontement. Dans un bassin, elles s'écartent du mur, que longent les traîneaux.
        float aside = site.BasinTiles != null ? 1.5f : 0;
        Place("balance_idle", q.X1 - 0.6f, q.Y0 + 0.4f);
        Place("stock_grain_1x1_lvl3", q.X0 + 0.5f + aside, q.Y0 + 2.2f); Place("stock_beer_1x1_lvl3", q.X0 + 1.7f + aside, q.Y0 + 2f);
        Place("stock_cedar_1x1_lvl3", q.X0 + 0.5f + aside, q.Y1 - 1.9f); Place("stock_rope_1x1_lvl2", q.X0 + 1.8f + aside, q.Y1 - 1.8f);
        // Calcaire de Tourah apporté par la crue, au nord du quai, hors du chemin des traîneaux.
        if (_sim.HasFlood) for (int k = 0; k < 10; k++) _tourah.Add(Place("stock_limestone_1x1_lvl1", aside > 0 ? q.X0 + 1.9f + k % 5 * 0.5f : q.X0 + 0.4f + k % 5 * 1.15f, aside > 0 ? q.Y0 + 3f + k / 5 * 0.7f : q.Y0 - 0.9f - k / 5 * 1.1f));
        // Tas de gravats : il grandit et diminue avec le stock.
        float hx = (hp.X0 + hp.X1 + 1) / 2f, hy = (hp.Y0 + hp.Y1 + 1) / 2f;
        foreach (var (dx, dy) in new[] { (0f, 0f), (-1.1f, 0.5f), (0.6f, -1.1f), (-0.5f, -1f), (0.4f, 1.1f), (-1.4f, -0.8f), (1.3f, -0.2f) }) _heap.Add(Place("stock_rubble_1x1_lvl1", hx + dx - 0.6f, hy + dy));
        // Puits de la galerie : chevalement au-dessus du trou.
        if (_sim.HasShaft)
        {
            Place("scaffold_1x1_ladder_full", _sim.ShaftX + 0.5f, _sim.ShaftY + 0.5f);
            Place("stock_sand_1x1_lvl3", _sim.ShaftX - 1f, _sim.ShaftY + 0.2f);
        }
        // Foyers du village et du camp.
        foreach (var b in _sim.Camp)
        {
            if (b.Kind == "house2_1") { Animate("fx_campfire", X(b, 3.4f), Y(b, 3.4f), 8f); Animate("ouvrier_eat_se", X(b, 2.7f), Y(b, 3.4f), 4f); Animate("ouvrier_eat_s", X(b, 3.2f), Y(b, 2.75f), 4f); }
            if (b.Kind == "bakery") { Animate("boulanger_knead_se", X(b, -0.5f), Y(b, 1.4f), 5f); Place("stock_grain_1x1_lvl2", X(b, -0.4f), Y(b, 2.2f)); }
            if (b.Kind == "granary" && _sim.Supply != null) // le grain et la bière montrent ce que contient le grenier
            {
                foreach (var (dx, dy) in new[] { (-0.7f, 1.6f), (0.1f, 2.0f), (0.9f, 2.4f) }) _grain.Add(Place("stock_grain_1x1_lvl1", X(b, dx), Y(b, dy)));
                _beer = Place("stock_beer_1x1_lvl1", X(b, 1.9f), Y(b, 1.7f));
            }
            if (b.Kind == "rest_shelter") Animate("duo_chat_se", X(b, 0.6f), Y(b, 2.5f), 3f);
            if (b.Kind == "carpentry") { Animate("charpentier_saw_se", X(b, 1f), Y(b, 2.5f), 7f); Place("stock_cedar_1x1_lvl2", X(b, 2.6f), Y(b, 1.4f)); }
            if (b.Kind == "ropewalk") Animate("charpentier_lash_se", X(b, 1.4f), Y(b, 1.6f), 5f);
            if (b.Kind == "stone_workshop") { Animate("tailleur_chisel_se", X(b, 0.8f), Y(b, 2.5f), 8f); Animate("tailleur_chisel_s", X(b, 2.6f), Y(b, 1f), 8f); }
        }
    }

    // Point voisin d'un bâtiment, compté en tuiles depuis son coin ; à l'échelle réelle, tout se resserre autour de lui.
    private static float X(Simulation.Simulation.CampBuilding b, float x) => b.X + b.Width / 2f + (x - b.Width / 2f) * Nearness(b);
    private static float Y(Simulation.Simulation.CampBuilding b, float y) => b.Y + b.Depth / 2f + (y - b.Depth / 2f) * Nearness(b);
    private static float Nearness(Simulation.Simulation.CampBuilding b) => b.Kind.StartsWith("house") ? 1f : Mathf.Min(1f, Iso.Figure * 1.6f);

    /// <summary>Case libre pour une plante : ni piste, ni ouvrage, ni couloir de circulation du chantier.</summary>
    private bool Free(int x, int y)
    {
        if (!_sim.Grid.InBounds(x, y) || At(x, y) != Terrain.Sand || _taken.Contains((x, y))) return false;
        if (_sim.StoryPrecinct && Surroundings.Precinct is var p && x >= p.X0 - 2 && x <= p.X1 + 2 && y >= p.Y0 - 2 && y <= p.Y1 + 2) return false; // la future enceinte
        var s = _sim.Site;
        return !(x > 18 && x < s.NileX0 - 1 && y > s.EntryY - 11 && y < s.YardTiles.Y1 + 11);
    }

    /// <summary>Un affleurement couvre près de trois cases de côté : rien d'autre ne doit s'y trouver.</summary>
    private bool Room(int x, int y)
    {
        for (int b = -2; b <= 2; b++) for (int a = -2; a <= 2; a++) if (!Free(x + a, y + b)) return false;
        return true;
    }

    private static readonly string[] Outcrops = { "bible_chaos_rocheux", "bible_dune_rochers", "bible_gradins_calcaire", "bible_dalle_calcaire_fendue", "bible_dune_rochers", "bible_plateau_pierreux", "bible_ouadi", "bible_colline_sentier", "bible_plateau_silex", "bible_dune_croissant", "bible_carriere_abandonnee" };

    private void Outcrop(int x, int y, uint h, bool flip)
    {
        Still(Outcrops[h / 512 % (uint)Outcrops.Length], x + 0.5f, y + 0.5f, flip);
        for (int b = -1; b <= 1; b++) for (int a = -1; a <= 1; a++) _taken.Add((x + a, y + b));
    }

    private void Plants()
    {
        var g = _sim.Grid;
        int n0 = _sim.Site.NileX0, n1 = n0 + 9;
        int clump = Iso.Figure < 1f ? 6 : 1; // à l'échelle réelle, une case fait 10 m : une touffe n'y suffit pas
        var centers = _sim.Camp.Select(b => (b.X, b.Y)).ToArray();
        for (int y = 0; y < g.Height; y++)
            for (int x = 0; x < g.Width; x++)
            {
                uint h = Hash(x, y);
                float ox = 0.25f + h % 50 / 100f, oy = 0.25f + h / 64 % 50 / 100f;
                int v = 1 + (int)(h / 4096 % 3);
                bool flip = (h & 1) == 0;
                if (At(x, y) == Terrain.Water)
                {
                    // Papyrus et roseaux les pieds dans l'eau, sauf devant le quai.
                    bool bank = (x == n0 || x == n1) && !_taken.Contains((x, y));
                    if (bank && !(x == n0 && Math.Abs(y - _sim.Site.PortY) < 8) && h % 100 < 46)
                        for (int k = 0; k < clump; k++)
                        {
                            uint r = Hash(x * 16 + k, y * 16 + 5);
                            float edge = clump == 1 ? 0.35f : 0.12f + r % 30 / 100f;
                            Still(r % 3 == 0 ? $"reeds_f0{1 + r / 8 % 3}" : $"papyrus_f0{1 + r / 8 % 3}", x + (x == n0 ? edge : 1 - edge), clump == 1 ? y + oy : y + r / 64 % 100 / 100f, (r & 1) == 0);
                        }
                    continue;
                }
                if (!Free(x, y)) continue;
                int nile = x < n0 ? n0 - 1 - x : x - n1 - 1;
                uint roll = h / 7 % 1000;
                if (clump > 1 && nile is 0 or 5 or 6 && roll < 420)
                    for (int k = 0; k < 3; k++) // une palmeraie plutôt qu'un arbre tous les dix mètres
                    {
                        uint r = Hash(x * 16 + k, y * 16 + 9);
                        Still($"palm_{(r % 4 == 0 ? "small" : r % 4 == 1 ? "large" : "medium")}_f0{1 + r / 8 % 3}", x + r / 32 % 100 / 100f, y + r / 4096 % 100 / 100f, (r & 1) == 0);
                    }
                if (nile == 0) { if (roll < 220) Still($"palm_{(v == 1 ? "small" : "large")}_f0{v}", x + ox, y + oy, flip); else if (roll < 420) Still($"reeds_f0{v}", x + ox, y + oy, flip); }
                else if (_around != null && nile < (x < n0 ? _around.Cultivated.West : _around.Cultivated.East)) { if (Mathf.PosMod(y, 7) == 3 && roll < 160) Still($"palm_medium_f0{v}", x + ox, y + oy, flip); }
                else if (nile is 5 or 6) { if (roll < 210) Still(v == 2 ? $"doum_f0{v}" : $"palm_{(v == 1 ? "medium" : "large")}_f0{v}", x + ox, y + oy, flip); }
                else if (nile < 5) { if (Mathf.PosMod(y, 7) == 3 && roll < 130) Still($"palm_medium_f0{v}", x + ox, y + oy, flip); }
                else
                {
                    int village = centers.Min(c => Math.Max(Math.Abs(c.X - x), Math.Abs(c.Y - y)));
                    if (village is >= 2 and <= 4 && roll < 75) Still($"palm_{(v == 1 ? "small" : v == 2 ? "medium" : "large")}_f0{v}", x + ox, y + oy, flip);
                    else if (village is >= 2 and <= 5 && roll < 95) Still(v == 1 ? "bible_sycomore" : "bible_palmier_dattier", x + ox, y + oy, flip);
                    else if (clump > 1 && nile > 12 && roll >= 990 && Room(x, y)) Outcrop(x, y, h, flip);
                    else if (roll < 5) Still(v == 1 ? "bible_acacia_nilotica" : $"acacia_f0{v}", x + ox, y + oy, flip);
                    else if (roll < 14) Still($"tamarisk_f0{v}", x + ox, y + oy, flip);
                    else if (roll < 30) Still($"scrub_f0{v}", x + ox, y + oy, flip);
                    else if (roll < 38) Still(v == 1 ? "rock_large" : v == 2 ? "rock_medium" : "rock_small", x + ox, y + oy, flip);
                }
            }
    }

    private void Animals()
    {
        var site = _sim.Site;
        int vy = site.YardTiles.Y1 + 13, ex = site.EntryX;
        for (int k = 0; k < 4; k++) Animate(k % 2 == 0 ? "chevre_graze_se" : "mouton_graze_se", ex - 14.5f - k % 2 * 1.4f, vy + 2 + k * 1.3f, 4f, k % 3 == 0);
        Animate("chat_sleep_se", ex - 7.4f, vy + 2.6f, 1f);
        for (int k = 0; k < 3; k++) Animate("oie_walk_se", site.NileX0 - 1.6f - k * 0.5f, site.PortY + 12.5f + k * 0.6f, 4f);
        for (int k = 0; k < 4; k++) Animate(k % 2 == 0 ? "ibis_wade_se" : "canard_swim_se", site.NileX0 + 0.9f + k % 2 * 0.6f, site.PortY - 10 - k * 4, 3f, k > 1);
        string[] kinds = { "ibis", "heron", "kite", "ibis", "ibis" };
        for (int k = 0; k < kinds.Length; k++)
        {
            var s = SpriteBank.NewSprite();
            s.Scale = Vector2.One * SizeOf("fx_bird_" + kinds[k]);
            _sky.AddChild(s);
            var origin = Iso.ToScreen(_sim.Config.MapWidth / 2f, _sim.Config.MapHeight / 2f);
            _birds.Add(new Bird { Sprite = s, Frames = SpriteBank.Frames("fx_bird_" + kinds[k]), Phase = k * 1.7f, At = origin + new Vector2(-3000 + k * 1300, -1100 + k * 470), Velocity = new Vector2(120 + k * 9, 14 - k * 9) * Iso.Figure });
        }
        // Barques de pêche et bateaux, au large de la voie du bateau de Tourah. Le Nil coule vers le nord : on le descend à la rame, on le remonte à la voile.
        foreach (var (name, x, y, v) in new[] { ("skiff", 7.9f, 20f, -0.5f), ("cargo_rowing", 8.2f, 80f, -0.9f), ("skiff", 2.8f, 104f, 0.45f), ("cargo_sail", 3f, 8f, 0.7f),
                     ("cargo_rowing", 7.4f, 50f, -0.7f), ("cargo_sail", 3.4f, 48f, 0.6f), ("cargo_rowing", 8.6f, 112f, -0.8f), ("skiff", 8.8f, 66f, -0.4f) })
        {
            var s = Place($"boat_{name}_se", site.NileX0 + x, y, true);
            _boats.Add(new Drifter { Sprite = s, X = site.NileX0 + x, Y = y, Speed = v, Name = v > 0 ? $"boat_{name}_se" : $"boat_{name}_ne", Flip = v > 0 });
        }
        // Dessinés dans le bon sens, sans sillage : lents, loin du bord.
        foreach (var (name, x, y, v) in new[] { ("bible_voile_so", 5.2f, 30f, 0.55f), ("bible_rameurs_ne", 6.4f, 94f, -0.7f), ("bible_chaland_ne", 5.8f, 64f, -0.45f), ("bible_radeau_so", 2.1f, 76f, 0.2f) })
            _boats.Add(new Drifter { Sprite = Place(name, site.NileX0 + x, y), X = site.NileX0 + x, Y = y, Speed = v, Name = name });
    }

    private void People()
    {
        var site = _sim.Site;
        int ex = site.EntryX, ey = site.EntryY;
        var yd = site.YardTiles; var q = site.QuayTiles;
        int quayY = Math.Max(ey + 6, _sim.Plan.TileY0 + _sim.Plan.TileD + 2);
        Walker("contremaitre_stand", "contremaitre_order", 0f, 0f, 1, (ex + 1.6f, ey + 2.6f));
        Walker("contremaitre_stand", "contremaitre_order", 0f, 0f, 7, (17.2f, _sim.Config.MapHeight / 2f - 5));
        Walker("scribe_stand", "scribe_count", 0f, 0f, 1, (yd.X1 + 5.6f, yd.Y0 + 0.9f));
        Walker("scribe_stand", "scribe_write", 0f, 0f, 7, (q.X0 + (site.BasinTiles != null ? 2.4f : 1.2f), q.Y0 + 4.1f));
        Walker("architecte_walk", "architecte_plan", 1.0f, 9f, 1, (_sim.Plan.TileX0 - 0.5f, quayY - 1.8f), (_sim.Plan.TileX0 + 5.5f, quayY - 1.8f), (_sim.Plan.TileX0 + 2.5f, quayY - 1.7f));
        Walker("pretre_stand", "pretre_stand", 0f, 0f, 0, (_sim.Plan.TileX0 + _sim.Plan.TileW / 2f + 1.6f, _sim.Plan.TileY0 + _sim.Plan.TileD + 5.7f));
        // Porteurs d'eau : ils longent les pistes sans gêner les traîneaux, une fois la technique comprise.
        Walker("porteur_eau_walk", "porteur_eau_pour", 1.5f, 3.6f, -1, (ex + 16f, quayY + 3.6f), (ex + 8f, quayY + 3.6f), (ex + 12f, quayY + 3.6f));
        Walker("porteur_eau_walk", "porteur_eau_pour", 1.5f, 3.6f, -1, (ex + 9f, ey + 4.2f), (ex + 13f, ey + 4.2f));
        Walker("porteur_eau_walk", "porteur_eau_pour", 1.5f, 3.6f, -1, (q.X0 - 3f, quayY + 3f), (ex + 19f, quayY + 3f), (ex + 24f, quayY + 3f));
        _water.AddRange(_strollers.TakeLast(3).Select(w => w.Sprite));
        // Ânes de bât entre le quai et le village, et le chien du camp.
        int vy = yd.Y1 + 11;
        Walker("ane_pack_walk", "ane_pack_walk", 1.3f, 0f, -1, (q.X0 - 1f, quayY + 2.8f), (ex + 8f, vy + 1f), (ex - 10f, vy + 1f), (ex + 8f, vy + 1.6f));
        Walker("ane_pack_walk", "ane_pack_walk", 1.3f, 0f, -1, (ex + 6f, vy + 1.2f), (ex - 10f, vy + 1f), (ex + 8f, vy + 1.6f), (q.X0 - 1f, quayY + 2.8f));
        Walker("chien_trot", "chien_sit", 2.4f, 4f, 1, (ex - 9f, vy + 0.6f), (ex + 2f, vy + 0.4f), (ex - 3f, ey + 10.6f + 7));
    }

    private void Walker(string walk, string rest, float speed, float pause, int restDir, params (float x, float y)[] path)
    {
        var s = SpriteBank.NewSprite();
        s.Scale = Vector2.One * SizeOf(walk);
        _entities.AddChild(s);
        _all.Add(s);
        _strollers.Add(new Stroller
        {
            Sprite = s, Walk = SpriteBank.Clip(walk), Rest = SpriteBank.Clip(rest), Path = path.Select(p => new Vector2(p.x, p.y)).ToArray(),
            At = new Vector2(path[0].x, path[0].y), Speed = speed * Iso.Figure, PauseTime = pause, RestDir = restDir, Phase = _strollers.Count * 0.7f, Pause = speed == 0 ? float.PositiveInfinity : 0,
        });
    }

    // ------------------------------------------------------------------ animation

    public void Refresh(double delta, Rect2 view, int gameSpeed, float pace)
    {
        float dt = (float)delta * Math.Min(gameSpeed, 3);
        _time += dt;
        if (_underground) { Torches(); return; }
        var near = view.Grow(260);

        foreach (var l in _loops)
        {
            int f = (int)((_time + l.Phase) * l.Fps) % l.Frames.Length;
            if (f == l.Shown || (l.Shown >= 0 && !near.HasPoint(l.Sprite.Position))) continue;
            l.Shown = f;
            SpriteBank.Show(l.Sprite, l.Frames[f], l.Flip);
        }
        float moved = (float)delta * Math.Min(pace, 3f);
        // Les passants hors de vue s'arrêtent : seuls ceux qu'on regarde coûtent.
        foreach (var w in _strollers) if (w.Shown.clip == null || near.HasPoint(w.Sprite.Position)) Stroll(w, moved);
        foreach (var b in _birds)
        {
            b.At += b.Velocity * dt;
            if (b.At.X > Iso.ToScreen(_sim.Config.MapWidth, 0).X) b.At.X -= Iso.ToScreen(_sim.Config.MapWidth * 2, 0).X;
            b.Sprite.Position = b.At + new Vector2(0, Mathf.Sin(_time * 0.8f + b.Phase) * 14f);
            SpriteBank.Show(b.Sprite, b.Frames[(int)((_time + b.Phase) * 7f) % b.Frames.Length]);
        }
        foreach (var b in _boats)
        {
            b.Y = Mathf.PosMod(b.Y + b.Speed * moved + 8, _sim.Config.MapHeight + 16) - 8;
            b.Sprite.Position = Iso.ToScreen(b.X, b.Y) + new Vector2(0, 2f * Mathf.Sin(_time * 1.4f + b.X));
            SpriteBank.Show(b.Sprite, SpriteBank.Get(b.Name), b.Flip);
        }
        bool wet = _sim.Skills?.Has("sable_mouille") ?? true;
        foreach (var s in _water) s.SelfModulate = wet ? Colors.White : Colors.Transparent;
        Hands();
        Heap();
        Annexes();
        Queens();
        Sparkles();
    }

    private void Stroll(Stroller w, float dt)
    {
        bool resting = w.Pause > 0;
        if (resting) { w.Pause -= dt; }
        else
        {
            var d = w.Path[w.Next] - w.At;
            float step = w.Speed * dt;
            if (d.Length() <= step) { w.At = w.Path[w.Next]; w.Next = (w.Next + 1) % w.Path.Length; w.Pause = w.PauseTime; }
            else
            {
                w.At += d.Normalized() * step;
                if (Clip.ShouldTurn(w.Dir, d.X, d.Y)) w.Dir = Clip.Direction(d.X, d.Y);
            }
        }
        var clip = resting ? w.Rest : w.Walk;
        int dir = resting && w.RestDir >= 0 ? w.RestDir : w.Dir;
        int frame = (int)((_time + w.Phase) * (resting ? 3.5f : 9f)) % clip.Length;
        w.Sprite.Position = Iso.ToScreen(w.At.X, w.At.Y);
        if (w.Shown == (clip, dir, frame)) return;
        w.Shown = (clip, dir, frame);
        SpriteBank.Show(w.Sprite, clip.Frame(dir, frame), Clip.Mirrored(dir));
    }

    private readonly List<Sprite2D> _grain = new();
    /// <summary>Tas du quai : un cran pour cinq blocs, deux cents en tout.</summary>
    private readonly List<Sprite2D> _tourah = new();
    private Sprite2D? _beer;
    private int _tourahLevel = -1, _grainLevel = -1, _beerLevel = -1;

    private void Stores()
    {
        if (_sim.Supply is not { } s || _grain.Count == 0) return;
        int people = _sim.Workers.Count;
        int level = (int)MathF.Ceiling(s.MonthsLeft(people) / SupplyState.GranaryMonths * _grain.Count * 4);
        int beer = Math.Clamp((int)MathF.Ceiling(s.Beer / (people * SupplyState.JugsPerRation * SupplyState.FreshDays) * 4), 0, 4);
        if (level != _grainLevel)
        {
            _grainLevel = level;
            for (int k = 0; k < _grain.Count; k++) Pile(_grain[k], "stock_grain", Math.Clamp(level - k * 4, 0, 4));
        }
        if (beer != _beerLevel && _beer != null) Pile(_beer, "stock_beer", _beerLevel = beer);
    }

    private static void Pile(Sprite2D sprite, string stock, int level)
    {
        sprite.SelfModulate = level == 0 ? Colors.Transparent : Colors.White;
        if (level > 0) SpriteBank.Show(sprite, SpriteBank.Get($"{stock}_1x1_lvl{level}"));
    }

    private void Heap()
    {
        Stores();
        int stone = (_sim.StoneStock + 4) / 5;
        if (stone != _tourahLevel)
        {
            _tourahLevel = stone;
            for (int k = 0; k < _tourah.Count; k++) Pile(_tourah[k], "stock_limestone", Math.Clamp(stone - k * 4, 0, 4));
        }
        int level = Math.Min(_heap.Count * 4, (_sim.Site.Rubble + 2) / 3);
        if (level == _heapLevel) return;
        _heapLevel = level;
        for (int k = 0; k < _heap.Count; k++)
        {
            int l = Math.Clamp(level - k * 4, 0, 4);
            _heap[k].SelfModulate = l == 0 ? Colors.Transparent : Colors.White;
            if (l > 0) SpriteBank.Show(_heap[k], SpriteBank.Get($"stock_rubble_1x1_lvl{l}"));
        }
    }

    private Sprite2D? _temple;
    private int _templeShown = -1;

    /// <summary>Temple bâti sur ordre du roi : rien, puis ses murs, puis les offrandes. De brique, il garde la couleur de l'enduit de terre.</summary>
    private void Temple()
    {
        if (_temple == null) return;
        int stage = _sim.TempleProgress switch { 0 => 0, < 1 => 1, _ => 2 };
        if (stage == _templeShown) return;
        _templeShown = stage;
        _temple.SelfModulate = stage == 0 ? Colors.Transparent : _sim.TempleInBrick ? new Color("d9ab7d") : Colors.White;
        SpriteBank.Show(_temple, SpriteBank.Get($"djoser_temple_north_{(stage == 2 ? "idle" : "build02")}"));
    }

    /// <summary>Le complexe funéraire suit le monument : sable nu, chantier à partir du troisième gradin, puis achevé.</summary>
    private void Annexes()
    {
        Temple();
        if (_valley != null)
        {
            // Le temple bas monte quand la pyramide est à mi-hauteur ; la chaussée haute le suit et rejoint l'enceinte vers la fin.
            float raised = _sim.Blocks.PlacedCount / (float)Math.Max(1, _sim.Blocks.Count);
            _valley.Show((raised - 0.4f) / 0.3f, (raised - 0.5f) / 0.45f);
            foreach (var wall in _covered) wall.Visible = raised < 0.45f && !_underground;
        }
        int stage = _sim.IsComplete ? 2 : _sim.Site.AllPlaced || _sim.Site.CurrentCourse >= _sim.Plan.Courses.Count / 3 ? 1 : 0;
        if (stage == _annexStage) return;
        _annexStage = stage;
        foreach (var (s, name) in _annexes)
        {
            s.SelfModulate = stage == 0 ? Colors.Transparent : Colors.White;
            SpriteBank.Show(s, SpriteBank.Get($"djoser_{name}_{(stage == 2 ? "idle" : "build02")}"));
        }
    }

    /// <summary>Une torche toutes les quatre cases de galerie creusée, avec sa lueur.</summary>
    private void Torches()
    {
        if (_sim.DigPlanNext != _lit)
        {
            _lit = _sim.DigPlanNext;
            foreach (var c in _deep.GetChildren()) c.QueueFree();
            _flames.Clear();
            var add = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
            foreach (int cell in _sim.DigPlan)
            {
                var (x, y, _) = _sim.Grid.Coords(cell);
                if (_sim.Grid.Cells[cell] != Terrain.Gallery || x % 4 != 0 || _sim.Grid.Get(x, y - 1, Grid.Underground) != Terrain.Rock) continue;
                var at = Iso.ToScreen(x + 0.5f, y + 0.12f);
                _deep.AddChild(new Sprite2D { Texture = TombArt.Glow(), Material = add, Position = at + new Vector2(0, 6), Scale = new Vector2(4.2f, 3f), Modulate = new Color(1, 1, 1, 0.75f) });
                var flame = SpriteBank.NewSprite("fx_torch_stand_0", at);
                _deep.AddChild(flame);
                _flames.Add(flame);
            }
        }
        var frames = SpriteBank.Frames("fx_torch_stand");
        for (int k = 0; k < _flames.Count; k++) SpriteBank.Show(_flames[k], frames[(int)(_time * 8f + k * 2) % frames.Length], true, 14);
    }

    private readonly List<Sprite2D> _flames = new();
}
