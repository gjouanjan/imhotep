using Godot;
using Imhotep.Simulation.Knowledge;

namespace Imhotep.Game;

/// <summary>
/// Arbre généalogique d'une famille. La place de chacun vient de familles.json, les traits de personnages.json :
/// plein = attesté, tirets = admis mais non prouvé, pointillés rouges = discuté.
/// </summary>
public partial class FamilyTreeView : Control
{
    private const float CardW = 142, CardH = 62, StepX = 164, StepY = 118, Pad = 12;

    public Action<string>? PersonPicked;
    public string Selected = "";

    private KnowledgeBase _kb = null!;
    private Func<string, bool> _revealed = null!;
    private Family? _family;

    public void Init(KnowledgeBase kb, Func<string, bool> revealed)
    {
        (_kb, _revealed) = (kb, revealed);
        MouseDefaultCursorShape = CursorShape.Arrow;
    }

    public void Show(Family f)
    {
        _family = f;
        CustomMinimumSize = new Vector2(f.Cells.Values.Max(c => c[0]) * StepX + CardW + Pad * 2, f.Cells.Values.Max(c => c[1]) * StepY + CardH + Pad * 2);
        QueueRedraw();
    }

    private static Rect2 Card(int[] cell) => new(Pad + cell[0] * StepX, Pad + cell[1] * StepY, CardW, CardH);

    private string? At(Vector2 p) => _family?.Cells.FirstOrDefault(c => Card(c.Value).HasPoint(p)).Key;

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseMotion mm) MouseDefaultCursorShape = At(mm.Position) != null ? CursorShape.PointingHand : CursorShape.Arrow;
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } mb && At(mb.Position) is { } id)
        {
            Selected = id;
            PersonPicked?.Invoke(id);
            QueueRedraw();
            AcceptEvent();
        }
    }

    public override void _Draw()
    {
        if (_family == null) return;
        foreach (var (id, cell) in _family.Cells)
        {
            var p = _kb.Person(id)!;
            foreach (var s in p.Spouses)
                if (_family.Cells.TryGetValue(s.Id, out var other) && other[1] == cell[1] && Math.Abs(other[0] - cell[0]) == 1)
                {
                    Rect2 a = Card(cell), b = Card(other);
                    if (a.Position.X > b.Position.X) (a, b) = (b, a);
                    float y = a.GetCenter().Y;
                    foreach (float dy in new[] { -2.5f, 2.5f }) Stroke(new Vector2(a.End.X, y + dy), new Vector2(b.Position.X, y + dy), s.Certainty, KnowledgeTheme.GoldDark);
                }
            DrawParents(p, cell);
        }
        foreach (var (id, cell) in _family.Cells) DrawCard(_kb.Person(id)!, Card(cell));
    }

    /// <summary>
    /// Un couple côte à côte donne un seul trait qui descend entre les deux. Sinon, ou si l'un des liens est
    /// moins sûr que l'autre, un trait par parent : la certitude se lit toujours lien par lien.
    /// </summary>
    private void DrawParents(Person p, int[] cell)
    {
        var child = Card(cell);
        int[]? f = null, m = null;
        if (p.Father != null) _family!.Cells.TryGetValue(p.Father.Id, out f);
        if (p.Mother != null) _family!.Cells.TryGetValue(p.Mother.Id, out m);
        var top = new Vector2(child.GetCenter().X, child.Position.Y);
        bool couple = f != null && m != null && p.Father!.Certainty == p.Mother!.Certainty && f[1] == m[1] && Math.Abs(f[0] - m[0]) == 1
            && (_kb.Person(p.Father!.Id)!.Spouses.Any(s => s.Id == p.Mother!.Id) || _kb.Person(p.Mother!.Id)!.Spouses.Any(s => s.Id == p.Father.Id));
        if (couple)
        {
            float x = (Card(f!).GetCenter().X + Card(m!).GetCenter().X) / 2;
            Elbow(new Vector2(x, Card(f!).GetCenter().Y + 3), top, p.Father!.Certainty, Card(f!).End.Y + 24);
            return;
        }
        // Le lien le plus sûr est tracé en dernier, donc au-dessus.
        foreach (var (link, cellOf, dy) in new[] { (p.Father, f, 32f), (p.Mother, m, 42f) }.Where(l => l.Item2 != null).OrderBy(l => l.Item1!.Certainty == "atteste"))
            Elbow(new Vector2(Card(cellOf!).GetCenter().X, Card(cellOf!).End.Y), top, link!.Certainty, Card(cellOf!).End.Y + dy);
    }

    private void Elbow(Vector2 from, Vector2 to, string certainty, float midY)
    {
        Stroke(from, new Vector2(from.X, midY), certainty, KnowledgeTheme.Border);
        if (Math.Abs(from.X - to.X) > 1) Stroke(new Vector2(from.X, midY), new Vector2(to.X, midY), certainty, KnowledgeTheme.Border);
        Stroke(new Vector2(to.X, midY), to, certainty, KnowledgeTheme.Border);
    }

    private void Stroke(Vector2 a, Vector2 b, string certainty, Color color)
    {
        if (certainty == "atteste") DrawLine(a, b, color, 2);
        else if (certainty == "hypothese") DrawDashedLine(a, b, color, 2, 8);
        else DrawDashedLine(a, b, KnowledgeTheme.Alert, 2, 3);
    }

    private void DrawCard(Person p, Rect2 r)
    {
        bool known = _revealed(p.Id);
        bool sel = Selected == p.Id;
        DrawStyleBox(KnowledgeTheme.Box(sel ? KnowledgeTheme.Gold.Lightened(0.35f) : known ? KnowledgeTheme.PapyrusLight : KnowledgeTheme.PapyrusDark, known ? KnowledgeTheme.Border : KnowledgeTheme.InkSoft, sel ? 3 : known ? 2 : 1), r);
        if (!known)
        {
            DrawString(KnowledgeTheme.TitleFont, r.Position + new Vector2(0, 38), "?", HorizontalAlignment.Center, CardW, 28, KnowledgeTheme.InkSoft);
            return;
        }
        DrawRect(new Rect2(r.Position + new Vector2(2, 2), new Vector2(6, CardH - 4)), KnowledgeTheme.RoleColor(p.Role));
        int size = 17;
        while (size > 14 && KnowledgeTheme.BoldFont.GetStringSize(p.Name, fontSize: size).X > CardW - 20) size--;
        if (KnowledgeTheme.BoldFont.GetStringSize(p.Name, fontSize: size).X > CardW - 20)
        {
            // Nom long : jusqu'à trois lignes, les dates restent dans le panneau de droite.
            DrawMultilineString(KnowledgeTheme.BoldFont, r.Position + new Vector2(14, 19), p.Name, HorizontalAlignment.Left, CardW - 18, 14, 3, KnowledgeTheme.Ink);
            return;
        }
        DrawString(KnowledgeTheme.BoldFont, r.Position + new Vector2(14, 26), p.Name, HorizontalAlignment.Left, CardW - 16, size, KnowledgeTheme.Ink);
        DrawString(KnowledgeTheme.BodyFont, r.Position + new Vector2(14, 47), p.DisplayDates, HorizontalAlignment.Left, CardW - 16, 14, KnowledgeTheme.InkSoft);
    }
}
