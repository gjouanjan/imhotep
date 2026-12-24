using Godot;

namespace Imhotep.Game;

/// <summary>
/// La rive devant un temple de Nubie : campement des équipes, ateliers, débarcadère, palmiers et barques sur le Nil. Positions en mètres
/// depuis le pied de la falaise (x vers le nord, y vers le fleuve). Emplacements supposés : le camp des bâtisseurs d'Abou Simbel n'a pas été
/// retrouvé ; l'arrivée des hommes et des vivres par le fleuve ne fait guère de doute, si loin de l'Égypte.
/// </summary>
public partial class TempleShore : Node2D
{
    private readonly List<(Sprite2D Sprite, SpriteCell[] Frames, float Fps, float Phase)> _loops = new();
    private readonly List<(Sprite2D Sprite, float Y, float Speed, float Span, bool Flip, string Name)> _boats = new();
    private Vector2 _foot;
    private float _time;
    private ScenicBatch _still = null!;

    public void Init(Vector2 foot, Node2D entities)
    {
        _foot = foot;
        entities.AddChild(_still = new ScenicBatch { Name = "Rive" });
        // Débarcadère et marchandises.
        foreach (var (name, x, y) in new[]
                 {
                     ("landing_stage_3x2_active", 6f, 47.5f), ("landing_stage_3x2_active", -9f, 48.5f), ("storehouse_3x3_idle", 14f, 39f), ("stock_cedar_1x1_lvl4", 9f, 42.5f), ("stock_cedar_1x1_lvl3", 11f, 42.8f),
                     ("stock_grain_1x1_lvl4", 3.4f, 43f), ("stock_beer_1x1_lvl4", 1.8f, 43.6f), ("stock_rope_1x1_lvl4", -5.5f, 44f), ("beams_lashed", -3.5f, 42f),
                     // Campement du nord : ateliers près du sentier, tentes et huttes derrière.
                     ("carpentry_2x2_active", 33f, 23f), ("stone_workshop_2x2_active", 30f, 30f), ("rest_shelter_2x2_idle", 38f, 29f), ("physician_tent_2x2_idle", 43f, 24f), ("bakery_2x2_active", 46f, 33f),
                     ("brewery_2x2_active", 51f, 31f), ("granary_2x2_idle", 40f, 36.5f), ("granary_2x2_idle", 43f, 37.5f), ("house_lvl2_2x2_idle1", 52f, 23f), ("house_lvl2_2x2_idle2", 59f, 26f),
                     ("house_lvl1_1x1_idle1", 57f, 34f), ("house_lvl1_1x1_idle2", 62f, 33f), ("house_lvl1_1x1_idle3", 66f, 28f), ("house_lvl1_1x1_idle4", 34f, 38f), ("stock_mudbrick_1x1_lvl4", 49f, 38f),
                     // Campement du sud : baraques des porteurs.
                     ("physician_tent_2x2_idle", -31f, 24f), ("physician_tent_2x2_idle", -37f, 26f), ("rest_shelter_2x2_idle", -33f, 32f), ("house_lvl1_1x1_idle2", -42f, 32f), ("house_lvl1_1x1_idle4", -46f, 27f),
                     ("house_lvl1_1x1_idle1", -50f, 33f), ("kitchen_2x2_active", -39f, 37f), ("stock_grain_1x1_lvl3", -36f, 35f), ("stock_beer_1x1_lvl3", -41f, 35.5f), ("scribes_office_2x2_idle", -24f, 38f),
                     ("house_lvl2_2x2_idle3", -58f, 29f),
                 })
            Still(name, x, y);
        // Palmiers, doums et roseaux de la rive ; quelques touffes au désert.
        for (int k = 0; k < 150; k++)
        {
            float x = -130 + k * 1.75f + Roll(k, 1) * 2, n = Roll(k, 2), y = 40 + Roll(k, 3) * 7;
            if (Mathf.Abs(x) < 15) { if (n < 0.25f) Still($"reeds_f0{1 + k % 3}", x, 50.5f + Roll(k, 4)); continue; }
            if (n < 0.3f) Still($"palm_{(n < 0.1f ? "medium" : "large")}_f0{1 + k % 3}", x, y, k % 2 == 0);
            else if (n < 0.42f) Still($"doum_f0{1 + k % 3}", x, y, k % 2 == 0);
            else if (n < 0.55f) Still($"tamarisk_f0{1 + k % 3}", x, y - 1);
            else if (n < 0.85f) Still($"{(k % 2 == 0 ? "reeds" : "papyrus")}_f0{1 + k % 3}", x, 48 + Roll(k, 5) * 3);
            if (Roll(k, 6) < 0.5f) Still($"palm_{(k % 3 == 0 ? "large" : "medium")}_f0{1 + k % 3}", x, 126 + Roll(k, 7) * 10);
            if (Roll(k, 8) < 0.25f) Still(k % 2 == 0 ? $"scrub_f0{1 + k % 3}" : "rock_small", x, 18 + Roll(k, 9) * 24);
        }
        _still.Build();
        void Loop(string name, float x, float y, float fps) { var s = Put(entities, name + "_0", x, y); _loops.Add((s, SpriteBank.Frames(name), fps, x + 100)); }
        Loop("fx_campfire", 47f, 28f, 8); Loop("fx_campfire", -36f, 30f, 8);
        Loop("charpentier_saw_se", 34f, 26f, 6); Loop("tailleur_chisel_se", 31.5f, 32.5f, 7); Loop("boulanger_knead_se", 47.5f, 35f, 5); Loop("scribe_write_se", 11f, 40.5f, 3); Loop("ouvrier_eat_se", -34.8f, 31f, 4);
        foreach (var (name, x, y, flip) in new[] { ("boat_cargo_rowing_e", 5f, 53.5f, false), ("boat_skiff_e", -10f, 53f, true), ("boat_barge_empty_se", 20f, 56f, false) }) Put(entities, name, x, y, flip);
        // x va vers le nord : les rameurs descendent le courant, les voiles remontent vers le sud, vent dans le dos.
        foreach (var (name, y, speed, flip) in new[] { ("boat_cargo_sail_e", 74f, -1.5f, true), ("boat_cargo_rowing_e", 92f, 1.1f, false), ("boat_skiff_e", 64f, 0.7f, false), ("boat_cargo_sail_e", 104f, -1.2f, true) })
            _boats.Add((Put(entities, name, 0, y, flip), y, speed, 260, flip, name));
    }

    private static float Roll(int k, int salt) => Core(k * 73 + salt * 1999);
    private static float Core(int n) => ((uint)n * 2654435761u ^ (uint)n * 40503u) % 10007 / 10007f;

    private void Still(string name, float x, float y, bool flip = false) => _still.Add(name, Iso.ToScreen(_foot.X + x, _foot.Y + y), Scenery.SizeOf(name) * (name.StartsWith("palm") || name.StartsWith("doum") ? 0.8f : 1f), flip); // un dattier de quinze mètres

    private Sprite2D Put(Node2D entities, string name, float x, float y, bool flip = false)
    {
        var s = SpriteBank.NewSprite(name, Iso.ToScreen(_foot.X + x, _foot.Y + y), flip);
        s.Scale = Vector2.One * Scenery.SizeOf(name);
        entities.AddChild(s);
        return s;
    }

    public void Refresh(float delta)
    {
        _time += delta;
        foreach (var (s, frames, fps, phase) in _loops) SpriteBank.Show(s, frames[(int)(_time * fps + phase) % frames.Length]);
        for (int k = 0; k < _boats.Count; k++)
        {
            var b = _boats[k];
            float x = Mathf.PosMod(k * 71 + 60 + _time * b.Speed, b.Span) - b.Span / 2;
            b.Sprite.Position = Iso.ToScreen(_foot.X + x, _foot.Y + b.Y) + new Vector2(0, 3 * Mathf.Sin(_time * 1.3f + k));
        }
    }
}
