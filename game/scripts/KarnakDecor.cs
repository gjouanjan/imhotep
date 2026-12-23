using Godot;
using Imhotep.Simulation.Excavation;

namespace Imhotep.Game;

/// <summary>
/// Karnak vers 1290 av. J.-C., autour du chantier : à l'est les pylônes, les obélisques et les cours déjà bâtis, au nord le mur d'enceinte et
/// les maisons, à l'ouest l'avenue des béliers, le quai et le Nil, au sud les ateliers, le port et la ville. Positions en mètres depuis la
/// porte ouest (x vers le sud, y vers l'ouest). Pylônes et obélisques à leur place d'après les plans publiés, simplifiés ; béliers, port,
/// ateliers et maisons sont supposés (l'avenue des béliers visible aujourd'hui date surtout de Ramsès II).
/// </summary>
public partial class KarnakDecor : Node2D
{
    /// <summary>Rives du Nil, en mètres devant la porte ouest.</summary>
    private const float Bank = 98, OtherBank = 226;

    private readonly List<(Sprite2D Sprite, SpriteCell[] Frames, float Fps, float Phase)> _loops = new();
    private readonly List<(Sprite2D Sprite, float Y, float Speed)> _boats = new();
    private Vector2 _foot;
    private ShaderMaterial _land = null!;
    private TombSimulation _sim = null!;
    private ScenicBatch _still = null!;
    private Mound _mound = null!;
    private float _time, _flood;
    public bool Outside { get; set; }

    public void Init(TombSimulation sim, Node2D entities, Vector2 origin)
    {
        _sim = sim;
        _foot = new Vector2(sim.Plan.FacadeAt.X, sim.Plan.FacadeAt.Y);
        var noise = new NoiseTexture2D { Width = 256, Height = 256, Seamless = true, GenerateMipmaps = true, Normalize = true, Noise = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.Perlin, Frequency = 0.03f, FractalOctaves = 3, Seed = 23 } };
        _land = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/rive.gdshader") };
        _land.SetShaderParameter("sable", TombArt.Ground(0));
        _land.SetShaderParameter("bruit", noise);
        _land.SetShaderParameter("pied", _foot);
        _land.SetShaderParameter("nil", new Vector2(Bank, OtherBank));
        var ground = new Rect2(origin, Vector2.Zero).Grow(60000);
        AddChild(new Polygon2D { Material = _land, ZIndex = -28, Position = -origin, Polygon = new[] { ground.Position, new Vector2(ground.End.X, ground.Position.Y), ground.End, new Vector2(ground.Position.X, ground.End.Y) } });
        AddChild(new Temples { ZIndex = -24, TextureFilter = TextureFilterEnum.LinearWithMipmaps });
        AddChild(new Avenue { ZIndex = -23 });

        for (int k = 0; k < 7; k++)
            foreach (int side in new[] { -1, 1 })
            {
                // Tournés vers l'allée, comme des gardiens.
                float x = side * 7.5f, y = 54 + k * 5.6f;
                entities.AddChild(new Ram { Toward = side < 0, Position = Iso.ToScreen(_foot.X + x, _foot.Y + y), TextureFilter = TextureFilterEnum.LinearWithMipmaps });
            }
        var dump = new Vector2(sim.Yard!.Dump[0], sim.Yard.Dump[1]);
        entities.AddChild(_mound = new Mound { Position = Iso.ToScreen(_foot.X + dump.X + 3, _foot.Y + dump.Y - 11), TextureRepeat = TextureRepeatEnum.Enabled });
        entities.AddChild(_still = new ScenicBatch { Name = "Autour" });
        Town(entities);
    }

    private static float Roll(int k, int salt) => ((uint)(k * 73 + salt * 1999) * 2654435761u ^ (uint)(k * 73 + salt * 1999) * 40503u) % 10007 / 10007f;
    private void Still(string name, float x, float y, bool flip = false) => _still.Add(name, Iso.ToScreen(_foot.X + x, _foot.Y + y), Scenery.SizeOf(name) * (name.StartsWith("palm") || name.StartsWith("doum") ? 0.8f : 1f), flip);

    private Sprite2D Put(Node2D entities, string name, float x, float y, bool flip = false)
    {
        var s = SpriteBank.NewSprite(name, Iso.ToScreen(_foot.X + x, _foot.Y + y), flip);
        s.Scale = Vector2.One * Scenery.SizeOf(name);
        entities.AddChild(s);
        return s;
    }

    /// <summary>Un quartier : des rues serrées de maisons, une cour ou un arbre de temps en temps.</summary>
    private void Quarter(float x0, float y0, float x1, float y1, int seed)
    {
        int n = seed;
        for (float y = y0; y <= y1; y += 6.6f)
            for (float x = x0 + n % 2 * 2; x <= x1; x += 6.8f)
            {
                n++;
                float r = Roll(n, 41), dx = Roll(n, 42) * 1.6f - 0.8f, dy = Roll(n, 43) * 1.4f - 0.7f;
                if (r < 0.52f) Still($"house_lvl2_2x2_idle{1 + n % 3}", x + dx, y + dy);
                else if (r < 0.8f) { Still($"house_lvl1_1x1_idle{1 + n % 4}", x + dx - 1, y + dy); Still($"house_lvl1_1x1_idle{1 + (n + 2) % 4}", x + dx + 2.2f, y + dy + 1); }
                else if (r < 0.92f) Still($"palm_{(n % 2 == 0 ? "medium" : "large")}_f0{1 + n % 3}", x + dx, y + dy, n % 2 == 0);
                else Still(n % 2 == 0 ? "granary_2x2_idle" : "stock_mudbrick_1x1_lvl4", x + dx, y + dy);
            }
    }

    private void Town(Node2D entities)
    {
        foreach (var (name, x, y) in new[]
                 {
                     // Ateliers au bord de l'esplanade, entre les blocs et le quai.
                     ("stone_workshop_2x2_active", 34f, 56f), ("carpentry_2x2_active", 42f, 58f), ("stock_cedar_1x1_lvl4", 47f, 56f), ("beams_lashed", 38f, 53.5f), ("stock_rope_1x1_lvl4", 49.5f, 57f), ("rest_shelter_2x2_idle", 56f, 57f),
                     ("physician_tent_2x2_idle", 24f, 57f), ("scribes_office_2x2_idle", 64f, 59f), ("stock_beer_1x1_lvl4", 60f, 56.5f), ("stone_workshop_2x2_active", 74f, 57f), ("rest_shelter_2x2_idle", 84f, 56f),
                     // Boulangeries et greniers du temple.
                     ("bakery_2x2_active", 30f, 68f), ("bakery_2x2_active", 37f, 70f), ("brewery_2x2_active", 45f, 69f), ("granary_2x2_idle", 53f, 68f), ("granary_2x2_idle", 57f, 69.5f), ("granary_2x2_idle", 61f, 71f), ("kitchen_2x2_active", 24f, 71f), ("storehouse_3x3_idle", 71f, 71f),
                     ("stock_grain_1x1_lvl4", 50f, 72f), ("stock_grain_1x1_lvl3", 65f, 74f), ("stock_mudbrick_1x1_lvl4", 100f, 56f), ("stock_mudbrick_1x1_lvl4", 103f, 57.5f), ("stock_mudbrick_1x1_lvl3", 106f, 56.5f),
                     // Le port.
                     ("landing_stage_3x2_active", 34f, 95f), ("landing_stage_3x2_active", 52f, 95f), ("landing_stage_3x2_active", 70f, 95f), ("storehouse_3x3_idle", 42f, 84f), ("storehouse_3x3_idle", 60f, 84f), ("stock_grain_1x1_lvl4", 36f, 88f), ("stock_beer_1x1_lvl4", 38f, 89f),
                     ("stock_cedar_1x1_lvl4", 53f, 88.5f), ("stock_cedar_1x1_lvl3", 55.5f, 89f), ("stock_rope_1x1_lvl4", 57.5f, 90f), ("stock_grain_1x1_lvl4", 71f, 88f),
                     // Maisons des prêtres, au nord de l'avenue.
                     ("house_lvl2_2x2_idle1", -22f, 57f), ("house_lvl2_2x2_idle2", -30f, 58f), ("house_lvl2_2x2_idle3", -38f, 57f), ("house_lvl2_2x2_idle2", -46f, 58f), ("house_lvl2_2x2_idle1", -24f, 68f), ("house_lvl2_2x2_idle3", -33f, 69f), ("house_lvl2_2x2_idle2", -42f, 68f), ("house_lvl2_2x2_idle1", -51f, 70f),
                     ("granary_2x2_idle", -58f, 60f), ("storehouse_3x3_idle", -60f, 72f), ("scribes_office_2x2_idle", -28f, 80f), ("house_lvl2_2x2_idle3", -39f, 80f), ("house_lvl2_2x2_idle1", -49f, 81f),
                 })
            Still(name, x, y);
        Quarter(136, -40, 176, 74, 3);                 // Thèbes, au sud
        Quarter(92, 64, 128, 86, 5);
        Quarter(-150, -60, -100, 74, 9);               // au nord de l'enceinte
        Quarter(-84, 30, -70, 84, 12);
        // Jardin du temple, le long de l'avenue et devant les pylônes.
        for (int k = 0; k < 9; k++)
            foreach (int side in new[] { -1, 1 })
                if (k % 2 == 0) Still($"palm_{(k % 4 == 0 ? "large" : "medium")}_f0{1 + k % 3}", side * 13.5f, 54 + k * 4.2f, side < 0);
                else Still($"tamarisk_f0{1 + k % 3}", side * 13.5f, 54 + k * 4.2f);
        for (int k = 0; k < 170; k++)
        {
            float x = -170 + k * 2.1f, n = Roll(k, 2), y = 89 + Roll(k, 3) * 6;
            bool quay = x is > -12 and < 12, port = x is > 26 and < 78;
            if (!quay && !port && n < 0.35f) Still($"palm_{(n < 0.12f ? "medium" : "large")}_f0{1 + k % 3}", x, y, k % 2 == 0);
            else if (!quay && !port && n < 0.45f) Still($"doum_f0{1 + k % 3}", x, y, k % 2 == 0);
            else if (!quay && n < 0.8f) Still($"{(k % 2 == 0 ? "reeds" : "papyrus")}_f0{1 + k % 3}", x, 95.5f + Roll(k, 5) * 2, k % 3 == 0);
            if (Roll(k, 9) < 0.6f) Still($"palm_{(k % 3 == 0 ? "large" : "medium")}_f0{1 + k % 3}", x, OtherBank + 8 + Roll(k, 7) * 12, y > 92);
        }
        // Le long du mur d'enceinte et derrière les temples : palmiers des jardins, buissons des terrains vagues.
        for (int k = 0; k < 60; k++)
        {
            float x = 60 + Roll(k, 21) * 74, y = -190 + Roll(k, 22) * 112;
            if (x is > 66 and < 128 && y is > -186 and < -108) continue; // le lac
            if (x is > 55 and < 124 && y is > -103 and < -75) continue; // les magasins
            Still(k % 3 == 0 ? $"tamarisk_f0{1 + k % 3}" : $"palm_{(k % 2 == 0 ? "large" : "medium")}_f0{1 + k % 3}", x, y, k % 2 == 0);
        }
        for (int k = 0; k < 46; k++)
        {
            float x = -86 + Roll(k, 31) * 20, y = -50 + Roll(k, 32) * 76;
            if (x - y > -72 && y < 16) continue; // derrière le mur du nord et les pylônes, qui le cacheraient
            Still(k % 4 == 0 ? $"palm_medium_f0{1 + k % 3}" : k % 4 == 1 ? "rock_small" : $"scrub_f0{1 + k % 3}", x, y, k % 2 == 0);
        }
        _still.Build();
        void Loop(string name, float x, float y, float fps) { var s = Put(entities, name + "_0", x, y); _loops.Add((s, SpriteBank.Frames(name), fps, x + 200)); }
        Loop("fx_campfire", 28f, 74f, 8); Loop("fx_campfire", 80f, 60f, 8); Loop("fx_campfire", 140f, 0f, 8);
        Loop("tailleur_chisel_se", 36f, 59.5f, 7); Loop("tailleur_chisel_se", 76f, 60f, 7); Loop("charpentier_saw_se", 44f, 61.5f, 6); Loop("boulanger_knead_se", 32.5f, 71.5f, 5); Loop("boulanger_knead_se", 39.5f, 73f, 5);
        Loop("scribe_write_se", 65f, 62f, 3); Loop("ouvrier_eat_se", 29.6f, 75.4f, 4); Loop("ouvrier_eat_se", 81.5f, 61.5f, 4); Loop("scribe_count_se", 48f, 90f, 3); Loop("duo_chat_se", 20f, 62f, 3); Loop("duo_chat_se", -26f, 63f, 3); Loop("duo_chat_se", 134f, 20f, 3); Loop("duo_chat_se", -36f, 75f, 3);
        foreach (var (name, x, y) in new[] { ("pretre_stand_s_0", -3f, 52f), ("pretre_stand_s_0", 3f, 52f), ("garde_stand_s_0", -4.5f, 92f), ("garde_stand_s_0", 4.5f, 92f) }) Put(entities, name, x, y);
        foreach (var (name, x, y, flip) in new[] { ("boat_barge_empty_se", 32f, 102f, false), ("boat_cargo_rowing_e", 54f, 101.5f, false), ("boat_skiff_e", 74f, 101f, true), ("boat_skiff_e", -20f, 101f, false) }) Put(entities, name, x, y, flip);
        // Le fleuve descend vers le nord ; les voiles le remontent, vent dans le dos.
        foreach (var (name, y, speed, flip) in new[] { ("boat_cargo_sail_e", 122f, 1.4f, false), ("boat_cargo_rowing_e", 142f, -1.1f, true), ("boat_skiff_e", 112f, 0.7f, false), ("boat_cargo_sail_e", 160f, 1.1f, false), ("boat_barge_empty_se", 178f, -0.8f, true) }) _boats.Add((Put(entities, name, 0, y, flip), y, speed));
    }

    /// <summary>La butte de terre maigrit quand la salle se remplit, et retrouve sa taille quand on la vide.</summary>
    public void EarthLeft(float mean) => _mound.Set(1 - 0.72f * Mathf.Clamp(mean / 18, 0, 1));

    public void Refresh(float delta)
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
            sprite.Position = Iso.ToScreen(_foot.X + Mathf.PosMod(k * 67 + 150 + _time * speed, 320) - 150, _foot.Y + y) + new Vector2(0, 3 * Mathf.Sin(_time * 1.3f + k));
        }
    }

    // ------------------------------------------------------------------ volumes

    private partial class Ram : Node2D
    {
        public bool Toward;
        public override void _Draw()
        {
            DrawColoredPolygon(new[] { HallView.P(-2.2f, -0.9f, 0), HallView.P(3.4f, -1.9f, 0), HallView.P(3.4f, -0.2f, 0), HallView.P(-2.2f, 0.9f, 0) }, new Color(0.22f, 0.12f, 0.14f, 0.24f));
            HallView.Picture(this, Toward ? "belier_sud" : "belier_nord", Vector2.Zero);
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

    /// <summary>Dallage de l'avenue, du quai à la porte du deuxième pylône.</summary>
    private partial class Avenue : Node2D
    {
        public override void _Draw()
        {
            const float w = 5;
            for (int k = 0; k < 41; k++)
                for (int i = 0; i < 4; i++)
                {
                    float y = 14 + k * 2f, x = -w + i * w / 2, tone = 0.06f * Roll(k * 4 + i, 51);
                    DrawColoredPolygon(new[] { HallView.P(x, y, 0), HallView.P(x + w / 2, y, 0), HallView.P(x + w / 2, y + 2, 0), HallView.P(x, y + 2, 0) }, new Color("e8d3a4").Darkened(tone));
                    DrawPolyline(new[] { HallView.P(x, y + 2, 0), HallView.P(x, y, 0), HallView.P(x + w / 2, y, 0) }, new Color("9a7c50", 0.4f), 3);
                }
            // Le quai, dans l'axe, et ses deux petits obélisques.
            Masonry.Prism(this, Masonry.Box(-11, 89, 22, 12), 0, 1.4f, Masonry.Limestone, null, 5);
            foreach (float x in new[] { -8f, 8f })
            {
                Masonry.Prism(this, Masonry.Box(x - 0.7f, 96.3f, 1.4f, 1.4f), 1.4f, 2, Masonry.Limestone, null, 3);
                HallView.Picture(this, "obelisque", HallView.P(x, 97, 2), 0.13f);
            }
        }
    }

    /// <summary>Ce qui était déjà debout à l'est, d'arrière en avant : cours, pylônes, obélisques, lac et mur d'enceinte.</summary>
    private partial class Temples : Node2D
    {
        public override void _Ready() => TextureRepeat = TextureRepeatEnum.Enabled;

        private void Box(float x, float y, float wide, float deep, float high, Color c, float slope = 0) =>
            Masonry.Prism(this, Masonry.Box(x, y, wide, deep), 0, high, c, TombArt.Ground(3, 0.45f), 5, slope);

        private void Cornice(float x, float y, float wide, float high)
        {
            int n = (int)(wide / 0.9f);
            for (int k = 0; k < n; k++)
            {
                float a = x + wide * k / n, b = x + wide * (k + 1) / n;
                DrawColoredPolygon(new[] { HallView.P(a, y, high - 0.1f), HallView.P(b, y, high - 0.1f), HallView.P(b, y + 0.6f, high + 1.5f), HallView.P(a, y + 0.6f, high + 1.5f) }, (k % 4) switch { 0 => new Color("2f7f8f"), 2 => new Color("b5452c"), _ => new Color("efe0bb") });
            }
        }

        /// <summary>Un magasin de brique crue sous sa voûte, comme on en voit encore derrière le Ramesséum.</summary>
        private void Storeroom(float x, float y, float wide, float deep)
        {
            const float Spring = 2.4f, Rise = 2.6f;
            const int Parts = 10;
            var mud = new Color("d2ad79");
            Masonry.Prism(this, Masonry.Box(x, y, wide, deep), 0, Spring, mud, TombArt.Ground(3, 0.45f), 4);
            (float X, float Z) Arc(int k) => (x + wide / 2 - wide / 2 * MathF.Cos(MathF.PI * k / Parts), Spring + Rise * MathF.Sin(MathF.PI * k / Parts));
            for (int k = 0; k < Parts; k++)
            {
                var (a, b) = (Arc(k), Arc(k + 1));
                float light = 0.74f + 0.36f * MathF.Sin(MathF.PI * MathF.Max(0, 1 - (k + 0.5f) / Parts * 0.92f)) * (k < Parts * 0.6f ? 1 : 0.72f);
                DrawColoredPolygon(new[] { HallView.P(a.X, y, a.Z), HallView.P(b.X, y, b.Z), HallView.P(b.X, y + deep, b.Z), HallView.P(a.X, y + deep, a.Z) }, new Color(mud.R * light, mud.G * light * 0.99f, mud.B * light * 0.95f));
            }
            var front = Enumerable.Range(0, Parts + 1).Select(k => HallView.P(Arc(k).X, y + deep, Arc(k).Z)).ToArray();
            DrawColoredPolygon(front, mud.Darkened(0.06f));
            DrawPolyline(front, new Color("6e4d2c", 0.7f), 4);
            for (int k = 1; k < 7; k++) DrawPolyline(Enumerable.Range(0, Parts + 1).Select(p => HallView.P(Arc(p).X, y + deep * k / 7, Arc(p).Z)).ToArray(), new Color("6e4d2c", 0.16f), 4);
            float door = x + wide / 2 - 0.6f;
            DrawColoredPolygon(new[] { HallView.P(door, y + deep, 0), HallView.P(door + 1.2f, y + deep, 0), HallView.P(door + 1.2f, y + deep, 2.1f), HallView.P(door, y + deep, 2.1f) }, new Color("3a2618"));
        }

        public override void _Draw()
        {
            // Mur d'enceinte de brique crue, à l'est puis au nord et au sud.
            Box(-94, -262, 232, 7, 9, new Color("dcb680"), 0.5f);
            for (float y = -255; y < 30; y += 19) Box(-94, y, 7, 19, 9 + (int)((y + 255) / 19) % 2 * 0.6f, new Color("dcb680"), 0.3f);
            // Salle des fêtes de Thoutmosis III et cour du Moyen Empire.
            Box(-39, -240, 78, 40, 9, HallView.Wall0); Cornice(-39, -200, 78, 9);
            Box(-16, -240, 32, 40, 12, HallView.Wall0); Cornice(-16, -200, 32, 12);
            Box(-30, -186, 60, 24, 7, HallView.Wall0); Cornice(-30, -162, 60, 7);
            Box(-19, -160, 38, 34, 10, HallView.Wall0); Cornice(-19, -126, 38, 10);
            // Cinquième et quatrième pylônes, obélisques d'Hatchepsout entre les deux, de Thoutmosis Ier devant.
            HallView.Picture(this, "pylone", HallView.P(0, -112, 0), 0.52f);
            foreach (float x in new[] { -11f, 11f }) HallView.Picture(this, "obelisque", HallView.P(x, -101, 0));
            HallView.Picture(this, "pylone", HallView.P(0, -88, 0), 0.66f);
            foreach (float x in new[] { -11f, 11f }) HallView.Picture(this, "obelisque", HallView.P(x, -77, 0), 0.7f);
            // Le lac sacré et ses degrés.
            Vector2[] Lake(float grow, float z) => Masonry.Box(68 - grow, -184 - grow, 58 + 2 * grow, 72 + 2 * grow).Select(p => HallView.P(p.X, p.Y, z)).ToArray();
            DrawColoredPolygon(Lake(3.2f, 0), new Color("e3cc9b"));
            DrawColoredPolygon(Lake(1.8f, -0.4f), new Color("cdb07c"));
            DrawColoredPolygon(Lake(0.6f, -0.9f), new Color("b0915f"));
            DrawPolygon(Lake(0, -1.3f), new[] { new Color("2c6672"), new Color("37808a"), new Color("4a9a9c"), new Color("37808a") });
            for (int k = 0; k < 26; k++)
            {
                float x = 72 + Roll(k, 61) * 46, y = -180 + Roll(k, 62) * 64;
                DrawLine(HallView.P(x, y, -1.3f), HallView.P(x + 3, y + 0.2f, -1.3f), new Color("bfe0d6", 0.4f), 5);
            }
            // Magasins du temple, au sud des pylônes.
            for (int k = 0; k < 6; k++) Storeroom(58 + k * 10.4f, -100, 9.6f, 22);
        }
    }
}
