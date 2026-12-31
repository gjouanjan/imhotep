using Godot;

namespace Imhotep.Game;

/// <summary>Les croquis de la pyramide rouge.</summary>
public partial class StoryPaper
{
    private const string RedNotes = "res://assets/recit/pyramide_rouge/carnet/";
    private static readonly Color Rust = new("cf8d66"), Hollow_ = new("4a3320"), Pale = new("f3e8cc");
    private static readonly Vector2[] RedShape = { new(110, 0), new(0.5f, 104.7f) };

    /// <summary>Le nom de la pyramide : le roi, le soleil qui se lève, la pyramide.</summary>
    private void RedName()
    {
        Title("Le nom de la pyramide");
        Vector2 c = new(150, 166);
        var ring = Enumerable.Range(0, 49).Select(k => k / 48f * Mathf.Tau).Select(a => c + new Vector2(Math.Sign(MathF.Cos(a)) * 66 + MathF.Cos(a) * 46, MathF.Sin(a) * 52)).ToArray();
        Line(0.05f, 0.3f, Ink, 4, ring);
        Line(0.28f, 0.34f, Ink, 5, c + new Vector2(116, -54), c + new Vector2(116, 54));
        Glyphs(0.25f, c + new Vector2(-98, 18), "𓋴𓄤𓆑𓂋𓅱", 45, Ink);
        float up = Part(0.4f, 0.7f);
        if (up > 0) for (int g = 0; g < 7; g++) DrawCircle(new Vector2(328, 160), 58 - g * 7, new Color(0.98f, 0.74f, 0.26f, 0.09f * up), true, -1, true);
        Glyphs(0.42f, new Vector2(300, 182), "𓈍", 58, Red);
        Glyphs(0.6f, new Vector2(384, 186), "𓉴", 66, Ink);
        Say(0.36f, new Vector2(150, 258), "Snéfrou", 28, Ink);
        Say(0.52f, new Vector2(328, 258), "brille", 28, Red, HorizontalAlignment.Center, 110);
        Say(0.66f, new Vector2(414, 258), "pyramide", 20, Ink, HorizontalAlignment.Center, 110);
        Line(0.74f, 0.84f, Ink, 2, new Vector2(60, 288), new Vector2(Wide - 60, 288));
        Say(0.8f, new Vector2(Wide / 2, 336), "« Snéfrou brille »", 31, Red, HorizontalAlignment.Center, 440);
        Say(0.86f, new Vector2(Wide / 2, 372), "On traduit aussi : « Snéfrou apparaît »,", 19, Ink, HorizontalAlignment.Center, 450);
        Say(0.88f, new Vector2(Wide / 2, 398), "comme le soleil au matin.", 19, Ink, HorizontalAlignment.Center, 450);
    }

    /// <summary>Trois pyramides du même roi, à la même échelle.</summary>
    private void Lessons()
    {
        Title("Trois essais du même roi");
        const float M = 0.86f;
        void One(float from, float ground, Color tone, Color line, string name, string note, params Vector2[] half)
        {
            Line(S(from), S(from + 0.6f), Ink, 3, new Vector2(14, ground), new Vector2(232, ground));
            Fill(S(from + 0.2f), S(from + 1.2f), tone, Outline(122, ground, M, half));
            Line(S(from), S(from + 1.6f), line, 3.5f, Outline(122, ground, M, half));
            Say(S(from + 0.8f), new Vector2(248, ground - 48), name, 23, line, HorizontalAlignment.Left, 216);
            Say(S(from + 1.4f), new Vector2(248, ground - 22), note, 18, Ink, HorizontalAlignment.Left, 216);
        }
        var steps = new List<Vector2>();
        for (int k = 0; k < 8; k++) { float half = 66 - k * 8; steps.Add(new(half, k * 11.4f)); steps.Add(new(half - 2.2f, (k + 1) * 11.4f)); }
        One(1, 164, Stone, Ink, "Meïdoum", "des degrés", steps.ToArray());
        One(4.6f, 286, Stone, Ink, "La rhomboïdale", "deux pentes, des fissures", Bent);
        Line(S(7), S(8.4f), Red, 3, new Vector2(112, 286), new Vector2(118, 264), new Vector2(110, 244), new Vector2(119, 222));
        One(13.5f, 408, Rust, Red, "La troisième", "une seule pente", RedShape);
    }

    /// <summary>Même hauteur, base plus large : la rhomboïdale derrière, la rouge devant.</summary>
    private void Wider()
    {
        Title("La même hauteur, plus d'assise");
        const float G = 316, X = 235, M = 1.92f;
        Line(0, S(0.8f), Ink, 4, new Vector2(10, G), new Vector2(Wide - 10, G));
        Fill(S(3.4f), S(5), new Color(Rust, 0.85f), Outline(X, G, M, RedShape));
        Line(S(3), S(6), Red, 5, new Vector2(X - 110 * M, G), new Vector2(X, G - 104.7f * M), new Vector2(X + 110 * M, G));
        Fill(S(0.8f), S(1.8f), new Color(Stone, 0.55f), Outline(X, G, M, Bent));
        Line(S(0.6f), S(2.4f), Ink, 3, Outline(X, G, M, Bent));
        if (_t < S(12.2f)) Say(S(1.4f), new Vector2(X, G - 24), "la rhomboïdale : 189 m", 19, Ink, HorizontalAlignment.Center, 260);
        void Size(float from, float half, float y, string text, Color ink)
        {
            Line(S(from), S(from + 0.8f), ink, 2.5f, new Vector2(X - half * M, y), new Vector2(X + half * M, y));
            foreach (int s in new[] { -1, 1 }) Line(S(from), S(from + 0.4f), ink, 2.5f, new Vector2(X + s * half * M, y - 8), new Vector2(X + s * half * M, y + 8));
            Say(S(from + 0.4f), new Vector2(X, y + 30), text, 24, ink, HorizontalAlignment.Center, 420);
        }
        Size(5, 110, G + 20, "220 mètres de côté", Red);
        // L'angle, au pied gauche.
        float a = Part(S(8), S(9));
        if (a > 0) DrawArc(new Vector2(X - 110 * M, G), 62, -Mathf.DegToRad(43.6f) * a, 0, 24, Blue, 4, true);
        Say(S(8.6f), new Vector2(66, G - 128), "43°", 32, Blue, HorizontalAlignment.Center, 100);
        for (int k = -2; k <= 2; k++) Arrow(S(12.4f + Math.Abs(k) * 0.2f), S(13.2f + Math.Abs(k) * 0.2f), new Vector2(X + k * 62, G - 104 + Math.Abs(k) * 30), new Vector2(X + k * 74, G - 44 + Math.Abs(k) * 14), Blue, 4);
        Say(S(13), new Vector2(Wide / 2, G + 92), "Le poids s'étale.", 25, Blue, HorizontalAlignment.Center, 440);
    }

    /// <summary>Le Nil entre les deux chantiers du roi.</summary>
    private void TwoSites()
    {
        Title("Deux chantiers à la fois");
        var box = new Rect2(18, 60, Wide - 36, 296);
        DrawRect(box, new Color("e3cb93"));
        Vector2[] river = { new(290, 60), new(276, 104), new(292, 150), new(270, 200), new(282, 250), new(256, 300), new(262, 356) };
        DrawPolyline(river, new Color("a9bd78"), 74, true); DrawPolyline(river, new Color("5f9ab0"), 17, true);
        DrawRect(box, new Color(Ink, 0.7f), false, 2.5f);
        // Les cadres dépassent un peu du dessin : on les rogne en recouvrant le papier.
        DrawRect(new Rect2(18, 52, Wide - 36, 8), new Color("e6d1a4")); DrawRect(new Rect2(18, 357, Wide - 36, 8), new Color("e6d1a4"));
        Vector2 north = new(172, 118), south = new(136, 306);
        Fill(S(1.4f), S(2.2f), Rust, north + new Vector2(-34, 0), north + new Vector2(34, 0), north + new Vector2(0, -30)); Line(S(1.2f), S(2.4f), Ink, 3, north + new Vector2(-34, 0), north + new Vector2(34, 0), north + new Vector2(0, -30), north + new Vector2(-34, 0));
        Say(S(1.6f), new Vector2(86, 104), "Dahchour", 23, Red, HorizontalAlignment.Center, 130);
        var steps = Enumerable.Range(0, 5).SelectMany(k => new[] { new Vector2(-26 + k * 5, -k * 7), new Vector2(-26 + k * 5, -(k + 1) * 7) }); steps = steps.Concat(steps.Reverse().Select(p => new Vector2(-p.X, p.Y)));
        Fill(S(4), S(4.8f), Stone, steps.Select(p => south + p).ToArray()); Line(S(3.8f), S(5), Ink, 3, steps.Select(p => south + p).Append(south + new Vector2(-26, 0)).ToArray());
        Say(S(4.2f), new Vector2(76, 340), "Meïdoum", 23, Red, HorizontalAlignment.Center, 130);
        // Un bateau va de l'un à l'autre.
        if (_t > S(8)) 
        {
            float go = MathF.Sin((_t * _pace - 8) * 0.42f - Mathf.Pi / 2) * 0.5f + 0.5f, u = Mathf.Lerp(1.1f, 4.9f, go); int k = (int)u;
            var at = river[k].Lerp(river[k + 1], u - k);
            DrawPolyline(new[] { at + new Vector2(-15, -5), at + new Vector2(-8, 5), at + new Vector2(8, 5), at + new Vector2(15, -5) }, Ink, 3, true); DrawLine(at + new Vector2(0, 4), at + new Vector2(0, -20), Ink, 2, true);
            DrawColoredPolygon(new[] { at + new Vector2(-9, -20), at + new Vector2(9, -20), at + new Vector2(7, -4), at + new Vector2(-7, -4) }, Pale);
        }
        Line(S(8), S(9.6f), Blue, 3, new Vector2(352, 118), new Vector2(362, 212), new Vector2(352, 306));
        Say(S(9), new Vector2(404, 206), "un jour", 21, Blue, HorizontalAlignment.Center, 100); Say(S(9.2f), new Vector2(404, 230), "de bateau", 21, Blue, HorizontalAlignment.Center, 100);
        Say(S(11.5f), new Vector2(Wide / 2, 394), "Les mêmes années sont écrites", 22, Ink, HorizontalAlignment.Center, 450);
        Say(S(12), new Vector2(Wide / 2, 420), "sur les pierres des deux chantiers.", 22, Ink, HorizontalAlignment.Center, 450);
    }

    /// <summary>Coupe de la pyramide rouge, le nord à droite comme sur le chantier : mêmes mètres que la fiche du monument.</summary>
    private Func<float, float, Vector2> RedSection(float ground, float m, float x, float from, bool rooms = true)
    {
        Vector2 On(float south, float up) => new(x - south * m, ground - up * m);
        Fill(S(from), S(from + 1), Rust, Outline(x, ground, m, RedShape));
        Line(S(from), S(from + 1.4f), Ink, 4, On(-110, 0), On(0, 104.7f), On(110, 0), On(-110, 0));
        if (!rooms) return On;
        Line(S(from + 1.4f), S(from + 2.6f), Hollow_, 3.5f, On(-79.6f, 28.6f), On(-23.2f, 0.7f), On(4.2f, 0.7f));
        foreach (float y in new[] { -15.8f, -4.2f }) Fill(S(from + 2), S(from + 2.6f), Hollow_, On(y, 0), On(y + 8.4f, 0), On(y + 8.4f, 12.3f), On(y, 12.3f));
        Line(S(from + 2.4f), S(from + 2.8f), Hollow_, 3, On(4.2f, 8.2f), On(11.4f, 8.2f));
        Fill(S(from + 2.6f), S(from + 3.2f), Hollow_, On(11.2f, 7.6f), On(15.4f, 7.6f), On(15.4f, 12), On(13.6f, 22.3f), On(13, 22.3f), On(11.2f, 12));
        return On;
    }

    /// <summary>Rien sous le sol : trois salles bâties, et des dizaines de mètres de pierre par-dessus.</summary>
    private void ThreeRooms()
    {
        Title("Trois salles, et rien sous le sol");
        const float G = 324;
        Fill(0, S(0.6f), new Color("d8be8a"), new(12, G), new(Wide - 12, G), new(Wide - 12, G + 34), new(12, G + 34));
        for (int k = 0; k < 90; k++) DrawCircle(new Vector2(16 + k * 0.618f % 1 * (Wide - 34), G + 5 + k * 0.755f % 1 * 26), 1.3f + k % 3 * 0.8f, new Color(Ink, 0.35f), true, -1, true);
        var on = RedSection(G, 1.98f, 235, 0.6f);
        for (int k = -2; k <= 2; k++) Arrow(S(11.6f + Math.Abs(k) * 0.2f), S(12.6f + Math.Abs(k) * 0.2f), on(k * 11 + 2, 82 - Math.Abs(k) * 9), on(k * 9 + 2, 32), Red, 4);
        Say(S(5.4f), new Vector2(Wide / 2, G + 68), "On ne creuse pas.", 25, Blue, HorizontalAlignment.Center, 440);
        Say(S(12), new Vector2(Wide / 2, G + 98), "Les plafonds porteront tout le poids.", 21, Red, HorizontalAlignment.Center, 440);
    }

    /// <summary>La date écrite sur la pierre d'angle, signe après signe.</summary>
    private void Dated()
    {
        Title("Une date sous la pyramide");
        Vector2[] block = { new(38, 96), new(432, 96), new(432, 262), new(38, 262) };
        Fill(0, S(0.6f), Pale, block); Line(0, S(1), Ink, 4, block.Append(block[0]).ToArray());
        for (int k = 0; k < 26; k++) DrawCircle(new Vector2(46 + k * 0.618f % 1 * 378, 104 + k * 0.755f % 1 * 150), 1.5f + k % 3, new Color(Ink, 0.12f), true, -1, true);
        string[] signs = { "𓆳", "𓊗", "𓎆", "𓏾" }; string[] sense = { "année", "fois", "dix", "cinq" };
        for (int k = 0; k < 4; k++)
        {
            float at = 1.6f + k * 1.1f, x = 88 + k * 98;
            Glyphs(S(at), new Vector2(x - 26, 206), signs[k], 72, Red);
            Say(S(at + 0.5f), new Vector2(x, 246), sense[k], 19, Ink, HorizontalAlignment.Center, 100);
        }
        Say(S(6.4f), new Vector2(Wide / 2, 306), "« L'année du 15e recensement »", 26, Red, HorizontalAlignment.Center, 450);
        // Compter le bétail, tous les ans ou un an sur deux.
        for (int k = 0; k < 9; k++) Glyphs(S(8 + k * 0.15f), new Vector2(34 + k * 45, 366), "𓃒", 34, new Color(Ink, 0.85f));
        Say(S(9), new Vector2(Wide / 2, 400), "On comptait les bœufs du pays, et on comptait les années.", 16, Ink, HorizontalAlignment.Center, 460);
        Say(S(10.4f), new Vector2(Wide / 2, 424), "(signes redessinés)", 14, Ink, HorizontalAlignment.Center, 450);
    }

    /// <summary>Djéser et le bas de la rhomboïdale : lits penchés ; la pyramide rouge : lits à plat partout.</summary>
    private void FlatBeds()
    {
        Title("Bien à plat");
        const float G = 322;
        Line(0, S(0.5f), Ink, 4, new Vector2(12, G + 2), new Vector2(Wide - 12, G + 2));
        for (int k = 2; k >= 0; k--) Slice(S(0.4f + (2 - k) * 0.4f), new Vector2(34 + k * 56, G - 14), 54, 118 + k * 44, 0.24f, 0.24f, Stone);
        Say(S(1), new Vector2(118, G + 36), "Avant", 24, Ink);
        Say(S(1.4f), new Vector2(118, G + 62), "la pierre penche", 18, Ink); Say(S(1.6f), new Vector2(118, G + 84), "et pousse vers le cœur", 18, Ink);
        for (int r = 0; r < 9; r++)
        {
            float a = Part(S(3 + r * 0.35f), S(3.6f + r * 0.35f)), left = 256 + r * 20;
            if (a <= 0) continue;
            for (float x = left; x < 452; x += 46) { var b = new Rect2(x, G - (r + 1) * 22 - (1 - a) * 18, Math.Min(45, 452 - x), 21); DrawRect(b, new Color(Rust.Lightened(0.05f + (r * 3 + (int)x) % 5 * 0.03f), a)); DrawRect(b, new Color(Ink, 0.65f * a), false, 1.6f); }
        }
        Say(S(4), new Vector2(356, G + 36), "Maintenant", 24, Red); Say(S(4.6f), new Vector2(356, G + 62), "chaque couche est", 18, Ink); Say(S(4.8f), new Vector2(356, G + 84), "posée à plat", 18, Ink);
        Arrow(S(6.6f), S(7.4f), new Vector2(424, 74), new Vector2(424, 108), Red, 5);
        Say(S(7), new Vector2(312, 92), "le poids descend droit", 19, Red, HorizontalAlignment.Center, 210);
    }

    /// <summary>Un bonhomme de 1,70 m, pour l'échelle.</summary>
    private void Man(float from, Vector2 foot, float m, Color ink)
    {
        float h = 1.7f * m, a = Part(from, from + 0.1f);
        if (a <= 0) return;
        var c = new Color(ink, a); float w = Math.Max(1.6f, h * 0.07f);
        DrawCircle(foot - new Vector2(0, h * 0.90f), h * 0.10f, c, true, -1, true);
        DrawLine(foot - new Vector2(0, h * 0.80f), foot - new Vector2(0, h * 0.42f), c, w * 1.9f, true);
        foreach (int s in new[] { -1, 1 }) { DrawLine(foot - new Vector2(0, h * 0.44f), foot + new Vector2(s * h * 0.11f, 0), c, w, true); DrawLine(foot - new Vector2(0, h * 0.76f), foot + new Vector2(s * h * 0.17f, -h * 0.46f), c, w, true); }
    }

    /// <summary>La première salle en travers : 3,65 m de large, onze rangs, 12,31 m sous plafond.</summary>
    private void ElevenRows()
    {
        Title("Onze rangs, et le ciel se ferme");
        const float G = 402, X = 215, M = 25.6f, Low = 4, Half = 1.82f, Step = 0.145f, Row = 8.31f / 11;
        Line(0, S(0.6f), Ink, 4, new Vector2(20, G), new Vector2(Wide - 20, G));
        void Course(float from, float z0, float z1, float open)
        {
            float a = Part(S(from), S(from + 0.6f));
            if (a <= 0) return;
            foreach (int s in new[] { -1, 1 })
                for (int k = 0; k < 2; k++)
                {
                    float x0 = (open + k * 1.7f) * M + (1 - a) * 34, wide = (k == 0 ? 1.7f : 3.6f - open - 1.7f + 0.6f) * M;
                    var box = new Rect2(s > 0 ? X + x0 : X - x0 - wide, G - z1 * M, wide - 1, (z1 - z0) * M - 1);
                    DrawRect(box, new Color(Stone.Lightened(((int)(z0 * 7) + k * 3) % 5 * 0.03f), a)); DrawRect(box, new Color(Ink, 0.7f * a), false, 1.6f);
                }
        }
        for (int r = 0; r < 4; r++) Course(0.5f + r * 0.3f, r, r + 1, Half);
        for (int r = 0; r < 11; r++) Course(2.4f + r * 0.75f, Low + r * Row, Low + (r + 1) * Row, Half - Step * (r + 1));
        float top = Part(S(11), S(11.8f)); var lid = new Rect2(X - 2.2f * M, G - 12.31f * M - 19, 4.4f * M, 18); DrawRect(lid, new Color(Stone, top)); DrawRect(lid, new Color(Ink, 0.7f * top), false, 1.6f);
        Man(S(1.6f), new Vector2(X, G - 2), M, Ink);
        Say(S(3.4f), new Vector2(412, G - 5.6f * M), "15 cm", 25, Red, HorizontalAlignment.Center, 110); Say(S(3.7f), new Vector2(412, G - 5.6f * M + 24), "à chaque rang", 16, Red, HorizontalAlignment.Center, 116);
        Line(S(11), S(12), Blue, 3, new Vector2(360, G), new Vector2(360, G - 12.31f * M)); foreach (float z in new[] { 0f, 12.31f }) Line(S(11), S(11.6f), Blue, 3, new Vector2(352, G - z * M), new Vector2(368, G - z * M));
        Say(S(11.6f), new Vector2(414, G - 9.6f * M), "12,30 m", 25, Blue, HorizontalAlignment.Center, 110);
    }

    /// <summary>La deuxième salle et la chambre du roi, le nord à droite, à l'échelle.</summary>
    private void HighDoor()
    {
        Title("Où est la suite ?");
        const float G = 388, M = 19.6f;
        Vector2 On(float south, float up) => new(362 - south * M, G - up * M);
        Fill(0, S(0.8f), Rust, new(16, 66), new(Wide - 16, 66), new(Wide - 16, G + 14), new(16, G + 14));
        for (int r = 0; r < 17; r++) Line(0, S(0.8f), new Color(Ink, 0.20f), 1.4f, new Vector2(16, G - r * M), new Vector2(Wide - 16, G - r * M));
        Line(0, S(1), Ink, 3, new(16, 66), new(Wide - 16, 66), new(Wide - 16, G + 14), new(16, G + 14), new(16, 66));
        Fill(S(0.4f), S(1.2f), Hollow_, On(0, 0), On(8.4f, 0), On(8.4f, 12.3f), On(0, 12.3f));
        Fill(S(0.4f), S(1.2f), Hollow_, new(Wide - 16, G - 1.3f * M), On(0.1f, 1.3f), On(0.1f, 0), new(Wide - 16, G));
        for (int k = 0; k < 11; k++) Line(S(1), S(1.6f), new Color(Stone, 0.35f), 1.6f, On(0, 4 + k * 0.755f), On(8.4f, 4 + k * 0.755f));
        Man(S(1.4f), On(1.6f, 0), M, Pale);
        if (_t > S(2.4f) && _t < S(7)) Say(S(2.6f), On(4.2f, 2.2f), "un mur ?", 22, new Color("ffd98a"), HorizontalAlignment.Center, 150);
        // La porte, puis ce qu'il y a derrière.
        Fill(S(6.6f), S(7.4f), new Color("f2b84b"), On(8.4f, 7.6f), On(9.1f, 7.6f), On(9.1f, 8.9f), On(8.4f, 8.9f));
        Line(S(7), S(8), new Color("ffd98a"), 3, On(7.7f, 0), On(7.7f, 7.6f));
        foreach (float z in new[] { 0.05f, 7.6f }) Line(S(7), S(7.6f), new Color("ffd98a"), 3, On(7.35f, z), On(8.05f, z));
        Say(S(7.6f), On(5.4f, 3.7f), "7,60 m", 25, new Color("ffd98a"), HorizontalAlignment.Center, 110);
        Fill(S(9.4f), S(10.2f), Hollow_, On(9.1f, 7.6f), On(15.4f, 7.6f), On(15.4f, 8.9f), On(9.1f, 8.9f));
        Fill(S(10), S(10.8f), Hollow_, On(15.4f, 7.6f), On(17.6f, 7.6f), On(17.6f, 16), On(16.6f, 16), On(15.4f, 11.6f));
        Say(S(10.6f), On(13.6f, 5.6f), "vers la chambre", 20, Ink, HorizontalAlignment.Center, 190); Say(S(10.8f), On(13.6f, 4.4f), "du roi", 20, Ink, HorizontalAlignment.Center, 190);
        Say(S(3), new Vector2(Wide / 2, 430), "La deuxième salle, vue de côté", 18, Ink, HorizontalAlignment.Center, 440);
    }

    /// <summary>Deux pierres datées, une trentaine de rangs d'écart, quatre ans.</summary>
    private void FourYears()
    {
        Title("Deux dates, quatre ans");
        const float G = 366;
        Line(0, S(0.6f), Ink, 4, new Vector2(14, G), new Vector2(Wide - 14, G));
        for (int r = 0; r < 30; r++)
        {
            float a = Part(S(1.6f + r * 0.2f), S(1.9f + r * 0.2f)), left = 40 + r * 8.6f;
            if (a <= 0) continue;
            var b = new Rect2(left, G - (r + 1) * 8.6f, 316 - left, 7.8f);
            DrawRect(b, new Color(r is 0 or 29 ? Pale : Rust.Lightened(r * 7 % 5 * 0.035f), a)); DrawRect(b, new Color(Ink, 0.5f * a), false, 1.2f);
        }
        Say(S(1), new Vector2(392, G - 14), "15e", 30, Red, HorizontalAlignment.Center, 130); Say(S(1.2f), new Vector2(392, G + 10), "recensement", 17, Red, HorizontalAlignment.Center, 130);
        Line(S(1), S(1.6f), Red, 2.5f, new Vector2(320, G - 5), new Vector2(350, G - 14));
        Line(S(7.6f), S(8.2f), Red, 2.5f, new Vector2(320, G - 29.5f * 8.6f), new Vector2(342, G - 29.5f * 8.6f));
        Say(S(7.8f), new Vector2(400, G - 29.5f * 8.6f - 2), "une date", 21, Red, HorizontalAlignment.Center, 120); Say(S(8), new Vector2(400, G - 29.5f * 8.6f + 20), "quatre ans après", 16, Red, HorizontalAlignment.Center, 130);
        Arrow(S(8.4f), S(9.6f), new Vector2(392, G - 48), new Vector2(392, G - 212), Blue, 5);
        Say(S(9), new Vector2(116, 148), "une trentaine", 23, Blue, HorizontalAlignment.Center, 190); Say(S(9.2f), new Vector2(116, 174), "de rangs", 23, Blue, HorizontalAlignment.Center, 190);
        Say(S(10.6f), new Vector2(Wide / 2, G + 54), "Un bloc toutes les quelques minutes.", 21, Ink, HorizontalAlignment.Center, 450);
    }

    /// <summary>Le pyramidion à côté d'un enfant.</summary>
    private void Capstone()
    {
        Title("La dernière pierre");
        const float G = 330, M = 150;
        Line(0, S(0.6f), Ink, 4, new Vector2(16, G), new Vector2(Wide - 16, G));
        Fill(S(0.4f), S(1.4f), Pale, new(196 - 0.785f * M, G), new(196 + 0.785f * M, G), new(196, G - 1.03f * M));
        Fill(S(0.8f), S(1.8f), new Color(Stone, 0.8f), new(196 + 0.42f * M, G), new(196 + 0.785f * M, G), new(196, G - 1.03f * M));
        Line(S(0.3f), S(2.2f), Ink, 4.5f, new(196 - 0.785f * M, G), new(196, G - 1.03f * M), new(196 + 0.785f * M, G), new(196 - 0.785f * M, G));
        Line(S(1.6f), S(2.2f), Ink, 2.5f, new(196, G - 1.03f * M), new(196 + 0.42f * M, G));
        Man(S(2.6f), new Vector2(376, G - 2), M * 0.72f, Brick.Darkened(0.25f));
        Say(S(3), new Vector2(376, G - 1.32f * M), "un enfant", 20, Ink, HorizontalAlignment.Center, 130);
        Line(S(4.4f), S(5.2f), Red, 3, new Vector2(56, G), new Vector2(56, G - 1.03f * M)); foreach (float z in new[] { 0f, 1.03f }) Line(S(4.4f), S(4.8f), Red, 3, new Vector2(48, G - z * M), new Vector2(64, G - z * M));
        Say(S(4.8f), new Vector2(66, G - 1.03f * M - 16), "1 mètre", 22, Red, HorizontalAlignment.Center, 110);
        Line(S(5.4f), S(6), Red, 3, new Vector2(196 - 0.785f * M, G + 18), new Vector2(196 + 0.785f * M, G + 18));
        Say(S(5.6f), new Vector2(196, G + 46), "1,57 mètre", 22, Red, HorizontalAlignment.Center, 200);
        Say(S(7), new Vector2(Wide / 2, G + 88), "Posée à 105 mètres du sol.", 23, Blue, HorizontalAlignment.Center, 440);
    }

    /// <summary>Les restes trouvés en 1950 : ce que l'on sait, ce que l'on ignore.</summary>
    private void Remains()
    {
        Title("Est-ce le roi ?");
        const float G = 262;
        var on = RedSection(G, 1.72f, 235, 0.2f);
        float a = Part(S(3.6f), S(4.6f)); var at = on(13.3f, 12);
        if (a > 0) for (int g = 0; g < 6; g++) DrawCircle(at, (30 - g * 4) * (1 + 0.05f * MathF.Sin(_t * _pace * 2)), new Color(0.98f, 0.78f, 0.30f, 0.15f * a), true, -1, true);
        Line(S(4), S(4.8f), Red, 3, at + new Vector2(-12, -8), new Vector2(132, 124)); Say(S(4.4f), new Vector2(96, 108), "?", 62, Red, HorizontalAlignment.Center, 80);
        Say(S(5), new Vector2(Wide / 2, G + 40), "Un homme, plus tout jeune", 23, Ink, HorizontalAlignment.Center, 450);
        Say(S(7.6f), new Vector2(Wide / 2, G + 70), "des traces de momie", 21, Ink, HorizontalAlignment.Center, 450);
        Line(S(9), S(9.8f), new Color(Ink, 0.5f), 2, new Vector2(110, G + 88), new Vector2(Wide - 110, G + 88));
        Say(S(9.4f), new Vector2(Wide / 2, G + 118), "Snéfrou ? Ou quelqu'un enterré ici bien plus tard ?", 18, Red, HorizontalAlignment.Center, 460);
        Say(S(12.4f), new Vector2(Wide / 2, G + 148), "Leur âge n'a, semble-t-il, jamais été mesuré.", 18, Ink, HorizontalAlignment.Center, 460);
    }

    /// <summary>La frise des recensements lus sur les pierres, et les deux façons de compter.</summary>
    private void DateLine()
    {
        Title("Les dates lues sur les pierres");
        const float Y = 178, X0 = 46, D = 42;
        Line(0, S(1), Ink, 4, new Vector2(24, Y), new Vector2(Wide - 24, Y));
        for (int k = 0; k < 10; k++)
        {
            float x = X0 + k * D, from = 3 + k * 0.5f, a = Part(S(from), S(from + 0.5f));
            Line(S(0.6f), S(1), Ink, 2.5f, new Vector2(x, Y - 7), new Vector2(x, Y + 7));
            Say(S(0.8f), new Vector2(x, Y + 32), $"{15 + k}e", 17, Ink, HorizontalAlignment.Center, 46);
            if (a <= 0) continue;
            var b = new Rect2(x - 17, Y - 46 - (1 - a) * 12, 34, 26); DrawRect(b, new Color(Pale, a)); DrawRect(b, new Color(Ink, a), false, 2);
            Glyphs(S(from + 0.2f), b.Position + new Vector2(k % 2 == 0 ? 10 : 6, 22), k % 2 == 0 ? "𓆳" : "𓊗", 24, Red);
        }
        Say(S(1.4f), new Vector2(Wide / 2, Y + 60), "recensements du bétail (dessin de principe)", 15, Ink, HorizontalAlignment.Center, 450);
        void Count(float from, float y, string who, string years, float part, Color ink)
        {
            float w = Part(S(from), S(from + 1.4f)) * 250 * part;
            if (w > 0) { DrawRect(new Rect2(184, y - 22, w, 28), new Color(ink, 0.55f)); DrawRect(new Rect2(184, y - 22, w, 28), Ink, false, 2); }
            Say(S(from), new Vector2(26, y), who, 21, ink, HorizontalAlignment.Left, 160);
            Say(S(from + 1.2f), new Vector2(196, y - 1), years, 20, Ink, HorizontalAlignment.Left, 240);
        }
        Count(10, 306, "Stadelmann", "17 ans", 1, Red); Count(12.6f, 356, "d'autres", "10 ou 11 ans", 10.5f / 17, Blue);
        Say(S(13.6f), new Vector2(Wide / 2, 404), "Tout dépend d'une question : comptait-on", 18, Ink, HorizontalAlignment.Center, 460);
        Say(S(13.8f), new Vector2(Wide / 2, 426), "les bœufs chaque année, ou une année sur deux ?", 18, Ink, HorizontalAlignment.Center, 460);
    }
}
