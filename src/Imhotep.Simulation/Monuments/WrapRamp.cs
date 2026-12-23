using System.Linq;

namespace Imhotep.Simulation.Monuments;

/// <summary>
/// Rampe qui s'enroule autour d'une pyramide lisse, posée sur ses propres gradins. Elle part du sommet de la rampe frontale (ouest)
/// et passe par les faces sud, est, nord puis ouest. C'est une suite de tronçons d'un bloc de long, bâtis dans l'ordre.
///
/// Repère d'une face : « a » avance dans le sens de la montée, « l » s'enfonce vers le cœur depuis le bord extérieur.
/// Les quatre faces se déduisent l'une de l'autre par rotation.
/// </summary>
public sealed class WrapRamp
{
    /// <param name="Face">0 ouest, 1 sud, 2 est, 3 nord.</param>
    /// <param name="Top">Hauteur, en assises, au bout du tronçon.</param>
    /// <param name="Step">Rang dans la pente (0 = le plus bas) ; -1 pour un palier.</param>
    /// <param name="Reach">Première assise dont l'accès a besoin de ce tronçon.</param>
    /// <param name="X">Milieu du tronçon, en tuiles ; pour un angle, milieu du palier.</param>
    /// <param name="InX">Direction du cœur de la pyramide : les montants marchent de ce côté.</param>
    /// <param name="Waypoint">Point où l'itinéraire peut tourner.</param>
    /// <param name="Along">Rang du tronçon le long de la face, et retrait de la pyramide à cette hauteur, en blocs.</param>
    public readonly record struct Column(int Face, int Top, int Step, int Reach, float X, float Y, int InX, int InY, bool Waypoint, (int BX, int BY)[] Cells, int Need, int Volume, int Along, int Inset);

    public int Width { get; }

    /// <summary>
    /// Écart des voies vers le cœur au milieu du tronçon, en tuiles. Toutes les deux assises la pyramide recule d'un bloc : la
    /// rampe suit en biais, sans à-coup, et chacun marche en ligne droite d'un angle à l'autre.
    /// </summary>
    public float Drift(int c)
    {
        var col = Columns[c];
        float climbed = col.Step < 0 ? col.Top % 2 : (col.Top - 1) % 2 + (col.Step + 0.5f) / _run;
        return (climbed / 2f - 0.5f) / 2f;
    }

    /// <summary>Écart de chaque voie au milieu, en tuiles.</summary>
    public float LaneOffset { get; }
    public IReadOnlyList<Column> Columns { get; }
    /// <summary>Palier de départ, en haut de la rampe frontale (tuiles).</summary>
    public float LandingX { get; }
    public float LandingY { get; }

    private readonly int _n, _ox, _oy, _run;
    private readonly int[] _at;
    private static readonly (int x, int y)[] Inward = { (1, 0), (0, -1), (-1, 0), (0, 1) };

    public WrapRamp(MonumentPlan plan)
    {
        var def = plan.Definition;
        (_n, _ox, _oy, _run) = (def.Base.Width, plan.OriginBX, plan.OriginBY, def.Ramp.Wrap?.Run ?? 1);
        if (def.Ramp.Wrap is not { } wrap)
        {
            // Rampe frontale seule : aucun tronçon, mais les mêmes règles de circulation sur les assises.
            _at = new int[_n * _n];
            Array.Fill(_at, -1);
            Columns = Array.Empty<Column>();
            return;
        }
        int w = wrap.Width;
        Width = w;
        LaneOffset = 0.325f; // chaque voie garde 1,7 m du bord, même au plus étroit
        _at = new int[_n * _n];
        Array.Fill(_at, -1);

        int top = wrap.StartCourse, face = 0, a = (_n + def.Ramp.Width) / 2;
        LandingX = (_ox + Inset(top) - w / 2f) / 2f;
        LandingY = (_oy + _n / 2f) / 2f;
        var columns = new List<Column>();
        void Add(int at, int inset, int height, int step, bool corner, int cornerAt)
        {
            var cells = Enumerable.Range(inset - w, w).Select(l => Cell(face, at, l)).Where(c => BaseAt(c.x, c.y) < height).ToArray();
            int volume = cells.Sum(c => height - BaseAt(c.x, c.y));
            foreach (var (x, y) in cells) _at[(y - _oy) * _n + x - _ox] = columns.Count;
            float along = corner ? cornerAt + w / 2f : at + 0.5f;
            var (px, py) = Point(face, along, inset - w / 2f);
            var (ix, iy) = Inward[face];
            if (corner) { var next = Inward[(face + 1) % 4]; (ix, iy) = (ix + next.x, iy + next.y); }
            int need = Math.Max(1, (volume * def.Ramp.LoadsPerCourse + 3) / 4);
            columns.Add(new Column(face, height, step, step < 0 ? height + 1 : height, px / 2f, py / 2f, ix, iy, corner ? at == cornerAt : step == _run - 1, cells, need, volume, at, inset));
        }
        while (top < wrap.UntilCourse)
        {
            if (a + _run <= _n - Inset(top + 1))
            {
                for (int k = 0; k < _run; k++) Add(a++, Inset(top), top + 1, k, false, 0);
                top++;
                continue;
            }
            int corner = _n - Inset(top);
            while (a < corner) Add(a++, Inset(top), top, -1, false, 0);
            // Plus assez de place pour une pente sur la face suivante : la rampe s'arrête là.
            if (Inset(top) + _run > _n - Inset(top + 1)) break;
            for (int k = 0; k < w; k++) Add(corner + k, Inset(top), top, -1, true, corner);
            face = (face + 1) % 4;
            a = Inset(top);
        }
        while (columns.Count > 0 && columns[^1].Step < 0) columns.RemoveAt(columns.Count - 1); // un palier final ne mène nulle part
        for (int k = 0; k < _at.Length; k++) if (_at[k] >= columns.Count) _at[k] = -1;
        Columns = columns;
    }

    private static int Inset(int layer) => layer / 2;

    /// <summary>Case d'une face, à « a » blocs dans le sens de la montée et « l » blocs du bord de la base.</summary>
    public (int x, int y) Cell(int face, int a, int l) => face switch
    {
        0 => (_ox + l, _oy + a),
        1 => (_ox + a, _oy + _n - 1 - l),
        2 => (_ox + _n - 1 - l, _oy + _n - 1 - a),
        _ => (_ox + _n - 1 - a, _oy + l),
    };

    private (float x, float y) Point(int face, float a, float l) => face switch
    {
        0 => (_ox + l, _oy + a),
        1 => (_ox + a, _oy + _n - l),
        2 => (_ox + _n - l, _oy + _n - a),
        _ => (_ox + _n - a, _oy + l),
    };

    private bool Inside(int bx, int by) => bx >= _ox && by >= _oy && bx < _ox + _n && by < _oy + _n;

    /// <summary>Tronçon qui occupe une case, -1 si aucun.</summary>
    public int ColumnAt(int bx, int by) => Inside(bx, by) ? _at[(by - _oy) * _n + bx - _ox] : -1;

    /// <summary>Hauteur de la pyramide achevée sous une case : la rampe s'y appuie.</summary>
    public int BaseAt(int bx, int by)
    {
        int x = bx - _ox, y = by - _oy;
        return Inside(bx, by) ? 2 * Math.Min(Math.Min(x, y), Math.Min(_n - 1 - x, _n - 1 - y)) + 2 : 0;
    }

    /// <summary>Dernier tronçon nécessaire pour amener des blocs à une assise ; -1 si la rampe frontale suffit.</summary>
    public int LastFor(int layer)
    {
        int last = -1;
        for (int c = 0; c < Columns.Count && Columns[c].Reach <= layer; c++) last = c;
        return last;
    }

    /// <summary>Face par laquelle on arrive sur une assise.</summary>
    public int EntryFace(int layer) => LastFor(layer) is var c && c < 0 ? 0 : Columns[c].Face;

    /// <summary>Hauteur du sol d'un tronçon, en pente douce, au point (x, y) en tuiles.</summary>
    public float SurfaceAt(int c, float x, float y)
    {
        var col = Columns[c];
        if (col.Step < 0) return col.Top;
        float fx = x * 2f - MathF.Floor(x * 2f), fy = y * 2f - MathF.Floor(y * 2f);
        float t = col.Face switch { 0 => fy, 1 => fx, 2 => 1 - fy, _ => 1 - fx };
        return col.Top - 1 + (col.Step + t) / _run;
    }
}
