using Godot;
using Imhotep.Simulation.World;

namespace Imhotep.Game;

/// <summary>Le Sphinx au pied de la ville, et Abou Simbel au bord de son lac.</summary>
public partial class TodayTemple
{
    // ------------------------------------------------------------------ Gizeh : x vers l'est, y vers le sud

    private void Plateau()
    {
        Land(9000, 9500);
        const float high = 40, west = 50;
        // Les pyramides, à leur vraie place et à leur hauteur d'aujourd'hui.
        var far = new Node2D { Name = "Au loin", ZIndex = -24 };
        AddChild(far);
        foreach (var (id, name, x, y, wide, tall, rise) in new[]
                 {
                     ("mykerinos", "Mykérinos", -951f, 330f, 104.6f, 65.5f, 56f), ("khephren", "Khéphren", -651f, -95f, 215.3f, 143.5f, west), ("kheops", "Khéops", -329f, -435f, 230.3f, 146.6f, high),
                     ("", "G Ia", -169f, -485f, 47f, 30.3f, high), ("", "G Ib", -169f, -425f, 47f, 30f, high), ("", "G Ic", -169f, -365f, 47f, 29.6f, high),
                 }.OrderBy(p => p.Item3 + p.Item4))
        {
            var shape = new Surroundings.Neighbour { Name = name, BaseMeters = wide, HeightMeters = tall, Monument = id };
            if (id != "" && CampaignSession.Progress.JudgementOf(id) is { } built) shape.Take(Simulation.Monuments.MonumentDefinition.FromJson(Godot.FileAccess.GetFileAsString(TombScene.DataPath(id))), built);
            RuinPyramid.Add(shape, id, new Vector2(_foot.X + x, _foot.Y + y), far, far, true, rise);
        }
        // Mastabas arasés du cimetière de l'est.
        for (int i = 0; i < 4; i++) for (int j = 0; j < 5; j++) _behind.Ruin(-128 + i * 24, -330 + j * 40, 14, 30, 3.5f, Broken(3, 5.5f, i * 5 + j), Lime.Darkened(0.1f), 1.1f);
        // Le temple de la vallée de Khéphren : le granit tient, le toit et le parement ont disparu.
        var granite = new Color("a9796a");
        _solids.Ruin(44, 52, 45, 45, 1.5f, (u, v) =>
        {
            float edge = MathF.Min(MathF.Min(u, 1 - u), MathF.Min(v, 1 - v));
            if (edge < 0.13f) return u > 0.9f && (MathF.Abs(v - 0.26f) < 0.05f || MathF.Abs(v - 0.74f) < 0.05f) ? 0 : 8.8f + 2.2f * Roll((int)(u * 15), (int)(v * 15)) - (u < 0.2f ? 1.5f : 0);
            if (MathF.Abs(u - 0.8f) < 0.04f) return 7.7f;
            bool inside = u is > 0.22f and < 0.74f && v is > 0.2f and < 0.8f;
            return inside && (int)(u * 30) % 3 == 0 && (int)(v * 30) % 3 == 0 ? 4.4f : 0;
        }, new Color("cda97a"));
        for (int k = 0; k < 6; k++) for (int j = 0; j < 2; j++) { float x = 58 + j * 8, y = 60 + k * 5; _solids.At(x, y); _solids.Box(x, y, 1.1f, 1.1f, 0, 4.6f, granite); }
        // La chaussée, sans ses murs, devenue l'allée des visiteurs.
        Way(5, Paving, false, V(44, 62), V(-60, 37), V(-230, -24));
        // Le temple d'Aménophis II, en brique, au nord-est.
        _behind.Ruin(26, -64, 22, 26, 2, (u, v) => u is < 0.1f or > 0.9f || v is < 0.09f or > 0.9f || MathF.Abs(v - 0.5f) < 0.05f ? 2.6f + Roll((int)(u * 11), (int)(v * 13)) : 0, Brick, 0.9f);
        // La plate-forme des visiteurs au sud, les gradins du son et lumière à l'est, puis la ville.
        Flat(-34, 27, 76, 14, new Color("d8c096"), -10);
        _solids.Rope(-34, 27.4f, 40, 27.4f, 2.4f, new Color("5d5348"), new Color("c9b48c"));
        for (int k = 0; k < 9; k++) { _solids.At(112 + k * 1.6f, -8); _solids.Box(112 + k * 1.6f, -34, 1.6f, 52, 0, 0.5f + k * 0.55f, new Color("cfc4ae")); for (int j = 0; j < 24; j++) if (Roll(j, k + 71) < 0.9f) _solids.Box(112.4f + k * 1.6f, -33 + j * 2.1f, 0.6f, 1.6f, 0.5f + k * 0.55f, 1.0f + k * 0.55f, new Color("5b7f95")); }
        Way(8, Asphalt, true, V(142, -620), V(142, 620));
        Way(6, Asphalt, false, V(142, 118), V(20, 118), V(-120, 74));
        Coaches(60, 124, 9, false); Coaches(104, 124, 6, false);
        Flat(54, 122, 84, 18, new Color("8d8374"), -10);
        _solids.Booth(100, 44, 7, 5, 3.4f, new Color("e2d5b8"), new Color("a78962")); _solids.Booth(100, 58, 7, 5, 3.4f, new Color("e2d5b8"), new Color("a78962"));
        for (int k = 0; k < 6; k++) _solids.Awning(99, 68 + k * 5, 3.8f, 3.8f, 2.8f, new Color(new[] { "efe3c6", "c98b52", "7e9aa0" }[k % 3]));
        Town(154, -620, 640, 620, 23, false, 3, 9); Town(-60, 190, 138, 620, 25, false, 2, 6);
        foreach (float x in new[] { -20f, 0f, 20f, 52f }) _solids.Spotlight(x, 24.4f);
        for (int k = 0; k < 18; k++) Palm(133 + Roll(k, 73) * 4, -140 + k * 16, k);
        for (int k = 0; k < 90; k++) Plant(k % 3 == 0 ? "rock_medium" : "rock_small", -260 + Roll(k, 74) * 330, k % 2 == 0 ? 66 + Roll(k, 75) * 130 : -70 - Roll(k, 76) * 140, k % 2 == 1);

        _visitors.Stroll(new[] { V(96, 62), V(70, 48), V(38, 34), V(4, 34), V(-28, 33), V(6, 36), V(40, 37) }, 80, 2.6f, 5);
        _visitors.Stroll(new[] { V(40, 58), V(-60, 37), V(-200, -13), V(-60, 38) }, 40, 1.8f, 5);
        _visitors.Stroll(new[] { V(98, 100), V(98, 60), V(92, 40), V(90, 20), V(94, 60) }, 36, 2.4f, 5);
        Group(4, 31, 12, 4); Group(-20, 31, 8, 4); Group(26, 31, 14, 4); Group(34, 32, 9, 4);
        _visitors.Stand(42, 32, 0, true); _visitors.Stand(98, 52, 0, true);
    }

    // ------------------------------------------------------------------ Abou Simbel : x vers le nord, y vers le lac

    private void Nubia()
    {
        // L'esplanade dallée devant les colosses, et la rive du lac Nasser.
        Flat(-34, 9, 74, 42, new Color("d9c094"), -10);
        Way(5, Paving, false, V(0, 14), V(0, 58), V(60, 58), V(150, 50), V(230, 20));
        Way(5, Paving, false, V(0, 58), V(-60, 54), V(-150, 60));
        foreach (float x in new[] { -17f, -6f, 6f, 17f }) _solids.Spotlight(x, 22);
        _solids.Rope(-21, 11, -3, 11, 2, new Color("5d5348"), new Color("c9b48c")); _solids.Rope(3, 11, 21, 11, 2, new Color("5d5348"), new Color("c9b48c"));
        // Bancs du son et lumière, tournés vers la façade.
        for (int k = 0; k < 8; k++) for (int j = 0; j < 2; j++) { float x = 5 + j * 14, y = 36 + k * 1.9f; _solids.At(x + 6, y); _solids.Box(x, y, 12, 0.7f, 0, 0.55f, new Color("b9a37c")); }
        for (int k = 0; k < 7; k++) { Lamp(_solids, -28 + k * 10, 55); }
        _solids.Panel(-8, 27); _solids.Panel(8, 27);
        _solids.Booth(60, 46, 6, 4.5f, 3.2f, new Color("e2d5b8"), new Color("a78962"));
        for (int k = 0; k < 3; k++) _solids.Awning(72 + k * 6, 44, 4, 4, 2.8f, new Color(new[] { "efe3c6", "c98b52", "7e9aa0" }[k]));
        Cruise2(-86, 92); Cruise2(120, 128);
        for (int k = 0; k < 26; k++) { float x = -180 + k * 14 + Roll(k, 77) * 6; if (MathF.Abs(x) < 36) continue; Plant(k % 3 == 0 ? "tamarisk_f01" : k % 3 == 1 ? "scrub_f02" : "palm_medium_f01", x, 62 + Roll(k, 78) * 4); }
        for (int k = 0; k < 60; k++) { float x = -170 + Roll(k, 79) * 340; if (x is > -38 and < 44) continue; Plant(k % 2 == 0 ? "rock_small" : "rock_medium", x, 18 + Roll(k, 80) * 34); }
        _visitors.Stroll(new[] { V(0, 56), V(0, 30), V(0, 9), V(1, 24), V(2, 54) }, 34, 1.6f, 4);
        _visitors.Stroll(new[] { V(-24, 18), V(-6, 20), V(14, 18), V(26, 24), V(0, 30) }, 40, 3, 4);
        _visitors.Stroll(new[] { V(0, 58), V(60, 58), V(150, 50), V(60, 58) }, 30, 1.6f, 4);
        Group(-10, 19, 10, 4); Group(12, 24, 12, 4); Group(-2, 32, 6, 4);
        _visitors.Stand(-3.4f, 8, 0, true); _visitors.Stand(4, 9, 0, true);
    }

    /// <summary>Un bateau de croisière sur le lac, parallèle à la rive.</summary>
    private void Cruise2(float x, float y)
    {
        var s = _solids;
        s.At(x + 30, y + 6);
        s.Box(x, y, 60, 12, 0, 2.4f, new Color("33475a"), new Color("d9d6cc"));
        for (int k = 0; k < 3; k++)
        {
            float z = 2.4f + k * 2.7f, cut = k * 3;
            s.Box(x + 3 + cut, y + 0.6f, 54 - 2 * cut, 10.8f, z, z + 2.7f, new Color("f0eee6"));
            for (int j = 0; j < 13 - k * 2; j++) { float a = x + 5 + cut + j * 3.8f; s.South(a, a + 2.4f, y + 11.41f, z + 0.7f, z + 2, new Color("4a5a66")); }
        }
    }
}
