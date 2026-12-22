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
    public enum WorkerRow { Walk = 0, Carry = 1, Work = 2, Idle = 3, Pull = 4 }
    public const int WorkerRows = 5;

    // Ordre des tuiles dans l'atlas du sol.
    public enum GroundTile { Sand = 0, Water = 1, Quarry = 2, Rock = 3, Gallery = 4, Dump = 5, Monument = 6, Shaft = 7, Yard = 8, Quay = 9, RampZone = 10 }
    public const int GroundTileCount = 11;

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
            new Color("c7ad7c"), // entrepôt de blocs (terre battue)
            new Color("bfb39b"), // quai (dallage)
            new Color("d2b884"), // couloir de rampe (sable tassé)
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
                    if (t == 9 && ((x / 16 + y / 8) % 2 == 0)) c = c.Darkened(0.06f); // dalles du quai
                    if (t == 8 && (x + y * 3) % 23 == 0) c = c.Darkened(0.15f);      // traces de traîneaux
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
    /// Planche provisoire d'ouvrier : 8 images × 5 lignes (marche, portage, travail, repos, halage), 32 × 48 px.
    /// Une planche par métier, différenciée par la couleur du pagne et de la coiffe pour lire le chantier.
    /// Placeholder volontairement simple : les vrais personnages viendront de la bible graphique (style Metal Slug).
    /// </summary>
    public static ImageTexture WorkerSheet(Color kilt, Color head, Color tool)
    {
        int fw = WorkerFrameW, fh = WorkerFrameH;
        var img = Image.CreateEmpty(fw * WorkerFrames, fh * WorkerRows, false, Image.Format.Rgba8);
        var skin = new Color("9a5b34");
        var hair = new Color("1d1410");
        var belt = new Color("c9a227");
        var basket = new Color("8a6a3a");
        var rubble = new Color("cdb68e");

        for (int row = 0; row < WorkerRows; row++)
            for (int f = 0; f < WorkerFrames; f++)
            {
                int ox = f * fw, oy = row * fh;
                float phase = f / (float)WorkerFrames * Mathf.Tau;
                bool walking = row is 0 or 1 or 4;
                int bob = walking ? (int)Mathf.Round(Mathf.Abs(Mathf.Sin(phase)) * 2) : row == 3 ? (f / 4) : 0;
                int legSwing = walking ? (int)Mathf.Round(Mathf.Sin(phase) * (row == 4 ? 3 : 4)) : 0;
                int baseY = oy + fh - 2 - bob;
                int lean = row == 4 ? 3 : 0; // le haleur se penche en avant

                // Jambes
                Rect(img, ox + 13 + legSwing, baseY - 12, 3, 12, skin);
                Rect(img, ox + 17 - legSwing, baseY - 12, 3, 12, skin.Darkened(0.15f));
                // Pagne et ceinture
                Rect(img, ox + 11, baseY - 19, 11, 8, kilt);
                Rect(img, ox + 11, baseY - 20, 11, 2, belt);
                // Torse
                Rect(img, ox + 12 + lean / 2, baseY - 30, 9, 10, skin);
                // Tête et coiffe
                Disc(img, ox + 16 + lean, baseY - 35, 5, skin);
                Rect(img, ox + 11 + lean, baseY - 41, 11, 4, hair);
                Rect(img, ox + 11 + lean, baseY - 39, 11, 2, head);
                Rect(img, ox + 18 + lean, baseY - 36, 2, 2, Colors.White); // œil
                // Bras
                if (row == 1)
                {
                    Rect(img, ox + 10, baseY - 42, 3, 12, skin);   // bras levés pour tenir le panier
                    Rect(img, ox + 20, baseY - 42, 3, 12, skin);
                    Rect(img, ox + 7, baseY - 47 + 2, 18, 6, basket);
                    Rect(img, ox + 9, baseY - 48 + 2, 14, 2, rubble);
                    Rect(img, ox + 7, baseY - 41 + 2, 18, 1, Ink);
                }
                else if (row == 2)
                {
                    int lift = (int)Mathf.Round((Mathf.Sin(phase) + 1) * 5);
                    Rect(img, ox + 20, baseY - 30 - lift, 3, 10, skin);
                    Rect(img, ox + 21, baseY - 34 - lift, 6, 3, tool); // outil
                    Rect(img, ox + 9, baseY - 29, 3, 9, skin);
                }
                else if (row == 4)
                {
                    // Bras tendus vers l'arrière, mains sur la corde.
                    Rect(img, ox + 9, baseY - 27, 9, 3, skin);
                    Rect(img, ox + 5, baseY - 26, 5, 2, new Color("b89a5e")); // corde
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

    /// <summary>Traîneau de bois vu en isométrie (deux patins, traverses), 64 × 40 px, centre au sol en (32, 28).</summary>
    public static ImageTexture Sledge()
    {
        var img = Image.CreateEmpty(64, 40, false, Image.Format.Rgba8);
        var wood = new Color("8b5e34");
        var dark = new Color("5e3d22");
        // Plateau en losange aplati.
        for (int y = 0; y < 40; y++)
            for (int x = 0; x < 64; x++)
            {
                float d = Mathf.Abs(x - 32f) / 30f + Mathf.Abs(y - 26f) / 13f;
                if (d <= 1f) img.SetPixel(x, y, (x + y) % 7 == 0 ? dark : wood);
                else if (d <= 1.12f && y > 26) img.SetPixel(x, y, dark); // épaisseur des patins
            }
        // Patins relevés à l'avant.
        Rect(img, 4, 22, 6, 3, dark);
        Rect(img, 54, 22, 6, 3, dark);
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>Bateau de transport du Nil (coque en papyrus relevée, mât, voile), 160 × 110 px, ligne de flottaison en (80, 92).</summary>
    public static ImageTexture Boat()
    {
        var img = Image.CreateEmpty(160, 110, false, Image.Format.Rgba8);
        var hull = new Color("a8783f");
        var hullDark = new Color("6f4c27");
        var sail = new Color("efe6cf");
        for (int x = 8; x < 152; x++)
        {
            float t = (x - 80f) / 72f;
            int top = 84 - (int)(t * t * 22); // proue et poupe relevées
            for (int y = top; y < 96; y++) img.SetPixel(x, y, y < top + 3 ? hullDark : hull);
        }
        Rect(img, 20, 92, 120, 3, hullDark);
        Rect(img, 78, 18, 4, 68, hullDark);        // mât
        Rect(img, 54, 20, 52, 42, sail);           // voile
        Rect(img, 54, 20, 52, 2, hullDark);
        Rect(img, 54, 60, 52, 2, hullDark);
        Rect(img, 126, 70, 4, 20, hullDark);       // rame-gouvernail
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>Contour de sélection d'un bloc (même gabarit que <see cref="Block"/>).</summary>
    public static ImageTexture BlockOutline()
    {
        int w = Iso.BlockW, h = Iso.BlockSpriteH;
        var img = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);
        var c = new Color("ffd84a");
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float fx = x + 0.5f, fy = y + 0.5f;
                float top = Mathf.Abs(fx - 32f) / 32f + Mathf.Abs(fy - 16f) / 16f;
                float edge = fx <= 32 ? 16f + fx * 0.5f : 16f + (64f - fx) * 0.5f;
                bool border = (top <= 1f && top > 0.86f) || (fy > edge && fy <= edge + Iso.BlockLayerH && (fx < 2.5f || fx > 61.5f || fy > edge + Iso.BlockLayerH - 2.5f));
                if (border) img.SetPixel(x, y, c);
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
