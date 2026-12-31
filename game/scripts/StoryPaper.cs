using Godot;
using Imhotep.Simulation.Story;

namespace Imhotep.Game;

/// <summary>Le papyrus d'Imhotep : à droite de la scène, il dessine à l'encre ce qu'il explique, au rythme de sa voix.</summary>
public partial class StoryPaper : Control
{
    public required StoryBook Book { get; init; }
    /// <summary>De 0 (rangé) à 1 (déroulé).</summary>
    public float Shown { get; private set; }

    private const float Wide = 470, High = 440;
    private static readonly Color Ink = new("3a2212"), Red = new("a8321c"), Blue = new("2f6d86"), Stone = new("d9c196"), Brick = new("b07a4c");
    private static readonly FontFile Signs = GD.Load<FontFile>("res://fonts/NotoSansEgyptianHieroglyphs-Regular.ttf");
    private static readonly Dictionary<string, Texture2D> Pictures = new();
    private StoryBook.Step? _step;
    private string _id = "";
    private float _t;
    /// <summary>Secondes que représente une unité de _t : S(5) est l'instant « cinq secondes après l'ouverture du croquis ».</summary>
    private float _pace = 8;
    private float S(float seconds) => seconds / _pace;

    public override void _Ready()
    {
        (AnchorLeft, AnchorRight) = (1, 1);
        (OffsetLeft, OffsetRight, OffsetTop, OffsetBottom) = (-Wide - 26, -26, 92, 92 + High);
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        PivotOffset = new Vector2(Wide, 0);
        Visible = false;
    }

    public void Set(StoryBook.Step step) => _step = step;

    public void Tell(float part, float dt)
    {
        var now = _step?.Sketches.FirstOrDefault(s => (!s.Id.StartsWith("photo:") || StoryPhotos.Find(s.Id["photo:".Length..]) != null) && part >= s.From && part < s.To - 0.02f);
        if (now != null && now.Id != _id && Shown < 0.05f) _id = now.Id;
        bool open = now != null && now.Id == _id;
        Shown = Mathf.MoveToward(Shown, open ? 1 : 0, dt * 2.2f);
        if (now != null && now.Id == _id)
        {
            _pace = Math.Max(1, Math.Min(8, (now.To - now.From) * _step!.Seconds * 0.75f));
            _t = (part - now.From) * _step.Seconds / _pace;
        }
        Visible = Shown > 0.01f;
        float u = Shown * Shown * (3 - 2 * Shown);
        Scale = new Vector2(u, 1);
        Modulate = new Color(1, 1, 1, Math.Min(1, Shown * 2));
        if (Visible) QueueRedraw();
    }

    // ------------------------------------------------------------------ encre

    private float Part(float from, float to) => Mathf.Clamp((_t - from) / (to - from), 0, 1);

    private void Line(float from, float to, Color ink, float wide, params Vector2[] points)
    {
        float part = Part(from, to);
        if (part <= 0) return;
        float all = 0;
        for (int k = 1; k < points.Length; k++) all += points[k].DistanceTo(points[k - 1]);
        float left = all * part;
        var line = new List<Vector2> { points[0] };
        for (int k = 1; k < points.Length && left > 0; k++)
        {
            float d = points[k].DistanceTo(points[k - 1]);
            line.Add(left >= d ? points[k] : points[k - 1].Lerp(points[k], left / Math.Max(d, 1e-3f)));
            left -= d;
        }
        if (line.Count > 1) DrawPolyline(line.ToArray(), ink, wide, true);
    }

    private void Fill(float from, float to, Color ink, params Vector2[] points) { if (Part(from, to) is > 0 and var a) DrawColoredPolygon(points, new Color(ink, ink.A * a)); }

    private void Say(float from, Vector2 at, string text, int size, Color ink, HorizontalAlignment align = HorizontalAlignment.Center, float wide = 220)
    {
        float a = Part(from, from + 0.12f);
        if (a <= 0) return;
        var p = align == HorizontalAlignment.Center ? at - new Vector2(wide / 2, 0) : align == HorizontalAlignment.Right ? at - new Vector2(wide, 0) : at;
        DrawString(KnowledgeTheme.BoldFont, p, text, align, wide, size, new Color(ink, a));
    }

    private void Glyphs(float from, Vector2 at, string text, int size, Color ink)
    {
        float a = Part(from, from + 0.2f);
        if (a > 0) DrawString(Signs, at, text, HorizontalAlignment.Left, -1, size, new Color(ink, a));
    }

    private void Picture(float from, string path, Rect2 box, float alpha = 1)
    {
        float a = Part(from, from + 0.15f) * alpha;
        if (a <= 0) return;
        if (!Pictures.TryGetValue(path, out var t)) Pictures[path] = t = GD.Load<Texture2D>(path);
        var size = t.GetSize();
        float k = Math.Min(box.Size.X / size.X, box.Size.Y / size.Y);
        DrawTextureRect(t, new Rect2(box.Position + (box.Size - size * k) / 2, size * k), false, new Color(1, 1, 1, a));
    }

    private void Arrow(float from, float to, Vector2 a, Vector2 b, Color ink, float wide = 4)
    {
        Line(from, to, ink, wide, a, b);
        if (Part(from, to) < 1) return;
        Vector2 d = (b - a).Normalized(), n = new(-d.Y, d.X);
        DrawColoredPolygon(new[] { b + d * 10, b - d * 6 + n * 8, b - d * 6 - n * 8 }, ink);
    }

    public override void _Draw()
    {
        var all = new Rect2(0, 0, Wide, High);
        DrawStyleBox(new StyleBoxFlat { BgColor = new Color("ecd9b0"), BorderColor = new Color("a98549"), BorderWidthLeft = 2, BorderWidthRight = 2, BorderWidthTop = 2, BorderWidthBottom = 2, CornerRadiusTopLeft = 6, CornerRadiusTopRight = 6, CornerRadiusBottomLeft = 6, CornerRadiusBottomRight = 6, ShadowColor = new Color(0, 0, 0, 0.45f), ShadowSize = 16 }, all);
        // Fibres croisées du papyrus, bords assombris.
        for (int k = 0; k < 74; k++) DrawLine(new Vector2(3, 3 + k * 5.9f), new Vector2(Wide - 3, 3 + k * 5.9f + (k * 37 % 5 - 2)), new Color(0.52f, 0.38f, 0.17f, 0.05f + (k * 53 % 7) * 0.008f), 1.4f);
        for (int k = 0; k < 60; k++) DrawLine(new Vector2(4 + k * 7.8f, 3), new Vector2(4 + k * 7.8f + (k * 29 % 5 - 2), High - 3), new Color(1, 0.97f, 0.85f, 0.05f + (k * 31 % 5) * 0.012f), 1.4f);
        for (int k = 0; k < 12; k++) DrawRect(new Rect2(k, k, Wide - 2 * k, High - 2 * k), new Color(0.42f, 0.26f, 0.09f, 0.035f), false, 2);
        switch (_id)
        {
            case "noms": Names(); break;
            case "mastaba": Mastaba(); break;
            case "brique": BrickOrStone(); break;
            case "outils": Tools(); break;
            case "poids": Weight(); break;
            case "nil": Nile(); break;
            case "projets": Plans(); break;
            case "regle": Ruler(); break;
            case "nom_khephren": KhafreName(); break;
            case "plus_haut": HigherGround(); break;
            case "sol_penche": LeaningGround(); break;
            case "trois_quatre_cinq": ThreeFourFive(); break;
            case "quatre_aretes": FourEdges(); break;
            case "granit": HardStone(); break;
            case "deux_portes": TwoDoors(); break;
            case "lion": LionInQuarry(); break;
            case "tourne": Twist(); break;
            case "route_pierre": StoneRoad(); break;
            case "cinq_parties": FiveParts(); break;
            case "pleine": SolidMountain(); break;
            case "decalee": OffCentre(); break;
            case "rayons": Rays(); break;
            case "noms_kheops": KheopsNames(); break;
            case "heritage": Heritage(); break;
            case "nombre": Number(); break;
            case "etoiles": Stars(); break;
            case "vide": Hollow(); break;
            case "merer": Merer(); break;
            case "levier": Lever(); break;
            case "tunnel": Tunnel(); break;
            case "muons": Muons(); break;
            case "hauteurs": Heights(); break;
            case "noms_snefrou": SnefrouNames(); break;
            case "lisse": Smooth(); break;
            case "pentes": Slopes(); break;
            case "sol": Soil(); break;
            case "encorbellement": Corbel(); break;
            case "cedre": Cedar(); break;
            case "joint": Joint(); break;
            case "coude": Bend(); break;
            case "lits": Beds(); break;
            case "satellite": Sister(); break;
            case "rouge": RedSlope(); break;
            case "herses": Slabs(); break;
            case "domaines": Estates(); break;
            case "plaques": Plates(); break;
            case "nom_rouge": RedName(); break;
            case "lecons": Lessons(); break;
            case "large": Wider(); break;
            case "deux_chantiers": TwoSites(); break;
            case "trois_salles": ThreeRooms(); break;
            case "date": Dated(); break;
            case "lits_plats": FlatBeds(); break;
            case "onze_rangs": ElevenRows(); break;
            case "porte_perchee": HighDoor(); break;
            case "quatre_ans": FourYears(); break;
            case "pyramidion": Capstone(); break;
            case "restes": Remains(); break;
            case "dates": DateLine(); break;
            case var id when id.StartsWith("photo:"): Portrait(id["photo:".Length..]); break;
        }
    }

    /// <summary>Portrait ou photographie d'archives, sa légende et sa source.</summary>
    private void Portrait(string id)
    {
        if (StoryPhotos.Find(id) is not { } photo) return;
        StoryPhotos.Print(this, photo, new Rect2(60, 34, Wide - 120, 300), Part(0, 0.15f), new Vector2(0.5f, 0.4f), 1, 0.7f);
        DrawMultilineString(KnowledgeTheme.BoldFont, new Vector2(30, 376), $"{photo.Caption}, {photo.Year}", HorizontalAlignment.Center, Wide - 60, 19, 2, new Color(Ink, Part(0.1f, 0.25f)));
        DrawString(KnowledgeTheme.BodyFont, new Vector2(20, High - 12), photo.Credit, HorizontalAlignment.Center, Wide - 40, 13, new Color(Ink, 0.75f));
    }

    private void Title(string text) => Say(0, new Vector2(Wide / 2, 44), text, 27, new Color("6b3f14"), HorizontalAlignment.Center, Wide - 20);

    private void Names()
    {
        Title("Un roi, deux noms");
        Picture(0.05f, "res://assets/recit/djeser/carnet/djeser.webp", new Rect2(14, 78, 200, 320));
        // Le premier nom s'écrit dans une façade de palais, sous le faucon.
        Line(0.25f, 0.5f, Ink, 4, new Vector2(262, 80), new Vector2(262, 246), new Vector2(414, 246), new Vector2(414, 80), new Vector2(262, 80));
        Line(0.45f, 0.55f, Ink, 3, new Vector2(262, 200), new Vector2(414, 200));
        for (int k = 1; k < 10; k++) Line(0.5f, 0.6f, Ink, 2.5f, new Vector2(262 + k * 15.2f, 200), new Vector2(262 + k * 15.2f, 246));
        Glyphs(0.35f, new Vector2(288, 134), "𓊹𓂋", 50, Ink);
        Glyphs(0.4f, new Vector2(294, 188), "𓄡𓏏", 42, Ink);
        Say(0.5f, new Vector2(338, 276), "Netjérikhet", 26, Red);
        Say(0.55f, new Vector2(338, 298), "de son vivant", 18, Ink);
        Glyphs(0.75f, new Vector2(262, 352), "𓂦𓊃𓂋", 36, Ink);
        Say(0.85f, new Vector2(338, 392), "Djéser", 26, Red);
        Say(0.9f, new Vector2(338, 414), "le nom donné plus tard", 18, Ink);
    }

    private void Courses(float from, float x0, float x1, float y0, float y1, float slope, int rows, Color tone, float wear = 0)
    {
        for (int r = 0; r < rows; r++)
        {
            float a = Part(from + r * 0.25f / rows, from + 0.1f + r * 0.25f / rows);
            if (a <= 0) continue;
            float h = (y1 - y0) / rows, y = y1 - (r + 1) * h, inset = slope * (r + 0.5f) * h;
            float left = x0 + inset + wear * (r * 7 % 5) * r * 0.6f, right = x1 - inset - wear * (r * 11 % 6) * r * 0.6f;
            for (float x = left - (r % 2) * 14; x < right; x += 28)
            {
                float p = Math.Max(left, x), q = Math.Min(right, x + 27);
                if (q - p < 3) continue;
                DrawRect(new Rect2(p, y, q - p, h - 1.2f), new Color(tone.Lightened((r * 5 + (int)x * 3) % 7 * 0.02f), a));
                DrawRect(new Rect2(p, y, q - p, h - 1.2f), new Color(Ink, a * 0.55f), false, 1.2f);
            }
        }
    }

    private void Mastaba()
    {
        Title("La tombe d'un roi, avant Djéser");
        const float G = 220;
        Courses(0.05f, 90, 380, 120, G, 0.16f, 9, Brick, Part(0.75f, 1) * 2.2f);
        Line(0, 0.2f, Ink, 4, new Vector2(20, G), new Vector2(Wide - 20, G));
        Line(0.3f, 0.5f, Ink, 3.5f, new Vector2(222, G), new Vector2(222, 316), new Vector2(170, 316), new Vector2(170, 384), new Vector2(300, 384), new Vector2(300, 316), new Vector2(248, 316), new Vector2(248, G));
        Fill(0.45f, 0.55f, new Color(Ink, 0.22f), new Vector2(170, 316), new Vector2(300, 316), new Vector2(300, 384), new Vector2(170, 384));
        Fill(0.5f, 0.6f, Red, new Vector2(196, 358), new Vector2(274, 358), new Vector2(274, 378), new Vector2(196, 378));
        Say(0.52f, new Vector2(316, 356), "le caveau", 21, Ink, HorizontalAlignment.Left);
        Say(0.35f, new Vector2(262, 276), "le puits", 21, Ink, HorizontalAlignment.Left);
        Say(0.3f, new Vector2(Wide / 2, 104), "massif de brique crue", 21, Red);
        // Le vent et la pluie.
        for (int k = 0; k < 3; k++) Line(0.72f + k * 0.05f, 0.9f + k * 0.05f, Blue, 3, new Vector2(22, 136 + k * 22), new Vector2(48, 128 + k * 22), new Vector2(66, 140 + k * 22), new Vector2(94, 130 + k * 22));
        for (int k = 0; k < 7; k++) Line(0.8f, 0.95f, Blue, 2.5f, new Vector2(398 + k % 4 * 14, 84 + k * 14), new Vector2(392 + k % 4 * 14, 100 + k * 14));
    }

    private void BrickOrStone()
    {
        Title("De la brique à la pierre");
        Picture(0.05f, "res://assets/recit/djeser/croquis/briques.webp", new Rect2(24, 80, 180, 170));
        Picture(0.4f, "res://assets/recit/djeser/croquis/bloc.webp", new Rect2(266, 80, 180, 170));
        Arrow(0.3f, 0.45f, new Vector2(208, 170), new Vector2(252, 170), Red, 5);
        Say(0.1f, new Vector2(114, 284), "La brique crue", 24, Red);
        Say(0.15f, new Vector2(114, 312), "terre, paille et soleil", 19, Ink);
        Say(0.2f, new Vector2(114, 336), "le vent et la pluie l'usent", 19, Ink);
        Say(0.45f, new Vector2(356, 284), "Le calcaire", 24, Red);
        Say(0.5f, new Vector2(356, 312), "taillé dans la roche", 19, Ink);
        Say(0.55f, new Vector2(356, 336), "il dure des millénaires", 19, Ink);
        Line(0.75f, 0.9f, Ink, 2, new Vector2(60, 366), new Vector2(Wide - 60, 366));
        Say(0.8f, new Vector2(Wide / 2, 400), "Tout un monument en pierre ?", 25, Ink, HorizontalAlignment.Center, Wide - 20);
    }

    private void Tools()
    {
        Title("Les outils du chantier");
        (string, string, string)[] all = { ("carnet/ciseau", "Ciseau de cuivre", "à raffûter sans cesse"), ("croquis/maillet", "Maillet de bois", "pour frapper le ciseau"), ("croquis/dolerite", "Boule de dolérite", "pour écraser le granit"), ("croquis/bloc", "Petit bloc", "une équipe le manie") };
        for (int k = 0; k < 4; k++)
        {
            float x = k % 2 * 222 + 18, y = k / 2 * 176 + 56, t = 0.06f + k * 0.17f;
            Picture(t, $"res://assets/recit/djeser/{all[k].Item1}.webp", new Rect2(x + 30, y, 150, 112));
            Say(t + 0.05f, new Vector2(x + 106, y + 136), all[k].Item2, 22, Red);
            Say(t + 0.08f, new Vector2(x + 106, y + 157), all[k].Item3, 18, Ink);
        }
        Say(0.78f, new Vector2(Wide / 2, 424), "Ni fer, ni poulie", 22, Ink);
    }

    /// <summary>Une tranche de maçonnerie : lits de pierre à plat, ou penchés vers le cœur.</summary>
    private void Slice(float from, Vector2 foot, float wide, float high, float tilt, float lean, Color tone, float bulge = 0)
    {
        const int Rows = 9;
        float h = high / Rows;
        for (int r = 0; r < Rows; r++)
        {
            float a = Part(from + r * 0.02f, from + 0.08f + r * 0.02f);
            if (a <= 0) continue;
            float x = foot.X + lean * r * h + bulge * MathF.Sin((r + 0.5f) / Rows * MathF.PI), y = foot.Y - r * h;
            Vector2 A = new(x, y), B = new(x + wide, y + tilt * wide), up = new(lean * h, -h + 1.5f);
            DrawColoredPolygon(new[] { A, B, B + up, A + up }, new Color(tone.Lightened(r * 7 % 5 * 0.03f), a));
            DrawPolyline(new[] { A, B, B + up, A + up, A }, new Color(Ink, a * 0.7f), 1.4f, true);
            var mid = A.Lerp(B, r % 2 == 0 ? 0.42f : 0.66f);
            DrawLine(mid, mid + up, new Color(Ink, a * 0.6f), 1.3f, true);
        }
    }

    private void Weight()
    {
        Title("Comment tenir si haut ?");
        const float G = 330;
        // À gauche : lits à plat, le mur se ventre et s'ouvre. À droite : lits penchés, chaque tranche s'appuie sur la suivante.
        float push = Part(0.28f, 0.5f) * 13;
        for (int k = 2; k >= 0; k--) Slice(0.04f + k * 0.05f, new Vector2(48 + k * 47, G), 45, 128 + k * 44, 0, 0, Stone, -push * (3 - k));
        Line(0, 0.1f, Ink, 4, new Vector2(12, G + 2), new Vector2(218, G + 2));
        Arrow(0.3f, 0.42f, new Vector2(48, 262), new Vector2(16, 262), Red, 5);
        Say(0.36f, new Vector2(114, G + 34), "Lits à plat", 23, Red);
        Say(0.4f, new Vector2(114, G + 60), "le poids pousse dehors", 18, Ink);

        for (int k = 2; k >= 0; k--) Slice(0.5f + (2 - k) * 0.07f, new Vector2(262 + k * 48, G - 12), 46, 116 + k * 42, 0.27f, 0.27f, Stone.Lightened(0.12f));
        Line(0.48f, 0.56f, Ink, 4, new Vector2(246, G + 2), new Vector2(Wide - 14, G + 2));
        Arrow(0.72f, 0.84f, new Vector2(276, 206), new Vector2(326, 219), Blue, 5);
        Say(0.76f, new Vector2(354, G + 34), "Lits penchés", 23, Blue);
        Say(0.8f, new Vector2(354, G + 60), "tout s'appuie sur le cœur", 18, Ink);
    }

    private static Vector2[]? _river;

    private void Nile()
    {
        Title("Le chemin des pierres");
        // La carte du jeu, réduite à la vallée : Saqqarah, Tourah et Assouan y ont leur vraie place.
        const string Map = "res://assets/carte/carte_papyrus.png";
        if (!Pictures.TryGetValue(Map, out var map)) Pictures[Map] = map = GD.Load<Texture2D>(Map);
        var box = new Rect2(18, 60, Wide - 36, High - 78);
        var (saq, tur, asw) = StoryMap.Quarries;
        var from = new Rect2(saq.X - 600, saq.Y - 75, 1390, 1390 * box.Size.Y / box.Size.X);
        float zoom = box.Size.X / from.Size.X;
        from.Position = new Vector2(from.Position.X, Math.Min(from.Position.Y, 1800 - from.Size.Y));
        DrawTextureRectRegion(map, box, from);
        DrawRect(box, new Color(Ink, 0.6f), false, 2);
        Vector2 On(Vector2 p) => box.Position + (p - from.Position) * zoom;
        _river ??= StoryMap.River;
        var route = _river.Select(On).ToArray();
        Line(0.55f, 0.95f, Red, 4, route);
        void Dot(float t, Vector2 p, string name, string what, HorizontalAlignment side)
        {
            if (Part(t, t + 0.05f) <= 0) return;
            DrawCircle(On(p), 8, KnowledgeTheme.PapyrusLight, true, -1, true);
            DrawCircle(On(p), 5.5f, Red, true, -1, true);
            var at = On(p) + new Vector2(side == HorizontalAlignment.Left ? 16 : -16, 0);
            DrawRect(side == HorizontalAlignment.Left ? new Rect2(at.X - 5, at.Y - 20, 178, 46) : new Rect2(at.X - 173, at.Y - 20, 178, 46), new Color(0.95f, 0.88f, 0.71f, 0.85f * Part(t, t + 0.1f)));
            Say(t, at + new Vector2(0, -2), name, 22, Red, side, 168);
            Say(t + 0.03f, at + new Vector2(0, 19), what, 17, Ink, side, 168);
        }
        Dot(0.1f, saq, "Saqqarah", "calcaire ordinaire", HorizontalAlignment.Right);
        Dot(0.3f, tur, "Tourah", "calcaire fin, blanc", HorizontalAlignment.Left);
        Dot(0.5f, asw, "Assouan", "granit rose", HorizontalAlignment.Right);
        Say(0.8f, On(asw.Lerp(saq, 0.5f)) + new Vector2(96, 0), "plus de 800 km", 20, Red);
    }

    private void Plans()
    {
        Title("Le projet grandit");
        const float G = 370, M = 4.4f, X = 235;
        Line(0, 0.1f, Ink, 4, new Vector2(16, G), new Vector2(Wide - 16, G));
        Vector2[] Steps(float width, params float[] tops)
        {
            var left = new List<Vector2>();
            float half = width / 2, before = 0;
            foreach (float top in tops) { left.Add(new Vector2(X - half * 3.05f, G - before * M)); half -= (top - before) * 0.2f; left.Add(new Vector2(X - half * 3.05f, G - top * M)); before = top; half -= 5.2f; }
            return left.Concat(left.AsEnumerable().Reverse().Select(p => new Vector2(2 * X - p.X, p.Y))).ToArray();
        }
        Fill(0.05f, 0.2f, Stone, Steps(71, 8.4f));
        Line(0.02f, 0.2f, Ink, 3, Steps(71, 8.4f));
        Say(0.18f, new Vector2(X, G - 12), "le mastaba", 21, Ink);
        Line(0.5f, 0.95f, Red, 3.5f, Steps(98, 11, 21.5f, 32, 42));
        Say(0.95f, new Vector2(X, G - 130), "quatre gradins", 23, Red);
        Arrow(0.85f, 0.95f, new Vector2(428, G), new Vector2(428, G - 42 * M + 12), Ink, 2.5f);
        Say(0.95f, new Vector2(424, G - 104), "42 m", 21, Ink, HorizontalAlignment.Right, 80);
        Say(0.3f, new Vector2(Wide / 2, 74), "« un escalier vers le ciel ? »", 21, Blue, HorizontalAlignment.Center, Wide - 20);
        Say(0.6f, new Vector2(X, G + 34), "On enveloppe, on ne détruit rien", 21, Ink, HorizontalAlignment.Center, Wide - 20);
    }

    private void Ruler()
    {
        Title("Dresser une pierre bien plate");
        const float Y = 230;
        float slide = Part(0.12f, 0.5f), cut = Part(0.62f, 0.82f);
        var top = new List<Vector2>();
        float Bump(float x) => 15 * Mathf.Exp(-Mathf.Pow((x - 150) / 26, 2)) + 12 * Mathf.Exp(-Mathf.Pow((x - 318) / 22, 2));
        for (int k = 0; k <= 60; k++) { float x = 50 + k * 6.2f; top.Add(new Vector2(x, Y - Bump(x) * (1 - cut) + (k * 13 % 3) * 0.8f)); }
        var face = top.Concat(new[] { new Vector2(422, 350), new Vector2(50, 350) }).ToArray();
        DrawColoredPolygon(face, Stone.Lightened(0.15f));
        DrawPolyline(face.Append(face[0]).ToArray(), Ink, 3, true);
        // La règle glisse ; l'enduit rouge reste sur les bosses.
        foreach (float b in new[] { 150f, 318f })
            if (slide * 400 > b - 80 && cut < 1) DrawPolyline(top.Where(p => Math.Abs(p.X - b) < 20).ToArray(), new Color(Red, 1 - cut), 7, true);
        float rx = 40 + slide * 60, ry = Y - 32 + cut * 14;
        DrawRect(new Rect2(rx, ry, 300, 17), new Color("9a6b3a"));
        DrawRect(new Rect2(rx, ry + 12, 300, 5), Red);
        DrawRect(new Rect2(rx, ry, 300, 17), Ink, false, 2);
        Say(0.1f, new Vector2(rx + 150, ry - 14), "règle enduite de rouge", 21, Ink);
        Say(0.45f, new Vector2(236, 290), "le rouge reste sur les bosses", 21, Red, HorizontalAlignment.Center, 380);
        Say(0.65f, new Vector2(236, 320), "le ciseau les enlève", 21, Ink, HorizontalAlignment.Center, 380);
        if (Part(0.55f, 0.6f) > 0 && cut < 1) Picture(0.55f, "res://assets/recit/djeser/carnet/ciseau.webp", new Rect2(120 + cut * 170, 128 + Mathf.Sin(_t * 90) * 4, 64, 64));
        Say(0.85f, new Vector2(236, 396), "Et l'on recommence, jusqu'à ce que rien ne marque.", 18, Ink, HorizontalAlignment.Center, Wide - 20);
    }
}
