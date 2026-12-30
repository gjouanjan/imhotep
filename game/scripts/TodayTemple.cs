using Godot;
using Imhotep.Simulation.Excavation;
using Imhotep.Simulation.Today;

namespace Imhotep.Game;

/// <summary>
/// Un temple ou le Sphinx de nos jours : l'ouvrage du joueur, sans couleurs ni toits, au milieu de ses ruines, des visiteurs et de la ville
/// moderne. Positions en mètres depuis le pied de la façade, comme dans les abords antiques. Les pans de mur et les immeubles sont
/// placés d'après les plans publiés, simplifiés.
/// </summary>
public partial class TodayTemple : TodayWorld
{
    private TombSimulation _sim = null!;
    private Node2D _entities = null!, _ground = null!;
    private Solids _behind = null!, _solids = null!;
    private ScenicBatch _still = null!, _far = null!;
    private Visitors _visitors = null!;
    private ShaderMaterial? _land;
    private Vector2 _foot;
    private float _time;

    /// <summary>La coupe dans le temple, pour regarder le même endroit que dans le monde d'autrefois.</summary>
    public TombRenderer View { get; private set; } = null!;

    private static readonly Color Sandstone = new("d2ab78"), Brick = new("a98560"), Asphalt = new("736a60"), Paving = new("cdb68e"), Lime = new("e0c794");

    public void Init(TombSimulation built)
    {
        string id = built.Config.Tomb.Id;
        _sim = Weathering.Of(built, Book.Of(id));
        _foot = new Vector2(_sim.Plan.FacadeAt.X, _sim.Plan.FacadeAt.Y);
        _entities = new Node2D { Name = "Entites", YSortEnabled = true };
        AddChild(_ground = new Node2D { Name = "Sol", ZIndex = -15 });
        Func<float, float, Vector2> meters = (x, y) => Iso.ToScreen(_foot.X + x, _foot.Y + y);
        AddChild(_behind = new Solids { Name = "Derriere", ZIndex = -24, Ground = meters });
        AddChild(_far = new ScenicBatch { Name = "Jardins", ZIndex = -24 });
        AddChild(View = new TombRenderer { Name = "Coupe" });
        AddChild(_entities);
        View.Init(_sim, _entities);
        _entities.AddChild(_solids = new Solids { Name = "Volumes", Ground = meters });
        _entities.AddChild(_still = new ScenicBatch { Name = "Abords" });
        _entities.AddChild(_visitors = new Visitors { Name = "Visiteurs", Ground = p => Iso.ToScreen(_foot.X + p.X, _foot.Y + p.Y), Hidden = p => View.Built?.Hides(_foot.X + p.X, _foot.Y + p.Y, 0) == true || _sim.IsDomain && Screened(p) });
        switch (id)
        {
            case "karnak_hypostyle": Karnak(); break;
            case "louxor": Luxor(); break;
            case "ramesseum": Ramesseum(); break;
            case "sphinx": Plateau(); break;
            default: Nubia(); break;
        }
        foreach (var s in new[] { _behind, _solids }) s.Build();
        foreach (var b in new[] { _far, _still }) b.Build();
    }

    public override void Refresh(float delta, Rect2 view, float zoom)
    {
        _time += delta;
        _land?.SetShaderParameter("temps", _time);
        View.TextureFilter = _entities.TextureFilter = _ground.TextureFilter = SpriteBank.FilterFor(zoom * Iso.Figure);
        View.Refresh(delta, 1);
        _visitors.Refresh(delta, view);
    }

    // ------------------------------------------------------------------ outils

    private static Vector2 V(float x, float y) => new(x, y);

    /// <summary>Le sable, le fleuve à sa place d'aujourd'hui et les champs.</summary>
    private void Land(float bank, float otherBank, bool along = false, bool fields = true, float down = -1)
    {
        var noise = new NoiseTexture2D { Width = 256, Height = 256, Seamless = true, GenerateMipmaps = true, Normalize = true, Noise = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.Perlin, Frequency = 0.03f, FractalOctaves = 3, Seed = 31 } };
        _land = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/rive.gdshader") };
        _land.SetShaderParameter("sable", TombArt.Ground(0));
        _land.SetShaderParameter("bruit", noise);
        _land.SetShaderParameter("pied", _foot);
        _land.SetShaderParameter("nil", new Vector2(bank, otherBank));
        _land.SetShaderParameter("est", along);
        _land.SetShaderParameter("champs", fields);
        _land.SetShaderParameter("aval", down);
        var r = new Rect2(Iso.ToScreen(_foot.X, _foot.Y), Vector2.Zero).Grow(90000);
        AddChild(new Polygon2D { Material = _land, ZIndex = -28, Polygon = new[] { r.Position, new Vector2(r.End.X, r.Position.Y), r.End, new Vector2(r.Position.X, r.End.Y) } });
    }

    private void Way(float wide, Color c, bool dashes, params Vector2[] path) => Road(_ground, path, wide, c, dashes, p => Iso.ToScreen(_foot.X + p.X, _foot.Y + p.Y));

    private void Flat(float x, float y, float wide, float deep, Color c, int layer = -9) => _ground.AddChild(new Polygon2D
    {
        ZIndex = layer, Color = c, Polygon = new[] { V(x, y), V(x + wide, y), V(x + wide, y + deep), V(x, y + deep) }.Select(p => Iso.ToScreen(_foot.X + p.X, _foot.Y + p.Y)).ToArray(),
    });

    private void Plant(string name, float x, float y, bool behind = false) => (behind ? _far : _still).Add(name, Iso.ToScreen(_foot.X + x, _foot.Y + y), Scenery.SizeOf(name) * (name.StartsWith("palm") || name.StartsWith("doum") ? 0.8f : 1), Roll((int)(x * 9), (int)(y * 7)) < 0.5f);
    private void Palm(float x, float y, int k, bool behind = false) => Plant(Roll(k, 91) < 0.18f ? $"tamarisk_f0{1 + k % 3}" : $"palm_{(k % 3 == 0 ? "medium" : "large")}_f0{1 + k % 3}", x, y, behind);

    /// <summary>Des rues d'immeubles : quelques cours vides, quelques palmiers, des voitures.</summary>
    private void Town(float x0, float y0, float x1, float y1, int seed, bool behind, int low = 2, int high = 6)
    {
        const float lot = 15, street = 7;
        var s = behind ? _behind : _solids;
        Flat(x0 - 4, y0 - 4, x1 - x0 + 8, y1 - y0 + 8, new Color("b39c78"), -9);
        int n = seed * 100, row = 0;
        for (float y = y0; y + 11 <= y1; y += row++ % 2 == 0 ? lot : lot + street)
            for (float x = x0; x + 11 <= x1; x += n % 5 == 4 ? lot + street : lot)
            {
                n++;
                float r = Roll(n, 81);
                if (r < 0.1f) { Palm(x + 5, y + 5, n, behind); Palm(x + 9, y + 8, n + 1, behind); continue; }
                s.Building(x + Roll(n, 82), y + Roll(n, 83), 10.5f + Roll(n, 84) * 3, 10.5f + Roll(n, 85) * 3, low + (int)(Roll(n, 86) * Roll(n, 87) * (high - low + 1)), n);
                if (row % 2 == 1 && r > 0.72f) s.Car(x + 3, y + 17.5f, true, Paints[n % Paints.Length]);
            }
    }

    private static readonly Color[] Paints = { new("e8e6e0"), new("c9cdd0"), new("4a5a6b"), new("8c3a30"), new("d8d2c0"), new("3c3e42") };

    /// <summary>Des cars rangés côte à côte, le nez vers la route.</summary>
    private void Coaches(float x, float y, int count, bool side, bool behind = false)
    {
        for (int k = 0; k < count; k++) if (Roll(k, (int)(x + y)) > 0.18f) (behind ? _behind : _solids).Bus(side ? x : x + k * 4.4f, side ? y + k * 4.4f : y, side, new[] { new Color("2f6f9f"), new Color("c0702c"), new Color("3f8060"), new Color("8a3a4a") }[k % 4]);
    }

    /// <summary>Un tas de blocs écroulés, plus haut au milieu.</summary>
    private static Func<float, float, float> Mound(float high, int seed) => (u, v) =>
        high * MathF.Pow(MathF.Max(0, 1 - MathF.Pow(MathF.Abs(2 * u - 1), 2.4f)), 0.7f) * MathF.Pow(MathF.Max(0, 1 - MathF.Pow(MathF.Abs(2 * v - 1), 2.2f)), 0.7f) * (0.55f + 0.75f * Roll((int)(u * 97), (int)(v * 89) + seed));

    /// <summary>Un mur arasé à hauteur inégale.</summary>
    private static Func<float, float, float> Broken(float low, float high, int seed) => (u, v) =>
        Mathf.Lerp(low, high, 0.5f + 0.5f * MathF.Sin(u * 9 + v * 7 + seed) * MathF.Cos(u * 4 - v * 5 + seed * 2)) + (Roll((int)(u * 40), (int)(v * 40) + seed) - 0.5f) * 1.6f;

    /// <summary>Enceinte de brique crue : assises ondulées, crête fondue.</summary>
    private void Mud(Solids s, float x, float y, float wide, float deep, float high, int seed) =>
        s.Ruin(x, y, wide, deep, 3.5f, (u, v) => high * (0.55f + 0.45f * MathF.Sin(u * 13 + v * 11 + seed) * MathF.Sin(u * 5 + v * 6 + 1)) + Roll((int)(u * 80), (int)(v * 80) + seed) * 0.8f, Brick, 0.9f);

    /// <summary>Derrière la tour du second pylône du Ramesséum, la seule encore debout.</summary>
    private static bool Screened(Vector2 p)
    {
        float d = -53 - p.Y, a = p.X + d;
        return d > 0.4f && a is > 3 and < 29 && 0.8f + 0.816f * d < (a < 16 ? 13 : 9);
    }

    private void Lamp(Solids s, float x, float y)
    {
        s.At(x, y); s.Post(x, y, 0, 5.4f, 0.14f, new Color("4b4f50")); s.Box(x - 0.35f, y - 0.35f, 0.7f, 0.7f, 5.4f, 5.75f, new Color("dfe2dc"));
    }

    /// <summary>Une image du chantier, posée au milieu des visiteurs ou derrière le monument.</summary>
    private void Statue(Action<Node2D> draw, float x, float y, bool behind = false, float faded = 0.85f)
    {
        var n = new Drawn { Paint = draw, Position = Iso.ToScreen(_foot.X + x, _foot.Y + y), Material = HallView.Old(faded), TextureFilter = TextureFilterEnum.LinearWithMipmaps };
        if (behind) { n.ZIndex = -23; AddChild(n); } else _entities.AddChild(n);
    }

    private partial class Drawn : Node2D
    {
        public Action<Node2D> Paint = _ => { };
        public override void _Ready() => TextureRepeat = TextureRepeatEnum.Enabled;
        public override void _Draw() => Paint(this);
    }

    /// <summary>Guide et son groupe, arrêtés devant quelque chose.</summary>
    private void Group(float x, float y, int count, int gaze)
    {
        for (int k = 0; k < count; k++) _visitors.Stand(x + (Roll(k, (int)(x * 3)) - 0.5f) * 4, y + (Roll(k, (int)(y * 5) + 1) - 0.5f) * 3, gaze);
    }

    // ------------------------------------------------------------------ Karnak : x vers le sud, y vers l'ouest

    private void Karnak()
    {
        Land(620, 1050);
        // La grande cour et le premier pylône, jamais fini : trente et un mètres au sud, vingt et un au nord.
        Flat(-50, 14, 100, 84, Paving.Lightened(0.05f), -10);
        Way(9, Paving, false, V(0, 14), V(0, 190));
        foreach (int side in new[] { -1, 1 })
        {
            float top = side > 0 ? 31.6f : 21.7f, x0 = side > 0 ? 5 : -56.5f;
            _solids.Ruin(x0, 98, 51.5f, 14, 2, (u, v) => top - (Roll((int)(u * 26), side + 4) < 0.35f ? 1.1f : 0) - (side < 0 ? 5 * MathF.Max(0, 0.28f - u) * 6 * Roll((int)(u * 26), 3) : 0), Sandstone, 1.1f);
            // Colonnades des bords de la cour, et les béliers rangés là quand on a bâti le pylône.
            float col = side > 0 ? 43 : -45;
            _solids.Ruin(side > 0 ? 48 : -51, 16, 2, 82, 2, Broken(9, 13, side + 7), Sandstone);
            for (int k = 0; k < 14; k++)
            {
                float y = 19 + k * 5.6f;
                if (side > 0 && y is > 28 and < 56) continue; // le temple de Ramsès III
                _solids.At(col, y); _solids.Round(col, y, 1.15f, 0.95f, 0, 9.4f, Sandstone); _solids.Round(col, y, 0.95f, 1.5f, 9.4f, 11.2f, Sandstone.Lightened(0.05f));
                _solids.Box(col - 0.9f, y - 2.8f, 1.8f, 5.6f, 11.2f, 12.6f, Sandstone);
            }
        }
        _solids.Ruin(-5, 100, 10, 10, 2, (u, v) => MathF.Abs(u - 0.5f) > 0.3f ? 17 : 0, Sandstone);
        for (int k = 0; k < 13; k++) Ram(-36, 18 + k * 5.8f, "belier_sud");
        for (int k = 0; k < 6; k++) Ram(35, 62 + k * 5.8f, "belier_nord");
        for (int k = 0; k < 10; k++) { Ram(-8, 122 + k * 5.4f, "belier_sud"); Ram(8, 122 + k * 5.4f, "belier_nord"); }
        // Le kiosque de Taharqa : une colonne sur dix.
        foreach (int side in new[] { -1, 1 })
            for (int k = 0; k < 5; k++)
            {
                float x = side * 7.5f, y = 40 + k * 6.4f;
                bool whole = side > 0 && k == 2;
                _solids.At(x, y);
                _solids.Round(x, y, 1.7f, 1.6f, 0, 0.7f, Sandstone.Darkened(0.05f));
                _solids.Round(x, y, 1.45f, 1.35f, 0.7f, whole ? 17.2f : 1.4f + 2.4f * Roll(k, side + 9), Sandstone);
                if (whole) { _solids.Round(x, y, 1.35f, 2.5f, 17.2f, 20.4f, Sandstone.Lightened(0.06f)); _solids.Box(x - 1, y - 1, 2, 2, 20.4f, 21.2f, Sandstone); }
            }
        // Le temple de Ramsès III, au sud de la cour, et la chapelle de Séthi II, en face.
        _solids.Ruin(30, 30, 62, 24, 2, (u, v) => u < 0.1f ? (MathF.Abs(v - 0.5f) < 0.12f ? 0 : 11 + (Roll((int)(v * 13), 6) < 0.3f ? 1.1f : 0)) : v > 0.92f || v < 0.09f || u > 0.96f ? 8.8f : u > 0.66f ? 7.7f : MathF.Abs(v - 0.5f) > 0.3f && u < 0.6f ? 6.6f : 0, Sandstone);
        _solids.Ruin(-33, 72, 14, 22, 2, (u, v) => 6.6f - (Roll((int)(u * 9), (int)(v * 12)) < 0.2f ? 1.1f : 0), Sandstone.Lightened(0.08f));

        // Derrière la salle, d'est en ouest : salle des fêtes, cour ouverte, sanctuaire de granit, pylônes en tas, deux obélisques debout.
        _behind.Ruin(-39, -240, 78, 38, 2, (u, v) => u is < 0.03f or > 0.97f || v is < 0.05f or > 0.95f ? 5.5f + 2 * Roll((int)(u * 40), (int)(v * 20)) : v is > 0.3f and < 0.62f && u is > 0.2f and < 0.8f ? 7.7f : (int)(u * 13) % 3 == 0 && (int)(v * 9) % 2 == 0 ? 3.3f : 0, Sandstone);
        for (int k = 0; k < 22; k++) { float x = -34 + Roll(k, 11) * 66, y = -198 + Roll(k, 12) * 32; _behind.At(x, y); _behind.Box(x, y, 1 + Roll(k, 13) * 2.4f, 1 + Roll(k, 14) * 1.6f, 0, 0.5f + Roll(k, 15), Sandstone); }
        _behind.Ruin(-26, -164, 52, 40, 2, (u, v) => MathF.Abs(u - 0.5f) < 0.09f && v is > 0.35f and < 0.85f ? 7.7f : (int)(u * 26) % 6 == 0 || (int)(v * 20) % 7 == 0 ? 1.1f + 4.5f * Roll((int)(u * 13), (int)(v * 10)) : 0, Sandstone);
        foreach (float x in new[] { -3f, 3f }) { _behind.At(x, -123); _behind.Box(x - 0.6f, -123.6f, 1.2f, 1.2f, 0, 6.8f, new Color("b5735c")); }
        _behind.Ruin(-24, -118, 48, 9, 2, (u, v) => MathF.Abs(u - 0.5f) < 0.06f ? 0 : Mound(7, 3)(u, v) + 0.6f, Sandstone);
        Obelisk(-11, -101, 1);
        _behind.Ruin(-32, -95, 64, 12, 2, (u, v) => MathF.Abs(u - 0.5f) < 0.05f ? 0 : Mound(9.5f, 5)(u, v) + 0.8f, Sandstone);
        Obelisk(11, -77, 0.7f);
        _behind.Ruin(-52, -67, 104, 13.5f, 2, (u, v) => MathF.Abs(u - 0.5f) < 0.035f ? 0 : 1.6f + Mound(12.5f, 8)(u, v) * (0.75f + 0.25f * MathF.Sin(u * 17)), Sandstone);
        // Le lac sacré, ses gradins du son et lumière, le mur de l'enceinte.
        Flat(62, -190, 70, 84, new Color("cdb384"), -10); Flat(65, -187, 64, 78, new Color("a88a5e"), -10); Flat(68, -184, 58, 72, new Color("4b8180"), -10); Flat(70, -182, 54, 68, new Color("5e9793"), -10);
        _behind.Ruin(72, -208, 50, 16, 2, (u, v) => MathF.Floor((1 - v) * 8) * 0.9f + 0.9f, new Color("c9c2b2"), 0.9f);
        foreach (var (x, y, w, d) in new[] { (-94f, -262f, 250f, 8f), (-94f, -254f, 8f, 366f) }) Mud(_behind, x, y, w, d, 7.5f, (int)x);
        Mud(_solids, -94, 112, 34, 7, 7, 4); Mud(_solids, 58, 112, 96, 7, 7, 5); Mud(_behind, 148, -254, 8, 366, 7, 6);
        // Les pylônes du sud, sur le chemin de Mout.
        _behind.Ruin(62, -78, 12, 46, 2, (u, v) => MathF.Abs(v - 0.5f) < 0.07f ? 0 : 2 + Mound(16, 11)(u * 0.6f + 0.2f, v), Sandstone);
        _behind.Ruin(100, -84, 12, 48, 2, (u, v) => MathF.Abs(v - 0.5f) < 0.07f ? 0 : 6 + Mound(17, 12)(u * 0.5f + 0.25f, v), Sandstone);
        // Musée en plein air au nord : des blocs rangés sur leurs banquettes.
        for (int k = 0; k < 70; k++)
        {
            float x = -86 + k % 7 * 4.2f, y = -44 + k / 7 * 6;
            if (Roll(k, 21) < 0.14f) continue;
            _behind.At(x, y); _behind.Box(x, y, 1.4f + Roll(k, 22) * 1.8f, 1.2f, 0, 0.5f + Roll(k, 23) * 1.1f, Sandstone.Lightened(0.08f * Roll(k, 24)));
        }

        // Dehors : esplanade, cars, ville.
        Flat(-60, 122, 120, 66, new Color("cdb890"), -10);
        Way(9, Asphalt, true, V(-320, 204), V(320, 204));
        Coaches(-56, 168, 9, false); Coaches(28, 168, 8, false);
        _solids.Booth(-24, 150, 9, 5, 3.6f, new Color("e2d5b8"), new Color("a78962")); _solids.Booth(16, 150, 9, 5, 3.6f, new Color("e2d5b8"), new Color("a78962"));
        for (int k = 0; k < 5; k++) _solids.Awning(-56 + k * 5, 134, 3.6f, 3.6f, 2.8f, new Color(new[] { "efe3c6", "c98b52", "7e9aa0" }[k % 3]));
        Town(-330, -250, -112, 150, 3, true); Town(-330, -420, 330, -280, 5, true); Town(172, -240, 330, 160, 7, true);
        Town(-330, 222, -70, 330, 9, false); Town(80, 222, 330, 330, 11, false);
        for (int k = 0; k < 34; k++) { Palm(-60 + k * 3.6f, 194 + Roll(k, 31) * 4, k); if (k % 2 == 0) Palm(-108 + Roll(k, 32) * 9, -240 + k * 10, k, true); if (k % 2 == 1) Palm(136 + Roll(k, 33) * 8, -250 + k * 10, k, true); }
        for (int k = 0; k < 16; k++) { Palm(-104 + Roll(k, 34) * 38, 122 + Roll(k, 35) * 60, k); Palm(66 + Roll(k, 36) * 70, 122 + Roll(k, 37) * 60, k); }
        for (int k = 0; k < 30; k++) Palm(58 + Roll(k, 38) * 84, 14 + Roll(k, 39) * 92 is var y && y is > 26 and < 58 ? y + 34 : y, k, true);
        foreach (float y in new[] { 26f, 60f, 92f }) { _solids.Spotlight(-14, y); _solids.Spotlight(15, y); }
        for (int k = 0; k < 6; k++) { Lamp(_solids, -13, 124 + k * 11); Lamp(_solids, 13, 124 + k * 11); }
        _solids.Panel(-6, 20); _solids.Panel(6, 118);

        // Le plus visité des temples : le long de l'axe, dans la nef, autour du lac.
        _visitors.Stroll(new[] { V(0, 160), V(0, 90), V(-2, 34), V(0, 6), V(0, -20), V(0, -42), V(1, -20), V(1, 8), V(3, 60), V(2, 120) }, 90, 2.6f, 4);
        _visitors.Stroll(new[] { V(0, -6), V(0, -23.2f), V(24, -23.2f), V(46, -23.2f), V(24, -23.2f), V(-26, -23.2f), V(-46, -23.2f), V(-24, -23.2f) }, 40, 0.9f, 5);
        _visitors.Stroll(new[] { V(-20, 30), V(-24, 80), V(16, 82), V(20, 26) }, 26, 3, 4);
        _visitors.Stroll(new[] { V(-40, 142), V(30, 146), V(40, 164), V(-46, 164) }, 26, 3, 3);
        Group(2, 24, 9, 4); Group(-2, -14, 7, 4); Group(13, 57, 8, 6); Group(-1, 132, 8, 4);
        _visitors.Stand(-5, 16, 0, true); _visitors.Stand(5, 118, 0, true); _visitors.Stand(-6, 148, 0, true);
    }

    private void Ram(float x, float y, string name) => Statue(n =>
    {
        n.DrawColoredPolygon(new[] { HallView.P(-2.2f, -0.9f, 0), HallView.P(3.4f, -1.9f, 0), HallView.P(3.4f, -0.2f, 0), HallView.P(-2.2f, 0.9f, 0) }, new Color(0.22f, 0.12f, 0.14f, 0.24f));
        HallView.Picture(n, name, Vector2.Zero);
    }, x, y);

    /// <summary>Obélisque de granit, encore debout parmi les tas de blocs.</summary>
    private void Obelisk(float x, float y, float scale) => Statue(n => HallView.Picture(n, "obelisque", Vector2.Zero, scale), x, y, true, 0.5f);

    // ------------------------------------------------------------------ Louxor : x vers l'ouest, y vers le nord

    private void Luxor()
    {
        Land(128, 560, along: true, down: 1);
        var old = new LouxorDecor.OldTemple { Ruined = true, ZIndex = -23, Position = Iso.ToScreen(_foot.X, _foot.Y), TextureFilter = TextureFilterEnum.LinearWithMipmaps, Material = HallView.Old() };
        AddChild(old);
        // L'esplanade et l'allée des sphinx, dégagée jusqu'à Karnak.
        Flat(-42, 1, 84, 42, Paving.Lightened(0.05f), -10);
        Way(6.5f, Paving, false, V(0, 2), V(0, 420));
        for (int k = 0; k < 52; k++)
            foreach (int side in new[] { -1, 1 })
            {
                float y = 46 + k * 5.2f;
                bool gone = Roll(k, side + 5) < 0.12f;
                Statue(n =>
                {
                    if (gone) { Masonry.Prism(n, Masonry.Box(-1.8f, -0.7f, 3.6f, 1.4f), 0, 0.9f, Masonry.Limestone.Darkened(0.12f), null, 3); return; }
                    n.DrawColoredPolygon(new[] { HallView.P(-2.2f, -0.9f, 0), HallView.P(3.4f, -1.9f, 0), HallView.P(3.4f, -0.2f, 0), HallView.P(-2.2f, 0.9f, 0) }, new Color(HallView.Shade, 0.24f));
                    GateView.Picture(n, side < 0 ? "sphinx_ouest" : "sphinx_est", Vector2.Zero);
                }, side * 7.2f, y);
            }
        // Murs de soutènement de l'allée : la ville moderne est plus haute que le temple.
        foreach (int side in new[] { -1, 1 }) { _solids.At(side * 15, 46); for (int k = 0; k < 46; k++) { float y = 48 + k * 8; _solids.At(side * 15.5f, y + 4); _solids.Box(side * 15.5f - 0.5f, y, 1, 8, 0, 2.4f, new Color("c3a678")); } }
        // Le socle vide de l'obélisque parti à Paris.
        _solids.Panel(13.5f, 18.5f);
        Mosque();
        // La corniche, ses bateaux de croisière, la ville.
        Way(11, Asphalt, true, V(78, -330), V(78, 420));
        Way(7, new Color("bda57e"), false, V(94, -330), V(94, 420));
        for (int k = 0; k < 60; k++) { float y = -300 + k * 12; Palm(101 + Roll(k, 41) * 5, y, k); if (k % 2 == 0) Palm(69 + Roll(k, 42) * 3, y + 5, k); Lamp(_solids, 88.5f, y + 3); if (Roll(k, 43) < 0.45f) _solids.Car(75 + k % 2 * 4, y, false, Paints[k % Paints.Length]); }
        foreach (float y in new[] { -150f, -62f, 40f, 128f }) Cruise(136, y);
        Coaches(48, 96, 8, true); Coaches(48, 20, 5, true);
        Flat(44, 14, 28, 122, new Color("c9b38a"), -10);
        for (int k = 0; k < 4; k++) _solids.Awning(28 + k * 5, 52, 3.6f, 3.6f, 2.8f, new Color(new[] { "efe3c6", "c98b52", "7e9aa0" }[k % 3]));
        _solids.Booth(26, 32, 7, 4.5f, 3.4f, new Color("e2d5b8"), new Color("a78962"));
        Town(-330, -330, -64, 40, 13, true); Town(-330, 56, -26, 400, 15, false); Town(24, 146, 66, 400, 17, false);
        for (int k = 0; k < 40; k++) { Palm(-60 + Roll(k, 44) * 22, -260 + k * 7.2f, k, true); if (k < 26) Palm(36 + Roll(k, 45) * 26, -230 + k * 8.4f, k, true); }
        // Statues et blocs rangés le long de l'enceinte.
        for (int k = 0; k < 60; k++)
        {
            float x = 32 + k % 6 * 4, y = -66 + k / 6 * 5.4f;
            if (Roll(k, 46) < 0.25f) continue;
            _solids.At(x, y); _solids.Box(x, y, 1.2f + Roll(k, 47) * 1.6f, 1.1f, 0, 0.5f + Roll(k, 48), Sandstone.Lightened(0.06f));
        }
        foreach (float x in new[] { -20f, -5f, 5f, 21f }) _solids.Spotlight(x, 11.5f);

        _visitors.Stroll(new[] { V(0, 90), V(0, 40), V(-3, 14), V(0, 0), V(0, -14), V(0, 0), V(3, 14), V(4, 44) }, 46, 2, 4);
        _visitors.Stroll(new[] { V(-20, 16), V(-4, 24), V(20, 17), V(24, 30), V(-22, 32) }, 34, 2.4f, 4);
        _visitors.Stroll(new[] { V(0, 60), V(0, 300) }, 60, 2.2f, 3);
        _visitors.Stroll(new[] { V(94, -200), V(94, 300) }, 60, 2.2f, 1);
        _visitors.Stroll(new[] { V(-8, -24), V(10, -24), V(10, -56), V(-8, -56) }, 18, 2, 4);
        Group(9, 22, 9, 4); Group(-12, 25, 8, 4); Group(13.5f, 20.5f, 5, 4);
        _visitors.Stand(-4.5f, 3, 0, true); _visitors.Stand(27, 38, 0, true);
    }

    /// <summary>La mosquée d'Abou el-Haggag, bâtie sur les colonnes de la cour quand le temple était enseveli.</summary>
    private void Mosque()
    {
        // Entre la cour et le pylône, qui en cache le bas.
        var s = new Solids { Name = "Mosquée", ZIndex = -19, Ground = _solids.Ground };
        AddChild(s);
        Color white = new("e9dcc0"), line = new("c9b084");
        // Le socle : ce qui reste de la butte, retenu par les colonnes et le mur est.
        s.Ruin(-26, -34, 14, 22, 2, (u, v) => 6.6f, new Color("b99a6c"), 1.1f);
        s.At(-18, -21);
        s.Box(-25.5f, -33, 13, 19, 6.6f, 13.4f, white);
        for (int k = 0; k < 4; k++) { float x = -24 + k * 3; s.South(x, x + 1.2f, -13.99f, 8.6f, 11.6f, new Color("5a4a3a")); }
        for (int k = 0; k < 5; k++) { float y = -32 + k * 3.6f; s.East(-12.49f, y, y + 1.3f, 8.6f, 11.6f, new Color("4a3c30")); }
        for (int k = 0; k < 13; k += 2) s.Box(-25.5f + k, -14.4f, 1, 0.4f, 13.4f, 14.3f, white);
        for (int k = 0; k < 19; k += 2) s.Box(-12.9f, -33 + k, 0.4f, 1, 13.4f, 14.3f, white);
        for (int k = 0; k < 6; k++) { float a = k / 6f, b = (k + 1) / 6f; s.Round(-19, -24, 3.2f * MathF.Cos(a * 1.55f), 3.2f * MathF.Cos(b * 1.55f), 13.4f + 3.4f * MathF.Sin(a * 1.55f), 13.4f + 3.4f * MathF.Sin(b * 1.55f), white, k == 5); }
        // Le vieux minaret de brique, et le nouveau.
        foreach (var (x, y, high) in new[] { (-23.5f, -31f, 1f), (-15f, -16.5f, 0.86f) })
        {
            s.At(x + 1, y + 1);
            s.Box(x - 1.6f, y - 1.6f, 3.2f, 3.2f, 6.6f, 6.6f + 8.5f * high, high == 1 ? new Color("c49a6c") : white);
            s.Round(x, y, 1.35f, 1.05f, 6.6f + 8.5f * high, 6.6f + 14 * high, high == 1 ? new Color("c49a6c") : white);
            s.Round(x, y, 1.7f, 1.7f, 6.6f + 11 * high, 6.6f + 11.5f * high, line);
            s.Round(x, y, 1.05f, 0.15f, 6.6f + 14 * high, 6.6f + 16.4f * high, white);
        }
        s.Build();
    }

    /// <summary>Bateau de croisière à quai, trois ponts blancs ; il est long de soixante-dix mètres.</summary>
    private void Cruise(float x, float y)
    {
        var s = _solids;
        s.At(x + 6, y + 35);
        s.Box(x, y, 13, 70, 0, 2.6f, new Color("33475a"), new Color("d9d6cc"));
        for (int k = 0; k < 3; k++)
        {
            float z = 2.6f + k * 2.7f, cut = k * 2.5f;
            s.Box(x + 0.5f, y + 3 + cut, 12, 64 - 2 * cut, z, z + 2.7f, new Color("f0eee6"));
            for (int j = 0; j < 16 - k; j++) { float a = y + 5 + cut + j * 3.7f; s.East(x + 12.51f, a, a + 2.4f, z + 0.7f, z + 2, new Color("3f4d58")); }
        }
        s.Box(x + 2, y + 26, 9, 16, 10.7f, 13, new Color("d8c9a4"));
    }

    // ------------------------------------------------------------------ Ramesséum : x vers le nord, y vers l'est (la vallée)

    private void Ramesseum()
    {
        Land(9000, 9500);
        AddChild(new RamesseumDecor.Mountain { ZIndex = -25, Position = Iso.ToScreen(_foot.X, _foot.Y), TextureRepeat = TextureRepeatEnum.Enabled });
        // Le désert s'arrête aux champs : canne à sucre et trèfle, juste devant le pylône.
        for (int k = 0; k < 90; k++)
        {
            float x = -330 + k % 15 * 46, y = 34 + k / 15 * 44, r = Roll(k, 51);
            Flat(x + 1, y + 1, 43, 41, new Color(r < 0.4f ? "5f7a34" : r < 0.65f ? "7a9142" : r < 0.85f ? "8c9a4c" : "7a5c3a").Darkened(0.1f * Roll(k, 52)), -10);
            for (int j = 1; j < 12 && r < 0.85f; j++) Flat(x + 1, y + j * 3.6f, 43, 0.5f, new Color("4a5e28", 0.4f), -10);
        }
        Way(6, Asphalt, true, V(-330, 30), V(330, 30));
        Way(3, Paving, false, V(44, 28), V(44, -20), V(29, -28));
        // Le pylône : devant ses tranches affaissées, l'éboulis.
        foreach (var (x, y, w, d, h, n) in new[] { (-37f, -2f, 16f, 10f, 4.4f, 1), (18f, -3f, 24f, 11f, 6.6f, 2), (24f, -18f, 14f, 10f, 5.5f, 3), (-20f, 0f, 12f, 6f, 2.6f, 4) }) _solids.Ruin(x, y, w, d, 1.5f, Mound(h, n), Sandstone, 0.8f);
        for (int k = 0; k < 40; k++) { float x = -44 + Roll(k, 53) * 88, y = 2 + Roll(k, 54) * 15; _solids.At(x, y); _solids.Box(x, y, 0.7f + Roll(k, 55) * 1.6f, 0.7f + Roll(k, 56) * 1.2f, 0, 0.4f + Roll(k, 57) * 0.9f, Sandstone.Lightened(0.05f)); }
        _solids.Booth(50, 12, 5, 4, 3, new Color("dccfae"), new Color("a98a5c"));
        _solids.Awning(58, 12, 5, 5, 2.8f, new Color("efe3c6")); _solids.Panel(46, 8);
        Coaches(66, 14, 3, false);
        // Le village de Gourna et ses maisons basses, de part et d'autre.
        Town(120, -190, 260, 14, 19, true, 1, 3); Town(-260, -180, -130, 14, 21, true, 1, 3);
        for (int k = 0; k < 44; k++) { Palm(-330 + k * 15 + Roll(k, 58) * 6, 24.5f + Roll(k, 59) * 2, k); if (k % 2 == 0) Palm(-110 + Roll(k, 60) * 220, 80 + Roll(k, 61) * 190, k); }
        foreach (var (x, y) in new[] { (33f, -8f), (36f, -14f), (40f, 6f), (-46f, 10f), (48f, 20f) }) Plant("tamarisk_f01", x, y);
        for (int k = 0; k < 60; k++) Plant(k % 3 == 0 ? $"scrub_f0{1 + k % 3}" : "rock_small", -120 + Roll(k, 62) * 240, k % 2 == 0 ? 4 + Roll(k, 63) * 18 : -200 - Roll(k, 64) * 50, k % 2 == 1);

        _visitors.Stroll(new[] { V(44, 20), V(42, -20), V(18, -28), V(4, -30), V(2, -60), V(0, -76), V(0, -96), V(0, -128), V(1, -96), V(2, -60), V(6, -30), V(30, -28) }, 34, 1.4f, 4);
        _visitors.Stroll(new[] { V(2, -35), V(7, -44), V(10, -36) }, 8, 1.2f, 5);
        Group(4, -34, 8, 5); Group(1, -84, 5, 4); Group(0, -112, 6, 4);
        _visitors.Stand(46, 10, 0, true); _visitors.Stand(3, -28, 0, true);
    }
}
