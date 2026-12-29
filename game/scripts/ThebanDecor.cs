using Godot;
using Imhotep.Simulation.Excavation;

namespace Imhotep.Game;

/// <summary>Ce que partagent les abords de Karnak et de Louxor : la rive du Nil, les rues de Thèbes, la butte de terre, les gestes et les bateaux.</summary>
public abstract partial class ThebanDecor : Node2D
{
    private readonly List<(Sprite2D Sprite, SpriteCell[] Frames, float Fps, float Phase)> _loops = new();
    private readonly List<(Sprite2D Sprite, float Y, float Speed)> _boats = new();
    protected Vector2 _foot;
    private ShaderMaterial _land = null!;
    protected TombSimulation _sim = null!;
    protected ScenicBatch _still = null!, _far = null!;
    private Mound _mound = null!;
    protected float _time, _flood;
    public bool Outside { get; set; }

    /// <summary>Le sol et le fleuve. « west » : le Nil coule le long de y, à l'ouest d'un monument tourné vers le nord.</summary>
    protected void Land(TombSimulation sim, Vector2 origin, float bank, float otherBank, bool west = false, bool fields = false)
    {
        _sim = sim;
        _foot = new Vector2(sim.Plan.FacadeAt.X, sim.Plan.FacadeAt.Y);
        var noise = new NoiseTexture2D { Width = 256, Height = 256, Seamless = true, GenerateMipmaps = true, Normalize = true, Noise = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.Perlin, Frequency = 0.03f, FractalOctaves = 3, Seed = 23 } };
        _land = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/rive.gdshader") };
        _land.SetShaderParameter("sable", TombArt.Ground(0));
        _land.SetShaderParameter("bruit", noise);
        _land.SetShaderParameter("pied", _foot);
        _land.SetShaderParameter("nil", new Vector2(bank, otherBank));
        if (fields) _land.SetShaderParameter("champs", true);
        if (west) { _land.SetShaderParameter("est", true); _land.SetShaderParameter("aval", 1f); }
        var ground = new Rect2(origin, Vector2.Zero).Grow(60000);
        AddChild(new Polygon2D { Material = _land, ZIndex = -28, Position = -origin, Polygon = new[] { ground.Position, new Vector2(ground.End.X, ground.Position.Y), ground.End, new Vector2(ground.Position.X, ground.End.Y) } });
    }

    /// <summary>La butte de terre près du dépôt de déblais, puis la réserve du décor immobile.</summary>
    protected void Heap(Node2D entities, float dx, float dy)
    {
        var dump = new Vector2(_sim.Yard!.Dump[0], _sim.Yard.Dump[1]);
        entities.AddChild(_mound = new Mound { Position = Iso.ToScreen(_foot.X + dump.X + dx, _foot.Y + dump.Y + dy), TextureRepeat = TextureRepeatEnum.Enabled });
        entities.AddChild(_still = new ScenicBatch { Name = "Autour" });
        AddChild(_far = new ScenicBatch { Name = "Derriere", ZIndex = -25, Position = -Iso.ToScreen(_foot.X, _foot.Y) });
    }

    protected void Loop(Node2D entities, string name, float x, float y, float fps) { var s = Put(entities, name + "_0", x, y); _loops.Add((s, SpriteBank.Frames(name), fps, x + 200)); }
    protected void Sail(Sprite2D boat, float across, float speed) => _boats.Add((boat, across, speed));
    /// <summary>Un point du fleuve : le long du courant, puis en travers.</summary>
    protected abstract Vector2 Afloat(float along, float across);

    protected static float Roll(int k, int salt) => ((uint)(k * 73 + salt * 1999) * 2654435761u ^ (uint)(k * 73 + salt * 1999) * 40503u) % 10007 / 10007f;
    /// <summary>Vrai pour ce que le monument cache : dessiné avant lui, avec le sol.</summary>
    protected virtual bool Behind(float x, float y) => false;
    protected void Still(string name, float x, float y, bool flip = false) => (Behind(x, y) ? _far : _still).Add(name, Iso.ToScreen(_foot.X + x, _foot.Y + y), Scenery.SizeOf(name) * (name.StartsWith("palm") || name.StartsWith("doum") ? 0.8f : 1f), flip);

    protected Sprite2D Put(Node2D entities, string name, float x, float y, bool flip = false)
    {
        var s = SpriteBank.NewSprite(name, Iso.ToScreen(_foot.X + x, _foot.Y + y), flip);
        s.Scale = Vector2.One * Scenery.SizeOf(name);
        entities.AddChild(s);
        return s;
    }

    /// <summary>Cours et petits métiers d'une ville du Nouvel Empire.</summary>
    private static readonly string[] Courts =
    {
        "four_a_pain", "tissage", "metier_tisser", "vannerie", "jarres_eau", "kiosque_palmiers", "treille_repas", "puits_abrite", "four_potier", "atelier_faience", "char_abri",
        "menuiserie", "blanchisserie", "chapelle_cobra", "medecin", "scribe_abri", "canards", "enclos_chevres", "grenier_silo", "fabrique_papyrus", "ruches", "salaison", "puits_margelle", "potager_porteur", "bassin_lotus", "bassin_t_chapelle", "treille_papyrus", "four_faience_rond", "coulee_cuivre",
    };

    private static readonly string[] Folk = { "porteuse_jarre", "mere", "fillette", "garcon", "ancien", "potier", "poissonnier", "pretre" };

    /// <summary>Un quartier : des rues serrées de maisons, une cour ou un arbre de temps en temps.</summary>
    protected void Quarter(float x0, float y0, float x1, float y1, int seed)
    {
        int n = seed;
        for (float y = y0; y <= y1; y += 6.6f)
            for (float x = x0 + n % 2 * 2; x <= x1; x += 6.8f)
            {
                n++;
                float r = Roll(n, 41), dx = Roll(n, 42) * 1.6f - 0.8f, dy = Roll(n, 43) * 1.4f - 0.7f;
                if (n % 2 == 0) Still($"bible_{Folk[(int)(Roll(n, 45) * (Folk.Length - 0.01f))]}_{1 + n / 2 % 3}", x + 3.2f + Roll(n, 46), y + 3.4f, n % 4 == 0);
                if (n % 37 == 11) { Still("bible_marche_couvert", x, y); Still("bible_etal_poissonnier", x - 6.4f, y + 5.6f); Still("bible_echoppe", x + 1.5f, y + 5.8f); }
                else if (n % 23 == 7) Still("bible_jardin_clos", x, y);
                else if (r < 0.46f) Still($"house_lvl2_2x2_idle{1 + n % 3}", x + dx, y + dy);
                else if (r < 0.66f) { Still($"house_lvl1_1x1_idle{1 + n % 4}", x + dx - 1, y + dy); Still($"house_lvl1_1x1_idle{1 + (n + 2) % 4}", x + dx + 2.2f, y + dy + 1); }
                else if (r < 0.86f) Still("bible_" + Courts[(int)(Roll(n, 44) * (Courts.Length - 0.01f))], x + dx, y + dy);
                else if (r < 0.90f) Still("bible_sycomore", x + dx, y + dy, n % 2 == 0);
                else if (r < 0.95f) Still($"palm_{(n % 2 == 0 ? "medium" : "large")}_f0{1 + n % 3}", x + dx, y + dy, n % 2 == 0);
                else Still(n % 2 == 0 ? "granary_2x2_idle" : "stock_mudbrick_1x1_lvl4", x + dx, y + dy);
            }
    }

    /// <summary>La butte de terre maigrit quand la salle se remplit, et retrouve sa taille quand on la vide.</summary>
    public void EarthLeft(float mean) => _mound.Set(1 - 0.72f * Mathf.Clamp(mean / 18, 0, 1));

    public virtual void Refresh(float delta)
    {
        float dt = delta * Math.Min(_sim.Speed, 3);
        _time += dt;
        _land.SetShaderParameter("temps", _time);
        _flood = Mathf.MoveToward(_flood, _sim.Date is { Season: Simulation.Supply.Season.Akhet } ? 1 : 0, delta * 0.25f);
        _land.SetShaderParameter("monte", _flood);
        foreach (var (s, frames, fps, phase) in _loops) SpriteBank.Show(s, frames[(int)(_time * fps + phase) % frames.Length]);
        for (int k = 0; k < _boats.Count; k++)
        {
            var (sprite, y, speed) = _boats[k];
            var at = Afloat(Mathf.PosMod(k * 67 + 150 + _time * speed, 320) - 150, y);
            sprite.Position = Iso.ToScreen(_foot.X + at.X, _foot.Y + at.Y) + new Vector2(0, 3 * Mathf.Sin(_time * 1.3f + k));
        }
    }

    /// <summary>La butte où l'on prend la terre et où on la rapporte.</summary>
    private partial class Mound : Node2D
    {
        private float _size = 1;
        public void Set(float size) { size = MathF.Round(size, 2); if (size == _size) return; _size = size; QueueRedraw(); }

        public override void _Draw()
        {
            var grain = TombArt.Ground(0, 0.8f);
            foreach (var (x, y, r, h) in new[] { (-9f, -3f, 8f, 4f), (6f, -4f, 9f, 5f), (0f, 0f, 12f, 7f) })
            {
                float s = MathF.Cbrt(_size), radius = r * s, high = h * s;
                const int n = 26;
                DrawColoredPolygon(Enumerable.Range(0, n).Select(k => HallView.P(x + 2.5f + radius * 1.12f * Mathf.Cos(k * Mathf.Tau / n), y - 2 + radius * 1.05f * Mathf.Sin(k * Mathf.Tau / n), 0)).ToArray(), new Color(0.22f, 0.12f, 0.14f, 0.2f));
                Vector2 Ring(int k, float t)
                {
                    float a = k * Mathf.Tau / n, bump = 1 + 0.08f * Mathf.Sin(a * 3 + x) + 0.05f * Mathf.Sin(a * 7 + y);
                    return HallView.P(x + radius * bump * t * Mathf.Cos(a), y + radius * bump * t * Mathf.Sin(a), high * (1 - t * t * (1.6f - 0.6f * t)));
                }
                float[] rings = { 1, 0.72f, 0.45f, 0.2f, 0.02f };
                for (int j = 0; j + 1 < rings.Length; j++)
                    for (int i = 0; i < n; i++)
                    {
                        float a = (i + 0.5f) * Mathf.Tau / n, light = 0.92f + 0.2f * (-0.6f * Mathf.Cos(a) + 0.55f * Mathf.Sin(a)) * rings[j];
                        var c = HallView.Earth.Lightened(0.1f) * new Color(light, light, light);
                        Vector2 a0 = Ring(i, rings[j]), a1 = Ring(i + 1, rings[j]), b1 = Ring(i + 1, rings[j + 1]), b0 = Ring(i, rings[j + 1]);
                        // Deux triangles : vu de biais, un quadrilatère du bord peut se croiser, et Godot le refuse.
                        foreach (var points in new[] { new[] { a0, a1, b1 }, new[] { a0, b1, b0 } })
                            if (Math.Abs((points[1] - points[0]).Cross(points[2] - points[0])) > 30) DrawPolygon(points, new[] { c, c, c }, points.Select(p => p / new Vector2(512, 256)).ToArray(), grain);
                    }
            }
        }
    }
}
