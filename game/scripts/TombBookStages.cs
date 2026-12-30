using Godot;
using Imhotep.Simulation.Excavation;
using Imhotep.Simulation.Knowledge;

namespace Imhotep.Game;

/// <summary>Une scène animée du livre d'une tombe : elle joue ses étapes l'une après l'autre, chacune le temps de la lire.</summary>
public abstract partial class BookStage : Control
{
    /// <summary>Taille de la scène, dans le repère du cadre 1600 × 900.</summary>
    public const float W = 880, H = 560;

    public List<RoyalBook.Step> Steps = new();
    public Action<int>? Changed;
    public Action? Finished;
    public int Index { get; private set; }
    /// <summary>L'étape d'où l'on vient : la scène s'anime de l'une à l'autre.</summary>
    protected int From;
    /// <summary>Secondes depuis le début de l'étape.</summary>
    public float T;
    /// <summary>Horloge de la scène, qui ne s'arrête pas : flammes, eau, étoiles.</summary>
    protected float Clock;
    /// <summary>Mention sous la scène quand l'étape n'a pas d'image d'archive.</summary>
    public virtual string Note => "";

    protected KnowledgeBase Kb = null!;
    protected RoyalBook Book = null!;
    protected Func<string, bool> RoomOpen = null!;
    protected RoyalBook.Step Now => Steps[Index];
    private readonly Dictionary<string, Texture2D?> _pictures = new();
    private TombWalls? _walls;
    protected TombWalls? Walls => _walls ??= TombWalls.Of(Book.Id);

    public void Setup(KnowledgeBase kb, RoyalBook book, List<RoyalBook.Step> steps, Func<string, bool> roomOpen) => (Kb, Book, Steps, RoomOpen) = (kb, book, steps, roomOpen);

    public override void _Ready()
    {
        Size = new Vector2(W, H);
        ClipContents = true;
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        Build();
    }

    protected virtual void Build() { }
    protected virtual void Entered() { }

    public void Jump(int step)
    {
        (From, Index, T) = (Index, step, 0);
        Entered();
        Changed?.Invoke(step);
        QueueRedraw();
    }

    public void Advance(float dt, bool playing)
    {
        Clock += dt;
        QueueRedraw();
        if (!playing) { T = Math.Min(T + dt, Math.Max(T, Now.Seconds * 0.6f)); return; } // en pause, le geste commencé se termine
        T += dt;
        if (T < Now.Seconds) return;
        if (Index < Steps.Count - 1) Jump(Index + 1);
        else { T = Now.Seconds; Finished?.Invoke(); }
    }

    // ------------------------------------------------------------------ outils de dessin

    protected static float Ease(float t) { t = Mathf.Clamp(t, 0, 1); return t * t * (3 - 2 * t); }
    /// <summary>De 0 à 1 entre deux instants de l'étape.</summary>
    protected float During(float from, float to) => Ease((T - from) / (to - from));

    /// <summary>L'image d'une étape : illustration du savoir, archive ou paroi de la tombe.</summary>
    protected Texture2D? Picture(string name)
    {
        if (name.Length == 0 || name.StartsWith("paroi:")) return null;
        if (_pictures.TryGetValue(name, out var known)) return known;
        string path = name.StartsWith("archive:") ? $"res://data/savoir/images/{Kb.Image(name[8..])!.File}" : $"res://data/savoir/illustrations/{name}.webp";
        return _pictures[name] = ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;
    }

    /// <summary>Pose une image dans un cadre sans la déformer ; rend la place prise.</summary>
    protected Rect2 Put(Texture2D tex, Vector2 center, Vector2 box, float alpha = 1, float zoom = 1, Color? tint = null)
    {
        var size = tex.GetSize();
        size *= Math.Min(box.X / size.X, box.Y / size.Y) * zoom;
        var r = new Rect2(center - size / 2, size);
        DrawTextureRect(tex, r, false, new Color(tint ?? Colors.White, alpha));
        return r;
    }

    protected void Say(string text, Vector2 at, int size, Color color, Font? font = null, HorizontalAlignment align = HorizontalAlignment.Center, Color? halo = null)
    {
        font ??= KnowledgeTheme.BoldFont;
        float wide = font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
        var p = align == HorizontalAlignment.Center ? at - new Vector2(wide / 2, 0) : align == HorizontalAlignment.Right ? at - new Vector2(wide, 0) : at;
        // Un nom ne sort jamais de la scène.
        p.X = Mathf.Clamp(p.X, 6, Math.Max(6, W - 6 - wide));
        if (halo is { } h) DrawStringOutline(font, p, text, HorizontalAlignment.Left, -1, size, 6, h);
        DrawString(font, p, text, HorizontalAlignment.Left, -1, size, color);
    }

    private static GradientTexture2D Radial(params (float At, Color Color)[] stops)
    {
        var g = new Gradient { Offsets = stops.Select(s => s.At).ToArray(), Colors = stops.Select(s => s.Color).ToArray() };
        return new GradientTexture2D { Gradient = g, Width = 256, Height = 256, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(1, 0.5f) };
    }

    private GradientTexture2D? _glow, _dark;
    /// <summary>Halo de lumière, à teinter.</summary>
    protected void Glow(Vector2 at, float radius, Color color) =>
        DrawTextureRect(_glow ??= Radial((0, Colors.White), (0.35f, new Color(1, 1, 1, 0.45f)), (1, new Color(1, 1, 1, 0))), new Rect2(at - Vector2.One * radius, Vector2.One * radius * 2), false, color);

    /// <summary>Nuit percée par une lampe : tout ce qui est déjà dessiné s'assombrit loin d'elle.</summary>
    protected void Dark(Vector2 lamp, float radius)
    {
        float flicker = 1 + 0.03f * Mathf.Sin(Clock * 9) + 0.02f * Mathf.Sin(Clock * 23);
        float half = 1300;
        // La texture est très agrandie : le rond éclairé en occupe le centre.
        float k = radius * flicker / half;
        _dark ??= Radial((0, Colors.Transparent), (0.05f, Colors.Transparent), (0.35f, new Color(0.05f, 0.025f, 0.01f, 0.93f)), (1, new Color(0.05f, 0.025f, 0.01f, 0.95f)));
        float size = radius * flicker / 0.35f;
        DrawTextureRect(_dark, new Rect2(lamp - Vector2.One * size, Vector2.One * size * 2), false);
        var shade = new Color(0.05f, 0.025f, 0.01f, 0.95f);
        var hole = new Rect2(lamp - Vector2.One * size, Vector2.One * size * 2);
        if (hole.Position.X > 0) DrawRect(new Rect2(0, 0, hole.Position.X, H), shade);
        if (hole.End.X < W) DrawRect(new Rect2(hole.End.X, 0, W - hole.End.X, H), shade);
        if (k > 0 && hole.Position.Y > 0) DrawRect(new Rect2(Math.Max(0, hole.Position.X), 0, Math.Min(W, hole.End.X) - Math.Max(0, hole.Position.X), hole.Position.Y), shade);
        if (hole.End.Y < H) DrawRect(new Rect2(Math.Max(0, hole.Position.X), hole.End.Y, Math.Min(W, hole.End.X) - Math.Max(0, hole.Position.X), H - hole.End.Y), shade);
    }

    /// <summary>Petite lampe à huile à deux mèches.</summary>
    protected void Lamp(Vector2 at, float k = 1)
    {
        Glow(at, 60 * k, new Color("ffb347", 0.55f));
        DrawColoredPolygon(new[] { at + new Vector2(-11, 3) * k, at + new Vector2(11, 3) * k, at + new Vector2(7, 10) * k, at + new Vector2(-7, 10) * k }, new Color("9a5a32"));
        float h = 11 + 2.5f * Mathf.Sin(Clock * 11) + 1.5f * Mathf.Sin(Clock * 27);
        DrawColoredPolygon(new[] { at + new Vector2(-4, 3) * k, at + new Vector2(0.8f * Mathf.Sin(Clock * 7), -h) * k, at + new Vector2(4, 3) * k }, new Color("ffd36b"));
        DrawColoredPolygon(new[] { at + new Vector2(-2, 3) * k, at + new Vector2(0, -h * 0.5f) * k, at + new Vector2(2, 3) * k }, new Color("fff6d0"));
    }

    protected void Stars(Rect2 area, int count, float alpha, int seed = 3)
    {
        var random = new Random(seed);
        for (int k = 0; k < count; k++)
        {
            var c = area.Position + new Vector2((float)random.NextDouble() * area.Size.X, (float)random.NextDouble() * area.Size.Y);
            float phase = (float)random.NextDouble() * Mathf.Tau, r = 1 + (float)random.NextDouble() * 1.4f;
            DrawCircle(c, r, new Color(1, 0.95f, 0.8f, alpha * (0.6f + 0.4f * Mathf.Sin(Clock * 1.7f + phase))));
        }
    }

    /// <summary>Roche taillée au ciseau, pour une salle sans décor.</summary>
    protected void Rock(Rect2 area, int seed = 11)
    {
        DrawRect(area, new Color("c3a276"));
        var random = new Random(seed);
        for (int k = 0; k < 420; k++)
        {
            var p = area.Position + new Vector2((float)random.NextDouble() * area.Size.X, (float)random.NextDouble() * area.Size.Y);
            float l = 8 + (float)random.NextDouble() * 16;
            DrawLine(p, p + new Vector2(l * 0.6f, l), new Color(random.Next(2) == 0 ? new Color("a5855b") : new Color("d9bb90"), 0.55f), 2);
        }
    }

    /// <summary>Une paroi peinte vue de face, à la hauteur voulue, décalée de « along » points vers la gauche.</summary>
    protected float Wall(Rect2 src, Rect2 view, float along, Texture2D? sheet = null, Color? tint = null)
    {
        float k = view.Size.Y / src.Size.Y, whole = src.Size.X * k;
        if (whole <= view.Size.X)
        {
            Rock(view);
            // Paroi haute et courte : on la montre en grand, et le regard descend le long du mur.
            float big = Math.Min(view.Size.X / src.Size.X, k * 1.9f);
            if (big > k * 1.15f)
            {
                float seen = view.Size.Y / big, down = (src.Size.Y - seen) * Mathf.Clamp(along, 0, 1);
                DrawTextureRectRegion(sheet ?? Walls!.Sheet(true), new Rect2(view.Position + new Vector2((view.Size.X - src.Size.X * big) / 2, 0), new Vector2(src.Size.X * big, view.Size.Y)), new Rect2(src.Position + new Vector2(0, down), new Vector2(src.Size.X, seen)), tint);
                return 0;
            }
            DrawTextureRectRegion(sheet ?? Walls!.Sheet(true), new Rect2(view.Position + new Vector2((view.Size.X - whole) / 2, 0), new Vector2(whole, view.Size.Y)), src, tint);
            return 0;
        }
        float slide = (whole - view.Size.X) * Mathf.Clamp(along, 0, 1);
        DrawTextureRectRegion(sheet ?? Walls!.Sheet(true), view, new Rect2(src.Position + new Vector2(slide / k, 0), new Vector2(view.Size.X / k, src.Size.Y)), tint);
        return slide;
    }

    /// <summary>« paroi:J/g » → sa place dans l'image des parois.</summary>
    protected Rect2? WallOf(string image)
    {
        if (!image.StartsWith("paroi:")) return null;
        var parts = image[6..].Split('/');
        return Walls?.Area(parts[0], parts[1]);
    }

    protected bool Seen(string effect) { for (int k = 0; k <= Index; k++) if (Steps[k].Effect == effect) return true; return false; }
}

/// <summary>La vie du roi : le soleil se lève sur son avènement et se couche sur sa mort, derrière la cime thébaine.</summary>
public partial class ReignStage : BookStage
{
    private static readonly (float At, Color Top, Color Low)[] Skies =
    {
        (0, new("2c3f66"), new("f0a56a")), (0.2f, new("5fa0c8"), new("fbe3b0")), (0.6f, new("4a93c4"), new("f6e6bd")),
        (0.88f, new("5b4a7a"), new("ef7f45")), (1, new("0d1b33"), new("6b3a4c")),
    };

    private static (Color Top, Color Low) Sky(float d)
    {
        for (int k = 1; k < Skies.Length; k++)
            if (d <= Skies[k].At)
            {
                float t = (d - Skies[k - 1].At) / (Skies[k].At - Skies[k - 1].At);
                return (Skies[k - 1].Top.Lerp(Skies[k].Top, t), Skies[k - 1].Low.Lerp(Skies[k].Low, t));
            }
        return (Skies[^1].Top, Skies[^1].Low);
    }

    public override void _Draw()
    {
        float last = Math.Max(1, Steps.Count - 1);
        float day = Mathf.Lerp(From / last, Index / last, During(0, 2.4f));
        var (top, low) = Sky(day);
        DrawPolygon(new[] { Vector2.Zero, new(W, 0), new(W, 400), new(0, 400) }, new[] { top, top, low, low });
        if (day > 0.86f) Stars(new Rect2(0, 0, W, 260), 90, (day - 0.86f) / 0.14f);
        float a = Mathf.Pi * (1.02f - 1.04f * day);
        var sun = new Vector2(W / 2 + Mathf.Cos(a) * 390, 385 - Mathf.Sin(a) * 320);
        Glow(sun, 190, new Color("ffd070", 0.75f));
        DrawCircle(sun, 30, new Color("fff0b8"), true, -1, true);

        var light = new Color(0.45f, 0.42f, 0.55f).Lerp(Colors.White, Mathf.Clamp(Mathf.Sin(Mathf.Pi * Mathf.Clamp(day, 0.05f, 0.97f)) * 1.6f, 0, 1));
        // La cime en forme de pyramide, puis la falaise de Deir el-Bahari.
        Vector2[] far = { new(0, 400), new(0, 330), new(90, 318), new(200, 270), new(300, 214), new(362, 176), new(420, 220), new(510, 262), new(640, 282), new(760, 316), new(W, 322), new(W, 400) };
        DrawColoredPolygon(far, new Color("c89a68") * light);
        DrawColoredPolygon(new Vector2[] { new(362, 176), new(420, 220), new(510, 262), new(640, 282), new(760, 316), new(W, 322), new(W, 400), new(395, 400) }, new Color("a97b50") * light);
        DrawColoredPolygon(new Vector2[] { new(0, 400), new(0, 372), new(260, 358), new(520, 364), new(W, 356), new(W, 400) }, new Color("ddb983") * light);
        // La bande cultivée et le Nil.
        DrawRect(new Rect2(0, 398, W, 22), new Color("6f8f4a") * light);
        DrawPolygon(new Vector2[] { new(0, 420), new(W, 420), new(W, H), new(0, H) }, new[] { new Color("5f9fb0") * light, new Color("5f9fb0") * light, new Color("1f5663") * light, new Color("1f5663") * light });
        for (int k = 0; k < 44; k++)
        {
            float y = 428 + k * 3f, x = (k * 197 + Clock * (10 + k % 5 * 4)) % (W + 120) - 60;
            DrawLine(new Vector2(x, y), new Vector2(x + 26 + k % 4 * 12, y), new Color(low, 0.35f), 2);
        }
        DrawRect(new Rect2(sun.X - 26, 420, 52, H - 420), new Color("ffe09a", 0.10f));

        if (From != Index && Picture(Steps[From].Image) is { } before) Put(before, new Vector2(W / 2 - 160 * During(0, 0.7f), 300), new Vector2(430, 360), 1 - During(0, 0.6f));
        if (WallOf(Now.Image) is { } wall)
        {
            var view = new Rect2(120, 110, 640, 330);
            DrawRect(view.Grow(6), new Color("3b2616", During(0.3f, 1)));
            Wall(wall, view, During(1, Now.Seconds), tint: new Color(1, 1, 1, During(0.3f, 1.2f)));
        }
        else if (Picture(Now.Image) is { } tex)
        {
            float arrive = During(0.2f, 1.2f);
            bool archive = Now.Image.StartsWith("archive:");
            var c = new Vector2(W / 2 + 120 * (1 - arrive), 296 + 3 * Mathf.Sin(Clock * 1.2f));
            if (archive)
            {
                var size = tex.GetSize() * Math.Min(560 / tex.GetSize().X, 350 / tex.GetSize().Y);
                DrawRect(new Rect2(c - size / 2, size).Grow(9), new Color(KnowledgeTheme.PapyrusLight, arrive));
            }
            else Glow(c, 260, new Color(1, 0.95f, 0.8f, 0.35f * arrive));
            Put(tex, c, archive ? new Vector2(560, 350) : new Vector2(430, 360), arrive);
        }
        // La frise du règne.
        const float y0 = 512;
        DrawRect(new Rect2(0, 478, W, 82), new Color("140d08", 0.55f));
        DrawLine(new Vector2(70, y0), new Vector2(W - 70, y0), new Color(KnowledgeTheme.Papyrus, 0.5f), 2);
        DrawLine(new Vector2(70, y0), new Vector2(70 + (W - 140) * day, y0), KnowledgeTheme.Gold, 4);
        for (int k = 0; k < Steps.Count; k++)
        {
            var c = new Vector2(70 + (W - 140) * k / last, y0);
            DrawCircle(c, k == Index ? 8 : 5, k <= Index ? KnowledgeTheme.Gold : new Color("8d7a60"), true, -1, true);
        }
        Say(TombBook.Capital(Now.Date), new Vector2(70 + (W - 140) * Index / last, y0 + 32), 20, KnowledgeTheme.Gold, KnowledgeTheme.TitleFont);
    }
}

/// <summary>Le plan d'une tombe couché dans la scène, l'entrée à gauche.</summary>
public sealed class PlanView
{
    public readonly TombPlan Plan;
    public readonly TombDefinition Tomb;
    public readonly float Cell;
    private readonly bool _swap, _flipX;
    private readonly Vector2 _origin;
    private readonly int _x0, _y0, _x1, _y1;
    private readonly Vector2[] _centers;

    public PlanView(string id, Rect2 area)
    {
        Tomb = TombScene.LoadDefinition(id);
        Plan = new TombPlan(Tomb);
        (_x0, _x1, _y0, _y1) = (Plan.Cells.Min(c => c.X), Plan.Cells.Max(c => c.X), Plan.Cells.Min(c => c.Y), Plan.Cells.Max(c => c.Y));
        _swap = _y1 - _y0 > _x1 - _x0;
        float wide = (_swap ? _y1 - _y0 : _x1 - _x0) + 1, tall = (_swap ? _x1 - _x0 : _y1 - _y0) + 1;
        Cell = Math.Min(area.Size.X / wide, area.Size.Y / tall);
        _origin = area.Position + (area.Size - new Vector2(wide, tall) * Cell) / 2;
        // L'entrée à gauche : on retourne la tombe si sa première salle tombe du mauvais côté.
        var first = Plan.Cells[Plan.RoomCells[0][0]];
        var burial = Plan.Cells[Plan.RoomCells[Plan.BurialRoom][0]];
        _flipX = _swap ? first.Y > burial.Y : first.X > burial.X;
        _centers = Plan.RoomCells.Select(cells => cells.Aggregate(Vector2.Zero, (s, k) => s + Rect(k).GetCenter()) / Math.Max(1, cells.Count)).ToArray();
    }

    public Rect2 Rect(int cell) { var c = Plan.Cells[cell]; return At(c.X, c.Y); }

    public Rect2 At(int x, int y)
    {
        float u = _swap ? y - _y0 : x - _x0, v = _swap ? x - _x0 : y - _y0;
        // Deux retournements valent un demi-tour : la gauche reste à gauche quand on avance.
        if (_flipX) u = (_swap ? _y1 - _y0 : _x1 - _x0) - u;
        if (_flipX != _swap) v = (_swap ? _x1 - _x0 : _y1 - _y0) - v;
        return new Rect2(_origin + new Vector2(u, v) * Cell, Vector2.One * Cell);
    }

    public int Room(string id) => Tomb.Rooms.FindIndex(r => r.Id == id);
    public Vector2 Center(int room) => _centers[room];

    /// <summary>Le chemin d'une salle à l'autre, par les portes : on remonte jusqu'à la salle commune, puis on redescend.</summary>
    public List<Vector2> Path(int from, int to)
    {
        List<int> Up(int r) { var l = new List<int> { r }; while (r > 0) l.Add(r = Plan.ParentRoom[r]); return l; }
        List<int> a = Up(from), b = Up(to);
        int common = a.First(b.Contains);
        return a.TakeWhile(r => r != common).Append(common).Concat(b.TakeWhile(r => r != common).Reverse()).Select(Center).ToList();
    }

    public static Vector2 Along(List<Vector2> path, float t)
    {
        float whole = 0;
        for (int k = 1; k < path.Count; k++) whole += path[k].DistanceTo(path[k - 1]);
        float left = whole * Mathf.Clamp(t, 0, 1);
        for (int k = 1; k < path.Count; k++)
        {
            float d = path[k].DistanceTo(path[k - 1]);
            if (left <= d) return path[k - 1].Lerp(path[k], d > 0 ? left / d : 0);
            left -= d;
        }
        return path[^1];
    }
}

/// <summary>Visite à la lampe : la flamme suit le plan de salle en salle, et la paroi de la salle s'éclaire dessous.</summary>
public partial class VisitStage : BookStage
{
    private PlanView _plan = null!;
    private List<Vector2> _path = new();
    private const float Floor = 286;

    public override string Note => "Plan de la tombe. Les parois sont celles du jeu : vrais textes, disposition composée. Clique une salle éclairée pour y aller.";

    protected override void Build()
    {
        _plan ??= new PlanView(Book.Id, new Rect2(26, 40, W - 52, Floor - 76));
        MouseDefaultCursorShape = CursorShape.PointingHand;
    }

    protected override void Entered()
    {
        Build();
        int to = _plan.Room(Now.Room), from = From == Index ? 0 : _plan.Room(Steps[From].Room);
        _path = _plan.Path(from, to);
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click) return;
        for (int k = 0; k < _plan.Plan.Cells.Count; k++)
        {
            if (!_plan.Rect(k).Grow(3).HasPoint(click.Position)) continue;
            string id = _plan.Tomb.Rooms[_plan.Plan.Cells[k].Room].Id;
            int step = Steps.FindIndex(s => s.Room == id);
            if (step < 0) continue;
            Jump(step);
            AcceptEvent();
            return;
        }
    }

    public override void _Draw()
    {
        float walk = During(0, 2.2f);
        var lamp = PlanView.Along(_path, walk);
        // La paroi d'abord : la nuit la recouvre, puis le plan se pose au-dessus.
        var view = new Rect2(0, Floor, W, H - Floor);
        float along = During(2, Now.Seconds - 0.5f);
        string side = Now.Image.StartsWith("paroi:") ? Now.Image[6..] : "";
        bool shown = Now.Image.Length > 0 && side.Length == 0; // l'étape a son image : elle passe devant la paroi
        var wall = side.Length > 0 ? WallOf(Now.Image) : shown ? null : along < 0.5f ? Walls?.Area(Now.Room, "g") ?? Walls?.Area(Now.Room, "d") : Walls?.Area(Now.Room, "d") ?? Walls?.Area(Now.Room, "g");
        bool two = side.Length == 0 && !shown && Walls?.Area(Now.Room, "g") != null && Walls?.Area(Now.Room, "d") != null;
        float pan = two ? (along < 0.5f ? along * 2 : (along - 0.5f) * 2) : along;
        if (wall is { } w) Wall(w, view, pan);
        else
        {
            Rock(view, 11 + Index);
            if (Picture(Now.Image) is { } tex)
            {
                bool archive = Now.Image.StartsWith("archive:");
                Put(tex, new Vector2(W / 2, Floor + (H - Floor) / 2 + 4), new Vector2(620, archive ? 262 : 240));
            }
        }
        var flame = new Vector2(Mathf.Lerp(-120, 200, walk) + (W - 400) * (two ? pan : along), Floor + 120 + 6 * Mathf.Sin(Clock * 2));
        Dark(flame, 430 + 260 * During(2.2f, 5));
        DrawRect(new Rect2(0, 0, W, Floor), new Color("1a110b"));
        DrawRect(new Rect2(0, Floor - 3, W, 3), KnowledgeTheme.GoldDark);

        int here = _plan.Room(Now.Room);
        for (int k = 0; k < _plan.Plan.Cells.Count; k++)
        {
            int room = _plan.Plan.Cells[k].Room;
            string id = _plan.Tomb.Rooms[room].Id;
            int step = Steps.FindIndex(s => s.Room == id);
            var color = room == here ? new Color("f0c56c") : step >= 0 && step < Index ? new Color("b98d55") : step >= 0 || RoomOpen(id) ? new Color("6d4f33") : new Color("38281b");
            var r = _plan.Rect(k);
            float near = Mathf.Clamp(1 - r.GetCenter().DistanceTo(lamp) / 90, 0, 1);
            DrawRect(r.Grow(0.4f), color.Lerp(new Color("ffe9ae"), near * 0.5f));
        }
        foreach (int cell in _plan.Plan.Pillars.Keys) DrawRect(_plan.At(cell % _plan.Plan.Width, cell / _plan.Plan.Width).Grow(-0.5f), new Color("241810"));
        for (int k = 1; k < _path.Count; k++) DrawDashedLine(_path[k - 1], _path[k], new Color("ffe9ae", 0.35f), 2, 6);
        Lamp(lamp, 0.8f);
        var name = _plan.Tomb.Rooms[here];
        Say($"{name.Id}. {name.Name}", new Vector2(W / 2, 28), 21, KnowledgeTheme.Gold, KnowledgeTheme.TitleFont);
        Say($"{name.Length:0.#} m de long, {name.Width:0.#} m de large, {name.Height:0.#} m de haut{(name.Drop > 0 ? $", descend de {name.Drop:0.#} m" : "")}".Replace('.', ','), new Vector2(W / 2, Floor - 14), 16, KnowledgeTheme.Papyrus, KnowledgeTheme.BodyFont);
    }
}

/// <summary>Le voyage de la momie ou du trésor, sur le relief de la montagne thébaine.</summary>
public partial class JourneyStage : BookStage
{
    private Texture2D _relief = null!;
    private Vector2 _eye;
    private float _wide = 1500;
    public override string Note => "Relief : Copernicus DEM. Les villes lointaines sont posées au bord de la carte, hors échelle.";

    protected override void Build() { _relief = GD.Load<Texture2D>("res://assets/vallee/relief.png"); Entered(); (_eye, _wide) = Aim(); }

    private static Vector2 Spot(RoyalBook.Step s) => RoyalBook.Places[s.Place] is var p ? new(p.X, p.Y) : default;

    /// <summary>La caméra serre les deux bouts du trajet.</summary>
    private (Vector2, float) Aim()
    {
        Vector2 a = Spot(Steps[From]), b = Spot(Now);
        float wide = Mathf.Clamp(Math.Max(Math.Abs(a.X - b.X) * 1.7f, Math.Abs(a.Y - b.Y) * 2.7f) + 260, 620, 1900);
        var eye = (a + b) / 2 + new Vector2(0, -wide * 0.04f);
        float tall = wide * H / W;
        return (new Vector2(Mathf.Clamp(eye.X, wide / 2, Math.Max(wide / 2, 2032 - wide / 2)), Mathf.Clamp(eye.Y, tall / 2, Math.Max(tall / 2, 1328 - tall / 2))), wide);
    }

    private static Vector2 Curve(Vector2 a, Vector2 b, float t)
    {
        var side = (b - a).Orthogonal() * 0.16f;
        return a.Lerp(b, t) + side * 4 * t * (1 - t);
    }

    public override void _Draw()
    {
        if (_relief == null) return;
        var (eye, wide) = Aim();
        float smooth = Mathf.Clamp((float)GetProcessDeltaTime() * 2.2f, 0, 1);
        if (T < 0.001f && From == Index) smooth = 1;
        _eye = _eye.Lerp(eye, smooth);
        _wide = Mathf.Lerp(_wide, wide, smooth);
        float k = W / _wide;
        var corner = _eye - new Vector2(W, H) / 2 / k;
        DrawRect(new Rect2(0, 0, W, H), new Color("3c2920"));
        DrawTextureRectRegion(_relief, new Rect2(0, 0, W, H), new Rect2(corner, new Vector2(W, H) / k));
        DrawRect(new Rect2(0, 0, W, H), new Color("2a1408", 0.28f));
        Vector2 On(Vector2 p) => (p - corner) * k;

        var seen = new HashSet<string>();
        for (int s = 1; s <= Index; s++)
        {
            Vector2 a = Spot(Steps[s - 1]), b = Spot(Steps[s]);
            if (a == b) continue;
            float upTo = s < Index ? 1 : From == Index - 1 || From == Index ? During(0.4f, 3.4f) : 1;
            for (float t = 0; t < upTo; t += 0.03f) DrawCircle(On(Curve(a, b, t)), s == Index ? 3.4f : 2.4f, s == Index ? KnowledgeTheme.Gold : new Color(KnowledgeTheme.Papyrus, 0.6f));
        }
        for (int s = 0; s <= Index; s++)
        {
            if (!seen.Add(Steps[s].Place)) continue;
            bool here = Steps[s].Place == Now.Place;
            var at = On(Spot(Steps[s]));
            DrawCircle(at, here ? 9 : 6, KnowledgeTheme.Ink, true, -1, true);
            DrawCircle(at, here ? 6 : 4, here ? KnowledgeTheme.Gold : KnowledgeTheme.Papyrus, true, -1, true);
        }
        // Le nom du lieu où l'on est, et de celui d'où l'on vient : les autres se chevaucheraient.
        if (From != Index && Steps[From].Place != Now.Place) Say(RoyalBook.Places[Steps[From].Place].Name, On(Spot(Steps[From])) + new Vector2(0, 28), 17, KnowledgeTheme.Papyrus, halo: KnowledgeTheme.Ink);
        Say(RoyalBook.Places[Now.Place].Name, On(Spot(Now)) + new Vector2(0, 32), 21, KnowledgeTheme.Gold, KnowledgeTheme.TitleFont, halo: KnowledgeTheme.Ink);

        float go = From == Index ? 1 : During(0.4f, 3.4f);
        var spot = On(Curve(Spot(Steps[From]), Spot(Now), go));
        if (Picture("cercueil_dore_couche") is { } coffin && Book.Id != "kv62") Put(coffin, spot + new Vector2(0, -22 + 2 * Mathf.Sin(Clock * 6) * (go < 1 ? 1 : 0)), new Vector2(66, 50));
        else if (Picture("coffre_dore") is { } chest) Put(chest, spot + new Vector2(0, -22), new Vector2(56, 46));

        // L'image de l'étape, dans le coin libre.
        float show = During(1.4f, 2.4f);
        if (Picture(Now.Image) is { } tex)
        {
            var size = tex.GetSize() * Math.Min(270 / tex.GetSize().X, 230 / tex.GetSize().Y);
            bool left = On(Spot(Now)).X > W / 2;
            var card = new Rect2(new Vector2(left ? 24 : W - 24 - size.X - 24, 24 - 20 * (1 - show)), size + new Vector2(24, 24));
            DrawRect(card, new Color(KnowledgeTheme.PapyrusLight, 0.95f * show));
            DrawRect(card, new Color(KnowledgeTheme.GoldDark, show), false, 2);
            DrawTextureRect(tex, new Rect2(card.Position + new Vector2(12, 12), size), false, new Color(1, 1, 1, show));
        }
        if (Now.Date.Length > 0)
        {
            DrawRect(new Rect2(0, H - 44, W, 44), new Color("140d08", 0.6f));
            Say(TombBook.Capital(Now.Date), new Vector2(W / 2, H - 14), 22, KnowledgeTheme.Gold, KnowledgeTheme.TitleFont);
        }
    }
}

/// <summary>Les images d'archive et les parois, l'une après l'autre, avec un lent mouvement vers le détail.</summary>
public partial class GalleryStage : BookStage
{
    private void Plate(RoyalBook.Step s, float alpha, float t, float seconds)
    {
        float zoom = 1 + 0.10f * Mathf.Clamp(t / seconds, 0, 1);
        if (WallOf(s.Image) is { } wall)
        {
            var view = new Rect2(0, 60, W, 440);
            Wall(wall, view, Ease((t - 1) / (seconds - 2)), tint: new Color(1, 1, 1, alpha));
            return;
        }
        if (Picture(s.Image) is not { } tex) return;
        var c = new Vector2(W / 2, H / 2);
        if (s.Image.StartsWith("archive:"))
        {
            var size = tex.GetSize() * Math.Min((W - 60) / tex.GetSize().X, (H - 50) / tex.GetSize().Y);
            var frame = new Rect2(c - size / 2, size);
            DrawRect(frame.Grow(8), new Color(KnowledgeTheme.Papyrus, alpha));
            // On approche en resserrant la part montrée : le cadre, lui, ne bouge pas.
            var part = tex.GetSize() / zoom;
            DrawTextureRectRegion(tex, frame, new Rect2((tex.GetSize() - part) / 2, part), new Color(1, 1, 1, alpha));
        }
        else
        {
            Glow(c, 330, new Color("ffce80", 0.45f * alpha));
            Put(tex, c, new Vector2(560, 440), alpha, zoom);
        }
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(0, 0, W, H), new Color("1c130d"));
        float fade = During(0, 0.8f);
        if (From != Index && fade < 1) Plate(Steps[From], 1 - fade, Steps[From].Seconds, Steps[From].Seconds);
        Plate(Now, fade, T, Now.Seconds);
    }
}
