using Godot;

namespace Imhotep.Game;

/// <summary>Ce qui bouge sur les tableaux de la pyramide rhomboïdale (images calculées par outils/recit/tableaux_rhomboidale.py).</summary>
public partial class StoryTableau
{
    /// <summary>Octobre 1839 : le vent se lève du fond du couloir, la poussière court vers nous et la lanterne vacille.</summary>
    private void Wind()
    {
        var f = Frame(0);
        float blow = Ease((_part - 0.30f) / 0.08f), time = (float)_clock;
        // La lumière baisse par à-coups, sans jamais mourir.
        float dim = blow * (0.16f + 0.10f * MathF.Sin(time * 9.1f) * MathF.Sin(time * 3.7f) + 0.08f * MathF.Sin(time * 17.3f));
        if (dim > 0) DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.03f, 0.015f, 0.01f, Mathf.Clamp(dim, 0, 0.4f)));
        if (blow <= 0) return;
        var deep = f.Position + new Vector2(0.5f, 0.455f) * f.Size;
        for (int k = 0; k < 70; k++)
        {
            float a = k * 2.399f, go = (time * (0.30f + k % 5 * 0.05f) + k * 0.618f) % 1, far = go * go * go;
            Vector2 way = new(MathF.Cos(a) * 1.1f, MathF.Sin(a) * 0.72f);
            float reach = Size.X * 0.62f, tail = MathF.Max(0, go - 0.035f);
            DrawLine(deep + way * reach * (0.03f + tail * tail * tail), deep + way * reach * (0.03f + far), new Color(1, 0.86f, 0.64f, blow * 0.34f * go), (0.8f + 2.0f * far) * Unit, true);
        }
    }

    /// <summary>De la rhomboïdale à Khéops : les noms viennent quand Imhotep les dit.</summary>
    private void NamesFromBent()
    {
        var f = Frame(0);
        (float X, float Y, string Name, float From)[] all = { (0.442f, 0.53f, "Rhomboïdale, 105 m", 0.02f), (0.634f, 0.53f, "Rouge, 105 m", 0.12f), (0.855f, 0.455f, "Khéops, 147 m", 0.28f), (0.271f, 0.555f, "Meïdoum, 92 m", 0.48f), (0.142f, 0.60f, "Djéser, 62 m", 0.54f) };
        foreach (var k in all) Caption(f.Position + new Vector2(k.X, k.Y) * f.Size - new Vector2(0, 30 * Unit), k.Name, Ease((_part - k.From) / 0.05f), 21);
    }
}
