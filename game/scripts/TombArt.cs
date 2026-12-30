using Godot;
using Imhotep.Simulation.Excavation;

namespace Imhotep.Game;

/// <summary>
/// Textures provisoires des tombes, dessinées par code : sols et parois à chaque étape
/// (roche brute, dressée, enduite, dessin rouge quadrillé, peinture). À remplacer par les modules de la
/// bible graphique (lots G et Z11), en gardant une texture par mètre de paroi.
/// </summary>
public static class TombArt
{
    /// <summary>Un mètre de paroi en largeur ; la hauteur de la texture suit celle de la salle.</summary>
    public const int WallW = 64;
    public const int Variants = 8;

    private static readonly Color Red = new("a83a22"), Blue = new("2f6b8f"), Green = new("4c8a5b"), Yellow = new("e0ab3a"),
        Black = new("2a1d18"), White = new("f7f0de"), Skin = new("a5562f"), SkinF = new("d9a45f");

    private static RandomNumberGenerator Rng(int seed) => new() { Seed = (ulong)seed };
    private static Color Shade(Color c, float d) => new(Mathf.Clamp(c.R + d, 0, 1), Mathf.Clamp(c.G + d, 0, 1), Mathf.Clamp(c.B + d, 0, 1), c.A);

    /// <summary>Paroi à une étape donnée ; « height » est la hauteur dessinée de la salle, en pixels.</summary>
    public static ImageTexture Wall(CellStage stage, int variant, string style, Color background, int height)
    {
        var img = Image.CreateEmpty(WallW, height, false, Image.Format.Rgba8);
        var rng = Rng(100 + variant * 7 + (int)stage);
        if (stage <= CellStage.Cut) Rough(img, rng);
        else if (stage == CellStage.Dressed) Smooth(img, rng);
        else
        {
            var plaster = new Color("e9dfc8");
            Fill(img, stage == CellStage.Painted ? background : plaster, rng, 0.018f);
            if (stage >= CellStage.Drafted)
            {
                var art = Image.CreateEmpty(WallW, height, false, Image.Format.Rgba8);
                Scene(art, variant, style);
                if (stage == CellStage.Painted) img.BlendRect(art, new Rect2I(0, 0, WallW, height), Vector2I.Zero);
                else Draft(img, art);
            }
        }
        return Mipmapped(img);
    }

    private static void Fill(Image img, Color c, RandomNumberGenerator rng, float noise)
    {
        for (int y = 0; y < img.GetHeight(); y++)
            for (int x = 0; x < img.GetWidth(); x++) img.SetPixel(x, y, Shade(c, rng.RandfRange(-noise, noise)));
    }

    private static void Rough(Image img, RandomNumberGenerator rng)
    {
        int height = img.GetHeight();
        var bed = new[] { new Color("b08d62"), new Color("a07c55"), new Color("bb996d"), new Color("967350") };
        for (int y = 0; y < height; y++)
            for (int x = 0; x < WallW; x++)
                img.SetPixel(x, y, Shade(bed[((y + (int)(Mathf.Sin(x * 0.098f) * 2)) / 13 + 4) % 4], rng.RandfRange(-0.03f, 0.03f)));
        // Coups de pic : éclats clairs soulignés d'ombre.
        for (int i = 0; i < height / 2; i++)
        {
            int x = rng.RandiRange(1, WallW - 8), y = rng.RandiRange(1, height - 5), l = rng.RandiRange(3, 7);
            for (int k = 0; k < l; k++) { Px(img, x + k, y + k / 2, new Color("cfb083")); Px(img, x + k, y + k / 2 + 1, new Color("6f5239")); }
        }
        // Lit de silex.
        int fy = rng.RandiRange(20, height - 26);
        for (int x = 0; x < WallW; x += rng.RandiRange(7, 13)) Rect(img, x, fy + rng.RandiRange(-1, 1), rng.RandiRange(2, 5), 2, new Color("4a4038"));
    }

    private static void Smooth(Image img, RandomNumberGenerator rng)
    {
        int height = img.GetHeight();
        Fill(img, new Color("d3b88c"), rng, 0.012f);
        for (int y = 0; y < height; y += 3)
            for (int x = (y * 7) % 11; x < WallW; x += 11) { Px(img, x, y, new Color("bfa277")); Px(img, x + 1, y + 1, new Color("bfa277")); }
        for (int x = 0; x < WallW; x++) Px(img, x, 31 + (x / 23), new Color("c4a87c"));
    }

    /// <summary>Dessin préparatoire : quadrillage rouge pâle, contours rouges des figures à venir.</summary>
    private static void Draft(Image img, Image art)
    {
        int height = img.GetHeight();
        for (int y = 0; y < height; y++)
            for (int x = 0; x < WallW; x++)
                if (x % 8 == 0 || y % 8 == 0) img.SetPixel(x, y, img.GetPixel(x, y).Lerp(new Color("c9543a"), 0.22f));
        for (int y = 1; y < height - 1; y++)
            for (int x = 1; x < WallW - 1; x++)
            {
                var c = art.GetPixel(x, y);
                if (c.A > 0.5f && (Differs(c, art.GetPixel(x + 1, y)) || Differs(c, art.GetPixel(x, y + 1)))) img.SetPixel(x, y, new Color("9c2f1c"));
            }
    }

    private static bool Differs(Color a, Color b) => b.A < 0.5f || Mathf.Abs(a.R - b.R) + Mathf.Abs(a.G - b.G) + Mathf.Abs(a.B - b.B) > 0.25f;

    private static void Scene(Image a, int v, string style)
    {
        // Frise de khékérou, bande étoilée, soubassement.
        int height = a.GetHeight(), foot = height - 14;
        const int head = 23;
        for (int x = 0; x < WallW; x += 8)
        {
            Rect(a, x + 2, 2, 4, 9, (x / 8) % 2 == 0 ? Blue : Green);
            Rect(a, x + 1, 1, 6, 2, Red);
            Rect(a, x + 3, 5, 2, 3, Yellow);
        }
        Rect(a, 0, 11, WallW, 2, Black);
        Rect(a, 0, 13, WallW, 7, new Color("23466e"));
        for (int x = 4; x < WallW; x += 10) { Px(a, x, 16, Yellow); Px(a, x - 1, 16, Yellow); Px(a, x + 1, 16, Yellow); Px(a, x, 15, Yellow); Px(a, x, 17, Yellow); }
        Rect(a, 0, 20, WallW, 1, Black);
        Rect(a, 0, height - 12, WallW, 2, Yellow);
        Rect(a, 0, height - 10, WallW, 3, Red);
        Rect(a, 0, height - 7, WallW, 7, Black);

        if (style == "papyrus")
        {
            // Amdouat en figures cursives : autant de registres que la paroi peut en porter.
            for (int reg = 0; head + reg * 21 + 19 < height - 12; reg++)
            {
                int y0 = head + reg * 21;
                Rect(a, 0, y0 + 19, WallW, 1, Red);
                if ((v + reg) % 4 == 0) { StickBoat(a, 8, y0 + 4); continue; }
                for (int k = 0; k < 6; k++) Stick(a, 5 + k * 10, y0 + 2, (v * 3 + reg + k) % 4);
            }
            return;
        }
        // Figures grandeur nature ou registres superposés, colonnes de texte sur toute la hauteur.
        int room = foot - head;
        switch (v % 4)
        {
            case 0 when room >= 116:
                var big = Image.CreateEmpty(WallW / 2, 64, false, Image.Format.Rgba8);
                Figure(big, 14, 63, v / 4 * 3);
                big.Resize(WallW, 128, Image.Interpolation.Nearest);
                int top = foot - 126, cut = Math.Max(0, head - top);
                a.BlendRect(big, new Rect2I(0, cut, WallW, 128 - cut), new Vector2I(0, top + cut));
                if (top - head > 26) { Glyphs(a, 0, head, 7, v, top - head - 4); Rect(a, 0, top - 3, WallW, 1, Red); }
                break;
            case 2: Glyphs(a, 1, head, 7, v, room); break;
            default:
                int n = Math.Max(1, room / 60), band = room / n;
                if (v % 4 == 1) Glyphs(a, 2, head, 3, v, room);
                for (int reg = 0; reg < n; reg++)
                {
                    int y = foot - reg * band;
                    if (reg > 0) Rect(a, v % 4 == 1 ? 28 : 0, y + 1, WallW, 1, Red);
                    if (v % 4 == 1) { Figure(a, 45, y, v + 2 + reg); continue; }
                    Figure(a, 18, y, v + 3 + reg);
                    if (v % 4 == 0) Figure(a, 45, y, v + 1 + reg);
                    else { Offering(a, 36, y); Glyphs(a, 47, y - 58, 2, v + reg, 57); }
                }
                break;
        }
    }

    private static void Figure(Image a, int cx, int foot, int kind)
    {
        kind %= 6;
        bool woman = kind == 2, mummy = kind == 1;
        var skin = mummy ? Green : woman ? SkinF : Skin;
        int hip = foot - 27, neck = foot - 45;
        if (mummy) { Rect(a, cx - 4, neck, 9, 45, White); Rect(a, cx - 4, neck + 12, 9, 2, Red); Rect(a, cx + 1, foot - 3, 7, 3, White); }
        else
        {
            if (woman) { Rect(a, cx - 3, neck + 8, 8, 34, Red); Rect(a, cx - 3, neck + 24, 8, 2, Yellow); }
            else { Rect(a, cx - 5, hip, 3, 25, skin); Rect(a, cx + 3, hip, 3, 25, skin); Rect(a, cx - 5, hip - 3, 11, 13, White); Rect(a, cx + 4, hip + 2, 4, 9, White); Rect(a, cx - 5, hip - 4, 11, 2, Yellow); }
            Rect(a, cx - 5, foot - 2, 6, 2, skin); Rect(a, cx + 3, foot - 2, 6, 2, skin);
            Rect(a, cx - 6, neck + 1, 13, 4, skin);
            if (!woman) Rect(a, cx - 3, neck + 4, 8, 12, skin);
        }
        Rect(a, cx - 5, neck, 11, 4, Blue); Rect(a, cx - 5, neck + 3, 11, 1, Yellow); // collier
        // Bras : l'un offre, l'autre tient un sceptre.
        Rect(a, cx + 6, neck + 4, 8, 3, skin); Rect(a, cx + 13, neck - 6, 1, 36, Yellow);
        Rect(a, cx - 8, neck + 3, 3, 17, skin); Rect(a, cx - 9, neck + 20, 5, 1, Yellow); Rect(a, cx - 7, neck + 20, 1, 4, Yellow);
        int h = neck - 9;
        switch (kind)
        {
            case 0: Rect(a, cx - 2, h + 1, 7, 8, skin); Rect(a, cx - 5, h, 4, 13, Yellow); Rect(a, cx - 4, h - 1, 9, 3, Blue); Rect(a, cx + 5, h - 1, 2, 3, Yellow); break;       // némès
            case 1: Rect(a, cx - 2, h + 1, 6, 8, Green); Rect(a, cx - 3, h - 8, 7, 9, White); Rect(a, cx - 5, h - 6, 2, 7, Green); Rect(a, cx + 4, h - 6, 2, 7, Green); break;      // Osiris
            case 2: Rect(a, cx - 2, h + 1, 6, 8, SkinF); Rect(a, cx - 5, h, 5, 14, Black); Rect(a, cx - 3, h - 1, 8, 2, Black); Disc(a, cx, h - 5, 3, Red); Rect(a, cx - 5, h - 8, 1, 7, Black); Rect(a, cx + 5, h - 8, 1, 7, Black); break; // Hathor
            case 3: Rect(a, cx - 3, h + 1, 7, 7, Black); Rect(a, cx + 4, h + 4, 5, 3, Black); Rect(a, cx - 3, h - 4, 2, 6, Black); Rect(a, cx + 1, h - 4, 2, 6, Black); Rect(a, cx - 5, h + 2, 3, 12, Blue); break; // Anubis
            case 4: Rect(a, cx - 3, h + 1, 7, 7, White); Rect(a, cx + 4, h + 3, 3, 2, Black); Rect(a, cx + 1, h + 4, 2, 4, Black); Rect(a, cx - 5, h, 4, 13, Blue); Disc(a, cx, h - 4, 4, Red); break; // Rê-Horakhty
            default: Rect(a, cx - 2, h + 1, 7, 8, skin); Rect(a, cx - 4, h - 5, 9, 8, Blue); Rect(a, cx + 4, h - 1, 2, 3, Yellow); break; // couronne bleue
        }
        Px(a, cx + 2, h + 3, Black);
    }

    private static void Offering(Image a, int x, int foot)
    {
        Rect(a, x + 3, foot - 22, 2, 22, Black); Rect(a, x - 1, foot - 24, 10, 2, Red);
        Rect(a, x, foot - 28, 3, 4, Yellow); Rect(a, x + 4, foot - 30, 4, 6, Green); Rect(a, x + 1, foot - 32, 6, 2, Blue);
    }

    private static void Glyphs(Image a, int x, int y, int columns, int v, int tall)
    {
        var rng = Rng(900 + v);
        var inks = new[] { Black, Blue, Red, Green };
        for (int c = 0; c < columns; c++)
        {
            int gx = x + c * 8;
            Rect(a, gx, y, 1, tall, Black);
            for (int r = 0; r < (tall - 1) / 8; r++)
            {
                var ink = inks[rng.RandiRange(0, 3)];
                int gy = y + 2 + r * 8;
                switch (rng.RandiRange(0, 6))
                {
                    case 0: Rect(a, gx + 2, gy + 2, 5, 1, ink); Rect(a, gx + 2, gy + 4, 5, 1, ink); break;            // eau
                    case 1: Disc(a, gx + 4, gy + 3, 2, Red); break;                                                   // soleil
                    case 2: Rect(a, gx + 4, gy + 2, 1, 5, ink); Rect(a, gx + 2, gy + 3, 5, 1, ink); Rect(a, gx + 3, gy, 3, 2, ink); break; // ankh
                    case 3: Rect(a, gx + 2, gy + 2, 3, 4, ink); Rect(a, gx + 5, gy + 1, 2, 2, ink); Px(a, gx + 3, gy + 6, ink); break;     // oiseau
                    case 4: Rect(a, gx + 5, gy, 1, 6, ink); Rect(a, gx + 3, gy + 1, 2, 3, ink); break;                 // roseau
                    case 5: Rect(a, gx + 2, gy + 3, 5, 2, ink); Px(a, gx + 4, gy + 2, ink); break;                    // bouche
                    default: Rect(a, gx + 2, gy + 1, 5, 5, ink); Rect(a, gx + 3, gy + 2, 3, 4, White); break;         // maison
                }
            }
        }
        Rect(a, x + columns * 8, y, 1, tall, Black);
    }

    private static void Stick(Image a, int x, int y, int kind)
    {
        Rect(a, x, y + 4, 1, 7, Black); Px(a, x - 1, y + 5, Black); Px(a, x + 1, y + 5, Black); Px(a, x + 2, y + 6, Black);
        Px(a, x - 1, y + 11, Black); Px(a, x - 1, y + 12, Black); Px(a, x + 1, y + 11, Black); Px(a, x + 1, y + 12, Black); Px(a, x + 2, y + 13, Black); Px(a, x - 2, y + 13, Black);
        Rect(a, x - 1, y + 1, 2, 3, kind == 1 ? Red : Black);
        if (kind == 0) Disc(a, x, y, 1, Red);
        if (kind == 2) Rect(a, x + 3, y + 1, 1, 12, Black);
        if (kind == 3) { Px(a, x + 1, y + 2, Black); Px(a, x + 2, y + 2, Black); }
    }

    private static void StickBoat(Image a, int x, int y)
    {
        Rect(a, x + 4, y + 11, 40, 1, Black); Rect(a, x, y + 7, 1, 3, Black); Rect(a, x + 1, y + 9, 3, 1, Black); Rect(a, x + 44, y + 9, 3, 1, Black); Rect(a, x + 47, y + 6, 1, 4, Black);
        Rect(a, x + 18, y, 1, 11, Black); Rect(a, x + 28, y, 1, 11, Black); Rect(a, x + 18, y, 11, 1, Black);
        Disc(a, x + 23, y + 5, 2, Red);
        Stick(a, x + 11, y - 3, 2); Stick(a, x + 35, y - 3, 3);
    }

    /// <summary>Halo de lampe à huile, dessiné en mode additif.</summary>
    /// <summary>
    /// Enduit tombé d'une paroi : la roche nue par plaques, sur quatre mètres de côté, et un voile de poussière entre elles.
    /// « lost » : part de la surface disparue.
    /// </summary>
    public static ImageTexture Gone(float lost)
    {
        const int s = 512;
        static byte[] Noise(float frequency, int octaves, int seed) =>
            new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.Perlin, Frequency = frequency, FractalOctaves = octaves, Seed = seed }.GetSeamlessImage(s, s).GetData();
        byte[] big = Noise(0.008f, 5, 11), grain = Noise(0.05f, 3, 5);
        var count = new int[256];
        foreach (byte v in big) count[v]++;
        int limit = 0;
        for (int sum = 0; limit < 255 && (sum += count[limit]) < lost * s * s;) limit++;
        var data = new byte[s * s * 4];
        for (int k = 0; k < s * s; k++)
        {
            float n = grain[k] / 255f, over = big[k] - limit + (n - 0.5f) * 10;
            Color c;
            if (over < 0) c = new Color("bd9c70").Lerp(new Color("e0c79c"), n) is var rock && over > -5 ? new Color(rock.Darkened(0.42f), 0.95f) : new Color(rock, 0.97f); // l'épaisseur de l'enduit fait une ombre au bord
            else c = new Color("cdb28a", Mathf.Clamp(0.10f + lost * 0.35f + (n - 0.5f) * 0.25f + Math.Max(0, 14 - over) * 0.015f, 0, 0.6f));
            (data[k * 4], data[k * 4 + 1], data[k * 4 + 2], data[k * 4 + 3]) = ((byte)c.R8, (byte)c.G8, (byte)c.B8, (byte)c.A8);
        }
        return Mipmapped(Image.CreateFromData(s, s, false, Image.Format.Rgba8, data));
    }

    public static ImageTexture Glow()
    {
        const int s = 128;
        var img = Image.CreateEmpty(s, s / 2, false, Image.Format.Rgba8);
        for (int y = 0; y < s / 2; y++)
            for (int x = 0; x < s; x++)
            {
                float d = new Vector2((x - 63.5f) / 64f, (y - 31.5f) / 32f).Length();
                float f = Mathf.Max(0, 1 - d);
                f = Mathf.Floor(f * f * 7) / 7f; // paliers, dans l'esprit pixel art
                img.SetPixel(x, y, new Color(1f, 0.70f, 0.28f, f * 0.34f));
            }
        return Mipmapped(img);
    }

    /// <summary>
    /// Sol de la bible graphique (rang de sols.png), en nappe de 512 × 256 pixels répétable : les quatre variantes y
    /// alternent par losange. « Contraste » adoucit le grain d'une pierre dressée.
    /// </summary>
    public static ImageTexture Ground(int row, float contrast = 1f) => Grounds.TryGetValue((row, contrast), out var known) ? known : Grounds[(row, contrast)] = MakeGround(row, contrast);
    /// <summary>Gardés : une texture employée dans un _Draw et oubliée aussitôt est effacée par le ramasse-miettes, et le dessin devient blanc.</summary>
    private static readonly Dictionary<(int, float), ImageTexture> Grounds = new();

    private static ImageTexture MakeGround(int row, float contrast)
    {
        var sheet = GD.Load<Texture2D>("res://assets/sprites/sols.png").GetImage();
        const int w = 512, h = 256;
        var img = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);
        var mean = new Color(0, 0, 0);
        for (int y = 0; y < Iso.TileH; y += 4) for (int x = 0; x < Iso.TileW; x += 4) mean += sheet.GetPixel(x, row * Iso.TileH + y) / 512f;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int gx = Mathf.FloorToInt((y + 0.5f) / Iso.TileH + (x + 0.5f) / Iso.TileW), gy = Mathf.FloorToInt((y + 0.5f) / Iso.TileH - (x + 0.5f) / Iso.TileW);
                int variant = (Mathf.PosMod(gx, 4) * 3 + Mathf.PosMod(gy, 4) * 7 + Mathf.PosMod(gx, 4) * Mathf.PosMod(gy, 4)) % 4;
                int tx = Mathf.PosMod(x - (gx - gy) * Iso.TileW / 2 + Iso.TileW / 2, Iso.TileW), ty = Mathf.PosMod(y - (gx + gy) * Iso.TileH / 2, Iso.TileH);
                var c = mean.Lerp(sheet.GetPixel(variant * Iso.TileW + tx, row * Iso.TileH + ty), contrast);
                img.SetPixel(x, y, new Color(c.R, c.G, c.B));
            }
        return Mipmapped(img);
    }

    /// <summary>Nappes d'ombre très larges, à poser sur la roche pour qu'elle ne ressemble pas à un papier peint.</summary>
    public static NoiseTexture2D Clouds() => new()
    {
        Width = 256, Height = 256, Seamless = true,
        Noise = new FastNoiseLite { Seed = 11, Frequency = 0.014f, FractalOctaves = 3 },
        ColorRamp = new Gradient { Offsets = new[] { 0.2f, 0.85f }, Colors = new[] { new Color("120b0a", 0.42f), new Color("120b0a", 0f) } },
    };

    private static void Px(Image img, int x, int y, Color c) { if (x >= 0 && y >= 0 && x < img.GetWidth() && y < img.GetHeight()) img.SetPixel(x, y, c); }
    private static void Rect(Image img, int x, int y, int w, int h, Color c) { for (int j = y; j < y + h; j++) for (int i = x; i < x + w; i++) Px(img, i, j, c); }
    private static void Disc(Image img, int cx, int cy, int r, Color c)
    {
        for (int j = -r; j <= r; j++) for (int i = -r; i <= r; i++) if (i * i + j * j <= r * r + 1) Px(img, cx + i, cy + j, c);
    }

    /// <summary>Avec niveaux réduits, sinon les motifs scintillent en vue d'ensemble.</summary>
    private static ImageTexture Mipmapped(Image img)
    {
        img.GenerateMipmaps();
        return ImageTexture.CreateFromImage(img);
    }
}
