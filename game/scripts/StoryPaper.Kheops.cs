using Godot;

namespace Imhotep.Game;

/// <summary>Les croquis de Khéops.</summary>
public partial class StoryPaper
{
    private const string Pages = "res://assets/recit/kheops/carnet/";

    private void KheopsNames()
    {
        Title("Un roi, deux noms");
        Picture(0.05f, Pages + "kheops.webp", new Rect2(14, 78, 200, 320));
        Vector2 c = new(338, 142);
        var ring = Enumerable.Range(0, 49).Select(k => k / 48f * Mathf.Tau).Select(a => c + new Vector2(Math.Sign(MathF.Cos(a)) * 62 + MathF.Cos(a) * 42, MathF.Sin(a) * 44)).ToArray();
        Line(0.15f, 0.4f, Ink, 4, ring);
        Line(0.38f, 0.44f, Ink, 5, c + new Vector2(108, -46), c + new Vector2(108, 46));
        Glyphs(0.35f, c + new Vector2(-88, 18), "𓐍𓅱𓆑𓅱", 48, Ink);
        Say(0.45f, new Vector2(338, 226), "Khoufou", 27, Red);
        Say(0.5f, new Vector2(338, 250), "pour les Égyptiens", 18, Ink);
        Line(0.62f, 0.7f, Ink, 2, new Vector2(270, 282), new Vector2(406, 282));
        Say(0.7f, new Vector2(338, 334), "Khéops", 32, Red);
        Say(0.76f, new Vector2(338, 360), "pour les Grecs,", 18, Ink);
        Say(0.8f, new Vector2(338, 382), "deux mille ans plus tard", 18, Ink);
    }

    /// <summary>Les trois pyramides de Snéfrou, à la même échelle : un pixel par mètre.</summary>
    private void Heritage()
    {
        Title("Les pyramides de Snéfrou");
        void One(float from, float y, string name, string say, string high, Color ink, params Vector2[] half)
        {
            const float X = 128;
            var shape = half.Select(p => new Vector2(X - p.X, y - p.Y)).Concat(half.Reverse().Select(p => new Vector2(X + p.X, y - p.Y))).ToArray();
            Line(S(from), S(from + 0.6f), Ink, 3, new Vector2(14, y), new Vector2(242, y));
            Fill(S(from + 0.3f), S(from + 1.4f), Stone, shape);
            Line(S(from + 0.2f), S(from + 1.8f), Ink, 3, shape);
            Say(S(from + 0.8f), new Vector2(256, y - 56), name, 23, Red, HorizontalAlignment.Left, 210);
            Say(S(from + 1.3f), new Vector2(256, y - 31), say, 18, ink, HorizontalAlignment.Left, 210);
            Say(S(from + 1.6f), new Vector2(256, y - 8), high, 18, Ink, HorizontalAlignment.Left, 210);
        }
        One(1.6f, 160, "Meïdoum", "un escalier, puis une pente", "92 mètres", Ink, new(72, 0), new(1, 92));
        // Les degrés d'abord dessinés à l'intérieur.
        for (int k = 0; k < 6; k++) Line(S(2.6f + k * 0.12f), S(3.2f + k * 0.12f), new Color(Ink, 0.55f), 2, new Vector2(128 - 58 + k * 9.5f, 160 - 13 * k), new Vector2(128 - 58 + k * 9.5f, 160 - 13 * (k + 1)), new Vector2(128 + 58 - k * 9.5f, 160 - 13 * (k + 1)), new Vector2(128 + 58 - k * 9.5f, 160 - 13 * k));
        One(5.4f, 288, "La rhomboïdale", "fissurée : on casse la pente", "105 mètres", Red, new(94.5f, 0), new(60, 47), new(1, 105));
        Line(S(7.2f), S(8), Red, 3, new Vector2(98, 286), new Vector2(104, 268), new Vector2(97, 254), new Vector2(105, 236));
        One(9.6f, 416, "La pyramide rouge", "quatre faces lisses", "105 mètres", Blue, new(110, 0), new(1, 105));
    }

    private void Number()
    {
        Title("Le compte est vite fait");
        // Un tas de blocs qui ne cesse de monter.
        int n = (int)(Part(0, S(9)) * 78), shown = 0;
        for (int row = 0; row < 12 && shown < n; row++)
            for (int k = 0; k < 12 - row && shown < n; k++, shown++)
            {
                var box = new Rect2(22 + row * 8.2f + k * 16.4f, 392 - row * 15, 15.4f, 14);
                DrawRect(box, Stone.Lightened((row * 5 + k * 3) % 7 * 0.025f));
                DrawRect(box, new Color(Ink, 0.6f), false, 1.3f);
            }
        Line(0, S(0.6f), Ink, 4, new Vector2(12, 408), new Vector2(230, 408));
        Say(S(0.6f), new Vector2(Wide / 2, 92), "plus de 2 000 000 de blocs", 28, Red, HorizontalAlignment.Center, 440);
        (float, string, string)[] lines = { (3.4f, "25", "années de chantier"), (4.8f, "230", "blocs chaque jour"), (6.2f, "23", "blocs chaque heure") };
        for (int k = 0; k < 3; k++)
        {
            float y = 150 + k * 56;
            Say(S(lines[k].Item1), new Vector2(300, y), lines[k].Item2, 34, Red, HorizontalAlignment.Right, 90);
            Say(S(lines[k].Item1 + 0.3f), new Vector2(308, y - 3), lines[k].Item3, 18, Ink, HorizontalAlignment.Left, 160);
        }
        Line(S(7.4f), S(8), Ink, 2.5f, new Vector2(246, 292), new Vector2(456, 292));
        Say(S(7.8f), new Vector2(352, 332), "une pierre", 25, Blue);
        Say(S(8.1f), new Vector2(352, 360), "toutes les 2", 25, Blue);
        Say(S(8.4f), new Vector2(352, 388), "ou 3 minutes", 25, Blue);
    }

    private void Stars()
    {
        Title("Viser le nord, tracer le carré");
        // La nuit : deux étoiles tournent autour du pôle ; quand le fil à plomb passe par les deux, il montre le nord.
        var sky = new Rect2(22, 62, Wide - 44, 206);
        float night = Part(S(4.2f), S(5));
        if (night > 0)
        {
            DrawRect(sky, new Color(new Color("1b2743"), night));
            DrawRect(sky, new Color(Ink, night), false, 2.5f);
            for (int k = 0; k < 60; k++) DrawCircle(sky.Position + new Vector2(k * 0.618f % 1 * (sky.Size.X - 12) + 6, k * 0.755f % 1 * (sky.Size.Y - 12) + 6), 0.8f + k % 3 * 0.35f, new Color(1, 0.96f, 0.85f, 0.65f * night));
            Vector2 pole = new(170, 146);
            float turn = (1 - Mathf.SmoothStep(0, 1, Part(S(5), S(8.4f)))) * 1.35f;
            for (int k = 0; k < 24; k++) { DrawArc(pole, 36, k * 0.2618f, k * 0.2618f + 0.13f, 4, new Color(1, 0.96f, 0.85f, 0.35f * night), 1.5f, true); DrawArc(pole, 62, k * 0.2618f, k * 0.2618f + 0.13f, 6, new Color(1, 0.96f, 0.85f, 0.35f * night), 1.5f, true); }
            foreach (var (r, a) in new[] { (36f, -Mathf.Pi / 2), (62f, Mathf.Pi / 2) }) DrawCircle(pole + Vector2.FromAngle(a + turn) * r, 5.5f, new Color(1, 0.93f, 0.70f, night), true, -1, true);
            float line = Part(S(7.8f), S(8.8f));
            if (line > 0) { DrawLine(new Vector2(170, 66), new Vector2(170, 66 + 186 * line), new Color("f2b84b"), 2.5f, true); if (line >= 1) DrawColoredPolygon(new Vector2[] { new(163, 246), new(177, 246), new(170, 264) }, new Color("f2b84b")); }
            Say(S(5.4f), new Vector2(256, 118), "deux étoiles tournent", 18, new Color("f4e6c0"), HorizontalAlignment.Left, 190);
            Say(S(5.7f), new Vector2(256, 140), "autour d'un point vide", 18, new Color("f4e6c0"), HorizontalAlignment.Left, 190);
            Say(S(8.4f), new Vector2(256, 186), "alignées sur le fil :", 18, new Color("ffd37a"), HorizontalAlignment.Left, 190);
            Say(S(8.7f), new Vector2(256, 210), "voilà le nord", 21, new Color("ffd37a"), HorizontalAlignment.Left, 190);
        }
        // Le carré de la base et ses diagonales.
        Vector2[] q = { new(40, 292), new(152, 292), new(152, 404), new(40, 404), new(40, 292) };
        Line(0, S(1.6f), Ink, 3.5f, q);
        Line(S(1.4f), S(2.2f), new Color(Ink, 0.6f), 2, q[0], q[2]);
        Line(S(1.4f), S(2.2f), new Color(Ink, 0.6f), 2, q[1], q[3]);
        if (Part(S(2.2f), S(2.3f)) > 0) DrawCircle(new Vector2(96, 348), 5, Red, true, -1, true);
        Say(S(1.8f), new Vector2(96, 428), "230 m", 20, Red);
        Say(S(2.4f), new Vector2(172, 318), "quatre arêtes, une seule pointe", 19, Ink, HorizontalAlignment.Left, 290);
        Line(S(12.6f), S(13.6f), Blue, 3, new Vector2(178, 372), new Vector2(440, 372));
        for (int k = 0; k < 5; k++) Line(S(12.8f + k * 0.1f), S(13.4f + k * 0.1f), Blue, 2, new Vector2(186 + k * 61, 372), new Vector2(186 + k * 61, 360));
        Say(S(13), new Vector2(309, 400), "de niveau à 2 cm près", 21, Blue, HorizontalAlignment.Center, 280);
    }

    private void Hollow()
    {
        Title("Une montagne sur un plafond");
        const float G = 330;
        void Rocks(float from, float x, bool gable)
        {
            for (int r = 0; r < 6; r++)
                for (int k = 0; k < 7; k++)
                {
                    float a = Part(S(from + r * 0.12f), S(from + 0.5f + r * 0.12f)), left = x + k * 29 - r % 2 * 12, y = 208 - r * 20;
                    if (a <= 0 || left < x - 1 || left > x + 172) continue;
                    if (gable && y > 208 - 20 - (100 - Math.Abs(left + 14 - x - 100)) * 0.75f + 62) continue;
                    DrawRect(new Rect2(left, y, 28, 19), new Color(Stone.Darkened((r * 5 + k * 3) % 6 * 0.02f), a));
                    DrawRect(new Rect2(left, y, 28, 19), new Color(Ink, 0.45f * a), false, 1.2f);
                }
        }
        // À gauche, la dalle plate ; elle fléchit, puis se fend.
        float bend = Part(S(7.2f), S(9.4f)) * 15;
        Rocks(0.4f, 22, false);
        Vector2 a0 = new(16, 230), a1 = new(224, 230), m = new(120, 230 + bend);
        Fill(S(1.4f), S(2), new Color("e6b7a4"), a0, m, a1, a1 + new Vector2(0, 24), m + new Vector2(0, 24), a0 + new Vector2(0, 24));
        Line(S(1.4f), S(2.4f), Ink, 3, a0, m, a1, a1 + new Vector2(0, 24), m + new Vector2(0, 24), a0 + new Vector2(0, 24), a0);
        if (bend > 6) Line(S(8.4f), S(9), Red, 3.5f, m + new Vector2(0, 24), m + new Vector2(-5, 15), m + new Vector2(4, 8), m);
        foreach (float x in new[] { 16f, 194f }) { Fill(S(1), S(1.6f), Stone, new(x, 254), new(x + 30, 254), new(x + 30, G), new(x, G)); Line(S(1), S(1.8f), Ink, 3, new(x, 254), new(x + 30, 254), new(x + 30, G), new(x, G), new(x, 254)); }
        Arrow(S(6.8f), S(7.4f), new Vector2(120, 146), new Vector2(120, 206), Red, 5);
        Say(S(7.4f), new Vector2(120, G + 40), "Une dalle plate", 23, Red);
        Say(S(8.4f), new Vector2(120, G + 66), "plie, puis casse", 19, Ink);
        // À droite, les chevrons.
        const float X = 246;
        Rocks(9.2f, X, true);
        Vector2 top = new(X + 100, 176);
        foreach (float s in new[] { -1f, 1f })
        {
            Vector2 foot = top + new Vector2(s * 104, 78), n = new(0, 26);
            Fill(S(9.4f), S(10), new Color("efe2c2"), top, foot, foot + n, top + n);
            Line(S(9.4f), S(10.4f), Ink, 3, top, foot, foot + n, top + n, top);
            Arrow(S(11), S(12), top + new Vector2(s * 16, -22), top + new Vector2(s * 92, 36), Blue, 5);
            float x = s < 0 ? X - 6 : X + 176;
            Fill(S(9.2f), S(9.8f), Stone, new(x, 280), new(x + 30, 280), new(x + 30, G), new(x, G));
            Line(S(9.2f), S(10), Ink, 3, new(x, 280), new(x + 30, 280), new(x + 30, G), new(x, G), new(x, 280));
        }
        Line(0, S(1), Ink, 4, new Vector2(10, G), new Vector2(Wide - 10, G));
        Say(S(11), new Vector2(X + 100, G + 40), "Deux dalles penchées", 23, Blue);
        Say(S(12), new Vector2(X + 100, G + 66), "le poids part de côté", 19, Ink);
    }

    /// <summary>De Tourah à Gizeh : la carte est dessinée à la main, le nord en haut.</summary>
    private void Merer()
    {
        Title("Le voyage de Merer");
        var box = new Rect2(18, 60, 268, 362);
        DrawRect(box, new Color("e3cb93"));
        var river = new Vector2[] { new(206, 422), new(212, 360), new(196, 300), new(204, 240), new(184, 180), new(178, 120), new(186, 60) };
        for (int k = 1; k < river.Length; k++) DrawLine(river[k - 1], river[k], new Color("9fae5c"), 74, true);
        foreach (var p in river[1..^1]) DrawCircle(p, 37, new Color("9fae5c"), true, -1, true);
        DrawPolyline(river, new Color("5f9ab0"), 26, true);
        var canal = new Vector2[] { new(186, 188), new(140, 176), new(104, 172) };
        Line(S(1), S(2), new Color("5f9ab0"), 12, canal);
        DrawRect(new Rect2(0, 0, 18, High), new Color("ecd9b0")); DrawRect(new Rect2(18, 422, 268, 16), new Color("ecd9b0")); DrawRect(new Rect2(18, 52, 268, 8), new Color("ecd9b0"));
        DrawRect(box, new Color(Ink, 0.7f), false, 2.5f);
        // La pyramide au bord du plateau, la falaise blanche de l'autre côté.
        Fill(S(0.6f), S(1.4f), new Color("f3e6c4"), new(40, 166), new(98, 166), new(69, 122));
        Line(S(0.6f), S(1.6f), Ink, 3, new(40, 166), new(98, 166), new(69, 122), new(40, 166));
        for (int k = 0; k < 4; k++) Line(S(0.2f + k * 0.1f), S(1 + k * 0.1f), new Color("fbf5e4"), 9, new(252, 322 + k * 20), new(274, 316 + k * 20));
        Say(S(1.2f), new Vector2(70, 192), "Gizeh", 21, Red, HorizontalAlignment.Center, 100);
        Say(S(0.4f), new Vector2(254, 306), "Tourah", 21, Red, HorizontalAlignment.Center, 80);
        var road = new Vector2[] { new(236, 352), new(210, 352), new(196, 300), new(204, 240), new(186, 188), new(140, 176), new(108, 172) };
        float go = _t < S(12) ? Part(S(9.6f), S(13.8f)) : _t < S(14.6f) ? Part(S(9.6f), S(13.8f)) : 1 - Part(S(15), S(17));
        Line(S(9), S(12), new Color(Red, 0.8f), 3, road);
        float all = 0, left;
        for (int k = 1; k < road.Length; k++) all += road[k].DistanceTo(road[k - 1]);
        left = all * go;
        var at = road[^1];
        for (int k = 1; k < road.Length; k++) { float d = road[k].DistanceTo(road[k - 1]); if (left <= d) { at = road[k - 1].Lerp(road[k], left / d); break; } left -= d; }
        if (_t > S(3))
        {
            // Le bateau : chargé à l'aller, vide au retour.
            DrawColoredPolygon(new[] { at + new Vector2(-19, -5), at + new Vector2(19, -5), at + new Vector2(12, 7), at + new Vector2(-12, 7) }, new Color("7a4a26"));
            DrawPolyline(new[] { at + new Vector2(-25, -13), at + new Vector2(-19, -5), at + new Vector2(-12, 7), at + new Vector2(12, 7), at + new Vector2(19, -5), at + new Vector2(25, -13) }, Ink, 2.5f, true);
            if (_t < S(15) && _t > S(7.6f)) for (int k = 0; k < 3; k++) { DrawRect(new Rect2(at + new Vector2(-14 + k * 10, -13), new Vector2(9, 8)), new Color("fbf5e4")); DrawRect(new Rect2(at + new Vector2(-14 + k * 10, -13), new Vector2(9, 8)), Ink, false, 1.2f); }
        }
        // Son journal, à droite.
        Say(S(3.6f), new Vector2(378, 96), "Son journal", 22, Red, HorizontalAlignment.Center, 170);
        (float, string, string)[] days = { (9.4f, "Un jour", "on charge les pierres"), (11.6f, "Le lendemain", "on navigue"), (13.8f, "Enfin", "on décharge à Gizeh"), (16.4f, "Et l'on repart", "bateau vide") };
        Say(S(6.8f), new Vector2(378, 124), "quarante hommes", 18, Ink, HorizontalAlignment.Center, 170);
        for (int k = 0; k < 4; k++)
        {
            float y = 172 + k * 64;
            Line(S(days[k].Item1 - 0.3f), S(days[k].Item1 + 0.2f), new Color(Ink, 0.5f), 1.5f, new Vector2(302, y - 26), new Vector2(454, y - 26));
            Say(S(days[k].Item1), new Vector2(378, y), days[k].Item2, 20, Blue, HorizontalAlignment.Center, 170);
            Say(S(days[k].Item1 + 0.3f), new Vector2(378, y + 21), days[k].Item3, 17, Ink, HorizontalAlignment.Center, 170);
        }
    }

    /// <summary>Le bloc monte d'une cale à chaque coup de levier.</summary>
    private void Lever()
    {
        Title("Monter sans rampe");
        const float G = 350;
        float all = Mathf.Clamp((_t - S(1.2f)) / S(7.2f), 0, 0.999f) * 4;
        int turn = (int)all;
        float u = all - turn, push = u < 0.45f ? Mathf.SmoothStep(0, 1, u / 0.45f) : u < 0.7f ? 1 : 1 - Mathf.SmoothStep(0, 1, (u - 0.7f) / 0.3f);
        if (_t < S(1.2f)) push = 0;
        bool right = turn % 2 == 0;
        const float Step = 15;
        // Hauteur de chaque bord : un bord sur deux gagne deux cales.
        float L = 0, R = 0;
        for (int k = 0; k < turn; k++) if (k % 2 == 0) R += Step; else L += Step;
        float lift = u < 0.45f ? push * Step : Step;
        if (right) R += lift; else L += lift;
        Vector2 a = new(170, G - 8 - L), b = new(326, G - 8 - R), up = new Vector2(b.Y - a.Y, a.X - b.X).Normalized() * 78;
        // Les cales déjà glissées, de chaque côté.
        void Wedges(float x, float high, bool wait) { int n = (int)MathF.Round((high - (wait ? lift : 0)) / Step) + (wait && u > 0.55f ? 1 : 0); for (int k = 0; k <= n; k++) { var r = new Rect2(x, G - 8 - k * Step, 42, k == 0 ? 8 : Step - 1); DrawRect(r, new Color("a9743d")); DrawRect(r, Ink, false, 1.5f); } }
        Wedges(180, L, !right); Wedges(274, R, right);
        DrawColoredPolygon(new[] { a, b, b + up, a + up }, Stone.Lightened(0.15f));
        DrawPolyline(new[] { a, b, b + up, a + up, a }, Ink, 3.5f, true);
        // Le levier et son appui, du côté qui se soulève.
        float side = right ? 1 : -1, x0 = right ? 326 : 170;
        Vector2 pivot = new(x0 + side * 32, G - 20), tip = new(x0 - side * 6, (right ? b.Y : a.Y) + 1), arm = pivot + (pivot - tip).Normalized() * 92;
        DrawColoredPolygon(new[] { pivot + new Vector2(-15, 20), pivot + new Vector2(15, 20), pivot + new Vector2(5, 0), pivot + new Vector2(-5, 0) }, new Color("8a6a45"));
        DrawLine(tip, arm, Ink, 12, true); DrawLine(tip, arm, new Color("a9743d"), 8, true);
        if (push < 1 && u < 0.45f && _t > S(1.2f)) { var h = arm + new Vector2(0, -58); DrawLine(h, arm + new Vector2(0, -20), Red, 5, true); DrawColoredPolygon(new[] { arm + new Vector2(0, -8), arm + new Vector2(-9, -24), arm + new Vector2(9, -24) }, Red); }
        DrawLine(new Vector2(20, G), new Vector2(Wide - 20, G), Ink, 4, true);
        Say(S(0.4f), new Vector2(Wide / 2, 96), "On soulève un bord,", 22, Ink, HorizontalAlignment.Center, 440);
        Say(S(2.4f), new Vector2(Wide / 2, 124), "on glisse une cale,", 22, Ink, HorizontalAlignment.Center, 440);
        Say(S(4.2f), new Vector2(Wide / 2, 152), "et l'on passe à l'autre bord.", 22, Ink, HorizontalAlignment.Center, 440);
        Say(S(6), new Vector2(Wide / 2, G + 50), "À chaque coup, le bloc monte un peu.", 21, Blue, HorizontalAlignment.Center, 440);
    }

    private void Tunnel()
    {
        Title("Contourner les bouchons");
        const float G = 392;
        // Six pixels par mètre, la face nord à droite, comme dans la coupe du monument.
        Vector2 foot = new(452, G), crest = new(226, 104), door = new(370, 290), fork = new(222, 364), high = new(26, 268);
        Fill(0, S(1), new Color(Stone, 0.8f), foot, crest, new(14, 104), new(14, G));
        for (int r = 1; r < 16; r++) { float y = G - r * 18; Line(0, S(1), new Color(Ink, 0.14f), 1.2f, new(14, y), new(452 - (G - y) / 1.274f, y)); }
        Line(0, S(1), Ink, 4, new(14, G), foot, crest);
        void Way(float from, float to, Color c, float wide, params Vector2[] p) { Line(from, to, new Color(Ink, 0.9f), wide + 4, p); Line(from, to, c, wide, p); }
        Way(S(0.4f), S(1.6f), new Color("5a4028"), 7, door, fork, new(150, G + 8));
        Way(S(1), S(2.2f), new Color("5a4028"), 7, fork, high);
        // Les trois bouchons de granit.
        var dir = (high - fork).Normalized();
        for (int k = 0; k < 3; k++) Line(S(2.4f + k * 0.2f), S(2.7f + k * 0.2f), new Color("c0745c"), 9, fork + dir * (6 + k * 11), fork + dir * (15 + k * 11));
        Say(S(2.8f), new Vector2(104, 392 - 14), "les bouchons", 20, new Color("8f3f2a"), HorizontalAlignment.Center, 150);
        Say(S(1.4f), new Vector2(392, 262), "l'entrée", 20, Ink, HorizontalAlignment.Center, 100);
        Say(S(1.6f), new Vector2(392, 282), "cachée", 20, Ink, HorizontalAlignment.Center, 100);
        Say(S(2.2f), new Vector2(92, 262), "vers la Grande Galerie", 19, Ink, HorizontalAlignment.Left, 230);
        // Le percement avance, puis contourne le granit par le côté.
        Line(S(3.4f), S(8.6f), new Color(Red, 0.95f), 9, new Vector2(424, 356), new(380, 350), new(330, 353), new(284, 347), new(240, 350), new(214, 338), new(190, 330), new(176, 341));
        Arrow(S(8.6f), S(9.4f), new Vector2(170, 330), new Vector2(112, 302), Red, 4);
        Say(S(4.4f), new Vector2(322, 384), "le tunnel du calife", 21, Red, HorizontalAlignment.Center, 220);
        Say(S(10), new Vector2(Wide / 2, 82), "On entre encore par là aujourd'hui", 21, Blue, HorizontalAlignment.Center, 440);
    }

    private void Muons()
    {
        Title("Voir à travers la pierre");
        const float G = 372, M = 1.74f, X = 235;
        Vector2 On(float south, float up) => new(X - south * M, G - up * M); // le nord à droite
        Fill(0, S(1), Stone, On(-115, 0), On(115, 0), On(0, 146.6f));
        Line(0, S(1.4f), Ink, 4, On(-115, 0), On(115, 0), On(0, 146.6f), On(-115, 0));
        var dark = new Color("5a4028");
        Line(S(0.8f), S(1.6f), dark, 4, On(-108, 17), On(-83, 4), On(-35, 21.7f));
        Line(S(1.2f), S(2), dark, 11, On(-34, 25), On(7, 46));
        Line(S(1.4f), S(2), dark, 10, On(11, 45), On(11, 50));
        Line(S(1.4f), S(2), dark, 3, On(-34, 21.5f), On(-2, 21.5f));
        Fill(S(1.4f), S(2), dark, On(3, 21), On(-3, 21), On(-3, 27), On(3, 27));
        // Les particules tombent du ciel ; là où la pierre manque, il en passe davantage.
        for (int k = 0; k < 26; k++)
        {
            float a = Part(S(1.8f + k % 9 * 0.35f), S(2.6f + k % 9 * 0.35f));
            if (a <= 0) continue;
            float x = 34 + k * 16, lean = (k * 37 % 11 - 5) * 7, run = (_t * _pace * 0.55f + k * 0.37f) % 1;
            Vector2 from = new(x + lean, 66), to = new(x - lean, G);
            DrawLine(from, to, new Color(Blue, 0.16f * a), 1.4f, true);
            DrawLine(from.Lerp(to, run), from.Lerp(to, Math.Min(1, run + 0.08f)), new Color(Blue, 0.9f * a), 3, true);
        }
        float seen = Part(S(7), S(8.6f));
        if (seen > 0)
        {
            Vector2 a = On(-24, 58), b = On(9, 72);
            for (int g = 0; g < 7; g++) DrawLine(a, b, new Color(0.98f, 0.78f, 0.30f, 0.16f * seen), 34 - g * 4, true);
            DrawLine(a, b, new Color(new Color("fff3c8"), seen), 9, true);
            Say(S(8), new Vector2(98, 118), "un grand vide", 24, Red, HorizontalAlignment.Center, 180);
            Say(S(9), new Vector2(98, 142), "au moins 30 mètres", 18, Ink, HorizontalAlignment.Center, 180);
            Line(S(8.2f), S(8.8f), Red, 2.5f, new Vector2(128, 152), b + new Vector2(-8, -12));
        }
        Say(S(2.4f), new Vector2(Wide / 2, G + 28), "des particules venues du ciel", 20, Blue, HorizontalAlignment.Center, 440);
        Say(S(12.6f), new Vector2(Wide / 2, G + 54), "Découvert en 2017. Personne n'y est entré.", 19, Ink, HorizontalAlignment.Center, 440);
    }

    private void Heights()
    {
        Title("3 800 ans sans rival");
        const float G = 356, M = 1.5f;
        Line(0, S(0.6f), Ink, 4, new Vector2(12, G), new Vector2(Wide - 12, G));
        Fill(S(0.4f), S(1.4f), Stone.Lightened(0.15f), new(14, G), new(14 + 230 * 0.86f, G), new(113, G - 146.6f * M));
        Line(S(0.3f), S(1.6f), Ink, 3.5f, new(14, G), new(212, G), new(113, G - 146.6f * M), new(14, G));
        Say(S(1.2f), new Vector2(113, G + 28), "Khéops, 147 m", 21, Red);
        Say(S(1.6f), new Vector2(113, G + 52), "vers 2560 avant J.-C.", 17, Ink);
        // Le temps passe : une ligne de petits traits, un par siècle.
        for (int k = 0; k < 38; k++) { float a = Part(S(2 + k * 0.07f), S(2.2f + k * 0.07f)); if (a > 0) DrawLine(new Vector2(222 + k * 2.3f, 118), new Vector2(222 + k * 2.3f, k % 10 == 0 ? 102 : 109), new Color(Blue, a), 1.6f, true); }
        Say(S(3), new Vector2(264, 90), "38 siècles", 20, Blue, HorizontalAlignment.Center, 130);
        // La cathédrale de Lincoln et sa flèche de 160 m.
        const float C = 366;
        var tower = new Vector2[] { new(C - 72, G), new(C - 72, G - 58), new(C - 66, G - 88), new(C - 60, G - 58), new(C - 56, G - 38), new(C - 14, G - 38), new(C - 14, G - 82 * M), new(C, G - 160 * M), new(C + 14, G - 82 * M), new(C + 14, G - 38), new(C + 58, G - 38), new(C + 66, G - 52), new(C + 74, G - 38), new(C + 74, G) };
        Fill(S(5), S(6), new Color("c9b48c"), tower);
        Line(S(4.8f), S(6.6f), Ink, 3, tower);
        for (int k = 0; k < 7; k++) Line(S(5.8f), S(6.4f), new Color(Ink, 0.7f), 2, new(C - 50 + k * 16 + (k > 2 ? 6 : 0), G - 8), new(C - 50 + k * 16 + (k > 2 ? 6 : 0), G - 26));
        Say(S(6), new Vector2(C, G + 28), "Lincoln, 160 m", 21, Red);
        Say(S(6.4f), new Vector2(C, G + 52), "en 1311", 17, Ink);
        Say(S(15.8f), new Vector2(Wide / 2, 432), "La plus ancienne des sept merveilles, et la seule debout", 18, Ink, HorizontalAlignment.Center, 450);
    }
}
