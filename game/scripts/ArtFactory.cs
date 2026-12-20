using Godot;

namespace Imhotep.Game;

/// <summary>
/// Textures provisoires générées par code (aucun fichier image requis).
/// Elles respectent les gabarits de la fiche de calibration (128 × 64, lumière du nord-ouest)
/// et seront remplacées par les vrais atlas issus de la bible graphique.
/// </summary>
public static class ArtFactory
{
    public const int WorkerFrameW = 32;
    public const int WorkerFrameH = 48;
    public const int WorkerFrames = 8;
    public enum WorkerRow { Walk = 0, Carry = 1, Work = 2, Idle = 3 }

    // Ordre des tuiles dans l'atlas du sol.
    public enum GroundTile { Sand = 0, Water = 1, Quarry = 2, Rock = 3, Gallery = 4, Dump = 5, Monument = 6, Shaft = 7 }

    private static readonly Color Ink = new("4a3728");

    public static ImageTexture GroundAtlas()
    {
        var colors = new[]
        {
            new Color("dcc48e"), // sable
            new Color("3d7ea6"), // Nil
            new Color("c9b48a"), // carrière
            new Color("4b3b2e"), // roche souterraine
            new Color("a07850"), // galerie creusée (éclairée aux torches)
            new Color("b9a27a"), // déblais
            new Color("cdb27a"), // emprise du monument
            new Color("2a1f18"), // puits
        };
        var img = Image.CreateEmpty(Iso.TileW * colors.Length, Iso.TileH, false, Image.Format.Rgba8);
        var rng = new RandomNumberGenerator { Seed = 7 };
        for (int t = 0; t < colors.Length; t++)
            for (int y = 0; y < Iso.TileH; y++)
                for (int x = 0; x < Iso.TileW; x++)
                {
                    float d = Mathf.Abs(x - 63.5f) / 64f + Mathf.Abs(y - 31.5f) / 32f;
                    if (d > 1f) continue;
                    var c = colors[t];
                    float n = rng.RandfRange(-0.04f, 0.04f);
                    c = new Color(c.R + n, c.G + n, c.B + n);
                    if (t == 1) c = c.Lerp(new Color("6fb3d2"), Mathf.Max(0, Mathf.Sin((x + y * 2) * 0.25f)) * 0.25f); // reflets
                    if (d > 0.965f) c = c.Darkened(0.12f); // léger liseré pour lire la grille
                    img.SetPixel(t * Iso.TileW + x, y, c);
                }
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>Bloc de pierre 64 × 56 : dessus clair, face gauche éclairée (nord-ouest), face droite ombrée.</summary>
    public static ImageTexture Block()
    {
        int w = Iso.BlockW, h = Iso.BlockSpriteH;
        var img = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);
        var top = new Color("f2e6cc");
        var left = new Color("d9c7a2");
        var right = new Color("a89272");
        var rng = new RandomNumberGenerator { Seed = 3 };
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float fx = x + 0.5f, fy = y + 0.5f;
                bool inTop = Mathf.Abs(fx - 32f) / 32f + Mathf.Abs(fy - 16f) / 16f <= 1f;
                // Faces latérales : bande entre le bord bas du losange du dessus et le même bord décalé de 24 px.
                float edge = fx <= 32 ? 16f + fx * 0.5f : 16f + (64f - fx) * 0.5f;
                bool inSide = fy > edge && fy <= edge + Iso.BlockLayerH && !inTop;
                if (!inTop && !inSide) continue;
                Color c = inTop ? top : (fx <= 32 ? left : right);
                float n = rng.RandfRange(-0.035f, 0.035f);
                c = new Color(c.R + n, c.G + n, c.B + n);
                bool outline = inTop ? Mathf.Abs(fx - 32f) / 32f + Mathf.Abs(fy - 16f) / 16f > 0.94f
                    : fy > edge + Iso.BlockLayerH - 1.2f || Mathf.Abs(fx - 32f) < 0.6f || fx < 1f || fx > 63f;
                img.SetPixel(x, y, outline ? Ink : c);
            }
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>
    /// Planche provisoire d'ouvrier : 8 images × 4 lignes (marche, portage, travail, repos), 32 × 48 px.
    /// Placeholder volontairement simple : il sert à mesurer le coût de 500 sprites animés, pas le style.
    /// </summary>
    public static ImageTexture WorkerSheet()
    {
        int fw = WorkerFrameW, fh = WorkerFrameH;
        var img = Image.CreateEmpty(fw * WorkerFrames, fh * 4, false, Image.Format.Rgba8);
        var skin = new Color("9a5b34");
        var hair = new Color("1d1410");
        var kilt = new Color("f4efe2");
        var belt = new Color("c9a227");
        var stone = new Color("efe2c4");

        for (int row = 0; row < 4; row++)
            for (int f = 0; f < WorkerFrames; f++)
            {
                int ox = f * fw, oy = row * fh;
                float phase = f / (float)WorkerFrames * Mathf.Tau;
                bool walking = row is 0 or 1;
                int bob = walking ? (int)Mathf.Round(Mathf.Abs(Mathf.Sin(phase)) * 2) : row == 3 ? (f / 4) : 0;
                int legSwing = walking ? (int)Mathf.Round(Mathf.Sin(phase) * 4) : 0;
                int baseY = oy + fh - 2 - bob;

                // Jambes
                Rect(img, ox + 13 + legSwing, baseY - 12, 3, 12, skin);
                Rect(img, ox + 17 - legSwing, baseY - 12, 3, 12, skin.Darkened(0.15f));
                // Pagne et ceinture
                Rect(img, ox + 11, baseY - 19, 11, 8, kilt);
                Rect(img, ox + 11, baseY - 20, 11, 2, belt);
                // Torse
                Rect(img, ox + 12, baseY - 30, 9, 10, skin);
                // Tête
                Disc(img, ox + 16, baseY - 35, 5, skin);
                Rect(img, ox + 11, baseY - 41, 11, 4, hair);
                Rect(img, ox + 18, baseY - 36, 2, 2, Colors.White); // œil
                // Bras
                if (row == 1)
                {
                    Rect(img, ox + 10, baseY - 42, 3, 12, skin);   // bras levés pour tenir le bloc
                    Rect(img, ox + 20, baseY - 42, 3, 12, skin);
                    Rect(img, ox + 6, baseY - 47 + 2, 20, 7, stone); // bloc porté sur la tête
                    Rect(img, ox + 6, baseY - 41 + 2, 20, 1, Ink);
                }
                else if (row == 2)
                {
                    int lift = (int)Mathf.Round((Mathf.Sin(phase) + 1) * 5);
                    Rect(img, ox + 20, baseY - 30 - lift, 3, 10, skin);
                    Rect(img, ox + 21, baseY - 34 - lift, 6, 3, new Color("6b6b6b")); // outil
                    Rect(img, ox + 9, baseY - 29, 3, 9, skin);
                }
                else
                {
                    int swing = walking ? legSwing / 2 : 0;
                    Rect(img, ox + 9, baseY - 29 - swing, 3, 10, skin);
                    Rect(img, ox + 21, baseY - 29 + swing, 3, 10, skin);
                }
            }
        return ImageTexture.CreateFromImage(img);
    }

    private static void Rect(Image img, int x, int y, int w, int h, Color c)
    {
        for (int j = y; j < y + h; j++)
            for (int i = x; i < x + w; i++)
                if (i >= 0 && j >= 0 && i < img.GetWidth() && j < img.GetHeight()) img.SetPixel(i, j, c);
    }

    private static void Disc(Image img, int cx, int cy, int r, Color c)
    {
        for (int j = -r; j <= r; j++)
            for (int i = -r; i <= r; i++)
                if (i * i + j * j <= r * r) Rect(img, cx + i, cy + j, 1, 1, c);
    }
}
