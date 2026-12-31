using Godot;

namespace Imhotep.Game;

/// <summary>Ce qui bouge sur les tableaux de la pyramide rouge (images calculées par outils/recit/tableaux_pyramide_rouge.py).</summary>
public partial class StoryTableau
{
    /// <summary>1839 : les chauves-souris remontent le couloir vers la lanterne et nous frôlent.</summary>
    private void Bats()
    {
        var f = Frame(Current());
        float time = (float)_clock, some = Ease((_part - 0.04f) / 0.08f);
        var deep = f.Position + new Vector2(0.5f, 0.455f) * f.Size;
        for (int k = 0; k < 9; k++)
        {
            float go = (time * (0.16f + k % 4 * 0.025f) + k * 0.618f) % 1, near = go * go * go, a = k * 2.399f + MathF.Sin(time * 0.7f + k) * 0.35f;
            var at = deep + new Vector2(MathF.Cos(a) * 0.62f, MathF.Sin(a) * 0.40f) * Size.X * (0.02f + near) + new Vector2(MathF.Sin(time * 5.1f + k * 2), MathF.Cos(time * 4.3f + k)) * (4 + 26 * near) * Unit;
            float wide = (7 + 130 * near) * Unit, flap = MathF.Sin(time * 21 + k * 1.7f), alpha = some * Mathf.Clamp(go * 5, 0, 1) * Mathf.Clamp((1 - go) * 6, 0, 1);
            Vector2 P(float x, float y) => at + new Vector2(x, y) * wide;
            var c = new Color(0.07f, 0.04f, 0.03f, 0.94f * alpha);
            foreach (int s in new[] { -1, 1 })
                DrawColoredPolygon(new[] { P(s * 0.05f, -0.08f), P(s * 0.30f, -0.12f - 0.22f * flap), P(s * 0.62f, 0.02f - 0.42f * flap), P(s * 0.46f, 0.12f - 0.24f * flap), P(s * 0.30f, 0.09f - 0.10f * flap), P(s * 0.17f, 0.16f - 0.04f * flap), P(s * 0.05f, 0.14f) }, c);
            DrawSetTransform(at, 0, new Vector2(0.55f, 1)); DrawCircle(Vector2.Zero, wide * 0.15f, c, true, -1, true); DrawSetTransform(Vector2.Zero);
            foreach (int s in new[] { -1, 1 }) DrawColoredPolygon(new[] { P(s * 0.015f, -0.12f), P(s * 0.075f, -0.10f), P(s * 0.065f, -0.23f) }, c);
        }
        Caption(new Vector2(Size.X / 2, 150 * Unit), "John Perring, 1839", Ease((_part - 0.24f) / 0.05f), 26);
    }

    /// <summary>Deux yeux s'ouvrent au fond du couloir, clignent, et avancent d'un pas.</summary>
    private void Eyes()
    {
        var f = Frame(Current());
        float open = Ease((_part - 0.25f) / 0.04f), time = (float)_clock, step = Ease((_part - 0.46f) / 0.06f);
        float dim = 0.10f + 0.05f * MathF.Sin(time * 7.3f) * MathF.Sin(time * 2.9f);
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.02f, 0.01f, 0.01f, dim));
        if (open <= 0) return;
        float beat = time % 3.7f, lid = beat < 0.16f ? MathF.Abs(beat - 0.08f) / 0.08f : 1;
        float scale = f.Size.X / 1600 * (1.45f + 0.35f * step);
        var mid = f.Position + new Vector2(0.5f, 0.425f + 0.010f * step) * f.Size + new Vector2(MathF.Sin(time * 0.8f) * 3, 0) * scale;
        foreach (int s in new[] { -1, 1 })
        {
            var at = mid + new Vector2(s * 13, 0) * scale;
            for (int g = 0; g < 5; g++) DrawCircle(at, (13 - g * 2) * scale, new Color(0.75f, 1, 0.45f, 0.07f * open * lid), true, -1, true);
            DrawSetTransform(at, s * 0.18f, new Vector2(1, 0.72f * lid * open)); DrawCircle(Vector2.Zero, 4.6f * scale, new Color("dcff9a", open), true, -1, true); DrawCircle(Vector2.Zero, 1.5f * scale, new Color("2b3a10", open), true, -1, true); DrawSetTransform(Vector2.Zero);
        }
    }

    /// <summary>Cinq pyramides : les noms viennent quand Imhotep les appelle.</summary>
    private void NamesFromRed()
    {
        var f = Frame(0);
        (float X, float Y, string Name, float From)[] all = { (0.634f, 0.53f, "Rouge, 105 m", 0.02f), (0.855f, 0.455f, "Khéops, 147 m", 0.10f), (0.442f, 0.53f, "Rhomboïdale, 105 m", 0.62f), (0.271f, 0.555f, "Meïdoum, 92 m", 0.68f), (0.142f, 0.60f, "Djéser, 62 m", 0.74f) };
        foreach (var k in all) Caption(f.Position + new Vector2(k.X, k.Y) * f.Size - new Vector2(0, 30 * Unit), k.Name, Ease((_part - k.From) / 0.05f), 21);
    }
}
