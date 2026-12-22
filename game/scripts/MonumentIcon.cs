using Godot;

namespace Imhotep.Game;

/// <summary>Silhouettes des types de monuments, dessinées par code en attendant les sprites de la bible graphique.</summary>
public static class MonumentIcon
{
    /// <summary>Dessine la silhouette dans un carré de côté <paramref name="s"/>, posée sur le bord bas de <paramref name="at"/>.</summary>
    public static void Draw(CanvasItem c, string kind, Vector2 at, float s, Color light, Color shade)
    {
        Vector2 P(float x, float y) => at + new Vector2(x, y) * s;
        void Poly(Color col, params (float X, float Y)[] pts) => c.DrawColoredPolygon(pts.Select(p => P(p.X, p.Y)).ToArray(), col);
        void Rect(Color col, float x, float y, float w, float h) => c.DrawRect(new Rect2(P(x, y), new Vector2(w, h) * s), col);

        switch (kind)
        {
            case "mastaba":
                Poly(light, (0.1f, 0.9f), (0.18f, 0.5f), (0.82f, 0.5f), (0.9f, 0.9f));
                Rect(shade, 0.44f, 0.64f, 0.12f, 0.26f);
                for (int i = 0; i < 3; i++) { Rect(shade, 0.22f + i * 0.07f, 0.6f, 0.02f, 0.3f); Rect(shade, 0.62f + i * 0.07f, 0.6f, 0.02f, 0.3f); }
                break;
            case "pyramide_degres":
                for (int i = 0; i < 6; i++)
                {
                    float w = 0.92f - i * 0.14f, y = 0.9f - (i + 1) * 0.125f;
                    Rect(light, 0.5f - w / 2, y, w, 0.127f);
                    Rect(shade, 0.5f + w * 0.12f, y, w * 0.38f, 0.127f);
                }
                break;
            case "pyramide":
                Poly(light, (0.02f, 0.9f), (0.5f, 0.15f), (0.62f, 0.9f));
                Poly(shade, (0.62f, 0.9f), (0.5f, 0.15f), (0.98f, 0.9f));
                break;
            case "pyramide_rhomboidale":
                Poly(light, (0.04f, 0.9f), (0.22f, 0.5f), (0.5f, 0.24f), (0.57f, 0.5f), (0.62f, 0.9f));
                Poly(shade, (0.62f, 0.9f), (0.57f, 0.5f), (0.5f, 0.24f), (0.78f, 0.5f), (0.96f, 0.9f));
                break;
            case "sphinx":
                Poly(light, (0.02f, 0.9f), (0.02f, 0.78f), (0.26f, 0.76f), (0.3f, 0.5f), (0.55f, 0.52f), (0.9f, 0.56f), (0.98f, 0.72f), (0.98f, 0.9f));
                Poly(shade, (0.2f, 0.52f), (0.26f, 0.22f), (0.46f, 0.22f), (0.54f, 0.54f));
                Rect(light, 0.27f, 0.27f, 0.15f, 0.2f);
                Rect(shade, 0.02f, 0.84f, 0.3f, 0.02f);
                break;
            case "obelisque":
                Poly(light, (0.4f, 0.82f), (0.44f, 0.2f), (0.5f, 0.08f), (0.5f, 0.82f));
                Poly(shade, (0.5f, 0.82f), (0.5f, 0.08f), (0.56f, 0.2f), (0.6f, 0.82f));
                Rect(shade, 0.32f, 0.82f, 0.36f, 0.08f);
                break;
            case "colosse":
                for (int i = 0; i < 2; i++)
                {
                    float x = 0.06f + i * 0.48f;
                    Rect(shade, x + 0.2f, 0.4f, 0.16f, 0.5f);
                    Rect(light, x + 0.08f, 0.36f, 0.18f, 0.3f);
                    Rect(light, x, 0.6f, 0.24f, 0.09f);
                    Rect(light, x, 0.6f, 0.08f, 0.3f);
                    Poly(light, (x + 0.07f, 0.38f), (x + 0.1f, 0.16f), (x + 0.24f, 0.16f), (x + 0.28f, 0.38f));
                }
                break;
            case "tombe":
                Poly(shade, (0.0f, 0.9f), (0.1f, 0.42f), (0.34f, 0.2f), (0.62f, 0.28f), (0.9f, 0.46f), (1f, 0.9f));
                Rect(light, 0.34f, 0.46f, 0.32f, 0.44f);
                Rect(KnowledgeTheme.Night, 0.41f, 0.55f, 0.18f, 0.35f);
                Rect(light, 0.3f, 0.42f, 0.4f, 0.06f);
                break;
            case "ville":
                Rect(light, 0.04f, 0.62f, 0.26f, 0.28f); Rect(shade, 0.3f, 0.46f, 0.22f, 0.44f);
                Rect(light, 0.52f, 0.56f, 0.24f, 0.34f); Rect(shade, 0.76f, 0.68f, 0.2f, 0.22f);
                c.DrawCircle(P(0.62f, 0.26f), 0.12f * s, KnowledgeTheme.Gold);
                Rect(KnowledgeTheme.Night, 0.13f, 0.74f, 0.07f, 0.16f); Rect(KnowledgeTheme.Night, 0.6f, 0.72f, 0.08f, 0.18f);
                break;
            default: // temple : pylône à deux môles
                Poly(light, (0.04f, 0.9f), (0.1f, 0.26f), (0.4f, 0.26f), (0.42f, 0.9f));
                Poly(shade, (0.58f, 0.9f), (0.6f, 0.26f), (0.9f, 0.26f), (0.96f, 0.9f));
                Rect(light, 0.4f, 0.46f, 0.2f, 0.1f);
                Rect(KnowledgeTheme.Night, 0.43f, 0.56f, 0.14f, 0.34f);
                Rect(shade, 0.08f, 0.22f, 0.34f, 0.05f); Rect(light, 0.58f, 0.22f, 0.34f, 0.05f);
                break;
        }
    }
}

/// <summary>Grande silhouette sur fond étoilé, pour l'écran de contexte.</summary>
public partial class MonumentPortrait : StarryPanel
{
    public string Silhouette = "temple";

    public override void _Draw()
    {
        base._Draw();
        float s = Mathf.Min(Size.X * 0.86f, Size.Y * 0.8f);
        float ground = Size.Y * 0.8f;
        DrawCircle(new Vector2(Size.X * 0.72f, Size.Y * 0.2f), 30, KnowledgeTheme.Gold);
        DrawRect(new Rect2(0, ground, Size.X, Size.Y - ground - 3), new Color("a87f4b"));
        DrawRect(new Rect2(0, ground, Size.X, 5), new Color("c9a066"));
        MonumentIcon.Draw(this, Silhouette, new Vector2((Size.X - s) / 2, ground - s * 0.9f), s, new Color("f0dcb0"), new Color("b98d5a"));
    }
}
