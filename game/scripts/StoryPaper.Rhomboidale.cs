using Godot;

namespace Imhotep.Game;

/// <summary>Les croquis de la pyramide rhomboïdale.</summary>
public partial class StoryPaper
{
    private const string Dahshur = "res://assets/recit/rhomboidale/carnet/";

    /// <summary>Contour d'une pyramide : points (demi-largeur, hauteur) en mètres, du pied à la pointe.</summary>
    private static Vector2[] Outline(float x, float ground, float scale, params Vector2[] half) =>
        half.Select(p => new Vector2(x - p.X * scale, ground - p.Y * scale)).Concat(half.Reverse().Select(p => new Vector2(x + p.X * scale, ground - p.Y * scale))).ToArray();

    private static readonly Vector2[] Bent = { new(94.7f, 0), new(61.1f, 47), new(0.5f, 104.7f) };

    private void SnefrouNames()
    {
        Title("Le roi bâtisseur");
        Picture(0.05f, Dahshur + "snefrou.webp", new Rect2(14, 78, 200, 320));
        Vector2 c = new(338, 142);
        var ring = Enumerable.Range(0, 49).Select(k => k / 48f * Mathf.Tau).Select(a => c + new Vector2(Math.Sign(MathF.Cos(a)) * 62 + MathF.Cos(a) * 42, MathF.Sin(a) * 44)).ToArray();
        Line(0.1f, 0.35f, Ink, 4, ring);
        Line(0.33f, 0.4f, Ink, 5, c + new Vector2(108, -46), c + new Vector2(108, 46));
        Glyphs(0.3f, c + new Vector2(-92, 18), "𓋴𓄤𓆑𓂋𓅱", 42, Ink);
        Say(0.45f, new Vector2(338, 234), "Snéfrou", 32, Red);
        Line(0.55f, 0.62f, Ink, 2, new Vector2(270, 262), new Vector2(406, 262));
        Say(0.6f, new Vector2(338, 306), "trois grandes", 22, Ink);
        Say(0.64f, new Vector2(338, 332), "pyramides", 22, Ink);
        for (int k = 0; k < 3; k++) { float x = 288 + k * 50; Fill(0.7f + k * 0.07f, 0.78f + k * 0.07f, Stone, new(x - 20, 394), new(x + 20, 394), new(x, 362)); Line(0.7f + k * 0.07f, 0.8f + k * 0.07f, Ink, 2.5f, new(x - 20, 394), new(x + 20, 394), new(x, 362), new(x - 20, 394)); }
    }

    private void Smooth()
    {
        Title("De l'escalier à la pente");
        const float G = 336, X = 235, M = 2.15f;
        Line(0, S(1), Ink, 4, new Vector2(16, G), new Vector2(Wide - 16, G));
        // Huit degrés, puis le remplissage qui les efface.
        var steps = new List<Vector2>();
        for (int k = 0; k < 8; k++) { float half = 66 - k * 8; steps.Add(new(half, k * 11.4f)); steps.Add(new(half - 2.2f, (k + 1) * 11.4f)); }
        Fill(S(8.6f), S(10.5f), new Color("efe2c2"), Outline(X, G, M, new(72, 0), new(0.5f, 92)));
        Fill(S(1), S(2.4f), Stone, Outline(X, G, M, steps.ToArray()));
        Line(S(0.8f), S(5), Ink, 3, Outline(X, G, M, steps.ToArray()));
        Line(S(9), S(12), Red, 4.5f, new Vector2(X - 72 * M, G), new Vector2(X, G - 92 * M), new Vector2(X + 72 * M, G));
        Say(S(2.4f), new Vector2(92, 108), "des marches,", 22, Ink, HorizontalAlignment.Center, 170);
        Say(S(2.8f), new Vector2(92, 134), "comme chez Djéser", 18, Ink, HorizontalAlignment.Center, 170);
        Say(S(9.6f), new Vector2(384, 108), "puis une pente", 22, Red, HorizontalAlignment.Center, 170);
        Say(S(10), new Vector2(384, 134), "d'un seul trait", 18, Red, HorizontalAlignment.Center, 170);
        Say(S(5), new Vector2(X, G + 36), "Meïdoum, 92 mètres de haut", 23, Red, HorizontalAlignment.Center, 440);
        Say(S(12.5f), new Vector2(X, G + 66), "Personne n'a encore bâti une vraie pyramide.", 19, Ink, HorizontalAlignment.Center, 450);
    }

    /// <summary>Trois pentes sur la même base.</summary>
    private void Slopes()
    {
        Title("Quelle pente choisir ?");
        const float G = 372, X = 214, Half = 112;
        Line(0, S(0.8f), Ink, 4, new Vector2(16, G), new Vector2(Wide - 16, G));
        void One(float from, float degrees, string name, Color ink, bool chosen)
        {
            float h = Half * MathF.Tan(Mathf.DegToRad(degrees));
            var shape = new Vector2[] { new(X - Half, G), new(X, G - h), new(X + Half, G) };
            if (chosen) Fill(S(from), S(from + 1.2f), new Color(Stone, 0.75f), shape);
            Line(S(from), S(from + 1.6f), ink, chosen ? 5 : 3, shape);
            Line(S(from + 1), S(from + 1.4f), new Color(ink, 0.7f), 2, new(X + 6, G - h), new(X + 116, G - h));
            Say(S(from + 1.2f), new Vector2(X + 122, G - h + 2), name, 21, ink, HorizontalAlignment.Left, 130);
        }
        One(2, 32, "trop douce", Blue, false);
        One(4.4f, 68, "trop raide", Red, false);
        One(14.2f, 59, "près de 60°", Ink, true);
        // Le poids sur une petite base.
        if (_t > S(5.8f) && _t < S(14.2f)) for (int k = -1; k <= 1; k++) Arrow(S(5.8f + 0.2f * k), S(6.8f + 0.2f * k), new Vector2(X + k * 34, G - 130 + Math.Abs(k) * 30), new Vector2(X + k * 34, G - 26), Red, 5);
        Say(S(8.6f), new Vector2(Wide / 2, G + 46), "Personne n'a jamais essayé.", 22, Ink, HorizontalAlignment.Center, 440);
    }

    /// <summary>La même pyramide sur la roche, puis sur le gravier : elle descend d'un côté et se fend.</summary>
    private void Soil()
    {
        Title("Sur quoi pose-t-on ?");
        const float G = 262, H = 74;
        void Ground(float from, float x, bool rock)
        {
            float a = Part(S(from), S(from + 1));
            if (a <= 0) return;
            DrawRect(new Rect2(x, G, 206, H), new Color(rock ? new Color("a68a5f") : new Color("d8be8a"), a));
            if (rock) for (int k = 0; k < 4; k++) DrawLine(new Vector2(x, G + 14 + k * 17), new Vector2(x + 206, G + 10 + k * 17), new Color(Ink, 0.35f * a), 2, true);
            else for (int k = 0; k < 70; k++) DrawCircle(new Vector2(x + 6 + k * 0.618f % 1 * 194, G + 6 + k * 0.755f % 1 * (H - 12)), 1.6f + k % 4 * 0.9f, new Color(k % 3 == 0 ? Brick : Ink, 0.45f * a), true, -1, true);
            DrawRect(new Rect2(x, G, 206, H), new Color(Ink, a), false, 2.5f);
        }
        Ground(0.8f, 18, true); Ground(3.6f, 246, false);
        float sink = Part(S(5), S(8)) * 9, tilt = Part(S(10.4f), S(13)) * 0.075f;
        void Body(float from, Vector2 foot, float turn)
        {
            DrawSetTransform(foot, turn);
            Fill(S(from), S(from + 1), Stone, new(-84, 0), new(84, 0), new(0, -126));
            for (int r = 1; r < 7; r++) { float y = -r * 18, w = 84 * (1 + y / 126); Line(S(from + 0.4f), S(from + 1.2f), new Color(Ink, 0.4f), 1.4f, new(-w, y), new(w, y)); }
            Line(S(from), S(from + 1.4f), Ink, 3.5f, new(-84, 0), new(84, 0), new(0, -126), new(-84, 0));
            if (turn > 0.02f) Line(S(13), S(14.4f), Red, 4, new(12, 0), new(4, -20), new(16, -40), new(6, -62), new(14, -84));
            DrawSetTransform(Vector2.Zero);
        }
        Body(1.2f, new Vector2(121, G), 0); Body(4, new Vector2(349, G + sink), tilt);
        if (sink > 4) Arrow(S(6), S(7), new Vector2(452, G - 74), new Vector2(452, G - 14), Red, 5);
        Say(S(1.6f), new Vector2(121, G + H + 34), "La roche", 23, Blue);
        Say(S(2.4f), new Vector2(121, G + H + 60), "rien ne bouge", 19, Ink);
        Say(S(4.2f), new Vector2(349, G + H + 34), "Le gravier", 23, Red);
        Say(S(10.6f), new Vector2(349, G + H + 60), "un côté descend plus", 19, Ink);
        Say(S(14.4f), new Vector2(Wide / 2, 86), "la pierre ne plie pas : elle se fend", 21, Red, HorizontalAlignment.Center, 440);
    }

    /// <summary>L'encorbellement, rang après rang.</summary>
    private void Corbel()
    {
        Title("Chaque rang avance un peu");
        const float G = 384, X = 235;
        Line(0, S(0.8f), Ink, 4, new Vector2(30, G), new Vector2(Wide - 30, G));
        const int Rows = 13;
        for (int r = 0; r < Rows; r++)
        {
            float from = S(1 + r * 0.72f), a = Part(from, from + S(0.6f)), h = 23, y = G - (r + 1) * h, open = r < 4 ? 78 : 78 - (r - 3) * 8.2f;
            if (a <= 0) continue;
            foreach (int s in new[] { -1, 1 })
            {
                float slide = (1 - a) * 40;
                for (int k = 0; k < 2; k++)
                {
                    float x0 = open + k * 56 + slide, x1 = x0 + 55;
                    var box = s > 0 ? new Rect2(X + x0, y, x1 - x0, h - 1) : new Rect2(X - x1, y, x1 - x0, h - 1);
                    DrawRect(box, new Color(Stone.Lightened((r * 5 + k * 3) % 6 * 0.03f), a));
                    DrawRect(box, new Color(Ink, 0.7f * a), false, 1.8f);
                }
            }
        }
        float top = G - Rows * 23;
        for (int k = -1; k <= 1; k++) { float a = Part(S(10.4f), S(11)); DrawRect(new Rect2(X + k * 56 - 27, top - 24, 55, 23), new Color(Stone, a)); DrawRect(new Rect2(X + k * 56 - 27, top - 24, 55, 23), new Color(Ink, 0.7f * a), false, 1.8f); }
        // Le poids passe de rang en rang, puis dans les murs.
        foreach (int s in new[] { -1, 1 }) Line(S(12), S(14), Red, 4, new(X + s * 20, top - 34), new(X + s * 40, G - 230), new(X + s * 92, G - 100), new(X + s * 104, G - 8));
        Say(S(2), new Vector2(X, G - 26), "la chambre", 21, Ink, HorizontalAlignment.Center, 140);
        Say(S(12.4f), new Vector2(66, 118), "le poids", 20, Red, HorizontalAlignment.Center, 120);
        Say(S(12.8f), new Vector2(66, 142), "file dans", 20, Red, HorizontalAlignment.Center, 120);
        Say(S(13.2f), new Vector2(66, 166), "les murs", 20, Red, HorizontalAlignment.Center, 120);
        Say(S(14.6f), new Vector2(Wide / 2, G + 38), "Solide, si rien ne bouge.", 22, Ink, HorizontalAlignment.Center, 440);
    }

    /// <summary>Du Liban au Nil : la côte est dessinée à la main, le nord en haut.</summary>
    private void Cedar()
    {
        Title("Le bois vient de la mer");
        var box = new Rect2(18, 60, Wide - 36, 280);
        DrawRect(box, new Color("8fb4bf"));
        // Côte du delta, du Sinaï, puis du Levant qui remonte vers le nord.
        DrawColoredPolygon(new Vector2[] { new(18, 262), new(70, 250), new(120, 238), new(176, 232), new(226, 246), new(274, 252), new(312, 240), new(338, 210), new(352, 168), new(366, 122), new(384, 60), new(452, 60), new(452, 340), new(18, 340) }, new Color("e3cb93"));
        DrawPolyline(new Vector2[] { new(18, 262), new(70, 250), new(120, 238), new(176, 232), new(226, 246), new(274, 252), new(312, 240), new(338, 210), new(352, 168), new(366, 122), new(384, 60) }, Ink, 2.5f, true);
        DrawPolyline(new Vector2[] { new(150, 236), new(160, 268), new(158, 300), new(166, 340) }, new Color("5f9ab0"), 6, true);
        DrawPolyline(new Vector2[] { new(108, 242), new(140, 264), new(158, 296) }, new Color("5f9ab0"), 4, true);
        DrawRect(box, new Color(Ink, 0.7f), false, 2.5f);
        Fill(S(0.6f), S(1.2f), Stone, new(116, 326), new(148, 326), new(141, 314), new(132, 306), new(123, 314));
        Line(S(0.6f), S(1.4f), Ink, 2.5f, new(116, 326), new(148, 326), new(141, 314), new(132, 306), new(123, 314), new(116, 326));
        Say(S(0.8f), new Vector2(72, 322), "Dahchour", 20, Red, HorizontalAlignment.Center, 100);
        // Les cèdres sur la montagne.
        for (int k = 0; k < 5; k++)
        {
            float a = Part(S(5.4f + k * 0.2f), S(6 + k * 0.2f)), x = 398 + k % 3 * 20, y = 96 + k * 13;
            if (a <= 0) continue;
            DrawLine(new Vector2(x, y), new Vector2(x, y - 20), new Color(new Color("5a3a1e"), a), 3, true);
            for (int j = 0; j < 3; j++) DrawLine(new Vector2(x - 11 + j * 3, y - 8 - j * 6), new Vector2(x + 11 - j * 3, y - 8 - j * 6), new Color(new Color("3f6a3c"), a), 5, true);
        }
        Say(S(5.8f), new Vector2(398, 186), "le Liban", 22, Red, HorizontalAlignment.Center, 110);
        Say(S(6.4f), new Vector2(180, 110), "la mer", 22, new Color("1f4c60"), HorizontalAlignment.Center, 130);
        var road = new Vector2[] { new(356, 112), new(330, 150), new(300, 196), new(240, 218), new(176, 218), new(152, 240), new(160, 270), new(156, 300) };
        Line(S(6.6f), S(9), new Color(Red, 0.75f), 3, road);
        float all = 0;
        for (int k = 1; k < road.Length; k++) all += road[k].DistanceTo(road[k - 1]);
        if (_t > S(9))
            for (int b = 0; b < 7; b++)
            {
                float left = (((_t * _pace - 9) * 0.045f + b * 0.142f) % 1) * all;
                var at = road[^1];
                for (int k = 1; k < road.Length; k++) { float d = road[k].DistanceTo(road[k - 1]); if (left <= d) { at = road[k - 1].Lerp(road[k], left / d); break; } left -= d; }
                DrawColoredPolygon(new[] { at + new Vector2(-13, -3), at + new Vector2(13, -3), at + new Vector2(8, 5), at + new Vector2(-8, 5) }, new Color("7a4a26"));
                DrawPolyline(new[] { at + new Vector2(-16, -8), at + new Vector2(-8, 5), at + new Vector2(8, 5), at + new Vector2(16, -8) }, Ink, 2, true);
                DrawLine(at + new Vector2(-9, -6), at + new Vector2(10, -6), new Color("a4662f"), 4, true);
            }
        Say(S(12), new Vector2(Wide / 2, 378), "40 bateaux de bois en une année", 25, Red, HorizontalAlignment.Center, 450);
        Say(S(12.6f), new Vector2(Wide / 2, 408), "gravé sur la pierre de Palerme", 19, Ink, HorizontalAlignment.Center, 450);
    }

    /// <summary>Le joint du couloir nord : les blocs se décalent de vingt-trois centimètres.</summary>
    private void Joint()
    {
        Title("Le couloir s'est cassé");
        float drop = Mathf.SmoothStep(0, 1, Part(S(2.4f), S(4.4f))) * 38;
        const float Lean = 0.22f;
        void Side(float from, float x0, float x1, float down)
        {
            // Un tronçon du couloir en pente : plafond, vide, sol.
            Vector2 P(float x, float y) => new(x, y + (x - 24) * Lean + down);
            foreach (var (y0, y1, ink) in new[] { (84f, 128f, Stone), (128f, 204f, new Color("4a3320")), (204f, 248f, Stone) })
            {
                Fill(S(from), S(from + 0.8f), ink, P(x0, y0), P(x1, y0), P(x1, y1), P(x0, y1));
                if (ink == Stone) for (float x = x0; x <= x1 + 1; x += (x1 - x0) / 2) Line(S(from), S(from + 0.8f), Ink, 2.5f, P(x, y0), P(x, y1));
                Line(S(from), S(from + 1), Ink, 3, P(x0, y0), P(x1, y0)); Line(S(from), S(from + 1), Ink, 3, P(x0, y1), P(x1, y1));
            }
        }
        Side(0, 24, 234, 0); Side(0, 238, 446, drop);
        if (drop > 10) Line(S(4), S(4.6f), Red, 5, new(236, 116), new(236, 344));
        // La cote, entre l'ancien sol et le nouveau.
        float old = 204 + 214 * Lean;
        Line(S(5), S(5.6f), Red, 3, new(242, old), new(300, old)); Line(S(5), S(5.6f), Red, 3, new(242, old + 38), new(300, old + 38));
        Arrow(S(5.2f), S(5.8f), new Vector2(286, old + 4), new Vector2(286, old + 26), Red, 3);
        Say(S(5.4f), new Vector2(372, 291), "23 cm", 30, new Color("ffd98a"), HorizontalAlignment.Center, 130);
        Say(S(6.6f), new Vector2(Wide / 2, 410), "Le sol s'est enfoncé sous la pyramide.", 21, Ink, HorizontalAlignment.Center, 450);
    }

    /// <summary>La décision : la pyramide qu'on voulait, et celle qu'on fera.</summary>
    private void Bend()
    {
        Title("Casser la pente");
        const float G = 372, M = 1.72f, X = 226;
        Vector2[] foot = { new(94.7f, 0), new(61.1f, 47) };
        Line(0, S(0.6f), Ink, 4, new Vector2(14, G), new Vector2(Wide - 14, G));
        Fill(S(0.4f), S(1.4f), Stone, Outline(X, G, M, foot));
        Line(S(0.3f), S(1.6f), Ink, 4, Outline(X, G, M, foot));
        Say(S(1.6f), new Vector2(X, G - 34), "47 mètres : on s'arrête", 21, Ink, HorizontalAlignment.Center, 260);
        // Tout droit : plus de cent trente mètres.
        float fade = 1 - 0.6f * Part(S(12), S(13.4f));
        for (int k = 0; k < 9; k++)
        {
            float a = k / 9f, b = (k + 0.6f) / 9f;
            foreach (int s in new[] { -1, 1 }) Line(S(3.8f + k * 0.12f), S(4.1f + k * 0.12f), new Color(Red, fade), 3.5f, new Vector2(X + s * 61.1f * M * (1 - a), G - (47 + 85.6f * a) * M), new Vector2(X + s * 61.1f * M * (1 - b), G - (47 + 85.6f * b) * M));
        }
        if (_t < S(12.6f)) Say(S(5), new Vector2(X + 34, 142), "plus de 130 mètres", 21, Red, HorizontalAlignment.Left, 210);
        if (_t < S(12.6f)) Say(S(6), new Vector2(X + 48, 168), "bien trop lourd", 21, Red, HorizontalAlignment.Left, 200);
        Vector2[] head = { new(61.1f, 47), new(0.5f, 104.7f) };
        Fill(S(12.8f), S(14), new Color("efe2c2"), Outline(X, G, M, head));
        Line(S(12.6f), S(14.4f), Blue, 5, new Vector2(X - 61.1f * M, G - 47 * M), new Vector2(X, G - 104.7f * M), new Vector2(X + 61.1f * M, G - 47 * M));
        Say(S(14), new Vector2(X + 74, G - 84 * M), "43 degrés", 24, Blue, HorizontalAlignment.Left, 170);
        Say(S(1), new Vector2(X + 88 * M, G - 40), "54°", 22, Ink, HorizontalAlignment.Left, 60);
        Say(S(15.6f), new Vector2(Wide / 2, G + 44), "Moins haute, plus légère : 105 mètres.", 22, Blue, HorizontalAlignment.Center, 450);
    }

    /// <summary>Lits penchés en bas, lits à plat en haut.</summary>
    private void Beds()
    {
        Title("Poser autrement");
        const float G = 330;
        Line(0, S(0.5f), Ink, 4, new Vector2(12, G + 2), new Vector2(Wide - 12, G + 2));
        // En bas de la pyramide : les blocs penchent vers le cœur et poussent dessus.
        for (int k = 2; k >= 0; k--) Slice(0.04f + (2 - k) * 0.05f, new Vector2(34 + k * 56, G - 14), 54, 118 + k * 44, 0.24f, 0.24f, Stone);
        Say(S(1), new Vector2(118, G + 36), "Avant le coude", 22, Ink);
        Say(S(1.4f), new Vector2(118, G + 62), "la pierre penche", 18, Ink);
        for (int r = 0; r < 8; r++)
        {
            float a = Part(S(2.4f + r * 0.2f), S(3 + r * 0.2f)), left = 262 + r * 19;
            if (a <= 0) continue;
            for (float x = left; x < 452; x += 46) { var b = new Rect2(x, G - (r + 1) * 22, Math.Min(45, 452 - x), 21); DrawRect(b, new Color(Stone.Lightened(0.12f + (r * 3 + (int)x) % 5 * 0.02f), a)); DrawRect(b, new Color(Ink, 0.65f * a), false, 1.6f); }
        }
        Say(S(3), new Vector2(356, G + 36), "Après le coude", 22, Blue);
        Say(S(3.4f), new Vector2(356, G + 62), "la pierre est à plat", 18, Ink);
        Arrow(S(5), S(5.8f), new Vector2(384, 96), new Vector2(384, 140), Blue, 5);
        Say(S(5.6f), new Vector2(330, 88), "le poids descend droit", 19, Blue, HorizontalAlignment.Center, 240);
    }

    /// <summary>La petite pyramide : un couloir qui descend, puis remonte sous une voûte.</summary>
    private void Sister()
    {
        Title("La petite sœur");
        const float G = 330, M = 7.2f, X = 220;
        Vector2 On(float north, float up) => new(X + north * M, G - up * M);
        Fill(0, S(1), new Color(Stone, 0.85f), On(-26.4f, 0), On(26.4f, 0), On(0, 26));
        for (int r = 1; r < 9; r++) { float w = 26.4f * (1 - r / 9.2f); Line(S(0.4f), S(1.2f), new Color(Ink, 0.22f), 1.4f, On(-w, r * 2.9f), On(w, r * 2.9f)); }
        Line(0, S(1.4f), Ink, 4, On(-26.4f, 0), On(26.4f, 0), On(0, 26), On(-26.4f, 0));
        var dark = new Color("4a3320");
        // Un couloir descend sous le sol, un autre remonte et s'élargit en petite galerie.
        Line(S(1.6f), S(2.8f), dark, 8, On(25.4f, 1.1f), On(13.4f, -4.4f), On(9.4f, -4.4f));
        Line(S(3), S(4.2f), dark, 8, On(9.6f, -4.4f), On(4.4f, -1.4f));
        float up = Part(S(4), S(5.6f));
        if (up > 0) { Vector2 a = On(4.6f, -1.8f), b = a.Lerp(On(-1, 1.6f), up); DrawColoredPolygon(new[] { a, b, b + new Vector2(0, -34), a + new Vector2(0, -20) }, dark); DrawPolyline(new[] { a, b, b + new Vector2(0, -34), a + new Vector2(0, -20), a }, Ink, 2, true); }
        Fill(S(5.6f), S(6.2f), dark, On(-1, 1.6f), On(-3.4f, 1.6f), On(-3.4f, 5.6f), On(-2.2f, 8.6f), On(-1, 5.6f));
        Say(S(2), new Vector2(398, G + 44), "on descend", 19, Ink, HorizontalAlignment.Center, 130);
        Say(S(4.6f), new Vector2(214, G + 44), "puis on remonte", 19, Red, HorizontalAlignment.Center, 170);
        Line(S(6), S(6.8f), Red, 2.5f, new Vector2(128, 178), On(-2.6f, 6.6f));
        Say(S(6.2f), new Vector2(84, 146), "une petite", 20, Red, HorizontalAlignment.Center, 150);
        Say(S(6.4f), new Vector2(84, 170), "voûte", 20, Red, HorizontalAlignment.Center, 150);
        Say(S(8.6f), new Vector2(Wide / 2, G + 86), "Le modèle de la Grande Galerie ?", 23, Blue, HorizontalAlignment.Center, 440);
        Say(S(1.4f), new Vector2(366, 104), "26 mètres", 21, Ink, HorizontalAlignment.Center, 130);
    }

    /// <summary>La pente du haut de la rhomboïdale devient celle de toute la pyramide rouge.</summary>
    private void RedSlope()
    {
        Title("La pente qui a sauvé");
        const float M = 1.05f, X = 128;
        float a = 206, b = 404;
        Line(0, S(0.8f), Ink, 3, new Vector2(14, a), new Vector2(248, a));
        Fill(S(0.4f), S(1.4f), Stone, Outline(X, a, M, Bent));
        Line(S(0.3f), S(1.8f), Ink, 3, Outline(X, a, M, Bent));
        Say(S(1.4f), new Vector2(258, a - 52), "La rhomboïdale", 22, Ink, HorizontalAlignment.Left, 206);
        Say(S(2), new Vector2(258, a - 26), "deux pentes", 18, Ink, HorizontalAlignment.Left, 206);
        Line(S(3.4f), S(4), Ink, 3, new Vector2(14, b), new Vector2(248, b));
        Fill(S(5), S(6.4f), new Color("dca27c"), Outline(X, b, M, new(110, 0), new(0.5f, 104.7f)));
        Line(S(4.4f), S(6.6f), Ink, 3, Outline(X, b, M, new(110, 0), new(0.5f, 104.7f)));
        Say(S(5.4f), new Vector2(258, b - 78), "La pyramide rouge", 22, Red, HorizontalAlignment.Left, 206);
        Say(S(6), new Vector2(258, b - 52), "une seule pente", 18, Red, HorizontalAlignment.Left, 206);
        Say(S(6.4f), new Vector2(258, b - 28), "2 km plus au nord", 18, Ink, HorizontalAlignment.Left, 206);
        // La même inclinaison, reprise en bleu.
        Line(S(9), S(10), Blue, 6, new Vector2(X - 61.1f * M, a - 47 * M), new Vector2(X, a - 104.7f * M));
        Line(S(10), S(11.6f), Blue, 6, new Vector2(X - 110 * M, b), new Vector2(X, b - 104.7f * M));
        Arrow(S(9.8f), S(10.6f), new Vector2(42, a - 74 * M), new Vector2(42, b - 62 * M), Blue, 4);
        Say(S(10.4f), new Vector2(258, a - 92), "43 degrés", 23, Blue, HorizontalAlignment.Left, 206);
        Say(S(11), new Vector2(258, b - 110), "43 degrés", 23, Blue, HorizontalAlignment.Left, 206);
    }

    /// <summary>Les deux herses du couloir ouest : l'une a glissé, l'autre attend sur sa cale.</summary>
    private void Slabs()
    {
        Title("Deux dalles prêtes à glisser");
        void Gate(float from, float x, bool shut)
        {
            const float F = 336;
            // Le couloir vu de face : la rampe à 45 degrés sur le côté, le passage au milieu.
            Fill(S(from), S(from + 0.8f), Stone, new(x, 96), new(x + 206, 96), new(x + 206, F + 22), new(x, F + 22));
            var hole = new Color("4a3320");
            Fill(S(from + 0.2f), S(from + 1), hole, new(x + 128, F - 84), new(x + 178, F - 84), new(x + 178, F), new(x + 128, F));
            Fill(S(from + 0.2f), S(from + 1), hole, new(x + 14, 138), new(x + 62, 118), new(x + 178, F - 84), new(x + 178, F), new(x + 128, F), new(x + 128, F - 60));
            Line(S(from), S(from + 1), Ink, 3, new(x, 96), new(x + 206, 96), new(x + 206, F + 22), new(x, F + 22), new(x, 96));
            Line(S(from + 0.4f), S(from + 1.2f), Ink, 2.5f, new(x + 14, 138), new(x + 128, F - 60), new(x + 128, F), new(x + 178, F), new(x + 178, F - 84), new(x + 62, 118), new(x + 14, 138));
            float go = shut ? Mathf.SmoothStep(0, 1, Part(S(8.4f), S(10))) : 0;
            Vector2 d = new Vector2(114, 118).Normalized(), at = new Vector2(x + 58, 154) + d * (24 + go * 98);
            float a = Part(S(from + 0.6f), S(from + 1.2f));
            if (a <= 0) return;
            DrawSetTransform(at, d.Angle());
            DrawRect(new Rect2(-52, -21, 104, 42), new Color(new Color("f3e6c4"), a)); DrawRect(new Rect2(-52, -21, 104, 42), new Color(Ink, a), false, 3);
            if (!shut || go <= 0) { DrawRect(new Rect2(54, -20, 13, 40), new Color(new Color("a4662f"), a)); DrawRect(new Rect2(54, -20, 13, 40), new Color(Ink, a), false, 2); }
            DrawSetTransform(Vector2.Zero);
        }
        Gate(0.6f, 20, true); Gate(1.4f, 246, false);
        Say(S(10), new Vector2(123, 390), "Elle a glissé", 22, Red);
        Say(S(10.6f), new Vector2(123, 416), "passage bouché", 18, Ink);
        Say(S(12.6f), new Vector2(349, 390), "Elle attend", 22, Blue);
        Say(S(13.2f), new Vector2(349, 416), "retenue par le bois", 18, Ink);
    }

    /// <summary>La frise du temple bas : les domaines du roi, chacun sous les traits d'une femme qui porte des offrandes.</summary>
    private void Estates()
    {
        Title("Les domaines du roi");
        var wall = new Rect2(20, 74, Wide - 40, 246);
        float a = Part(0, S(1));
        DrawRect(wall, new Color(new Color("e9d9b4"), a));
        for (int k = 0; k < 4; k++) Picture(S(2.4f + k * 1.3f), Dahshur + "domaines.webp", new Rect2(36 + k * 104, 116, 88, 186));
        for (int k = 0; k < 4; k++) { Glyphs(S(3 + k * 1.3f), new Vector2(44 + k * 104, 112), k % 2 == 0 ? "𓉗𓋴𓄤𓆑" : "𓊖𓋴𓄤𓆑", 21, Ink); if (k > 0) Line(S(1.4f), S(2.2f), new Color(Ink, 0.45f), 2, new Vector2(26 + k * 104, 82), new Vector2(26 + k * 104, 312)); }
        DrawRect(wall, new Color(Ink, a), false, 3);
        Line(S(0.6f), S(1.6f), Ink, 3, new Vector2(20, 304), new Vector2(Wide - 20, 304));
        Say(S(7), new Vector2(Wide / 2, 360), "Une femme, un domaine", 25, Red, HorizontalAlignment.Center, 440);
        Say(S(8), new Vector2(Wide / 2, 390), "pain, bière, viande : ce que chacun envoyait", 19, Ink, HorizontalAlignment.Center, 450);
        Say(S(10), new Vector2(Wide / 2, 418), "(frise redessinée)", 16, Ink, HorizontalAlignment.Center, 440);
    }

    /// <summary>Quarante plaques dans la chambre basse, et la chambre haute qui apparaît.</summary>
    private void Plates()
    {
        Title("Une photo à travers la pierre");
        const float G = 318, M = 2.02f, X = 235;
        Vector2 On(float north, float up) => new(X + north * M, G - up * M);
        Fill(0, S(1), Stone, Outline(X, G, M, Bent));
        Line(0, S(1.2f), Ink, 4, On(-94.7f, 0), On(-61.1f, 47), On(0, 104.7f), On(61.1f, 47), On(94.7f, 0), On(-94.7f, 0));
        var dark = new Color("4a3320");
        Line(S(0.8f), S(1.6f), dark, 3, On(86, 11.8f), On(12, -23));
        Fill(S(1.2f), S(1.8f), dark, On(-3, -23), On(4, -23), On(4, -13), On(0.5f, -5), On(-3, -13));
        Vector2[] high = { On(-4, 3.2f), On(4, 3.2f), On(4, 11), On(0, 19.5f), On(-4, 11) };
        for (int k = 0; k < 24; k++)
        {
            float a = Part(S(4.4f + k % 8 * 0.3f), S(5.2f + k % 8 * 0.3f));
            if (a <= 0) continue;
            float x = X - 150 + k * 13, run = (_t * _pace * 0.5f + k * 0.37f) % 1;
            Vector2 from = new(x + (x - X) * 0.5f, 66), to = On(0.5f + (k % 5 - 2) * 0.9f, -21);
            DrawLine(from, to, new Color(Blue, 0.15f * a), 1.4f, true);
            DrawLine(from.Lerp(to, run), from.Lerp(to, Math.Min(1, run + 0.08f)), new Color(Blue, 0.9f * a), 3, true);
        }
        for (int k = 0; k < 8; k++) Line(S(2 + k * 0.1f), S(2.4f + k * 0.1f), new Color("f2b84b"), 4, On(-2.8f + k * 0.85f, -23.6f), On(-2.3f + k * 0.85f, -23.6f));
        float seen = Part(S(9.4f), S(10.8f));
        if (seen > 0)
        {
            for (int g = 0; g < 6; g++) DrawCircle(On(0, 10), 40 - g * 5, new Color(0.98f, 0.78f, 0.30f, 0.13f * seen), true, -1, true);
            DrawColoredPolygon(high, new Color(new Color("fff3c8"), seen)); DrawPolyline(high.Append(high[0]).ToArray(), new Color(Red, seen), 2.5f, true);
            Say(S(10), On(-52, 14), "la chambre haute", 20, Red, HorizontalAlignment.Center, 170);
        }
        Say(S(2.6f), new Vector2(Wide / 2, G + 78), "40 plaques, 40 jours", 25, Red, HorizontalAlignment.Center, 440);
        Say(S(14), new Vector2(Wide / 2, G + 106), "Pas d'autre grande salle dans la partie observée.", 18, Ink, HorizontalAlignment.Center, 450);
    }
}
