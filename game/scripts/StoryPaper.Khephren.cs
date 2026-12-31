using Godot;

namespace Imhotep.Game;

/// <summary>Les croquis de Khéphren.</summary>
public partial class StoryPaper
{
    private const string KhafreNotes = "res://assets/recit/khephren/carnet/";
    private static readonly Vector2[] KhafreShape = { new(107.65f, 0), new(0.5f, 143.5f) }, KhufuShape = { new(115.2f, 0), new(0.5f, 146.6f) };
    private static readonly Color Rose = new("c98a7a");

    /// <summary>Le nom de la pyramide : « Khéphren est grand ».</summary>
    private void KhafreName()
    {
        Title("Le nom de la pyramide");
        Vector2 c = new(142, 166);
        var ring = Enumerable.Range(0, 49).Select(k => k / 48f * Mathf.Tau).Select(a => c + new Vector2(Math.Sign(MathF.Cos(a)) * 58 + MathF.Cos(a) * 46, MathF.Sin(a) * 52)).ToArray();
        Line(0.05f, 0.3f, Ink, 4, ring);
        Line(0.28f, 0.34f, Ink, 5, c + new Vector2(108, -54), c + new Vector2(108, 54));
        Glyphs(0.22f, c + new Vector2(-84, 20), "𓇳𓈍𓆑", 54, Ink);
        Glyphs(0.42f, new Vector2(286, 188), "𓅨", 66, Red);
        Glyphs(0.56f, new Vector2(376, 188), "𓉴", 66, Ink);
        Say(0.32f, new Vector2(142, 258), "Khéphren", 28, Ink);
        Say(0.48f, new Vector2(318, 258), "grand", 28, Red, HorizontalAlignment.Center, 120);
        Say(0.62f, new Vector2(412, 258), "pyramide", 20, Ink, HorizontalAlignment.Center, 110);
        Line(0.70f, 0.80f, Ink, 2, new Vector2(60, 288), new Vector2(Wide - 60, 288));
        Say(0.76f, new Vector2(Wide / 2, 334), "« Khéphren est grand »", 30, Red, HorizontalAlignment.Center, 440);
        Say(0.82f, new Vector2(Wide / 2, 372), "Le soleil, dans le cartouche, c'est Rê.", 19, Ink, HorizontalAlignment.Center, 450);
        Say(0.84f, new Vector2(Wide / 2, 398), "Les Égyptiens disaient : Khafrê.", 19, Ink, HorizontalAlignment.Center, 450);
    }

    /// <summary>Les deux pyramides vues de l'est, à la même échelle : dix mètres de rocher font la différence.</summary>
    private void HigherGround()
    {
        Title("Plus petite, et pourtant plus haute");
        const float G = 306, M = 0.93f, Step = 10 * M;
        float left = 116, right = 340;
        Vector2[] land = { new(10, G - Step), new(222, G - Step), new(236, G), new(Wide - 10, G), new(Wide - 10, G + 26), new(10, G + 26) };
        Fill(0, S(0.8f), new Color("d8be8a"), land); Line(0, S(1), Ink, 4, land.Take(4).ToArray());
        Fill(S(1), S(2), Stone, Outline(right, G, M, KhufuShape)); Line(S(1), S(2.4f), Ink, 3.5f, Outline(right, G, M, KhufuShape));
        Say(S(1.6f), new Vector2(right, G + 56), "Khéops", 23, Ink); Say(S(1.9f), new Vector2(right, G + 80), "146,60 m", 19, Ink);
        Fill(S(3.4f), S(4.4f), new Color("f3e8cc"), Outline(left, G - Step, M, KhafreShape)); Line(S(3.2f), S(5), Red, 4, Outline(left, G - Step, M, KhafreShape));
        Say(S(4), new Vector2(left, G + 56), "Khéphren", 23, Red); Say(S(4.3f), new Vector2(left, G + 80), "143,50 m", 19, Red);
        void Level(float from, float x0, float x1, float y, Color ink) { for (float x = x0; x < x1; x += 14) Line(S(from), S(from + 0.6f), ink, 2, new Vector2(x, y), new Vector2(Math.Min(x + 8, x1), y)); }
        Level(6.4f, 20, 452, G - Step - 143.5f * M, Red); Level(7, 250, 452, G - 146.6f * M, Ink);
        Say(S(7), new Vector2(230, G - Step - 143.5f * M - 14), "environ sept mètres plus haut", 19, Red, HorizontalAlignment.Center, 400);
        Say(S(8.4f), new Vector2(Wide / 2, G + 118), "Le rocher fait la différence.", 22, Blue, HorizontalAlignment.Center, 440);
    }

    /// <summary>Le plateau penche : on taille d'un côté, on remblaie de l'autre.</summary>
    private void LeaningGround()
    {
        Title("D'abord, un sol bien plat");
        const float Y = 214; Vector2 a = new(18, 128), b = new(196, Y), d = new(Wide - 18, 306);
        Fill(0, S(0.6f), new Color("cdae78"), a, b, d, new(Wide - 18, 334), new(18, 334)); Line(0, S(1.2f), Ink, 4, a, b, d);
        Say(S(0.8f), new Vector2(72, 356), "nord-ouest", 19, Ink, HorizontalAlignment.Center, 150); Say(S(1), new Vector2(396, 356), "sud-est", 19, Ink, HorizontalAlignment.Center, 150);
        for (float x = 18; x < Wide - 18; x += 16) Line(S(2.4f), S(3.2f), Blue, 2.5f, new Vector2(x, Y), new Vector2(Math.Min(x + 9, Wide - 18), Y));
        // La roche à enlever, en damier.
        for (int r = 0; r < 4; r++) for (int k = 0; k < 8; k++)
        {
            float x = 20 + k * 22, y = Y - (r + 1) * 21, top = Mathf.Lerp(a.Y, b.Y, (x + 21 - a.X) / (b.X - a.X)); float gone = Part(S(4 + (3 - r) * 0.5f + k * 0.12f), S(4.6f + (3 - r) * 0.5f + k * 0.12f));
            if (y < top - 14) continue;
            var box = new Rect2(x, Math.Max(y, top), 21, y + 20 - Math.Max(y, top));
            if (gone > 0) DrawRect(box, new Color("ecd9b0") { A = gone }); if (gone > 0) DrawRect(box, new Color(Red, 0.7f), false, 1.5f);
        }
        Say(S(5), new Vector2(150, 106), "on taille : 10 mètres", 21, Red, HorizontalAlignment.Center, 260);
        // De gros blocs, de l'autre côté.
        for (int r = 0; r < 3; r++) for (int k = 0; k < 6; k++)
        {
            float x = 214 + k * 40 + r * 4, y = Y + r * 28 + 1, low = Mathf.Lerp(b.Y, d.Y, (x + 38 - b.X) / (d.X - b.X)), p = Part(S(7.6f + (2 - r) * 0.5f + k * 0.1f), S(8.2f + (2 - r) * 0.5f + k * 0.1f));
            if (p <= 0 || x + 38 > Wide - 18 || low < y + 8) continue;
            var box = new Rect2(x, y, 39, Math.Min(27, low - y)); DrawRect(box, new Color(Stone, p)); DrawRect(box, new Color(Ink, 0.7f * p), false, 1.8f);
        }
        Say(S(8.6f), new Vector2(344, Y - 18), "on bâtit un socle", 21, Blue, HorizontalAlignment.Center, 250);
        Say(S(11), new Vector2(Wide / 2, 404), "Et seulement après, la première assise.", 21, Ink, HorizontalAlignment.Center, 450);
    }

    /// <summary>Le triangle de la pente : trois, quatre, cinq.</summary>
    private void ThreeFourFive()
    {
        Title("Trois, quatre, cinq");
        const float U = 60; Vector2 corner = new(236, 338), foot = corner - new Vector2(3 * U, 0), top = corner - new Vector2(0, 4 * U);
        Fill(S(1), S(2.4f), new Color(Stone, 0.7f), foot, corner, top);
        void Side(float from, Vector2 p, Vector2 q, int n, Color ink) { Line(S(from), S(from + 1), ink, 5, p, q); for (int k = 0; k <= n; k++) if (Part(S(from + 1f * k / n), S(from + 1f * k / n + 0.2f)) > 0) DrawCircle(p.Lerp(q, (float)k / n), 7, Ink, true, -1, true); }
        Side(4.2f, foot, corner, 3, Blue); Side(5.6f, corner, top, 4, Blue); Side(7, foot, top, 5, Red);
        Say(S(4.8f), new Vector2(146, 376), "3", 38, Blue); Say(S(6.2f), new Vector2(264, 226), "4", 38, Blue); Say(S(7.6f), new Vector2(118, 214), "5", 38, Red);
        float a = Part(S(8.6f), S(9.4f)); if (a > 0) DrawArc(foot, 46, -Mathf.DegToRad(53.13f) * a, 0, 20, Red, 4, true);
        // Les deux pentes, côte à côte.
        const float X = 316, G = 338;
        Line(S(9.4f), S(10.4f), Red, 4, new Vector2(X, G), new Vector2(X + 96, G - 128)); Say(S(10), new Vector2(404, G - 146), "Khéphren : 53°", 17, Red, HorizontalAlignment.Center, 140);
        Line(S(10.4f), S(11.4f), Ink, 3, new Vector2(X, G), new Vector2(X + 100.5f, G - 128)); Say(S(11), new Vector2(424, G - 56), "Khéops :", 16, Ink, HorizontalAlignment.Center, 90); Say(S(11), new Vector2(424, G - 36), "51°50′", 16, Ink, HorizontalAlignment.Center, 90);
        Line(S(9.2f), S(9.8f), Ink, 3, new Vector2(X - 12, G), new Vector2(Wide - 16, G));
        Say(S(12), new Vector2(Wide / 2, 416), "Une corde à nœuds suffit.", 22, Ink, HorizontalAlignment.Center, 440);
    }

    /// <summary>La pyramide vue du ciel : quatre arêtes qui se cherchent.</summary>
    private void FourEdges()
    {
        Title("Vue du ciel");
        Vector2 c = new(Wide / 2, 226); const float H = 146; Vector2[] corner = { c + new Vector2(-H, -H), c + new Vector2(H, -H), c + new Vector2(H, H), c + new Vector2(-H, H) };
        Fill(0, S(0.8f), Stone, corner); Line(0, S(1.6f), Ink, 4, corner.Append(corner[0]).ToArray());
        for (int k = 1; k < 9; k++) { float h = H * (1 - k / 9f); Line(S(1.4f + k * 0.2f), S(2 + k * 0.2f), new Color(Ink, 0.22f), 1.4f, c + new Vector2(-h, -h), c + new Vector2(h, -h), c + new Vector2(h, h), c + new Vector2(-h, h), c + new Vector2(-h, -h)); }
        for (int k = 0; k < 4; k++) Line(S(2.6f), S(6.6f), Blue, 5, corner[k], c);
        if (Part(S(6.6f), S(7)) > 0) DrawCircle(c, 9, Red, true, -1, true);
        // Une petite erreur au pied, et l'arête manque la pointe.
        Vector2 off = c + new Vector2(30, -14);
        Line(S(9), S(11), Red, 4, corner[3], off); if (Part(S(11), S(11.4f)) > 0) DrawArc(off, 12, 0, Mathf.Tau, 24, Red, 4, true);
        Say(S(3.2f), new Vector2(Wide / 2, 398), "plus de 150 mètres, du coin au centre", 20, Blue, HorizontalAlignment.Center, 450);
        Say(S(11), new Vector2(Wide / 2, 424), "un petit écart en bas, un raté en haut", 20, Red, HorizontalAlignment.Center, 450);
    }

    /// <summary>Le granit et la boule de dolérite.</summary>
    private void HardStone()
    {
        Title("Plus dur que le cuivre");
        Picture(S(0.4f), KhafreNotes + "boules.webp", new Rect2(70, 66, 330, 196));
        Say(S(1.4f), new Vector2(Wide / 2, 296), "des boules de pierre", 26, Red, HorizontalAlignment.Center, 440);
        Say(S(2), new Vector2(Wide / 2, 326), "On frappe : le granit s'écrase en poudre.", 20, Ink, HorizontalAlignment.Center, 450);
        Say(S(4), new Vector2(Wide / 2, 372), "du sable et de l'eau", 26, Blue, HorizontalAlignment.Center, 440);
        Say(S(4.6f), new Vector2(Wide / 2, 402), "On frotte : la surface devient lisse.", 20, Ink, HorizontalAlignment.Center, 450);
    }

    /// <summary>Coupe de Khéphren, le nord à droite comme sur le chantier : mêmes mètres que la fiche du monument.</summary>
    private Func<float, float, Vector2> KhafreSection(float ground, float m, float x, float from, bool chamber = true)
    {
        Vector2 On(float south, float up) => new(x - south * m, ground - up * m);
        Fill(0, S(from + 0.4f), new Color("cdae78"), new(12, ground), new(Wide - 12, ground), new(Wide - 12, ground + 26 * m), new(12, ground + 26 * m));
        Fill(S(from), S(from + 1), Stone, Outline(x, ground, m, KhafreShape)); Line(S(from), S(from + 1.4f), Ink, 4, On(-107.65f, 0), On(0, 143.5f), On(107.65f, 0)); Line(0, S(from + 0.6f), Ink, 3, new Vector2(12, ground), new Vector2(Wide - 12, ground));
        if (chamber) Fill(S(from + 1.2f), S(from + 1.8f), Hollow_, On(-1.2f - 1, -4.4f), On(4.8f, -4.4f), On(4.8f, 1), On(1.3f, 3.6f), On(-2.2f, 1));
        return On;
    }

    /// <summary>Les deux entrées et leurs chemins qui se rejoignent.</summary>
    private void TwoDoors()
    {
        Title("Deux portes, un seul roi");
        var on = KhafreSection(266, 1.34f, 178, 0.2f);
        Line(S(3), S(5), Blue, 5, on(-113, 0), on(-84, -12), on(-62, -12), on(-44, -4.4f)); Fill(S(4.4f), S(4.8f), Blue, on(-76, -16), on(-71.6f, -16), on(-71.6f, -12), on(-76, -12));
        Line(S(6), S(8), Red, 5, on(-98.6f, 11.5f), on(-66, -4.4f), on(-1.2f, -4.4f));
        Say(S(3.2f), new Vector2(392, 316), "au ras du sol", 19, Blue, HorizontalAlignment.Center, 130);
        Arrow(S(6), S(6.6f), new Vector2(392, 196), on(-102, 14), Ink, 3); Say(S(6.2f), new Vector2(396, 182), "à 11,50 m", 21, Red, HorizontalAlignment.Center, 130);
        Say(S(8), on(1, -17), "la chambre", 19, Ink, HorizontalAlignment.Center, 140);
        Say(S(11), new Vector2(Wide / 2, 376), "Un changement de plan ?", 25, Red, HorizontalAlignment.Center, 440);
        Say(S(12), new Vector2(Wide / 2, 408), "Personne ne le sait.", 20, Ink, HorizontalAlignment.Center, 440);
    }

    /// <summary>La butte que les carriers contournent devient un lion.</summary>
    private void LionInQuarry()
    {
        Title("La butte oubliée");
        const float G = 312; Vector2[] mound = { new(96, G), new(104, G - 72), new(136, G - 92), new(166, G - 178), new(214, G - 188), new(238, G - 108), new(370, G - 96), new(388, G) };
        Line(0, S(0.6f), Ink, 4, new Vector2(12, G), new Vector2(Wide - 12, G));
        float gone = Part(S(7.4f), S(9));
        if (gone < 1) { Fill(S(0.4f), S(1.2f), new Color("cdae78") { A = 1 - gone }, mound); if (gone <= 0) Line(S(0.4f), S(1.8f), Ink, 3.5f, mound); }
        for (int k = 0; k < 18; k++)
        {
            // Les blocs partent l'un après l'autre, des deux côtés.
            int side = k % 2, col = k / 2 % 3, row = k / 6; float go = Part(S(2 + k * 0.2f), S(2.8f + k * 0.2f)), x = side == 0 ? 14 + col * 26 : 392 + col * 22;
            if (go >= 1 || _t < S(0.6f)) continue;
            var box = new Rect2(x + (side == 0 ? -1 : 1) * go * 60, G - 27 - row * 27, side == 0 ? 25 : 21, 26); DrawRect(box, new Color(Stone, 1 - go)); DrawRect(box, new Color(Ink, 0.6f * (1 - go)), false, 1.6f);
        }
        if (gone > 0) Picture(S(7.4f), KhafreNotes + "sphinx.webp", new Rect2(66, 74, 340, G - 66));
        Say(S(2.4f), new Vector2(Wide / 2, G + 38), gone > 0.5f ? "un lion couché, à tête de roi" : "on prend tout autour, on laisse la butte", 21, Ink, HorizontalAlignment.Center, 450);
        Say(S(9.6f), new Vector2(Wide / 2, G + 74), "Le visage de Khéphren ?", 25, Red, HorizontalAlignment.Center, 440);
        Say(S(10.4f), new Vector2(Wide / 2, G + 102), "Beaucoup le pensent, d'autres disent Khéops.", 18, Ink, HorizontalAlignment.Center, 450);
    }

    /// <summary>Le bas et le haut de la pyramide ne regardent pas tout à fait dans la même direction.</summary>
    private void Twist()
    {
        Title("Une pyramide qui tourne");
        Vector2 c = new(Wide / 2, 206); float turn = Part(S(6), S(8.4f)) * 0.13f;
        Vector2[] Square(float h, float a) => new[] { new Vector2(-h, -h), new Vector2(h, -h), new Vector2(h, h), new Vector2(-h, h) }.Select(p => c + p.Rotated(a)).ToArray();
        var low = Square(130, 0); Fill(0, S(0.8f), Stone, low); Line(0, S(1.4f), Ink, 4, low.Append(low[0]).ToArray());
        for (int k = 1; k < 7; k++) { var s = Square(130 - k * 17, turn * k / 7); Line(S(1 + k * 0.4f), S(1.6f + k * 0.4f), new Color(k == 6 ? Red : Ink, k == 6 ? 1 : 0.35f), k == 6 ? 4 : 1.8f, s.Append(s[0]).ToArray()); }
        for (int k = 0; k < 4; k++) Line(S(3.6f), S(4.6f), Blue, 3, low[k], Square(28, turn * 6 / 7)[k]);
        Say(S(6.4f), new Vector2(Wide / 2, 372), "quelques centimètres, en réalité", 21, Red, HorizontalAlignment.Center, 450);
        Say(S(7), new Vector2(Wide / 2, 396), "(dessin très exagéré)", 16, Ink, HorizontalAlignment.Center, 450);
        Say(S(8.6f), new Vector2(Wide / 2, 424), "Mesuré par Petrie, vers 1881", 18, Ink, HorizontalAlignment.Center, 450);
    }

    /// <summary>Du désert de Nubie à Gizeh : la route de la pierre sombre.</summary>
    private void StoneRoad()
    {
        Title("La pierre du roi");
        var box = new Rect2(16, 60, Wide - 32, 330); DrawRect(box, new Color("e3cb93"));
        Vector2[] river = { new(224, 62), new(228, 98), new(240, 138), new(226, 172), new(262, 206), new(300, 222), new(292, 256), new(304, 292), new(276, 330), new(232, 352), new(196, 388) };
        DrawPolyline(river, new Color("a9bd78"), 22, true); DrawPolyline(river, new Color("5f9ab0"), 9, true); DrawRect(box, new Color(Ink, 0.7f), false, 2.5f);
        void Place(float from, Vector2 at, string name, bool left, Color ink) { if (Part(S(from), S(from + 0.3f)) <= 0) return; DrawCircle(at, 6, ink, true, -1, true); Say(S(from), at + new Vector2(left ? -14 : 14, 6), name, 19, ink, left ? HorizontalAlignment.Right : HorizontalAlignment.Left, 190); }
        Place(0.4f, new Vector2(208, 92), "Gizeh", true, Red); Place(0.8f, new Vector2(304, 296), "Assouan", false, Ink); Place(1.2f, new Vector2(262, 341), "Abou Simbel", false, Ink); Place(2.4f, new Vector2(120, 338), "la carrière", true, Red);
        Vector2 q = new(120, 338), port = new(232, 352);
        for (int k = 0; k < 8; k++) Line(S(4.4f + k * 0.3f), S(4.7f + k * 0.3f), Red, 3.5f, q.Lerp(port, k / 8f), q.Lerp(port, k / 8f + 0.08f));
        Say(S(5), new Vector2(150, 306), "80 km à pied", 18, Red, HorizontalAlignment.Center, 180);
        float go = Mathf.Clamp((_t - S(7.6f)) / S(6), 0, 1);
        if (go > 0)
        {
            // Le bateau redescend le fleuve vers le nord.
            float u = Mathf.Lerp(9, 0.8f, go); int k = Math.Min((int)u, river.Length - 2); var at = river[k].Lerp(river[k + 1], u - k);
            DrawPolyline(new[] { at + new Vector2(-14, -5), at + new Vector2(-8, 5), at + new Vector2(8, 5), at + new Vector2(14, -5) }, Ink, 3, true); DrawRect(new Rect2(at + new Vector2(-6, -9), new Vector2(12, 9)), new Color("3f4a4c"));
        }
        Say(S(8), new Vector2(116, 200), "plus de 1 000 km", 18, Blue, HorizontalAlignment.Center, 180); Say(S(8.2f), new Vector2(116, 222), "sur le fleuve", 18, Blue, HorizontalAlignment.Center, 180);
        Say(S(3), new Vector2(Wide / 2, 420), "Gebel el-Asr, dans le désert de Nubie", 20, Ink, HorizontalAlignment.Center, 450);
    }

    /// <summary>Plan du temple haut : ses cinq parties, de l'entrée au sanctuaire (dessin simplifié).</summary>
    private void FiveParts()
    {
        Title("Un temple en cinq parties");
        var wall = new Rect2(66, 92, 380, 176); DrawRect(wall, new Color("b7966a") { A = Part(0, S(0.6f)) });
        Fill(0, S(0.6f), Stone, new(14, 60), new(48, 180), new(14, 300)); Line(0, S(0.8f), Ink, 3, new Vector2(14, 60), new Vector2(48, 180), new Vector2(14, 300));
        void Room(int n, float from, Color ink, params Rect2[] rooms)
        {
            float a = Part(S(from), S(from + 0.5f)); if (a <= 0) return;
            foreach (var r in rooms) { DrawRect(r, new Color(ink, a)); DrawRect(r, new Color(Ink, 0.8f * a), false, 2); }
            Say(S(from + 0.2f), rooms[0].GetCenter() + new Vector2(0, 9), $"{n}", 26, Ink, HorizontalAlignment.Center, 40);
        }
        Color pale = new("f3e8cc");
        Room(1, 1.2f, pale, new Rect2(352, 112, 82, 136)); Room(2, 2.2f, pale, new Rect2(208, 112, 128, 136));
        for (int k = 0; k < 5; k++) { Line(S(2.4f), S(2.8f), new Color(Rose, 0.95f), 9, new Vector2(224 + k * 24, 118), new Vector2(224 + k * 24, 130)); Line(S(2.4f), S(2.8f), new Color(Rose, 0.95f), 9, new Vector2(224 + k * 24, 230), new Vector2(224 + k * 24, 242)); }
        Room(3, 3.4f, new Color("f0c987"), Enumerable.Range(0, 5).Select(k => new Rect2(152, 112 + (k + 2) % 5 * 28, 42, 23)).ToArray());
        Room(4, 4.6f, new Color("cbd3a4"), Enumerable.Range(0, 5).Select(k => new Rect2(112, 112 + (k + 2) % 5 * 28, 28, 23)).ToArray()); Room(5, 5.8f, new Color("e6a08c"), new Rect2(76, 112, 26, 136));
        string[] name = { "l'entrée", "la cour", "cinq niches à statues", "les magasins", "le sanctuaire" };
        for (int k = 0; k < 5; k++) Say(S(1.4f + k * 1.1f), new Vector2(k < 3 ? 40 : 276, 308 + k % 3 * 30), $"{k + 1}. {name[k]}", 20, k == 4 ? Red : Ink, HorizontalAlignment.Left, 230);
        Say(S(7.6f), new Vector2(Wide / 2, 418), "Les rois suivants copieront ce plan.", 21, Blue, HorizontalAlignment.Center, 450);
    }

    /// <summary>« Une montagne pleine » : ce que l'on croyait après Hérodote.</summary>
    private void SolidMountain()
    {
        Title("Une montagne pleine ?");
        var on = KhafreSection(290, 1.5f, 235, 0.2f, false);
        Say(S(1.2f), on(0, 44), "rien", 40, new Color(Ink, 0.75f), HorizontalAlignment.Center, 160);
        Say(S(2), new Vector2(Wide / 2, 356), "« Pas de chambre sous la terre »", 23, Ink, HorizontalAlignment.Center, 450);
        Say(S(2.6f), new Vector2(Wide / 2, 382), "Hérodote, deux mille ans après Khéphren", 17, Ink, HorizontalAlignment.Center, 450);
        if (Part(S(4.6f), S(5.2f)) is > 0 and var a) { DrawColoredPolygon(new[] { on(-2.2f, -5), on(4.8f, -5), on(4.8f, 1), on(1.3f, 4), on(-2.2f, 1) }, new Color(Red, a)); for (int g = 0; g < 5; g++) DrawCircle(on(1.3f, -1), 34 - g * 6, new Color(1, 0.75f, 0.25f, 0.10f * a), true, -1, true); }
        Say(S(5), new Vector2(Wide / 2, 416), "Elle attendait juste dessous.", 23, Red, HorizontalAlignment.Center, 450);
    }

    /// <summary>L'idée de Belzoni : la porte de Khéops n'est pas au milieu. Vue du nord, l'est est à gauche.</summary>
    private void OffCentre()
    {
        Title("L'idée de Belzoni");
        const float M = 0.92f;
        void One(float from, float x, float ground, Vector2[] shape, float east, float up, string name, Color ink, bool guess)
        {
            Fill(S(from), S(from + 0.8f), Stone, Outline(x, ground, M, shape)); Line(S(from), S(from + 1.4f), Ink, 3.5f, Outline(x, ground, M, shape)); Say(S(from + 0.4f), new Vector2(x, ground + 28), name, 21, Ink);
            for (int k = 0; k < 9; k++) Line(S(from + 1.4f), S(from + 2), new Color(Ink, 0.5f), 2, new Vector2(x, ground - 4 - k * 14), new Vector2(x, ground - 11 - k * 14));
            var at = new Vector2(x - east * M, ground - up * M); float a = Part(S(from + 2.4f), S(from + 2.8f)); if (a <= 0) return;
            DrawRect(new Rect2(at - new Vector2(5, 7), new Vector2(10, 14)), new Color(ink, a)); DrawArc(at, 17, 0, Mathf.Tau * a, 28, Red, 3.5f, true);
            if (guess) Say(S(from + 2.8f), at + new Vector2(-26, 6), "ici ?", 23, Red, HorizontalAlignment.Right, 80);
        }
        One(0.4f, 122, 230, KhufuShape, 7.3f, 17, "Khéops", Hollow_, false); One(4.6f, 346, 230, KhafreShape, 12, 11.5f, "Khéphren", Hollow_, true);
        Say(S(3.2f), new Vector2(Wide / 2, 306), "La porte est décalée vers l'est.", 23, Red, HorizontalAlignment.Center, 450);
        Say(S(3.6f), new Vector2(Wide / 2, 334), "(vues du nord : l'est est à gauche)", 16, Ink, HorizontalAlignment.Center, 450);
        Say(S(8), new Vector2(Wide / 2, 384), "Il creuse au même endroit, et il trouve.", 22, Blue, HorizontalAlignment.Center, 450);
    }

    /// <summary>Alvarez : des particules venues du ciel, comptées depuis la chambre.</summary>
    private void Rays()
    {
        Title("Compter la pluie du ciel");
        var on = KhafreSection(322, 1.62f, 235, 0.2f); var eye = on(1.3f, -1);
        float time = _t * _pace;
        for (int k = -5; k <= 5; k++)
        {
            float a = k * 0.115f, part = Part(S(3 + (k + 5) * 0.12f), S(4.4f + (k + 5) * 0.12f)); if (part <= 0) continue;
            var far = eye + new Vector2(MathF.Sin(a), -MathF.Cos(a)) * 258; Line(S(3 + (k + 5) * 0.12f), S(4.4f + (k + 5) * 0.12f), new Color(Blue, 0.55f), 2.2f, far, eye);
            if (part >= 1) DrawCircle(far.Lerp(eye, (time * 0.55f + k * 0.37f + 9) % 1), 4.5f, new Color("e0a92e"), true, -1, true);
        }
        if (Part(S(2), S(2.5f)) > 0) DrawRect(new Rect2(eye - new Vector2(7, 5), new Vector2(14, 10)), Red);
        Say(S(2.4f), on(1.3f, -22), "l'appareil", 19, Red, HorizontalAlignment.Center, 150);
        Say(S(8), new Vector2(Wide / 2, 396), "Un cinquième de la pyramide regardé :", 20, Ink, HorizontalAlignment.Center, 450);
        Say(S(8.6f), new Vector2(Wide / 2, 422), "aucune salle cachée.", 22, Red, HorizontalAlignment.Center, 450);
    }
}
