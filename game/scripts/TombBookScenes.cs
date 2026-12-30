using Godot;
using Imhotep.Simulation.Excavation;
using Imhotep.Simulation.Knowledge;

namespace Imhotep.Game;

/// <summary>Les dix scènes du livre, une par tombe royale (RoyalBook.Scenes).</summary>
public static class BookScenes
{
    public static BookStage Of(string kind) => kind switch
    {
        "descente" => new DescentScene(),
        "douze_heures" => new NightHoursScene(),
        "cachette" => new CacheScene(),
        "visages" => new FacesScene(),
        "chapelles" => new ShrinesScene(),
        "relief" => new ReliefScene(),
        "ciel" => new CeilingScene(),
        "crues" => new FloodScene(),
        "collision" => new CollisionScene(),
        "nout" => new NutScene(),
        _ => throw new ArgumentException($"Scène « {kind} » inconnue."),
    };
}

/// <summary>Une tombe vue en coupe, dépliée le long de son axe : de l'entrée à la chambre funéraire.</summary>
public sealed class TombSection
{
    public sealed record Part(TombDefinition.RoomDef Room, float U0, float U1, float Z0, float Z1);

    public readonly List<Part> Parts = new();
    public readonly float Length, Depth;
    private readonly Vector2 _origin;
    private readonly float _kx, _ky, _tall;

    /// <param name="tall">Agrandit la hauteur des salles : à l'échelle vraie, un couloir de deux mètres serait un trait.</param>
    public TombSection(string id, Rect2 area, float maxVertical, float tall)
    {
        var tomb = TombScene.LoadDefinition(id);
        var chain = new List<TombDefinition.RoomDef>();
        for (var r = tomb.Rooms.First(r => r.Type == "chambre_funeraire"); r != null; r = tomb.Rooms.Find(p => p.Id == r.Parent)) chain.Add(r);
        chain.Reverse();
        float u = 0, z = 0;
        foreach (var r in chain) { Parts.Add(new(r, u, u + r.Length, z, z + r.Drop)); u += r.Length; z += r.Drop; }
        (Length, Depth) = (u, z);
        _kx = area.Size.X / Length;
        _ky = Math.Min(area.Size.Y / Math.Max(1, Depth), _kx * maxVertical);
        (_origin, _tall) = (area.Position, tall);
    }

    public Vector2 At(float u, float z) => _origin + new Vector2(u * _kx, z * _ky);
    public Vector2 Floor(float u)
    {
        var p = Parts.Find(p => u <= p.U1) ?? Parts[^1];
        return At(u, Mathf.Lerp(p.Z0, p.Z1, Mathf.Clamp((u - p.U0) / (p.U1 - p.U0), 0, 1)));
    }
    public float High(Part p) => p.Room.Height * _tall;
    /// <summary>Le vide d'une salle, du sol au plafond, jusqu'à une part de sa longueur.</summary>
    public Vector2[] Void(Part p, float from = 0, float to = 1, float low = 0, float high = 1)
    {
        Vector2 a = At(Mathf.Lerp(p.U0, p.U1, from), Mathf.Lerp(p.Z0, p.Z1, from)), b = At(Mathf.Lerp(p.U0, p.U1, to), Mathf.Lerp(p.Z0, p.Z1, to));
        float h = High(p);
        return new[] { a - new Vector2(0, h * low), b - new Vector2(0, h * low) + new Vector2(0.6f, 0), b - new Vector2(0, h * high) + new Vector2(0.6f, 0), a - new Vector2(0, h * high) };
    }
    public Part Of(string room) => Parts.Find(p => p.Room.Id == room) ?? Parts[^1];
}

/// <summary>KV20 : la plus longue et la plus profonde, 210 mètres de couloirs qui tournent dans une roche qui s'effrite.</summary>
public partial class DescentScene : BookStage
{
    private TombSection _cut = null!;
    private float _u, _u0;
    public override string Note => "Coupe dépliée le long de l'axe : la vraie tombe tourne vers la droite, comme une horloge. Hauteur des salles exagérée.";

    protected override void Build() => _cut ??= new TombSection(Book.Id, new Rect2(60, 104, W - 130, 400), 1.25f, 9);
    protected override void Entered() { Build(); _u0 = From == Index ? 0 : _cut.Of(Steps[From].Room).U1; _u = _cut.Of(Now.Room).U1; }

    public override void _Draw()
    {
        DrawPolygon(new Vector2[] { new(0, 0), new(W, 0), new(W, 110), new(0, 110) }, new[] { new Color("7fb3cf"), new Color("7fb3cf"), new Color("f3dfb4"), new Color("f3dfb4") });
        // Calcaire au-dessus, marne friable dessous.
        DrawColoredPolygon(new Vector2[] { new(0, 96), new(120, 84), new(300, 40), new(470, 18), new(640, 30), new(W, 12), new(W, H), new(0, H) }, new Color("cba877"));
        var random = new Random(5);
        for (int k = 0; k < 26; k++)
        {
            float y = 90 + k * 14;
            DrawLine(new Vector2(0, y + 20), new Vector2(W, y), new Color("a98658", 0.35f), 1 + random.Next(3));
        }
        DrawColoredPolygon(new Vector2[] { new(0, 330), new(W, 290), new(W, H), new(0, H) }, new Color("8f8468"));
        for (int k = 0; k < 160; k++)
        {
            var p = new Vector2((float)random.NextDouble() * W, 335 + (float)random.NextDouble() * 225);
            DrawLine(p, p + new Vector2(random.Next(-14, 15), random.Next(4, 12)), new Color("6f654c", 0.7f), 1.5f);
        }
        Say("calcaire", new Vector2(W - 22, 200), 17, new Color("6b4c26"), KnowledgeTheme.ItalicFont, HorizontalAlignment.Right);
        Say("marne, qui s'effrite", new Vector2(420, 540), 17, new Color("3a3424"), KnowledgeTheme.ItalicFont, HorizontalAlignment.Left);

        float go = During(0.2f, 3.2f), lamp = Mathf.Lerp(_u0, _u, go);
        foreach (var p in _cut.Parts) DrawColoredPolygon(_cut.Void(p), new Color("23170e"));
        float reached = Math.Max(lamp, Enumerable.Range(0, Index).Select(k => _cut.Of(Steps[k].Room).U1).DefaultIfEmpty(0).Max());
        foreach (var p in _cut.Parts.Where(p => p.U0 < reached)) DrawColoredPolygon(_cut.Void(p, 0, Mathf.Clamp((reached - p.U0) / (p.U1 - p.U0), 0, 1)), new Color("6a4a2c"));

        var chamber = _cut.Parts[^1];
        if (Seen("deblais"))
        {
            // Les couloirs étaient pleins de déblais durcis par les crues : Carter les vide un à un.
            foreach (var p in _cut.Parts)
            {
                float left = Now.Effect == "deblais" ? 1 - Mathf.Clamp((lamp - p.U0) / (p.U1 - p.U0), 0, 1) : 0;
                if (left > 0.01f) DrawColoredPolygon(_cut.Void(p, 1 - left, 1, 0, 0.7f), new Color("b89a6c"));
            }
        }
        if (Seen("dalles"))
            for (int k = 0; k < 15; k++)
            {
                float show = Now.Effect == "dalles" ? During(3 + k * 0.12f, 3.4f + k * 0.12f) : 1, u = Mathf.Lerp(chamber.U0, chamber.U1, (k + 0.5f) / 15);
                var foot = _cut.Floor(u);
                DrawRect(new Rect2(foot + new Vector2(-1.6f, -_cut.High(chamber) * 0.8f), new Vector2(3.2f, _cut.High(chamber) * 0.45f)), new Color("f3ead2", show));
            }
        if (Now.Effect == "air")
            for (float u = 0; u < lamp; u += 1.2f)
            {
                var c = _cut.Floor(u) - new Vector2(0, 13);
                DrawCircle(c, 1.5f, new Color("8fc4d8"));
                if ((int)(u - Clock * 14) % 14 == 0) DrawCircle(c, 3.4f, Colors.White);
            }
        if (Seen("sarcophages"))
        {
            float drop = Now.Effect == "sarcophages" ? During(3, 4.4f) : 1;
            for (int k = 0; k < 2; k++) DrawRect(new Rect2(_cut.Floor(Mathf.Lerp(chamber.U0, chamber.U1, 0.3f + 0.35f * k)) + new Vector2(-8, -8 - 14 * (1 - drop)), new Vector2(15, 7)), new Color("e0a35c", drop));
        }
        Lamp(_cut.Floor(lamp) - new Vector2(0, 12), 0.75f);

        var part = _cut.Parts.Find(p => lamp <= p.U1) ?? _cut.Parts[^1];
        float depth = Mathf.Lerp(part.Z0, part.Z1, Mathf.Clamp((lamp - part.U0) / (part.U1 - part.U0), 0, 1));
        var box = new Rect2(W - 262, 26, 238, 74);
        DrawRect(box, new Color("140d08", 0.72f));
        // Le plan du jeu suit l'axe ; les totaux affichés sont ceux des relevés, 210 et 97 mètres.
        Say($"{lamp / _cut.Length * 210:0} m parcourus", box.Position + new Vector2(119, 31), 21, KnowledgeTheme.Gold, KnowledgeTheme.TitleFont);
        Say($"{depth / _cut.Depth * 97:0} m sous l'entrée", box.Position + new Vector2(119, 58), 19, KnowledgeTheme.Papyrus);
        if (Now.Effect.Length > 0 && Now.Room == "J2") Chamber(During(2.6f, 3.6f));
    }

    /// <summary>La chambre vue de près, dans une loupe : à l'échelle de la coupe, elle tient dans un ongle.</summary>
    private void Chamber(float show)
    {
        var view = new Rect2(24, 330, 330, 206);
        var spot = _cut.Floor(_cut.Parts[^1].U0);
        DrawLine(view.End - new Vector2(0, 120), spot, new Color(KnowledgeTheme.Gold, 0.6f * show), 2, true);
        DrawRect(view.Grow(4), new Color(KnowledgeTheme.Gold, show));
        DrawRect(view, new Color(new Color("5a452c"), show));
        DrawRect(new Rect2(view.Position + new Vector2(0, 150), new Vector2(view.Size.X, 56)), new Color(new Color("8a7350"), show));
        int slabs = Now.Effect == "dalles" ? (int)(15 * During(3.4f, 7)) : 15;
        if (Walls?.Area("J2", "g") is { } wall)
            for (int k = 0; k < slabs; k++)
                DrawTextureRectRegion(Walls.Sheet(true), new Rect2(view.Position + new Vector2(9 + k * 21, 34), new Vector2(19, 118)), new Rect2(wall.Position + new Vector2(wall.Size.X * k / 15, 40), new Vector2(wall.Size.X / 15, wall.Size.Y - 60)), new Color(1, 1, 1, show));
        for (int k = 0; k < 3; k++) DrawRect(new Rect2(view.Position + new Vector2(62 + k * 94, 6), new Vector2(18, 158)), new Color(new Color("a58a60"), show));
        if (Seen("sarcophages") && Picture("sarcophage_paupiere") is { } stone)
            for (int k = 0; k < 2; k++) Put(stone, view.Position + new Vector2(108 + k * 112, 160), new Vector2(84, 74), show);
        Lamp(view.Position + new Vector2(300, 172), 1.1f);
    }
}

/// <summary>KV34 : les douze heures de la nuit de l'Amdouat, en silhouettes cursives comme sur les murs de la chambre.</summary>
public partial class NightHoursScene : BookStage
{
    private static readonly Color Line = new("3a2a1c"), Red = new("a63a22");
    public override string Note => "Dessin simplifié d'après l'Amdouat : la barque de Rê traverse les douze heures de la nuit.";

    /// <summary>Silhouette au trait, comme les personnages de la chambre : tête, buste, bras, jambes.</summary>
    private void Man(Vector2 foot, float h, Color c, int pose = 0, float phase = 0)
    {
        var hip = foot - new Vector2(0, h * 0.45f);
        var neck = foot - new Vector2(0, h * 0.82f);
        float step = pose == 1 ? Mathf.Sin(Clock * 3 + phase) * h * 0.12f : h * 0.09f;
        DrawCircle(neck - new Vector2(-h * 0.02f, h * 0.10f), h * 0.075f, c, true, -1, true);
        float w = Math.Max(2.6f, h * 0.055f);
        DrawLine(neck, hip, c, w * 1.5f, true);
        DrawPolyline(new[] { foot + new Vector2(-step, 0), hip, foot + new Vector2(step, 0) }, c, w, true);
        var hand = pose switch { 2 => new Vector2(h * 0.22f, -h * 0.16f + Mathf.Sin(Clock * 2 + phase) * 3), 3 => new Vector2(h * 0.26f, h * 0.12f), _ => new Vector2(h * 0.14f, h * 0.22f) };
        DrawPolyline(new[] { neck + new Vector2(0, h * 0.05f), neck + hand * 0.6f + new Vector2(0, h * 0.05f), neck + hand }, c, w * 0.85f, true);
        DrawPolyline(new[] { neck + new Vector2(0, h * 0.05f), neck + new Vector2(-h * 0.10f, h * 0.25f) }, c, w * 0.85f, true);
    }

    private void Snake(Vector2 head, float length, float swell, Color c, float width = 4, float wave = 60)
    {
        var points = new List<Vector2>();
        for (float x = 0; x <= length; x += 6) points.Add(head + new Vector2(x, Mathf.Sin(x / wave * Mathf.Tau * 0.5f + Clock * 2) * swell * Mathf.Min(1, x / 40)));
        DrawPolyline(points.ToArray(), c, width, true);
        DrawCircle(head, width * 1.5f, c, true, -1, true);
        DrawLine(head, head + new Vector2(-10, 3), Red, 1.6f, true);
    }

    private void Water(float y, float tall, Color c)
    {
        for (int k = 0; k * 9 < tall; k++)
        {
            var p = new List<Vector2>();
            for (float x = 0; x <= W; x += 11) p.Add(new Vector2(x, y + k * 9 + ((int)(x / 11) % 2 == 0 ? -2.5f : 2.5f)));
            DrawSetTransform(new Vector2(-(Clock * 14 + k * 7) % 22, 0));
            DrawPolyline(p.Append(new Vector2(W + 22, y + k * 9)).ToArray(), c, 1.6f, true);
        }
        DrawSetTransform(Vector2.Zero);
    }

    private void Boat(Vector2 at, int hour)
    {
        DrawSetTransform(at, 0, Vector2.One * 1.5f);
        var c = Vector2.Zero;
        // À la quatrième et à la cinquième heure, la barque devient serpent pour glisser sur le sable.
        bool snake = hour is 4 or 5;
        var hull = new List<Vector2>();
        for (int k = 0; k <= 24; k++) { float t = k / 12f - 1; hull.Add(c + new Vector2(t * 128, -26 * t * t * t * t - 6 * t * t)); }
        DrawPolyline(hull.ToArray(), Line, 5, true);
        if (snake) foreach (int s in new[] { -1, 1 }) { DrawCircle(c + new Vector2(s * 128, -34), 7, Line, true, -1, true); DrawLine(c + new Vector2(s * 134, -34), c + new Vector2(s * 146, -30), Red, 2, true); }
        else foreach (int s in new[] { -1, 1 }) DrawLine(c + new Vector2(s * 128, -32), c + new Vector2(s * 122, -54), Line, 4, true);
        // Le dieu à tête de bélier sous son dais, protégé par Mehen à partir de la sixième heure.
        DrawRect(new Rect2(c + new Vector2(-24, -72), new Vector2(48, 64)), Line, false, 2);
        if (hour >= 7) { var m = new List<Vector2>(); for (int k = 0; k <= 26; k++) { float a = Mathf.Pi + k / 26f * Mathf.Pi; m.Add(c + new Vector2(Mathf.Cos(a) * 34, -10 + Mathf.Sin(a) * 74 + Mathf.Sin(k * 1.1f + Clock * 3) * 2)); } DrawPolyline(m.ToArray(), Line, 4, true); DrawCircle(m[^1], 5, Line, true, -1, true); }
        Man(c + new Vector2(0, -8), 54, Line, 3);
        DrawCircle(c + new Vector2(1, -66), 7, Red, true, -1, true);
        foreach (float x in new[] { -96f, -72, -48, 48, 72, 96 }) Man(c + new Vector2(x, -8 - 10 * Mathf.Pow(x / 128, 4)), 46, Line, x == 96 ? 2 : 0, x);
        DrawSetTransform(Vector2.Zero);
    }

    public override void _Draw()
    {
        int hour = int.TryParse(Now.Effect, out int h) ? h : 0;
        float slide = During(0, 1.6f);
        DrawRect(new Rect2(0, 0, W, H), new Color("e9d9b4"));
        var random = new Random(4);
        for (int k = 0; k < 90; k++) DrawLine(new Vector2(random.Next((int)W), random.Next((int)H)), new Vector2(random.Next((int)W), random.Next((int)H)).Lerp(new Vector2(440, 280), 0.2f), new Color("c9b283", 0.05f), 6);
        // Le ciel étoilé en haut, et les douze heures.
        DrawRect(new Rect2(0, 0, W, 60), new Color("24406b"));
        for (int k = 0; k < 12; k++)
        {
            var c = new Vector2(80 + k * 65.5f, 30);
            bool past = k + 1 < hour, now = k + 1 == hour;
            if (now) Glow(c, 40, new Color("ffcf6b", 0.9f));
            for (int a = 0; a < 5; a++) DrawLine(c, c + Vector2.Up.Rotated(a * Mathf.Tau / 5) * (now ? 14 : 9), past || now ? KnowledgeTheme.Gold : new Color("7f93b8"), now ? 4 : 3, true);
            Say($"{k + 1}", c + new Vector2(19, 6), 14, now ? KnowledgeTheme.Gold : new Color("aebad2"), align: HorizontalAlignment.Left);
        }
        DrawLine(new Vector2(0, 62), new Vector2(W, 62), Line, 2);
        foreach (float y in new[] { 200f, 404 }) DrawLine(new Vector2(0, y), new Vector2(W, y), Line, 1.6f);

        float river = 372;
        float x0 = Mathf.Lerp(-170, 440, slide), bob = 3 * Mathf.Sin(Clock * 1.6f);
        switch (hour)
        {
            case 0:
                Stars(new Rect2(0, 70, W, 120), 60, 0.6f);
                foreach (int k in Enumerable.Range(0, 12)) Man(new Vector2(110 + k * 60, 520), 80, Line, 1, k);
                Water(river, 30, new Color("4f7f92"));
                break;
            case 1:
                Water(river, 30, new Color("4f7f92"));
                foreach (int k in Enumerable.Range(0, 9)) { Baboon(new Vector2(110 + k * 80, 186)); }
                foreach (int k in Enumerable.Range(0, 10)) Snake(new Vector2(70 + k * 78, 470), 50, 5, Line, 3, 20);
                break;
            case 2:
                Water(river, 30, new Color("3f86a8")); Water(420, 90, new Color("3f86a8", 0.6f));
                foreach (int k in Enumerable.Range(0, 4)) SmallBoat(new Vector2((k * 230 + Clock * 26) % (W + 120) - 60, 176), k);
                foreach (int k in Enumerable.Range(0, 8)) Grain(new Vector2(110 + k * 94, 520));
                break;
            case 3:
                Water(river, 30, new Color("3f86a8"));
                foreach (int k in Enumerable.Range(0, 4)) SmallBoat(new Vector2((k * 230 + Clock * 20) % (W + 120) - 60, 176), k + 4);
                foreach (int k in Enumerable.Range(0, 7)) Osiris(new Vector2(130 + k * 104, 530), 92);
                break;
            case 4:
                Sand();
                // Le chemin en zigzag, coupé de portes.
                DrawPolyline(new Vector2[] { new(120, 62), new(300, 200), new(200, 300), new(440, 404), new(330, 470), new(620, 560) }, new Color("b98d4e", 0.55f), 26);
                foreach (var d in new Vector2[] { new(252, 160), new(330, 356), new(470, 514) }) DrawRect(new Rect2(d - new Vector2(5, 24), new Vector2(10, 48)), Red);
                Snake(new Vector2(560, 150), 260, 9, Line, 5); Snake(new Vector2(560, 480), 260, 9, Line, 5);
                break;
            case 5:
                Sand();
                // La butte de Sokar, le dieu faucon dans son œuf, et le lac de feu dessous.
                DrawColoredPolygon(new Vector2[] { new(300, 404), new(400, 210), new(480, 210), new(580, 404) }, new Color("d0a663", 0.7f));
                DrawSetTransform(new Vector2(440, 482), 0, new Vector2(1.9f, 0.62f));
                DrawCircle(Vector2.Zero, 74, new Color("c9a15e"), true, -1, true); DrawArc(Vector2.Zero, 74, 0, Mathf.Tau, 60, Line, 3, true);
                DrawSetTransform(Vector2.Zero);
                Man(new Vector2(250, 190), 92, Line, 3); Man(new Vector2(630, 190), 92, Line, 2); Beetle(new Vector2(440, 160), 24);
                foreach (int k in new[] { 0, 1, 2, 3, 4, 5 }) Man(new Vector2(k < 3 ? 60 + k * 58 : 528 + k * 58, 192), 84, Line, 1, k);
                Snake(new Vector2(352, 500), 180, 6, Line, 5); Falcon(new Vector2(440, 500));
                for (int k = 0; k < 46; k++) { float x = k * 19.5f, f = 8 + 7 * Mathf.Sin(Clock * 7 + k * 1.7f); DrawColoredPolygon(new Vector2[] { new(x, H), new(x + 9, H - 14 - f), new(x + 18, H) }, k % 2 == 0 ? Red : new Color("d9732e")); }
                break;
            case 6:
                Water(river, 30, new Color("4f7f92"));
                DrawArc(new Vector2(440, 482), 62, -2.6f, 2.6f, 50, Line, 6, true);
                DrawCircle(new Vector2(387, 450), 9, Line, true, -1, true);
                DrawSetTransform(new Vector2(440, 486), -Mathf.Pi / 2); Man(new Vector2(0, 40), 82, Line); DrawSetTransform(Vector2.Zero);
                Glow(new Vector2(440, 480), 110, new Color("ffb84a", 0.5f + 0.2f * Mathf.Sin(Clock * 2)));
                Beetle(new Vector2(440, 480), 20);
                foreach (int k in Enumerable.Range(0, 9)) if (k is < 3 or > 5) Man(new Vector2(110 + k * 82, 530), 84, Line, 2, k);
                foreach (int k in Enumerable.Range(0, 9)) Osiris(new Vector2(110 + k * 82, 190), 84);
                break;
            case 7:
                Sand();
                Snake(new Vector2(640, 366), 220, 16, Red, 11, 70);
                foreach (int k in Enumerable.Range(0, 4)) { var p = new Vector2(680 + k * 46, 352); DrawLine(p + new Vector2(6, -34), p + new Vector2(0, 14), Line, 3.5f, true); }
                Man(new Vector2(590, 398), 74, Line, 2);
                foreach (int k in Enumerable.Range(0, 10)) Man(new Vector2(90 + k * 78, 530), 84, Line, 1, k);
                foreach (int k in Enumerable.Range(0, 4)) { DrawRect(new Rect2(150 + k * 170, 130, 70, 56), Line, false, 3); DrawCircle(new Vector2(185 + k * 170, 160), 10, Red, true, -1, true); Man(new Vector2(110 + k * 170, 190), 88, Line, 2, k); }
                break;
            case 8:
                foreach (int row in new[] { 0, 1 })
                    foreach (int k in Enumerable.Range(0, 5))
                    {
                        var r = new Rect2(50 + k * 164, row == 0 ? 92 : 428, 128, 104);
                        float open = Mathf.Clamp(During(1.6f + k * 0.5f, 2.6f + k * 0.5f), 0, 1);
                        if (open > 0) { Glow(r.GetCenter(), 90, new Color("ffc04d", 0.5f * open)); foreach (int m in new[] { 0, 1, 2 }) Man(r.Position + new Vector2(30 + m * 34, 98), 72, new Color(Line, open), 2, m); }
                        DrawRect(new Rect2(r.Position, new Vector2(r.Size.X * (1 - open), r.Size.Y)), new Color("8a5f34"));
                        DrawRect(r, Line, false, 3);
                    }
                Water(river, 30, new Color("4f7f92"));
                break;
            case 9:
                Water(river, 30, new Color("4f7f92"));
                foreach (int k in Enumerable.Range(0, 12)) { var p = new Vector2(80 + k * 66, 526); Man(p, 80, Line, 3, k); DrawLine(p + new Vector2(6, -46), p + new Vector2(26 + 10 * Mathf.Sin(Clock * 2.4f), 8), Red, 3, true); }
                foreach (int k in Enumerable.Range(0, 9)) { var p = new Vector2(110 + k * 82, 186); DrawColoredPolygon(new[] { p + new Vector2(-20, 0), p + new Vector2(0, -28), p + new Vector2(20, 0) }, new Color("c98f4e")); Say("pain", p + new Vector2(0, -36), 12, new Color(Line, 0.6f)); }
                break;
            case 10:
                Water(river, 30, new Color("4f7f92")); Water(424, 120, new Color("3f86a8", 0.7f));
                foreach (int k in Enumerable.Range(0, 8)) { DrawSetTransform(new Vector2(110 + k * 98, 482 + 8 * Mathf.Sin(Clock * 1.3f + k)), k % 2 == 0 ? 1.3f : -1.2f); Man(new Vector2(0, 32), 74, Line, 2, k); DrawSetTransform(Vector2.Zero); }
                foreach (int k in Enumerable.Range(0, 12)) { var p = new Vector2(80 + k * 66, 190); Man(p, 82, Line, 3, k); if (k % 3 == 0) DrawArc(p + new Vector2(24, -44), 24, -1.3f, 1.3f, 16, Red, 2.5f, true); else DrawLine(p + new Vector2(20, -76), p + new Vector2(20, 0), Red, 2.5f, true); }
                break;
            case 11:
                Water(river, 30, new Color("4f7f92"));
                foreach (int k in Enumerable.Range(0, 6))
                {
                    var p = new Vector2(120 + k * 128, 540); DrawColoredPolygon(new[] { p + new Vector2(-46, 0), p + new Vector2(-34, -40), p + new Vector2(34, -40), p + new Vector2(46, 0) }, new Color("7b3a22"));
                    for (int f = 0; f < 5; f++) { float x = -28 + f * 14, t = 20 + 10 * Mathf.Sin(Clock * 8 + f * 2 + k); DrawColoredPolygon(new[] { p + new Vector2(x - 8, -40), p + new Vector2(x, -44 - t), p + new Vector2(x + 8, -40) }, f % 2 == 0 ? Red : new Color("ee8a35")); }
                }
                DrawArc(new Vector2(440, 130), 52, 0, Mathf.Tau * During(1, 4), 60, Line, 6, true);
                DrawCircle(new Vector2(440, 130), 22, Red, true, -1, true);
                foreach (int k in Enumerable.Range(0, 8)) if (k is < 3 or > 4) Man(new Vector2(110 + k * 94, 190), 84, Line, 2, k);
                break;
            default:
                Water(river, 30, new Color("4f7f92"));
                // Le grand serpent que la barque traverse de la queue à la bouche, puis le scarabée pousse le soleil dehors.
                var back = new List<Vector2>(); for (float x = 60; x <= 760; x += 8) back.Add(new Vector2(x, 476 + 10 * Mathf.Sin(x / 60 + Clock * 1.5f))); DrawPolyline(back.ToArray(), Line, 10, true); DrawCircle(back[^1], 14, Line, true, -1, true);
                foreach (int k in Enumerable.Range(0, 9)) Man(new Vector2(120 + k * 72, 540), 62, Line, 3, k);
                float rise = During(2, 7);
                var dawn = new Vector2(800, Mathf.Lerp(330, 116, rise));
                Glow(dawn, 200 * rise + 30, new Color("ffb347", 0.85f));
                DrawCircle(dawn, 26, Red, true, -1, true); Beetle(dawn + new Vector2(0, 46), 24);
                break;
        }
        if (hour > 0) Boat(new Vector2(hour == 12 ? Mathf.Lerp(-170, 380, slide) : hour == 7 ? Mathf.Lerp(-170, 270, slide) : x0, river + bob - 4), hour);
        // La nuit s'épaissit jusqu'à la septième heure, puis le jour revient.
        float dark = hour == 0 ? 0.1f : 0.20f * Mathf.Sin(Mathf.Pi * hour / 13f);
        DrawRect(new Rect2(0, 63, W, H - 63), new Color("16306b", dark));

        void Sand() { for (int k = 0; k < 26; k++) DrawArc(new Vector2(k * 36, 404), 22, Mathf.Pi, Mathf.Tau, 12, new Color("b98d4e", 0.6f), 2, true); DrawRect(new Rect2(0, 380, W, 24), new Color("d7b577", 0.8f)); }
        void Osiris(Vector2 f, float t) { DrawColoredPolygon(new[] { f + new Vector2(-8, 0), f + new Vector2(8, 0), f + new Vector2(11, -t * 0.7f), f + new Vector2(-11, -t * 0.7f) }, new Color("f7efd9")); DrawPolyline(new[] { f + new Vector2(-8, 0), f + new Vector2(8, 0), f + new Vector2(11, -t * 0.7f), f + new Vector2(-11, -t * 0.7f), f + new Vector2(-8, 0) }, Line, 2, true); DrawCircle(f + new Vector2(0, -t * 0.79f), t * 0.08f, new Color("5b7f52"), true, -1, true); DrawColoredPolygon(new[] { f + new Vector2(-7, -t * 0.84f), f + new Vector2(7, -t * 0.84f), f + new Vector2(2, -t * 1.08f), f + new Vector2(-2, -t * 1.08f) }, new Color("f7efd9")); }
        void Baboon(Vector2 f) { DrawCircle(f + new Vector2(0, -16), 16, Line, true, -1, true); DrawCircle(f + new Vector2(6, -40), 10, Line, true, -1, true); DrawLine(f + new Vector2(8, -22), f + new Vector2(24, -46 + 3 * Mathf.Sin(Clock * 3 + f.X)), Line, 4, true); }
        void Falcon(Vector2 f) { DrawColoredPolygon(new[] { f + new Vector2(-16, 0), f + new Vector2(10, 0), f + new Vector2(14, -34), f + new Vector2(0, -44) }, Line); DrawCircle(f + new Vector2(6, -46), 10, Line, true, -1, true); DrawColoredPolygon(new[] { f + new Vector2(14, -50), f + new Vector2(24, -43), f + new Vector2(14, -42) }, Red); }
        void Grain(Vector2 f) { Man(f, 82, Line, 2, f.X); for (int k = 0; k < 4; k++) DrawLine(f + new Vector2(26, 0), f + new Vector2(18 + k * 6, -40), new Color("7c8b3f"), 2, true); }
        void SmallBoat(Vector2 c, int k) { DrawPolyline(new[] { c + new Vector2(-46, -16), c + new Vector2(-34, 0), c + new Vector2(34, 0), c + new Vector2(46, -16) }, Line, 4, true); Man(c + new Vector2(-14, 0), 46, Line, 0, k); if (k % 2 == 0) DrawCircle(c + new Vector2(16, -22), 11, Red, true, -1, true); else Man(c + new Vector2(16, 0), 46, Line, 2, k); }
        void Beetle(Vector2 c, float r) { DrawSetTransform(c, 0, new Vector2(0.78f, 1)); DrawCircle(Vector2.Zero, r, Line, true, -1, true); DrawSetTransform(Vector2.Zero); DrawCircle(c - new Vector2(0, r), r * 0.45f, Line, true, -1, true); foreach (int s in new[] { -1, 1 }) for (int k = -1; k <= 1; k++) DrawPolyline(new[] { c + new Vector2(s * r * 0.6f, k * r * 0.4f), c + new Vector2(s * r * 1.2f, k * r * 0.6f), c + new Vector2(s * r * 1.35f, k * r * 0.6f + (k < 0 ? -r * 0.5f : r * 0.4f)) }, Line, 2.6f, true); }
    }
}

/// <summary>KV35 : la tombe d'Amenhotep II devient la cachette des rois ; les cercueils arrivent un à un.</summary>
public partial class CacheScene : BookStage
{
    private static readonly string[] Coffins = { "cercueil_peint_debout", "cercueil_noir_debout" };
    public override string Note => "Les cercueils sont des dessins du jeu : la plupart de ces rois furent trouvés dans des cercueils simples, parfois au nom d'un autre.";

    public override void _Draw()
    {
        DrawRect(new Rect2(0, 0, W, H), new Color("d8bf90"));
        if (Walls?.Area("J", "g") is { } wall) { DrawTextureRectRegion(Walls.Sheet(true), new Rect2(0, 0, W, 300), new Rect2(wall.Position, new Vector2(Math.Min(wall.Size.X, wall.Size.Y * W / 300), wall.Size.Y))); }
        DrawPolygon(new Vector2[] { new(0, 300), new(W, 300), new(W, H), new(0, H) }, new[] { new Color("7d5c39"), new Color("7d5c39"), new Color("a8804f"), new Color("a8804f") });
        // Trois places : la chambre du roi, la salle murée des neuf, la salle des trois momies sans nom.
        var zones = new (string Id, string Name, Rect2 Area)[] { ("J", "chambre du roi", new(16, 318, 190, 228)), ("Jb", "salle murée", new(222, 318, 420, 228)), ("Jc", "salle ouverte", new(658, 318, 206, 228)) };
        foreach (var (id, name, area) in zones)
        {
            DrawRect(area, new Color("2c1c10", 0.42f));
            DrawRect(area, new Color(Now.Effect == id ? KnowledgeTheme.Gold : new Color("5a4026"), 0.9f), false, Now.Effect == id ? 3 : 1);
            Say(name, area.Position + new Vector2(area.Size.X / 2, 20), 16, KnowledgeTheme.Papyrus, KnowledgeTheme.ItalicFont);
        }
        if (Picture("sarcophage_paupiere") is { } stone) Put(stone, new Vector2(111, 470), new Vector2(160, 130));

        bool gone = Now.Effect == "depart";
        foreach (var (id, _, area) in zones)
        {
            var here = Steps.Take(Index + 1).Where(s => s.Effect == id).SelectMany(s => s.Names.Select(n => (Step: s, Name: n))).ToList();
            int columns = id == "Jb" ? 5 : id == "Jc" ? 3 : 1, shown = 0;
            for (int k = 0; k < here.Count; k++)
            {
                bool fresh = here[k].Step == Now;
                float t = fresh ? During(0.6f + shown * 0.7f, 1.7f + shown++ * 0.7f) : 1;
                if (gone && id != "J") t = 1 - During(1 + k * 0.25f, 2 + k * 0.25f);
                if (t <= 0) continue;
                int row = k / columns, col = k % columns;
                float cell = area.Size.X / columns, tall = id == "J" ? 120 : 76;
                var c = area.Position + new Vector2(cell * (col + 0.5f), id == "J" ? 105 : 64 + row * 98) + (gone ? new Vector2(0, -160 * (1 - t)) : new Vector2(-300 * (1 - t), 0));
                bool bare = id == "Jc" || here[k].Name.EndsWith('*');
                if (fresh) Glow(c, 70, new Color("ffcf7a", 0.5f * t));
                if (bare) Mummy(c, tall * 0.92f, t); else if (Picture(Coffins[(k + 1) % 2 == 0 ? 1 : 0]) is { } tex) Put(tex, c, new Vector2(cell, tall), t);
                Say(here[k].Name.TrimEnd('*'), c + new Vector2(0, tall / 2 + 13), id == "Jc" ? 12 : 13, new Color(fresh ? KnowledgeTheme.Gold : KnowledgeTheme.Papyrus, t), halo: new Color("1c1009", t));
            }
        }
        var lamp = Array.Find(zones, z => z.Id == Now.Effect) is { Id: not null } zone ? zone.Area.GetCenter() + new Vector2(0, -60) : new Vector2(W / 2, 300);
        Dark(lamp + new Vector2(10 * Mathf.Sin(Clock), 0), gone || Now.Effect.Length == 0 ? 950 : 800);
        if (Picture(Now.Image) is { } picture) Put(picture, new Vector2(W / 2, 160), new Vector2(420, 250), During(0.8f, 1.8f));
    }

    private void Mummy(Vector2 c, float h, float alpha)
    {
        DrawSetTransform(c, 0, new Vector2(0.27f, 1));
        DrawCircle(new Vector2(0, h * 0.08f), h * 0.42f, new Color("d9c39a", alpha), true, -1, true);
        DrawSetTransform(Vector2.Zero);
        DrawCircle(c + new Vector2(0, -h * 0.38f), h * 0.105f, new Color("e2cfa8", alpha), true, -1, true);
        for (int k = 0; k < 8; k++) DrawLine(c + new Vector2(-h * 0.10f, -h * 0.24f + k * h * 0.085f), c + new Vector2(h * 0.10f, -h * 0.20f + k * h * 0.085f), new Color("a88d5f", alpha), 1.6f, true);
    }
}

/// <summary>WV22 : les visages du roi découpés au couteau, puis les sels, puis les restaurateurs.</summary>
public partial class FacesScene : BookStage
{
    /// <summary>Les visages sur la paroi « I/d », en points de l'image, et le musée où sont partis les vrais morceaux.</summary>
    private static readonly Rect2[] Heads = { new(128, 112, 50, 54), new(496, 112, 50, 54) };
    public override string Note => "Paroi du jeu. Les vrais visages manquants sont dans la chambre et sa salle voisine ; plusieurs sont au Louvre.";

    public override void _Draw()
    {
        var src = Walls!.Area("I", "d")!.Value;
        float k = Math.Max(W / src.Size.X, H / src.Size.Y);
        var at = new Rect2(new Vector2(W - src.Size.X * k, (H - src.Size.Y * k) / 2), src.Size * k);
        bool cut = Seen("decoupe"), salt = Seen("sels"), clean = Seen("restaure");
        float age = salt ? Now.Effect == "sels" ? During(1, 6) : 1 : 0, care = clean ? Now.Effect == "restaure" ? During(1, 8) : 1 : 0;
        DrawTextureRectRegion(Walls.Sheet(true), at, src);
        float front = W * care;
        // La crasse et les sels ne restent qu'à droite du front des restaurateurs.
        if (age > 0 && front < W)
        {
            DrawRect(new Rect2(front, 0, W - front, H), new Color("4a3216", 0.38f * age));
            var random = new Random(9);
            for (int n = 0; n < 620 * age; n++)
            {
                var c = new Vector2((float)random.NextDouble() * W, (float)Math.Pow(random.NextDouble(), 0.6) * H);
                float r = 1.5f + (float)random.NextDouble() * 3.4f;
                if (c.X < front) continue;
                DrawLine(c - new Vector2(r, 0), c + new Vector2(r, 0), new Color("f4f1e6", 0.8f), 1.6f);
                DrawLine(c - new Vector2(0, r), c + new Vector2(0, r), new Color("f4f1e6", 0.8f), 1.6f);
            }
        }
        if (cut)
            for (int n = 0; n < Heads.Length; n++)
            {
                var hole = new Rect2(at.Position + Heads[n].Position * k, Heads[n].Size * k);
                bool now = Now.Effect == "decoupe";
                float saw = now ? During(1 + n * 2, 3 + n * 2) : 1, fly = now ? During(3 + n * 2, 5 + n * 2) : 1;
                if (saw >= 1 || fly > 0) { DrawRect(hole, new Color("b9a27c")); for (int m = 0; m < 9; m++) DrawLine(hole.Position + new Vector2(m * hole.Size.X / 9, 0), hole.Position + new Vector2((m + 1) * hole.Size.X / 9, hole.Size.Y), new Color("93794f"), 2); }
                float left = saw * 4;
                Vector2[] corner = { hole.Position, new(hole.End.X, hole.Position.Y), hole.End, new(hole.Position.X, hole.End.Y), hole.Position };
                for (int e = 0; e < 4; e++) if (left > e) DrawLine(corner[e], corner[e].Lerp(corner[e + 1], Math.Min(1, left - e)), new Color("2a1a0e"), 3);
                if (now && saw >= 1 && fly < 1)
                {
                    var p = hole.Position.Lerp(new Vector2(W - 110, -90), fly);
                    DrawTextureRectRegion(Walls.Sheet(true), new Rect2(p, hole.Size), new Rect2(src.Position + Heads[n].Position, Heads[n].Size));
                    DrawRect(new Rect2(p, hole.Size), KnowledgeTheme.Gold, false, 2);
                }
            }
        if (Now.Effect == "decoupe") Say("vers le Louvre", new Vector2(W - 110, 34), 20, KnowledgeTheme.PapyrusLight, KnowledgeTheme.TitleFont, halo: KnowledgeTheme.Ink);
        if (Now.Effect == "restaure" && care < 1) { DrawLine(new Vector2(front, 0), new Vector2(front, H), new Color(1, 1, 1, 0.7f), 3); Glow(new Vector2(front, H * (0.5f + 0.35f * Mathf.Sin(Clock * 2.6f))), 90, new Color(1, 1, 0.9f, 0.6f)); }
        if (Now.Effect == "peint") Dark(new Vector2(Mathf.Lerp(80, W - 80, During(0, Now.Seconds)), 260), 420);
        if (Picture(Now.Image) is { } tex) Put(tex, new Vector2(W / 2, 330), new Vector2(320, 300), During(1, 2));
    }
}

/// <summary>KV62 : quatre chapelles dorées, un sarcophage, trois cercueils et un masque, emboîtés autour du roi.</summary>
public partial class ShrinesScene : BookStage
{
    private sealed record Shell(string Name, float Long, float Wide, Color Color, string Picture);
    /// <summary>Longueur et largeur en mètres, d'après les relevés de Carter ; largeur des cercueils approchée.</summary>
    private static readonly Shell[] Shells =
    {
        new("première chapelle", 5.08f, 3.28f, new("d9a441"), "chapelle_doree"), new("deuxième chapelle", 3.74f, 2.35f, new("e3b552"), "chapelle_doree"),
        new("troisième chapelle", 3.40f, 1.92f, new("d39a35"), "chapelle_doree"), new("quatrième chapelle", 2.90f, 1.48f, new("e8bf60"), "chapelle_doree"),
        new("sarcophage de quartzite", 2.74f, 1.40f, new("b5674a"), "sarcophage_granit_ouvert"), new("premier cercueil", 2.24f, 0.86f, new("e0b04a"), "cercueil_dore"),
        new("deuxième cercueil", 2.04f, 0.78f, new("cf8f3a"), "cercueil_dore_couche"), new("cercueil d'or massif", 1.88f, 0.51f, new("ffd65a"), "cercueil_couche_or"),
        new("masque et momie", 1.67f, 0.40f, new("fff0a8"), "masque_or"),
    };
    public override string Note => "Plan à l'échelle de la chambre, vu de dessus. À gauche, l'enveloppe ouverte à cette étape, dessinée d'après les planches du jeu.";

    public override void _Draw()
    {
        DrawPolygon(new Vector2[] { new(0, 0), new(W, 0), new(W, H), new(0, H) }, new[] { new Color("3a2614"), new Color("3a2614"), new Color("170e08"), new Color("170e08") });
        int level = int.TryParse(Now.Effect, out int n) ? n : 0, before = int.TryParse(Steps[From].Effect, out int m) ? m : 0;
        // À droite : le plan. La chambre fait 6,40 m sur 4,00 m.
        const float k = 62;
        var c = new Vector2(W - 232, 262);
        var room = new Rect2(c - new Vector2(4.02f, 6.37f) * k / 2, new Vector2(4.02f, 6.37f) * k);
        DrawRect(room.Grow(12), new Color("6a4a2c"));
        DrawRect(room, new Color("caa44d"));
        for (int s = 0; s < Shells.Length; s++)
        {
            var shell = Shells[s];
            float depth = s <= level ? 1 : 0.35f;
            var size = new Vector2(shell.Wide, shell.Long) * k;
            if (s >= 5)
            {
                DrawSetTransform(c, 0, new Vector2(size.X / size.Y, 1));
                DrawCircle(Vector2.Zero, size.Y / 2, shell.Color.Darkened(1 - depth), true, -1, true);
                DrawArc(Vector2.Zero, size.Y / 2, 0, Mathf.Tau, 50, new Color("2a1a0c"), 2, true);
                DrawSetTransform(Vector2.Zero);
            }
            else { var r = new Rect2(c - size / 2, size); DrawRect(r, shell.Color.Darkened((1 - depth) * 0.8f)); DrawRect(r, new Color("2a1a0c"), false, 2); if (s < 4 && s < level) { DrawRect(new Rect2(c.X - 15, r.Position.Y - 2, 30, 6), new Color("2a1a0c")); } }
            if (s == level) { float beat = 0.5f + 0.5f * Mathf.Sin(Clock * 4); DrawRect(new Rect2(c - size / 2, size).Grow(3), new Color(1, 1, 1, 0.35f + 0.45f * beat), false, 3); }
        }
        Say($"{Shells[level].Long:0.##} m de long".Replace('.', ','), new Vector2(c.X, H - 36), 19, KnowledgeTheme.Papyrus);

        // À gauche : ce qu'on ouvre. L'enveloppe d'avant s'écarte en grandissant.
        var center = new Vector2(262, 290);
        Glow(center, 330, new Color("ffb84a", 0.45f + 0.05f * Mathf.Sin(Clock * 3)));
        float go = From == Index ? 1 : During(0.2f, 1.6f);
        if (Picture(Shells[level].Picture) is { } tex) Put(tex, center, new Vector2(430, 400), go, 0.6f + 0.4f * go);
        if (go < 1 && before != level && Picture(Shells[before].Picture) is { } old) Put(old, center, new Vector2(430, 400), 1 - go, 1 + 0.9f * go);
        for (int s = 0; s < 34; s++)
        {
            float a = s * 2.4f, life = (Clock * 0.25f + s * 0.137f) % 1;
            DrawCircle(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (60 + life * 230), 2.2f * (1 - life), new Color("ffe08a", 0.8f * (1 - life)));
        }
        Say($"{level + 1}. {TombBook.Capital(Shells[level].Name)}", new Vector2(262, 44), 25, KnowledgeTheme.Gold, KnowledgeTheme.TitleFont);
        for (int s = 0; s < Shells.Length; s++) DrawCircle(new Vector2(262 + (s - 4) * 24, H - 30), s == level ? 8 : 5, s <= level ? KnowledgeTheme.Gold : new Color("6d4f33"), true, -1, true);
    }
}

/// <summary>KV57 : du mur nu à la couleur. La tombe d'Horemheb est restée ouverte à toutes ces étapes.</summary>
public partial class ReliefScene : BookStage
{
    private static readonly string[] Order = { "roche", "enduit", "grille", "esquisse", "correction", "relief", "couleur" };
    private ColorRect _wall = null!;
    private ShaderMaterial _mix = null!;
    public override string Note => "Paroi de la chambre, composée pour le jeu avec le Livre des Portes : un vrai mur inachevé, étape par étape.";

    private const string Code = @"shader_type canvas_item;
uniform sampler2D peint : filter_linear_mipmap, repeat_disable;
uniform sampler2D trait : filter_linear_mipmap, repeat_disable;
uniform vec4 zone; uniform vec2 pas; uniform float avant; uniform float apres; uniform float front;
float bruit(vec2 p) { return fract(sin(dot(floor(p), vec2(12.9898, 78.233))) * 43758.5453); }
vec3 etat(float n, vec2 uv, vec2 px) {
	vec3 roche = vec3(0.72, 0.59, 0.42) * (0.86 + 0.14 * bruit(px / vec2(9.0, 5.0)) + 0.10 * bruit((px + vec2(px.y * 0.6, 0.0)) / vec2(3.0, 22.0)));
	vec3 enduit = vec3(0.93, 0.89, 0.79) * (0.985 + 0.015 * bruit(px / 3.0));
	if (n < 0.5) return roche;
	if (n < 1.5) return enduit;
	if (n < 2.5) { vec2 g = mod(px, 27.5); return g.x < 1.4 || g.y < 1.4 ? mix(enduit, vec3(0.75, 0.25, 0.18), 0.55) : enduit; }
	vec3 t = texture(trait, uv).rgb;
	if (n < 3.5) return t;
	float encre = clamp((t.r - t.g) * 2.3 - 0.28, 0.0, 1.0);
	if (n < 4.5) return mix(t, vec3(0.10, 0.08, 0.08), smoothstep(0.15, 0.6, encre));
	vec3 p = texture(peint, uv).rgb;
	vec3 l = vec3(0.3, 0.55, 0.15);
	float haut = dot(texture(peint, uv - pas * 1.6).rgb, l), bas = dot(texture(peint, uv + pas * 1.6).rgb, l);
	if (n < 5.5) return enduit * (0.93 + clamp(haut - bas, -0.35, 0.35) * 0.9);
	return p * (1.0 + clamp(haut - bas, -0.2, 0.2) * 0.5);
}
void fragment() {
	vec2 uv = zone.xy + UV * zone.zw; vec2 px = UV * vec2(880.0, 560.0);
	float bord = front * 1.1 - 0.05 + 0.012 * sin(px.y * 0.07) + 0.006 * sin(px.y * 0.23);
	vec3 c = etat(UV.x < bord ? apres : avant, uv, px);
	c *= 1.0 - 0.35 * smoothstep(0.012, 0.0, abs(UV.x - bord)) * step(front, 0.999);
	COLOR = vec4(c, 1.0);
}";

    protected override void Build()
    {
        if (_mix != null) return;
        _mix = new ShaderMaterial { Shader = new Shader { Code = Code } };
        _mix.SetShaderParameter("peint", Walls!.Sheet(true));
        _mix.SetShaderParameter("trait", Walls.Sheet(false));
        var src = Walls.Area("J", "g")!.Value;
        var all = Walls.Sheet(true).GetSize();
        float wide = src.Size.Y * W / H;
        _mix.SetShaderParameter("zone", new Vector4(src.Position.X / all.X, src.Position.Y / all.Y, wide / all.X, src.Size.Y / all.Y));
        _mix.SetShaderParameter("pas", Vector2.One / all);
        _wall = new ColorRect { Size = new Vector2(W, H), Material = _mix, MouseFilter = MouseFilterEnum.Ignore, ShowBehindParent = true };
        AddChild(_wall);
    }

    private static int Level(RoyalBook.Step s) => Math.Max(0, Array.IndexOf(Order, s.Effect));

    public override void _Draw()
    {
        float front = From == Index ? 1 : During(0.6f, 5.2f);
        _mix.SetShaderParameter("avant", (float)Level(Steps[From]));
        _mix.SetShaderParameter("apres", (float)Level(Now));
        _mix.SetShaderParameter("front", front);
        if (front is > 0 and < 1)
        {
            // La main de l'artisan : ciseau, pinceau, selon l'étape.
            var hand = new Vector2((front * 1.1f - 0.05f) * W, H * (0.5f + 0.32f * Mathf.Sin(Clock * 3.1f)));
            Glow(hand, 120, new Color("ffd98a", 0.5f));
            string tool = Now.Effect is "relief" or "enduit" ? Now.Effect == "relief" ? "ciseau_cuivre" : "pierre_ponce" : "palette_scribe";
            if (Picture(tool) is { } tex) Put(tex, hand + new Vector2(34, 26), new Vector2(84, 84));
        }
        else if (Picture(Now.Image) is { } picture)
        {
            float show = During(5.4f, 6.4f);
            var card = new Rect2(W - 236, H - 216, 216, 196);
            DrawRect(card, new Color(KnowledgeTheme.PapyrusLight, 0.93f * show));
            DrawRect(card, new Color(KnowledgeTheme.GoldDark, show), false, 2);
            Put(picture, card.GetCenter(), card.Size - new Vector2(24, 24), show);
        }
    }
}

/// <summary>KV17 : le plafond astronomique de la chambre. Les vraies étoiles d'abord, puis les figures que les Égyptiens y voyaient.</summary>
public partial class CeilingScene : BookStage
{
    private static readonly Color Gold = new("f3d27a");
    // La Grande Ourse, Orion et Sirius, à peu près comme on les voit ; places relatives relevées à l'œil sur une carte du ciel.
    private static readonly Vector2[] Dipper = { new(560, 150), new(604, 132), new(642, 142), new(680, 156), new(690, 196), new(752, 204), new(762, 160) };
    private static readonly Vector2[] Orion = { new(190, 330), new(262, 318), new(216, 392), new(232, 386), new(248, 380), new(204, 462), new(280, 446), new(222, 296) };
    private static readonly Vector2 Sirius = new(368, 494);
    public override string Note => "Figures simplifiées d'après le plafond de la chambre. Orion et Sirius sont sûrs ; les autres constellations restent discutées.";

    private void Star(Vector2 c, float r, float alpha = 1)
    {
        Glow(c, r * 5, new Color(1, 0.95f, 0.75f, 0.5f * alpha * (0.8f + 0.2f * Mathf.Sin(Clock * 2 + c.X))));
        for (int a = 0; a < 5; a++) DrawLine(c, c + Vector2.Up.Rotated(a * Mathf.Tau / 5) * r, new Color(1, 0.97f, 0.85f, alpha), r * 0.42f, true);
    }

    private void Ink(float alpha, float width, params Vector2[] p) => DrawPolyline(p, new Color(Gold, alpha), width, true);

    public override void _Draw()
    {
        DrawPolygon(new Vector2[] { new(0, 0), new(W, 0), new(W, H), new(0, H) }, new[] { new Color("0d1c3c"), new Color("0d1c3c"), new Color("1c3a63"), new Color("1c3a63") });
        Stars(new Rect2(0, 0, W, H), 200, 0.7f);
        // La voûte : deux bandes de figures, séparées par une ligne de textes.
        DrawRect(new Rect2(0, 262, W, 12), new Color("c79a3e", 0.5f));
        float Show(string effect) => !Seen(effect) ? 0 : Now.Effect == effect ? During(0.8f, 3.2f) : 0.55f;

        float north = Show("ourse");
        foreach (var p in Dipper) Star(p, Now.Effect == "ourse" ? 8 : 6);
        if (north > 0)
        {
            // Meskhetiou : la cuisse, ou le taureau tout entier chez Séthi Ier.
            for (int k = 1; k < Dipper.Length; k++) DrawLine(Dipper[k - 1], Dipper[k - 1].Lerp(Dipper[k], north), new Color(Gold, 0.6f), 1.5f, true);
            Ink(north, 3.5f, new(590, 118), new(668, 112), new(760, 122), new(776, 150), new(772, 196), new(766, 238)); Ink(north, 3.5f, new(752, 238), new(752, 190), new(640, 186), new(634, 238)); Ink(north, 3.5f, new(618, 238), new(616, 180), new(590, 150), new(548, 164), new(538, 142), new(566, 116), new(590, 118));
            Ink(north, 3, new(560, 116), new(550, 96), new(564, 84)); Ink(north, 3, new(576, 114), new(588, 98), new(582, 82));
            Say("Meskhetiou, le Taureau", new Vector2(668, 72), 19, new Color(Gold, north), KnowledgeTheme.TitleFont);
        }
        float hippo = Show("hippo");
        if (hippo > 0)
        {
            // L'hippopotame debout, un crocodile sur le dos, et la corde qui tient la cuisse du ciel.
            Ink(hippo, 4, new(150, 240), new(146, 190), new(130, 150), new(150, 112), new(190, 92), new(214, 74), new(262, 76), new(272, 96), new(240, 108), new(226, 128), new(252, 168), new(246, 206), new(222, 222), new(224, 240));
            Ink(hippo, 3, new(226, 140), new(262, 156), new(268, 190)); DrawCircle(new Vector2(234, 88), 3, new Color(Gold, hippo), true, -1, true); Ink(hippo, 3, new(206, 76), new(200, 62), new(212, 70));
            Ink(hippo, 3, new(118, 236), new(112, 180), new(118, 120), new(130, 80), new(124, 60)); for (int k = 0; k < 7; k++) Ink(hippo, 2, new(114 + k, 200 - k * 18), new(104 + k, 192 - k * 18));
            Vector2[] rope = { new(268, 190), new(320, 112), new(430, 96), new(538, 160) };
            for (int k = 1; k < rope.Length; k++) DrawDashedLine(rope[k - 1], rope[k], new Color(Gold, hippo), 2, 8);
            foreach (var p in new Vector2[] { new(146, 190), new(190, 92), new(262, 76), new(252, 168), new(222, 222) }) Star(p, 5, hippo);
            Say("Reret, l'Hippopotame", new Vector2(196, 40), 19, new Color(Gold, hippo), KnowledgeTheme.TitleFont);
        }
        float lion = Show("lion");
        if (lion > 0)
        {
            Ink(lion, 3.5f, new(330, 236), new(336, 206), new(320, 190), new(330, 166), new(356, 164), new(372, 182), new(448, 184), new(470, 176), new(488, 150)); Ink(lion, 3.5f, new(448, 184), new(452, 214), new(446, 238)); Ink(lion, 3.5f, new(358, 206), new(434, 208), new(432, 238)); Ink(lion, 3.5f, new(346, 238), new(358, 206));
            foreach (var p in new Vector2[] { new(330, 166), new(372, 182), new(410, 184), new(470, 176), new(434, 208) }) Star(p, 5, lion);
            Say("le Lion", new Vector2(404, 142), 19, new Color(Gold, lion), KnowledgeTheme.TitleFont);
        }

        float orion = Show("orion"), sirius = Show("sirius");
        foreach (var p in Orion) Star(p, Now.Effect == "orion" ? 8 : 6);
        Star(Sirius, Now.Effect == "sirius" ? 15 : 10);
        if (orion > 0)
        {
            Ink(orion * 0.5f, 1.5f, Orion[0], Orion[2], Orion[5]); Ink(orion * 0.5f, 1.5f, Orion[1], Orion[4], Orion[6]);
            // Sah, le roi des étoiles, debout dans sa barque, regarde en arrière.
            Ink(orion, 4, new(224, 330), new(226, 400), new(206, 478)); Ink(orion, 4, new(236, 400), new(276, 470)); Ink(orion, 3.5f, new(192, 334), new(258, 322), new(300, 350)); DrawCircle(new Vector2(224, 312), 11, new Color(Gold, orion), true, -1, true); Ink(orion, 3.5f, new(218, 302), new(222, 278), new(230, 302)); Ink(orion, 3, new(300, 300), new(300, 480));
            Ink(orion, 4, new(130, 470), new(156, 492), new(300, 492), new(326, 466));
            Say("Sah, Orion", new Vector2(116, 330), 19, new Color(Gold, orion), KnowledgeTheme.TitleFont);
        }
        if (sirius > 0)
        {
            Ink(sirius, 4, new(372, 360), new(374, 420), new(366, 488)); Ink(sirius, 4, new(374, 420), new(390, 488)); Ink(sirius, 3.5f, new(372, 372), new(404, 392), new(410, 350)); DrawCircle(new Vector2(372, 346), 10, new Color(Gold, sirius), true, -1, true); Ink(sirius, 3, new(368, 336), new(360, 304)); Ink(sirius, 3, new(376, 336), new(384, 304));
            Ink(sirius, 4, new(328, 494), new(346, 508), new(400, 508), new(420, 490));
            Say("Sopdet, Sirius", new Vector2(420, 330), 19, new Color(Gold, sirius), KnowledgeTheme.TitleFont, HorizontalAlignment.Left);
        }
        float hours = Show("decans");
        if (hours > 0)
            for (int k = 0; k < 12; k++)
            {
                float t = Now.Effect == "decans" ? During(0.8f + k * 0.35f, 1.6f + k * 0.35f) : hours;
                float x = 566 + k % 6 * 52, y = 330 + k / 6 * 108;
                DrawRect(new Rect2(x - 23, y - 26, 46, 92), new Color(Gold, 0.35f * t), false, 1.5f);
                Star(new Vector2(x, y - 6), 7, t); Ink(t, 3, new(x, y + 14), new(x, y + 38), new(x - 7, y + 58)); Ink(t, 3, new(x, y + 38), new(x + 7, y + 58)); DrawCircle(new Vector2(x, y + 10), 5, new Color(Gold, t), true, -1, true);
            }
        if (hours > 0) Say("les décans, horloge de la nuit", new Vector2(696, 540), 18, new Color(Gold, hours), KnowledgeTheme.TitleFont);
        if (Picture(Now.Image) is { } tex) Put(tex, new Vector2(W / 2, 290), new Vector2(620, 420), During(0.6f, 1.6f));
    }
}

/// <summary>KV7 : dix crues au moins ont rempli la tombe de boue ; les fouilleurs la vident depuis deux siècles.</summary>
public partial class FloodScene : BookStage
{
    private TombSection _cut = null!;
    public override string Note => "Coupe dépliée, hauteurs exagérées. Le nombre de couches est celui que l'on sait, dix au moins ; leur épaisseur est imaginée.";
    protected override void Build() => _cut ??= new TombSection(Book.Id, new Rect2(54, 190, W - 108, 250), 3, 17);

    private int Floods(int upTo) { int n = 0; for (int k = 0; k <= upTo; k++) if (Steps[k].Effect.StartsWith("crue")) n += int.TryParse(Steps[k].Effect.AsSpan(5), out int c) ? c : 1; return n; }

    public override void _Draw()
    {
        bool raining = Now.Effect.StartsWith("crue");
        DrawPolygon(new Vector2[] { new(0, 0), new(W, 0), new(W, 190), new(0, 190) }, raining ? new[] { new Color("39424f"), new Color("39424f"), new Color("8d8a80"), new Color("8d8a80") } : new[] { new Color("6fa9cb"), new Color("6fa9cb"), new Color("f5e2b8"), new Color("f5e2b8") });
        DrawColoredPolygon(new Vector2[] { new(0, 176), new(90, 166), new(200, 120), new(330, 74), new(520, 40), new(700, 58), new(W, 30), new(W, H), new(0, H) }, new Color("c39d69"));
        for (int k = 0; k < 24; k++) DrawLine(new Vector2(0, 176 + k * 17), new Vector2(W, 150 + k * 17), new Color("a27d4d", 0.35f), 2);
        int now = Floods(Index), was = From < Index ? Floods(From) : now;
        float pulse = raining ? T % 3.4f : 0;
        // À chaque crue de l'étape, l'eau descend, monte, puis se retire et laisse sa couche.
        int fresh = now - was, done = raining ? Math.Min(fresh, (int)(T / 3.4f)) : fresh;
        float layers = was + done + (raining && done < fresh ? Ease((pulse - 1.8f) / 1.4f) : 0);
        float dug = 0;
        for (int k = 0; k <= Index; k++) if (Steps[k].Effect.StartsWith("fouille:")) { float to = float.Parse(Steps[k].Effect[8..], System.Globalization.CultureInfo.InvariantCulture); dug = k == Index ? Mathf.Lerp(dug, to, During(0.8f, 6)) : to; }
        float front = _cut.Length * dug;
        var random = new Random(8);
        foreach (var p in _cut.Parts)
        {
            DrawColoredPolygon(_cut.Void(p), new Color("2a1b10"));
            float from = Mathf.Clamp((front - p.U0) / (p.U1 - p.U0), 0, 1);
            if (from > 0) DrawColoredPolygon(_cut.Void(p, 0, from), new Color("8a6540"));
            for (int l = 0; l < 10 && from < 1; l++)
            {
                float thick = Mathf.Clamp(layers - l, 0, 1);
                if (thick <= 0) break;
                DrawColoredPolygon(_cut.Void(p, from, 1, l * 0.094f, (l + thick) * 0.094f), l % 2 == 0 ? new Color("9c8a68") : new Color("85714f"));
            }
        }
        if (raining && done < fresh)
        {
            for (int k = 0; k < 90; k++) { float x = (k * 97 + Clock * 60) % W, y = (k * 53 + Clock * 700) % 190; DrawLine(new Vector2(x, y), new Vector2(x - 5, y + 16), new Color("cfe0ea", 0.5f), 1.5f); }
            float run = Ease(pulse / 1.3f) * _cut.Length, level = Mathf.Clamp((pulse - 0.5f) / 1.1f, 0, 1) * (1 - Mathf.Clamp((pulse - 2.4f) / 0.9f, 0, 1));
            foreach (var p in _cut.Parts.Where(p => p.U0 < run))
                DrawColoredPolygon(_cut.Void(p, 0, Mathf.Clamp((run - p.U0) / (p.U1 - p.U0), 0, 1), 0, 0.2f + 0.75f * level), new Color("7f7350", 0.82f));
            for (int k = 0; k < 26; k++) { float u = (k * 11.3f + Clock * 60) % Math.Max(1, run); DrawCircle(_cut.Floor(u) - new Vector2(0, 8 + random.Next(20)), 2.5f, new Color("d8cba4", 0.7f)); }
        }
        if (dug > 0 && dug < 1 || Now.Effect.StartsWith("fouille")) { var spot = _cut.Floor(front); Lamp(spot - new Vector2(8, 16), 0.9f); }
        var burial = _cut.Parts[^1];
        if (layers < 1 && dug == 0) DrawRect(new Rect2(_cut.Floor((burial.U0 + burial.U1) / 2) + new Vector2(-14, -12), new Vector2(28, 12)), new Color("f3ead2"));
        var box = new Rect2(24, H - 74, 300, 52);
        DrawRect(box, new Color("140d08", 0.72f));
        Say(dug > 0 ? $"{dug * 100:0} % dégagés" : layers < 0.01f ? raining ? "l'eau entre" : "la tombe est propre" : $"{Math.Ceiling(layers - 0.01f):0} crue{(layers > 1.01f ? "s" : "")}", box.GetCenter() + new Vector2(0, 8), 21, KnowledgeTheme.Gold, KnowledgeTheme.TitleFont);
        if (Picture(Now.Image) is { } tex) Put(tex, new Vector2(W - 140, 112), new Vector2(230, 190), During(1, 2));
    }
}

/// <summary>KV11 : les ouvriers de Sethnakht percent la tombe voisine ; l'axe se décale, et le chantier repart.</summary>
public partial class CollisionScene : BookStage
{
    private PlanView _plan = null!;
    private int[] _order = null!;
    private int _was, _will;
    public override string Note => "Plan de KV11 vu de dessus. KV10 est figurée par un simple tracé : seul le point de rencontre est repris des relevés.";

    protected override void Build()
    {
        if (_plan != null) return;
        _plan = new PlanView(Book.Id, new Rect2(30, 120, W - 60, 330));
        // On creuse de l'entrée vers le fond : l'ordre des cases suit la distance le long du plan.
        var start = _plan.Center(0);
        var rank = Enumerable.Range(0, _plan.Tomb.Rooms.Count).ToDictionary(r => r, r => PathLength(r));
        _order = Enumerable.Range(0, _plan.Plan.Cells.Count).OrderBy(k => rank[_plan.Plan.Cells[k].Room] + _plan.Rect(k).GetCenter().DistanceTo(Door(_plan.Plan.Cells[k].Room)) * 0.5f).ToArray();
        float PathLength(int room) { var path = _plan.Path(0, room); float d = 0; for (int k = 1; k < path.Count; k++) d += path[k].DistanceTo(path[k - 1]); return d; }
        Vector2 Door(int room) => room == 0 ? start : _plan.Center(_plan.Plan.ParentRoom[room]);
    }

    private int Upto(RoyalBook.Step s) { if (s.Room.Length == 0) return 0; int room = _plan.Room(s.Room), last = 0; for (int k = 0; k < _order.Length; k++) if (_plan.Plan.Cells[_order[k]].Room == room) last = k + 1; return last; }
    protected override void Entered() { Build(); (_was, _will) = (From == Index ? 0 : Upto(Steps[From]), Upto(Now)); }

    public override void _Draw()
    {
        float hit = Now.Effect == "choc" ? During(3.0f, 3.2f) * (1 - During(3.2f, 4.6f)) : 0;
        DrawSetTransform(new Vector2(Mathf.Sin(Clock * 70), Mathf.Cos(Clock * 55)) * 7 * hit);
        Rock(new Rect2(-10, -10, W + 20, H + 20), 21);
        DrawRect(new Rect2(-10, -10, W + 20, H + 20), new Color("3a2413", 0.45f));
        var meet = _plan.Center(_plan.Room("D1"));
        // KV10, la tombe d'Amenmes, croise sous un angle.
        var along = new Vector2(0.90f, 0.44f).Normalized();
        float seen = Seen("choc") ? Now.Effect == "choc" ? During(3.0f, 4.4f) : 1 : 0.28f;
        var other = new[] { meet - along * 250, meet + along * 170 };
        DrawLine(other[0], other[1], new Color("4d3a5c", 0.35f + 0.6f * seen), 22);
        DrawLine(meet - along * 60, meet - along * 22, new Color("4d3a5c", 0.35f + 0.6f * seen), 44);
        Say("KV10, tombe d'Amenmes", other[0] + new Vector2(30, -22), 18, new Color("e2d3f0", 0.5f + 0.5f * seen), KnowledgeTheme.TitleFont, HorizontalAlignment.Left, new Color("1c1009", 0.8f));

        int cut = Mathf.RoundToInt(Mathf.Lerp(_was, _will, During(0.3f, Math.Min(6, Now.Seconds - 1))));
        if (Now.Effect == "choc") cut = Mathf.RoundToInt(Mathf.Lerp(_was, _will, During(0.3f, 3)));
        for (int k = 0; k < Math.Max(cut, _will < _was ? _was : 0); k++)
        {
            int room = _plan.Plan.Cells[_order[k]].Room;
            string id = _plan.Tomb.Rooms[room].Id;
            bool first = id is "A" or "B" or "Ba" or "Bb" or "C" || id.Length == 2 && id[0] == 'C';
            DrawRect(_plan.Rect(_order[k]).Grow(0.4f), k > cut - 14 ? new Color("fff0c0") : first ? new Color("c9905a") : id is "D1" or "D2" ? new Color("d96a4a") : new Color("eec271"));
        }
        if (cut > 0 && cut < _order.Length) Lamp(_plan.Rect(_order[cut - 1]).GetCenter(), 0.8f);
        if (hit > 0) { Glow(meet, 160 * hit, new Color("ffe9c0", hit)); for (int k = 0; k < 24; k++) DrawCircle(meet + Vector2.Right.Rotated(k * 1.7f) * (14 + 110 * During(3, 4.6f) * (0.4f + k % 5 * 0.15f)), 5 * hit + 1, new Color("d9bb90", hit)); }
        if (Now.Effect == "decale")
        {
            var next = _plan.Center(_plan.Room("E"));
            float beat = 0.6f + 0.4f * Mathf.Sin(Clock * 4);
            DrawDashedLine(_plan.Center(_plan.Room("C")), new Vector2(W - 60, _plan.Center(_plan.Room("C")).Y), new Color("f3e8d0", 0.6f), 2, 9);
            DrawDashedLine(new Vector2(meet.X, next.Y), new Vector2(W - 60, next.Y), new Color(KnowledgeTheme.Gold, beat), 3, 9);
            Say("ancien axe", new Vector2(W - 60, _plan.Center(_plan.Room("C")).Y - 10), 16, KnowledgeTheme.PapyrusLight, KnowledgeTheme.ItalicFont, HorizontalAlignment.Right, KnowledgeTheme.Ink);
        }
        DrawSetTransform(Vector2.Zero);
        DrawRect(new Rect2(24, H - 66, 520, 42), new Color("140d08", 0.72f));
        var legend = new (Color, string)[] { (new("c9905a"), "Sethnakht"), (new("d96a4a"), "le détour"), (new("eec271"), "Ramsès III") };
        for (int k = 0; k < 3; k++) { DrawRect(new Rect2(44 + k * 172, H - 53, 16, 16), legend[k].Item1); Say(legend[k].Item2, new Vector2(68 + k * 172, H - 38), 18, KnowledgeTheme.Papyrus, align: HorizontalAlignment.Left); }
        if (Picture(Now.Image) is { } tex) Put(tex, new Vector2(W - 150, H - 96), new Vector2(230, 170), During(1, 2));
    }
}

/// <summary>KV9 : Nout avale le soleil le soir et le remet au monde le matin, au plafond de la chambre.</summary>
public partial class NutScene : BookStage
{
    public override string Note => "Dessin simplifié d'après le Livre du Jour et le Livre de la Nuit, peints au plafond de la chambre funéraire.";
    // Le corps en voûte : les mains à gauche, la bouche, le dos, puis les pieds à droite.
    private static readonly Vector2[] Spine = { new(214, 196), new(270, 152), new(360, 128), new(460, 122), new(560, 130), new(640, 156), new(700, 206) };

    private static Vector2 On(float t)
    {
        float s = Mathf.Clamp(t, 0, 1) * (Spine.Length - 1);
        int k = Math.Min((int)s, Spine.Length - 2);
        return Spine[k].CubicInterpolate(Spine[k + 1], Spine[Math.Max(0, k - 1)], Spine[Math.Min(Spine.Length - 1, k + 2)], s - k);
    }

    /// <summary>Le soleil : de 0 à 1 dans le corps, la nuit ; de 1 à 2 dehors, le jour, de droite à gauche.</summary>
    private static Vector2 Sun(float t) => t <= 1 ? On(t) : new Vector2(Mathf.Lerp(700, 190, t - 1), 420 - Mathf.Sin((t - 1) * Mathf.Pi) * 190);

    public override void _Draw()
    {
        float Value(RoyalBook.Step s) => float.TryParse(s.Effect, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : 0;
        float a = Value(Steps[From]), b = Value(Now);
        float t = From == Index ? b : Mathf.Lerp(a, b, During(0.4f, Math.Max(2, Now.Seconds - 3)));
        if (t < 0) t = 0;
        bool day = t > 1.02f;
        float light = day ? Mathf.Clamp(Mathf.Sin((t - 1) * Mathf.Pi) * 1.5f, 0, 1) : 0;
        var deep = new Color("0c1836").Lerp(new Color("4d86b0"), light);
        DrawPolygon(new Vector2[] { new(0, 0), new(W, 0), new(W, H), new(0, H) }, new[] { deep, deep, deep.Lightened(0.12f), deep.Lightened(0.12f) });
        Stars(new Rect2(0, 0, W, 470), 130, 0.8f * (1 - light));
        DrawColoredPolygon(new Vector2[] { new(0, 520), new(200, 500), new(440, 512), new(700, 498), new(W, 516), new(W, H), new(0, H) }, new Color("7a5a34").Lerp(new Color("cfa45f"), light));

        var skin = new Color("e8b84e");
        var edge = new Color("3a2412");
        void Limb(float width, params Vector2[] p) { DrawPolyline(p, edge, width + 5, true); foreach (var q in p) DrawCircle(q, (width + 5) / 2, edge, true, -1, true); DrawPolyline(p, skin, width, true); foreach (var q in p) DrawCircle(q, width / 2, skin, true, -1, true); }
        var body = new List<Vector2>();
        for (int k = 0; k <= 60; k++) body.Add(On(k / 60f));
        Limb(20, Spine[1] + new Vector2(6, 14), new(176, 300), new(148, 420), new(128, 506));
        Limb(34, Spine[^1] + new Vector2(-14, 6), new(676, 330), new(672, 430), new(684, 506));
        Limb(24, new(684, 506), new(712, 513));
        Limb(36, Spine[^1], new(712, 330), new(704, 430), new(716, 506));
        Limb(26, new(716, 506), new(746, 513));
        DrawPolyline(body.ToArray(), edge, 63, true); DrawPolyline(body.ToArray(), skin, 58, true); DrawCircle(Spine[^1], 31, edge, true, -1, true); DrawCircle(Spine[^1], 29, skin, true, -1, true);
        Limb(20, Spine[1] + new Vector2(-14, 10), new(150, 296), new(116, 420), new(90, 506));
        // La tête tournée vers le couchant, sa longue chevelure.
        DrawCircle(new Vector2(214, 196), 36, edge, true, -1, true); DrawCircle(new Vector2(214, 196), 33.5f, skin, true, -1, true);
        DrawColoredPolygon(new Vector2[] { new(200, 162), new(242, 158), new(262, 200), new(258, 250), new(236, 236), new(238, 196) }, new Color("1d2c57"));
        DrawPolyline(new Vector2[] { new(196, 186), new(206, 181), new(218, 186), new(206, 190), new(196, 186) }, edge, 2.5f, true); DrawCircle(new Vector2(206, 186), 3.4f, edge, true, -1, true);
        DrawLine(new Vector2(187, 212), new Vector2(200, 214), new Color("a63a22"), 4, true);
        // La robe d'étoiles, et les douze disques que le soleil traverse.
        for (int k = 3; k < 58; k += 3) for (int s = -1; s <= 1; s++) { var p = On(k / 60f) + new Vector2(0, s * 17); for (int q = 0; q < 5; q++) DrawLine(p, p + Vector2.Up.Rotated(q * Mathf.Tau / 5) * 4, new Color("7a2f1c", 0.55f), 1.4f, true); }
        for (int k = 1; k <= 12; k++)
        {
            var p = On(k / 13f);
            bool past = !day && t * 13 >= k;
            DrawCircle(p, 11, past ? new Color("d9482b") : new Color("8a4a2a", 0.75f), true, -1, true);
            DrawArc(p, 11, 0, Mathf.Tau, 24, edge, 1.5f, true);
            Say($"{k}", p + new Vector2(0, -34), 14, KnowledgeTheme.Papyrus);
        }
        var sun = Sun(t);
        Glow(sun, day ? 150 : 74, new Color("ffb84a", 0.9f));
        DrawCircle(sun, day ? 24 : 16, new Color("e8452a"), true, -1, true);
        DrawArc(sun, day ? 24 : 16, 0, Mathf.Tau, 30, new Color("ffe08a"), 2.5f, true);
        if (t is > 0.96f and < 1.15f) for (int k = 0; k < 12; k++) DrawLine(sun + Vector2.Right.Rotated(k * Mathf.Tau / 12 + Clock * 0.4f) * 30, sun + Vector2.Right.Rotated(k * Mathf.Tau / 12 + Clock * 0.4f) * (44 + 6 * Mathf.Sin(Clock * 5 + k)), new Color("ffe08a"), 3, true);
        if (day)
        {
            // La barque du jour porte le soleil d'est en ouest.
            var hull = new List<Vector2>(); for (int k = 0; k <= 20; k++) { float s = k / 10f - 1; hull.Add(sun + new Vector2(s * 62, 40 - 20 * s * s * s * s)); }
            DrawPolyline(hull.ToArray(), new Color("8a5a2c"), 6, true);
        }
        Say("occident", new Vector2(112, 544), 18, KnowledgeTheme.Papyrus, KnowledgeTheme.ItalicFont);
        Say("orient", new Vector2(742, 544), 18, KnowledgeTheme.Papyrus, KnowledgeTheme.ItalicFont);
        int hour = Math.Clamp((int)(t * 13), 1, 12);
        Say(day ? "le jour, dans la barque" : t >= 0.99f ? "la naissance" : t <= 0.01f ? "le soir" : hour == 1 ? "1re heure de la nuit" : $"{hour}e heure de la nuit", new Vector2(W / 2, 44), 24, KnowledgeTheme.Gold, KnowledgeTheme.TitleFont);
        if (Picture(Now.Image) is { } tex) Put(tex, new Vector2(440, 350), new Vector2(330, 250), During(1, 2) * (day ? 0 : 1));
        // Chou, le dieu de l'air, porte le ciel à bout de bras.
        else if (Picture("chou_hd") is { } air) Put(air, new Vector2(440, 350), new Vector2(240, 300), 1 - light);
    }
}
