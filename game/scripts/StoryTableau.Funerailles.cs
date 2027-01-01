using Godot;

namespace Imhotep.Game;

/// <summary>Ce qui bouge sur les mises en bière et les convois peints par Guillaume : les flammes vacillent, l'encens monte.</summary>
public partial class StoryTableau
{
    private static readonly Texture2D Halo = TombArt.Glow();

    // Places relevées sur les images, de 0 à 1 ; le dernier nombre : la taille de la lueur, en part de la largeur.
    private static readonly Dictionary<string, Vector3[]> Flames = new()
    {
        ["depose_a"] = new Vector3[] { new(0.179f, 0.474f, 0.10f), new(0.18f, 0.262f, 0.09f), new(0.465f, 0.262f, 0.06f), new(0.82f, 0.262f, 0.09f), new(0.61f, 0.818f, 0.11f) },
        ["depose_b"] = new Vector3[] { new(0.179f, 0.474f, 0.10f), new(0.18f, 0.262f, 0.09f), new(0.465f, 0.262f, 0.06f), new(0.81f, 0.262f, 0.09f), new(0.608f, 0.82f, 0.11f) },
        ["kheops/depose_a"] = new Vector3[] { new(0.334f, 0.588f, 0.12f), new(0.313f, 0.797f, 0.10f), new(0.493f, 0.921f, 0.14f), new(0.717f, 0.801f, 0.10f), new(0.905f, 0.609f, 0.14f) },
        ["kheops/depose_b"] = new Vector3[] { new(0.335f, 0.585f, 0.12f), new(0.432f, 0.625f, 0.10f), new(0.624f, 0.527f, 0.12f), new(0.905f, 0.608f, 0.14f) },
        ["rhomboidale/depose_a"] = new Vector3[] { new(0.349f, 0.546f, 0.17f), new(0.628f, 0.553f, 0.17f) },
        ["rhomboidale/depose_b"] = new Vector3[] { new(0.349f, 0.546f, 0.17f), new(0.628f, 0.551f, 0.17f) },
        ["pyramide_rouge/depose_a"] = new Vector3[] { new(0.923f, 0.535f, 0.09f), new(0.89f, 0.855f, 0.11f) },
        ["pyramide_rouge/depose_b"] = new Vector3[] { new(0.923f, 0.535f, 0.09f), new(0.89f, 0.855f, 0.11f) },
        ["khephren/depose_a"] = new Vector3[] { new(0.139f, 0.42f, 0.08f), new(0.218f, 0.413f, 0.07f), new(0.268f, 0.406f, 0.06f), new(0.742f, 0.41f, 0.06f), new(0.796f, 0.415f, 0.07f), new(0.866f, 0.432f, 0.08f) },
        ["khephren/depose_b"] = new Vector3[] { new(0.188f, 0.67f, 0.09f), new(0.42f, 0.635f, 0.06f), new(0.574f, 0.637f, 0.06f), new(0.398f, 0.705f, 0.07f), new(0.594f, 0.705f, 0.07f), new(0.357f, 0.81f, 0.09f), new(0.632f, 0.80f, 0.09f), new(0.297f, 0.57f, 0.05f), new(0.707f, 0.57f, 0.05f), new(0.82f, 0.67f, 0.09f) },
        ["khephren/convoi"] = new Vector3[] { new(0.83f, 0.528f, 0.11f), new(0.764f, 0.516f, 0.10f), new(0.676f, 0.503f, 0.09f), new(0.598f, 0.489f, 0.08f), new(0.347f, 0.573f, 0.11f), new(0.315f, 0.548f, 0.08f), new(0.29f, 0.523f, 0.07f), new(0.267f, 0.51f, 0.06f), new(0.248f, 0.501f, 0.05f), new(0.226f, 0.48f, 0.05f), new(0.485f, 0.478f, 0.07f), new(0.456f, 0.475f, 0.06f), new(0.402f, 0.466f, 0.05f), new(0.363f, 0.462f, 0.04f) },
    };

    // D'où monte la fumée de l'encens.
    private static readonly Dictionary<string, Vector2[]> Incense = new()
    {
        ["depose_a"] = new Vector2[] { new(0.53f, 0.25f) }, ["depose_b"] = new Vector2[] { new(0.53f, 0.25f) },
        ["rhomboidale/depose_b"] = new Vector2[] { new(0.424f, 0.91f) },
        ["khephren/depose_b"] = new Vector2[] { new(0.357f, 0.79f), new(0.632f, 0.78f) },
        ["convoi"] = new Vector2[] { new(0.335f, 0.60f), new(0.362f, 0.60f) }, ["kheops/convoi"] = new Vector2[] { new(0.762f, 0.545f), new(0.803f, 0.53f) },
        ["rhomboidale/convoi"] = new Vector2[] { new(0.077f, 0.66f) }, ["khephren/convoi"] = new Vector2[] { new(0.665f, 0.745f) },
    };

    private void Lights(int k, float alpha)
    {
        string name = Views[k].Picture;
        if (!Flames.ContainsKey(name) && !Incense.ContainsKey(name)) return;
        var f = Frame(k);
        float t = (float)_clock;
        void Glow(Vector2 at, float half, Color tone) => DrawTextureRect(Halo, new Rect2(f.Position + at * f.Size - Vector2.One * half, Vector2.One * half * 2), false, tone);
        if (Flames.TryGetValue(name, out var flames))
            for (int n = 0; n < flames.Length; n++)
            {
                float beat = 0.5f + 0.28f * MathF.Sin(t * 8.3f + n * 2.1f) + 0.22f * MathF.Sin(t * 13.7f + n * 4.7f), wide = flames[n].Z * f.Size.X;
                var at = new Vector2(flames[n].X, flames[n].Y);
                Glow(at, wide * (0.9f + 0.14f * beat), new Color(1, 0.66f, 0.26f, (0.10f + 0.24f * beat) * alpha));
                Glow(at, wide * 0.16f, new Color(1, 0.90f, 0.62f, (0.15f + 0.45f * beat) * alpha));
            }
        if (Incense.TryGetValue(name, out var bowls))
            foreach (var from in bowls)
                for (int p = 0; p < 12; p++)
                {
                    float age = Mathf.PosMod(t * 0.13f + p / 12f, 1);
                    var at = from + new Vector2(MathF.Sin(age * 6 + from.X * 40 + t * 0.4f) * 0.010f * (0.3f + age), -0.20f * age);
                    Glow(at, (0.008f + 0.026f * age) * f.Size.X, new Color(1, 1, 1, 0.30f * Math.Min(1, age * 5) * (1 - age) * alpha));
                }
        if (name.Contains("depose")) Dust(new Color(1, 0.88f, 0.66f));
    }

    /// <summary>Djéser : ce qu'on dit de l'ouverture, puis du bouchon.</summary>
    private void Plug(int k)
    {
        var f = Frame(k);
        var at = f.Position + new Vector2(0.77f, 0.64f) * f.Size;
        Caption(at, "L'ouverture : un mètre de large", Ease((_part - 0.21f) / 0.04f) * (1 - Ease((_part - 0.35f) / 0.04f)), 23);
        Caption(at, "Le bouchon : 3,5 tonnes de granit", Ease((_part - 0.57f) / 0.04f), 23);
    }
}
