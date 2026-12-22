using Godot;
using Imhotep.Simulation.Knowledge;

namespace Imhotep.Game;

/// <summary>
/// Frise chronologique : périodes, monuments et personnages. Un monument non construit n'est qu'un point
/// sur l'axe ; une fois achevé, il prend sa silhouette et son nom. Molette : zoom. Glisser : déplacement.
/// </summary>
public partial class TimelineView : Control
{
    private const float BandH = 46, AxisY = 74, TagW = 252, TagH = 42, LaneGap = 5, PersonH = 22;
    private const float IconW = 42, MinNamed = 104, TagGap = 4;
    private const float MinYear = -3200, MaxYear = 450;

    public Action<string>? MonumentPicked;
    public Action<string>? PersonPicked;
    public string Selected = "";

    private KnowledgeBase _kb = null!;
    private Func<string, bool> _unlocked = null!, _revealed = null!;
    private float _scale = 1.6f, _origin = -2750;
    private bool _drag, _moved;
    private Vector2 _last;
    private readonly List<(Rect2 Box, string Id, bool Person)> _hits = new();

    public void Init(KnowledgeBase kb, Func<string, bool> unlocked, Func<string, bool> revealed)
    {
        (_kb, _unlocked, _revealed) = (kb, unlocked, revealed);
        ClipContents = true;
        Resized += () => { Clamp(); QueueRedraw(); };
    }

    /// <summary>Amène une période de l'histoire au centre de la vue.</summary>
    public void Focus(float start, float end, float maxScale = 6f)
    {
        float span = Math.Max(20, end - start);
        _scale = Math.Clamp(Size.X * 0.8f / span, FitScale, maxScale);
        _origin = (start + end) / 2 - Size.X / _scale / 2;
        Clamp();
        QueueRedraw();
    }

    public void ShowAll() => Focus(MinYear, MaxYear);

    private float FitScale => Math.Max(0.1f, Size.X / (MaxYear - MinYear));
    private float X(float year) => (year - _origin) * _scale;

    private void Clamp()
    {
        _scale = Math.Clamp(_scale, FitScale, 8f);
        _origin = Math.Clamp(_origin, MinYear, Math.Max(MinYear, MaxYear - Size.X / _scale));
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton mb)
        {
            if (mb.Pressed && mb.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
            {
                float year = _origin + mb.Position.X / _scale;
                _scale *= mb.ButtonIndex == MouseButton.WheelUp ? 1.2f : 1 / 1.2f;
                _scale = Math.Clamp(_scale, FitScale, 8f);
                _origin = year - mb.Position.X / _scale;
                Clamp();
                QueueRedraw();
                AcceptEvent();
            }
            else if (mb.ButtonIndex == MouseButton.Left)
            {
                if (mb.Pressed) { _drag = true; _moved = false; _last = mb.Position; }
                else { if (_drag && !_moved) Click(mb.Position); _drag = false; }
                AcceptEvent();
            }
        }
        else if (e is InputEventMouseMotion mm)
        {
            // Écart mesuré depuis le clic : un petit tremblement de la main reste un clic, pas un déplacement.
            if (_drag && (_moved || mm.Position.DistanceTo(_last) > 5))
            {
                _moved = true;
                _origin -= (mm.Position.X - _last.X) / _scale;
                _last = mm.Position;
                Clamp();
                QueueRedraw();
            }
            MouseDefaultCursorShape = _drag && _moved ? CursorShape.Drag : _hits.Any(h => h.Box.HasPoint(mm.Position)) ? CursorShape.PointingHand : CursorShape.Arrow;
        }
    }

    private void Click(Vector2 p)
    {
        for (int i = _hits.Count - 1; i >= 0; i--)
        {
            if (!_hits[i].Box.HasPoint(p)) continue;
            // Djéser est à la fois un roi et un monument : le préfixe évite de surligner les deux.
            Selected = (_hits[i].Person ? "p:" : "m:") + _hits[i].Id;
            if (_hits[i].Person) PersonPicked?.Invoke(_hits[i].Id); else MonumentPicked?.Invoke(_hits[i].Id);
            QueueRedraw();
            return;
        }
        if (p.Y < BandH && _kb.Periods.FirstOrDefault(x => p.X >= X(x.Start) && p.X < X(x.End)) is { } period) Focus(period.Start, period.End);
    }

    public override string _GetTooltip(Vector2 at)
    {
        for (int i = _hits.Count - 1; i >= 0; i--)
            if (_hits[i].Box.HasPoint(at))
                return _hits[i].Person ? _kb.Person(_hits[i].Id)!.Title : _kb.Entry(_hits[i].Id)!.Name + (_unlocked(_hits[i].Id) ? "" : " (à construire)");
        return at.Y < BandH ? _kb.Periods.FirstOrDefault(x => at.X >= X(x.Start) && at.X < X(x.End))?.Summary ?? "" : "";
    }

    public override void _Draw()
    {
        _hits.Clear();
        DrawRect(new Rect2(Vector2.Zero, Size), KnowledgeTheme.PapyrusLight);
        var body = KnowledgeTheme.BodyFont;

        foreach (var p in _kb.Periods)
        {
            float x0 = X(p.Start), x1 = X(p.End);
            if (x1 < 0 || x0 > Size.X) continue;
            var col = new Color(p.Color);
            DrawRect(new Rect2(x0, BandH, x1 - x0, Size.Y - BandH), new Color(col, 0.09f));
            DrawRect(new Rect2(x0, 0, x1 - x0, BandH), col.Lightened(0.35f));
            DrawLine(new Vector2(x0, 0), new Vector2(x0, Size.Y), new Color(KnowledgeTheme.Border, 0.35f), 1);
            // Le nom reste lisible quand la période déborde de l'écran.
            float left = Math.Max(x0, 0) + 8, room = Math.Min(x1, Size.X) - left - 6;
            Text(KnowledgeTheme.TitleFont, new Vector2(left, 21), p.Name, 17, KnowledgeTheme.Ink, room);
            Text(body, new Vector2(left, 38), p.Dynasties, 14, KnowledgeTheme.Ink, room);
        }
        DrawLine(new Vector2(0, BandH), new Vector2(Size.X, BandH), KnowledgeTheme.Border, 2);

        int step = new[] { 10, 20, 50, 100, 200, 500 }.First(s => s * _scale >= 74 || s == 500);
        for (int y = (int)Math.Floor(_origin / step) * step; X(y) < Size.X; y += step)
        {
            float x = X(y);
            DrawLine(new Vector2(x, AxisY - 6), new Vector2(x, AxisY), KnowledgeTheme.Border, 1);
            Text(body, new Vector2(x + 4, AxisY - 8), y == 0 ? "" : y < 0 ? $"−{-y}" : y.ToString(), 14, KnowledgeTheme.InkSoft, 80);
        }
        DrawLine(new Vector2(0, AxisY), new Vector2(Size.X, AxisY), KnowledgeTheme.Border, 2);

        DrawPeople(out float peopleTop);
        DrawMonuments(peopleTop);
    }

    private void DrawMonuments(float bottom)
    {
        // Chaque monument achevé garde au moins son icône à sa date ; son nom s'affiche dans la place libre à droite.
        var lanes = new List<List<(CatalogueEntry M, float X)>>();
        int maxLanes = Math.Max(1, (int)((bottom - AxisY - 30) / (TagH + LaneGap)));
        foreach (var m in _kb.Catalogue.OrderBy(m => m.Start))
        {
            float x = X(m.Start);
            if (!_unlocked(m.Id))
            {
                DrawCircle(new Vector2(x, AxisY), 6, KnowledgeTheme.PapyrusLight);
                DrawArc(new Vector2(x, AxisY), 6, 0, Mathf.Tau, 20, KnowledgeTheme.InkSoft, 1.5f, true);
                _hits.Add((new Rect2(x - 8, AxisY - 8, 16, 16), m.Id, false));
                continue;
            }
            // D'abord un rang où tout le monde garde son nom, puis un nouveau rang, enfin celui qui a le plus de place.
            var lane = lanes.Find(l => l[^1].X + TagW + TagGap <= x);
            if (lane == null && lanes.Count < maxLanes) lanes.Add(lane = new());
            if (lane == null && lanes.MinBy(l => l[^1].X) is { } widest && widest[^1].X + IconW + TagGap <= x) lane = widest;
            // Vraiment plus de place : le point doré reste cliquable, un zoom fait apparaître l'icône.
            lane?.Add((m, x));
            DrawCircle(new Vector2(x, AxisY), 7, KnowledgeTheme.Border);
            DrawCircle(new Vector2(x, AxisY), 5, KnowledgeTheme.Gold);
            _hits.Add((new Rect2(x - 8, AxisY - 8, 16, 16), m.Id, false));
        }
        for (int n = 0; n < lanes.Count; n++)
            foreach (var t in lanes[n]) DrawLine(new Vector2(t.X, AxisY + 7), new Vector2(t.X, LaneY(n) + TagH), new Color(KnowledgeTheme.GoldDark, 0.7f), 1.5f);
        for (int n = 0; n < lanes.Count; n++)
            for (int i = 0; i < lanes[n].Count; i++)
            {
                var (m, x) = lanes[n][i];
                float room = i + 1 < lanes[n].Count ? lanes[n][i + 1].X - x - TagGap : TagW;
                float width = room < MinNamed ? IconW : Math.Min(TagW, room);
                var box = new Rect2(x, LaneY(n), width, TagH);
                if (box.End.X < 0 || x > Size.X) continue;
                bool chosen = Selected == "m:" + m.Id;
                DrawStyleBox(KnowledgeTheme.Box(chosen ? KnowledgeTheme.Gold.Lightened(0.3f) : KnowledgeTheme.Papyrus, KnowledgeTheme.Border, chosen ? 2 : 1), box);
                MonumentIcon.Draw(this, m.Silhouette, box.Position + new Vector2(3, 3), 36, new Color("c99a55"), new Color("8a6236"));
                if (width > IconW)
                {
                    // Dans une étiquette étroite, le roi compte plus que « Tombe de… » ou « Pyramide de… ».
                    Text(KnowledgeTheme.BoldFont, box.Position + new Vector2(45, 18), width < 180 ? ShortName(m.Name) : m.Name, 15, KnowledgeTheme.Ink, width - 50);
                    Text(KnowledgeTheme.BodyFont, box.Position + new Vector2(45, 35), $"{m.Place} · {(m.Start < 0 ? $"−{-m.Start}" : m.Start)}", 14, KnowledgeTheme.InkSoft, width - 50);
                }
                _hits.Add((box, m.Id, false));
            }
    }

    private static string ShortName(string name)
    {
        foreach (var start in new[] { "Tombe de ", "Tombe d'", "Pyramide de ", "Pyramide d'", "Temple de ", "Temple d'" })
            if (name.StartsWith(start)) return char.ToUpper(name[start.Length]) + name[(start.Length + 1)..];
        return name;
    }

    private static float LaneY(int lane) => AxisY + 18 + lane * (TagH + LaneGap);

    private void DrawPeople(out float top)
    {
        var lanes = new List<List<(float A, float B)>>();
        var bars = new List<(Person P, float X, float W, int Lane)>();
        foreach (var p in _kb.People.Where(p => p.Role != "explorateur" && _revealed(p.Id)).OrderBy(p => p.Role != "pharaon").ThenBy(p => p.Start))
        {
            float x = X(p.Start), w = Math.Max(4, (p.End!.Value - p.Start) * _scale);
            float label = KnowledgeTheme.BodyFont.GetStringSize(p.Name, fontSize: 15).X + 14;
            float end = x + Math.Max(w, 6) + (label > w ? label : 0) + 6;
            // Les pharaons sont placés d'abord : s'il manque de la place, un règne passe avant un autre personnage.
            int lane = lanes.FindIndex(l => l.All(o => o.B < x || o.A > end));
            if (lane < 0 && lanes.Count < 7) { lane = lanes.Count; lanes.Add(new()); }
            if (lane < 0) continue;
            lanes[lane].Add((x, end));
            bars.Add((p, x, w, lane));
        }
        top = Size.Y - 34 - Math.Max(lanes.Count, 1) * PersonH;
        DrawRect(new Rect2(0, top - 24, Size.X, Size.Y - top + 24), new Color(KnowledgeTheme.PapyrusDark, 0.45f));
        DrawLine(new Vector2(0, top - 24), new Vector2(Size.X, top - 24), new Color(KnowledgeTheme.Border, 0.4f), 1);
        Text(KnowledgeTheme.TitleFont, new Vector2(10, top - 6), bars.Count > 0 ? "Règnes et personnages" : "Les personnages apparaîtront ici, à chaque monument achevé.", 16, KnowledgeTheme.InkSoft, Size.X - 20);
        foreach (var (p, x, w, lane) in bars)
        {
            if (x + w < 0 || x > Size.X) continue;
            var bar = new Rect2(x, top + 4 + lane * PersonH, w, PersonH - 5);
            float label = KnowledgeTheme.BodyFont.GetStringSize(p.Name, fontSize: 15).X + 14;
            bool inside = label <= w;
            DrawRect(bar, KnowledgeTheme.RoleColor(p.Role));
            if (Selected == "p:" + p.Id) DrawRect(bar.Grow(1), KnowledgeTheme.Ink, false, 2);
            Text(KnowledgeTheme.BodyFont, new Vector2(inside ? Math.Max(x, 0) + 6 : x + w + 5, bar.Position.Y + 14), p.Name, 15, inside ? new Color("fffaf0") : KnowledgeTheme.Ink, 260);
            _hits.Add((new Rect2(bar.Position, new Vector2(inside ? w : w + label, bar.Size.Y)), p.Id, true));
        }
        top -= 24;
    }

    private void Text(Font f, Vector2 at, string s, int size, Color c, float room)
    {
        if (room < 24 || s.Length == 0) return;
        // Coupe avec une ellipse plutôt qu'au milieu d'une lettre.
        if (f.GetStringSize(s, fontSize: size).X > room)
        {
            while (s.Length > 1 && f.GetStringSize(s + "…", fontSize: size).X > room) s = s[..^1];
            s = s.TrimEnd() + "…";
        }
        DrawString(f, at, s, HorizontalAlignment.Left, -1, size, c);
    }
}
