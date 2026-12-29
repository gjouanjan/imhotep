using Godot;
using Imhotep.Simulation.Excavation;

namespace Imhotep.Game;

/// <summary>Ce qui se bâtit pierre à pierre devant ou au-dessus des salles : la grande salle de Karnak, l'entrée de Louxor. Mesures en mètres depuis le milieu de la porte.</summary>
public abstract partial class BuiltView : Node2D
{
    protected TombSimulation _sim = null!;
    protected Vector2 _foot;
    private readonly List<Sledge> _sledges = new();

    /// <summary>Épaule d'un haleur, à l'écran : là où passe la corde.</summary>
    public Func<int, Vector2>? Shoulder;

    /// <summary>L'ouvrage est vu entier, du dehors : ce qui est dans ses salles ne se voit pas.</summary>
    public abstract bool Outside { get; }
    public abstract void NextLook();
    public abstract void OpenUp();
    /// <summary>Tout le chantier, puis l'ouvrage seul.</summary>
    public abstract Rect2 Site();
    public abstract Rect2 Close();
    public abstract bool Hides(float x, float y, float z);
    public abstract void Refresh(double delta);
    /// <summary>Le nom du roi écrit à cet endroit de l'écran, une fois la pierre sculptée ; null hors d'un cartouche.</summary>
    public abstract string? CartoucheAt(Vector2 world);
    /// <summary>Les sculpteurs sont assez descendus pour que l'on y lise des noms.</summary>
    public bool NamesShown => _sim.Raised && Enumerable.Range(0, 16).Any(b => _sim.RowsDone(b, FaceWork.Paint) > 9);
    /// <summary>Ce que porte un traîneau.</summary>
    protected abstract void Load(Sledge s);

    /// <summary>Point de l'écran d'un endroit du chantier.</summary>
    public Vector2 At(float x, float y, float z) => Position + P(x, y, z);
    internal static Vector2 P(float x, float y, float z) => Iso.ToScreen(x, y) - new Vector2(0, z * TombRenderer.DepthPx);
    protected Rect2 Around(params (float X, float Y, float Z)[] points)
    {
        var r = new Rect2(At(points[0].X, points[0].Y, points[0].Z), Vector2.Zero);
        foreach (var (x, y, z) in points) r = r.Expand(At(x, y, z));
        return r;
    }

    /// <summary>Hauteur du sol sous un homme perché : il se range devant son échafaudage, pas plus près.</summary>
    public float GroundUnder(int i) => Math.Max(0, _sim.HallGround(_sim.Workers.X[i] - _foot.X, _sim.Workers.Y[i] - _foot.Y));

    protected void AddSledges(Node2D entities)
    {
        for (int k = 0; k < _sim.SledgeCount; k++)
        {
            var s = new Sledge { View = this, Team = k };
            entities.AddChild(s);
            _sledges.Add(s);
        }
    }

    protected void MoveSledges() { foreach (var s in _sledges) s.Move(); }

    internal static void Quad(CanvasItem on, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color tone, Texture2D? grain) => Quad(on, a, b, c, d, new[] { tone, tone, tone, tone }, grain);
    internal static void Quad(CanvasItem on, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color[] tones, Texture2D? grain)
    {
        var points = new[] { a, b, c, d };
        if (Math.Abs((b - a).Cross(c - a)) + Math.Abs((c - a).Cross(d - a)) < 40) return;
        // Une pente vue par la tranche croise ses propres bords : deux triangles, sinon Godot refuse le dessin.
        float turn = Mathf.Sign((b - a).Cross(c - b));
        if (turn != Mathf.Sign((c - b).Cross(d - c)) || turn != Mathf.Sign((d - c).Cross(a - d)) || turn != Mathf.Sign((a - d).Cross(b - a)))
        {
            foreach (var t in new[] { new[] { 0, 1, 2 }, new[] { 0, 2, 3 } })
                if (Math.Abs((points[t[1]] - points[t[0]]).Cross(points[t[2]] - points[t[0]])) > 30)
                    on.DrawPolygon(t.Select(k => points[k]).ToArray(), t.Select(k => tones[k]).ToArray(), grain == null ? null : t.Select(k => points[k] / new Vector2(512, 256)).ToArray(), grain);
            return;
        }
        if (grain == null) on.DrawPolygon(points, tones); else on.DrawPolygon(points, tones, points.Select(p => p / new Vector2(512, 256)).ToArray(), grain);
    }

    protected partial class Sledge : Node2D
    {
        public BuiltView View = null!;
        public int Team;
        private (float X, float Y, float Dx, float Dy, bool Loaded, bool Moving) _at;
        private Vector2 _way, _across, _zero;
        private float _before, _after;
        /// <summary>Le traîneau s'éloigne du spectateur, ou vient vers lui : ce qui est derrière se dessine d'abord.</summary>
        public bool Away => _way.X + _way.Y > 0;

        public void Move()
        {
            _at = View._sim.SledgeOf(Team);
            float z = Math.Max(0, View._sim.HallGround(_at.X, _at.Y));
            Position = Iso.ToScreen(View._foot.X + _at.X, View._foot.Y + _at.Y) + new Vector2(0, z * WorkerRenderer.SortPerLayer);
            Visible = !View._sim.Raised && !View.Hides(View._foot.X + _at.X, View._foot.Y + _at.Y, z);
            if (Visible) QueueRedraw();
        }

        public override void _Draw()
        {
            var foot = View._foot;
            Vector2 at = new(_at.X, _at.Y);
            (_way, _zero) = (new Vector2(_at.Dx, _at.Dy), Iso.ToScreen(foot.X, foot.Y) - Position);
            _across = new Vector2(-_way.Y, _way.X);
            // Le traîneau suit la pente : chaque point est posé sur la terre qui le porte.
            _before = Math.Max(0, View._sim.HallGround(at.X + _way.X * 1.6f, at.Y + _way.Y * 1.6f));
            _after = Math.Max(0, View._sim.HallGround(at.X - _way.X * 1.6f, at.Y - _way.Y * 1.6f));
            bool left = _across.X + _across.Y > 0;
            Body(0, left ? -0.62f : 0.62f, 3.7f, 0.22f, 0, 0.26f, Masonry.Wood);
            Body(0, left ? 0.62f : -0.62f, 3.7f, 0.22f, 0, 0.26f, Masonry.Wood);
            foreach (float bar in new[] { -1.3f, 0f, 1.3f }) Body(bar, 0, 0.24f, 1.5f, 0.26f, 0.4f, Masonry.Wood);
            if (_at.Loaded) View.Load(this);
            if (View.Shoulder is not { } shoulder) return;
            var sim = View._sim;
            Vector2[] last = { Q(1.85f, 0.5f, 0.35f), Q(1.85f, -0.5f, 0.35f) };
            int n2 = 0;
            foreach (int i in sim.MenOf(Team))
            {
                if (sim.Workers.State[i] != Simulation.Agents.WorkerState.InTeam) continue;
                var to = shoulder(i) - Position;
                int side = n2++ % 2;
                if (to.DistanceTo(last[side]) < 420)
                {
                    DrawLine(last[side], to, new Color("5b4226"), 7);
                    DrawLine(last[side], to, new Color("d8bd86"), 4);
                }
                last[side] = to;
            }
        }

        /// <summary>Un point du traîneau : le long de la marche, de côté, puis au-dessus de la terre.</summary>
        public Vector2 Q(float along, float side, float z) => _zero + P(_at.X + _way.X * along + _across.X * side, _at.Y + _way.Y * along + _across.Y * side, z + Mathf.Lerp(_after, _before, along / 3.2f + 0.5f));

        /// <summary>Une boîte posée sur le traîneau.</summary>
        public void Body(float mid, float off, float length, float wide, float low, float high, Color c)
        {
            (float A, float S)[] f = { (mid - length / 2, off - wide / 2), (mid + length / 2, off - wide / 2), (mid + length / 2, off + wide / 2), (mid - length / 2, off + wide / 2) };
            for (int k = 0; k < 4; k++)
            {
                var (a, b) = (f[k], f[(k + 1) % 4]);
                var n = _way * ((k == 1 ? 1 : 0) - (k == 3 ? 1 : 0)) + _across * ((k == 2 ? 1 : 0) - (k == 0 ? 1 : 0));
                if (n.X + n.Y <= 0.01f) continue;
                float light = Mathf.Lerp(0.6f, 0.92f, Mathf.Clamp(n.Y - n.X * 0.5f + 0.5f, 0, 1));
                DrawColoredPolygon(new[] { Q(a.A, a.S, low), Q(b.A, b.S, low), Q(b.A, b.S, high), Q(a.A, a.S, high) }, new Color(c.R * light, c.G * light * 0.97f, c.B * light * 0.94f));
            }
            var top = f.Select(p => Q(p.A, p.S, high)).ToArray();
            DrawColoredPolygon(top, c.Lightened(0.1f));
            DrawPolyline(top.Append(top[0]).ToArray(), new Color("4d331d", 0.7f), 3);
        }
    }
}
