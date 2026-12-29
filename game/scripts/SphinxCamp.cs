using Godot;
using Imhotep.Simulation.Excavation;

namespace Imhotep.Game;

/// <summary>
/// Le chantier autour du Sphinx, d'après les rendus de Guillaume : l'échafaudage dressé devant le poitrail, ses échelles, ses paniers et ses pots
/// de couleur, le cordeau tendu sur le bord du fossé, la passerelle et les blocs qui attendent leur traîneau. Rien ici ne compte dans la
/// simulation : tout suit l'avancement des colonnes voisines. Mesures en mètres depuis le pied de la statue.
/// </summary>
public partial class SphinxCamp : Node2D
{
    private static readonly Color Dark = new("3a2415"), Wood = new("855a35"), Light = new("b98a55"), Plank = new("a87a4a"), Rope = new("dcc391");
    private static readonly Color[] Paints = { new("b4492c"), new("2f6f9b"), new("dfa93f"), new("efe6cf"), new("3b8f86") };
    private const float Back = 22.1f, Front = 24.7f, Storey = 2.6f;
    private static readonly float[] Posts = { -11.6f, -9.4f, -6.3f, -3.1f, 0f, 3.1f, 6.3f, 9.4f, 11.6f };

    private TombSimulation _sim = null!;
    private int _chest, _paws;
    private readonly List<(Sprite2D Man, float Y)> _men = new();
    private readonly List<Pile> _piles = new();
    private float _time;
    private bool _painting;

    public void Init(TombSimulation sim, Node2D entities)
    {
        _sim = sim;
        ZIndex = -11;
        int Near(float x) => Enumerable.Range(0, sim.Bands).MinBy(b => Mathf.Abs(sim.BandX(b) - x));
        (_chest, _paws) = (Near(19), Near(30));
        foreach (float y in new[] { -7.6f, -4.4f, -1.2f, 1.7f, 4.6f, 7.9f })
        {
            var s = SpriteBank.NewSprite();
            s.Visible = false;
            AddChild(s);
            _men.Add((s, y));
        }
        var grain = TombArt.Ground(3, 0.55f);
        var foot = new Vector2(sim.Plan.FacadeAt.X, sim.Plan.FacadeAt.Y);
        int n = 0;
        foreach (var (x, y, size) in new[] { (-34f, 34.8f, 6), (-22f, 34f, 9), (-11f, 34.6f, 5), (4f, 34f, 8), (14f, 34.4f, 5) })
        {
            var p = new Pile { Seed = ++n * 17, Full = size, Grain = grain, Position = Iso.ToScreen(foot.X + x, foot.Y + y) };
            entities.AddChild(p);
            _piles.Add(p);
        }
    }

    private static Vector2 P(float x, float y, float z) => Iso.ToScreen(x, y) - new Vector2(0, z * TombRenderer.DepthPx);
    private float Line(int band, FaceWork kind) => SphinxView.Rise(_sim.LineAt(band, kind));

    /// <summary>Demi-largeur de la terrasse des terrassiers au pied du poitrail, d'après le profil de la butte.</summary>
    private static float Terrace(float z) => z < 0.3f ? 99 : z > 16 ? 0 : 10.5f * Mathf.Pow(Mathf.Log(16.6f / z), 1 / 3f);

    /// <summary>Où pose une perche : le sol, la terrasse, ou le dos d'une patte.</summary>
    private float Foot(float y, float ground) => Mathf.Abs(y) is > 2.9f and < 9.5f ? Mathf.Max(ground, Mathf.Clamp(Line(_paws, FaceWork.Carve), 4.3f, 5.5f)) : ground;

    /// <summary>Bas d'une perche tel qu'on le voit : derrière une patte, son pied est caché.</summary>
    private float Seen(float y, float ground)
    {
        float foot = Foot(y, ground), paw = Mathf.Max(ground, Mathf.Clamp(Line(_paws, FaceWork.Carve), 4.3f, 5.5f));
        float behind = y < -9.3f ? -9.4f - y : Mathf.Abs(y) < 2.9f ? 3 - y : -1;
        return behind < 0 ? foot : Mathf.Max(foot, paw - 0.816f * behind);
    }

    /// <summary>Plancher où l'on travaille, devant le poitrail et sur les deux tours des côtés ; 0 quand il n'y a rien à dresser.</summary>
    private (float Middle, float Towers, float Ground) Heights()
    {
        if (!_sim.Started(_chest) || _sim.FacadeDone) return (0, 0, 0);
        float ground = Line(_chest, FaceWork.Cut), carve = Line(_chest, FaceWork.Carve), paint = Line(_chest, FaceWork.Paint);
        float work = carve > 6 ? carve : paint;
        return (Mathf.Min(work - 1.3f, 17), Mathf.Min(Mathf.Max(work, paint) - 1.3f, 16.5f), ground);
    }

    private void Pole(Vector2 a, Vector2 b, float w = 14)
    {
        DrawLine(a, b, Dark, w + 5);
        DrawLine(a, b, Wood, w);
        DrawLine(a - new Vector2(w * 0.24f, 0), b - new Vector2(w * 0.24f, 0), Light, w * 0.3f);
    }

    private void Deck(float y0, float y1, float z)
    {
        var top = new[] { P(Back - 0.3f, y0, z), P(Front, y0, z), P(Front, y1, z), P(Back - 0.3f, y1, z) };
        DrawColoredPolygon(top, Plank);
        for (float t = 0.2f; t < 0.95f; t += 0.2f) DrawLine(top[0].Lerp(top[1], t), top[3].Lerp(top[2], t), new Color(Dark, 0.55f), 3);
        foreach (var (a, b) in new[] { (top[1], top[2]), (top[2], top[3]) }) { DrawLine(a, b, Dark, 13); DrawLine(a, b, Light, 8); }
    }

    private void Ladder(Vector2 a, Vector2 b)
    {
        var wide = new Vector2(16, -8);
        int steps = (int)(a.DistanceTo(b) / 30);
        for (int s = 1; s < steps; s++) { var m = a.Lerp(b, s / (float)steps); DrawLine(m - wide, m + wide, Dark, 9); DrawLine(m - wide, m + wide, Light, 5); }
        Pole(a - wide, b - wide, 7);
        Pole(a + wide, b + wide, 7);
    }

    private void Disc(Vector2 at, float r, Color c)
    {
        DrawSetTransform(at, 0, new Vector2(1, 0.5f));
        DrawCircle(Vector2.Zero, r, c);
        DrawSetTransform(Vector2.Zero);
    }

    /// <summary>Un pot de terre plein de couleur, un peu plus de soixante-dix centimètres de large.</summary>
    private void Pot(Vector2 at, Color paint, float r = 23)
    {
        Disc(at + new Vector2(5, 2), r * 1.15f, new Color(0.2f, 0.1f, 0.05f, 0.3f));
        var body = new[] { at + new Vector2(-r, -r * 1.7f), at + new Vector2(r, -r * 1.7f), at + new Vector2(r * 0.8f, 0), at + new Vector2(0, r * 0.42f), at + new Vector2(-r * 0.8f, 0) };
        DrawColoredPolygon(body, new Color("8f5232"));
        DrawColoredPolygon(new[] { body[0], body[0].Lerp(body[1], 0.4f), body[4].Lerp(body[2], 0.4f), body[4] }, new Color("bb7446"));
        DrawPolyline(new[] { body[0], body[4], body[3], body[2], body[1] }, Dark, 3);
        Disc(at - new Vector2(0, r * 1.7f), r * 1.12f, Dark);
        Disc(at - new Vector2(0, r * 1.7f), r * 0.92f, paint);
        DrawLine(at + new Vector2(-r * 0.5f, -r * 1.5f), at + new Vector2(-r * 0.4f, -r * 0.8f), paint, 6); // une coulure
    }

    private void Basket(Vector2 at, float r = 20)
    {
        Disc(at + new Vector2(5, 2), r * 1.15f, new Color(0.2f, 0.1f, 0.05f, 0.3f));
        var body = new[] { at + new Vector2(-r, -r * 1.2f), at + new Vector2(r, -r * 1.2f), at + new Vector2(r * 0.72f, 0), at + new Vector2(0, r * 0.36f), at + new Vector2(-r * 0.72f, 0) };
        DrawColoredPolygon(body, new Color("a9793f"));
        for (int k = 1; k < 3; k++) DrawLine(body[0].Lerp(body[4], k / 3f), body[1].Lerp(body[2], k / 3f), new Color(Dark, 0.55f), 3);
        DrawPolyline(new[] { body[0], body[4], body[3], body[2], body[1] }, Dark, 3);
        Disc(at - new Vector2(0, r * 1.2f), r * 1.1f, Dark);
        Disc(at - new Vector2(0, r * 1.2f), r * 0.92f, new Color("d9b98a"));
        DrawCircle(at - new Vector2(5, r * 1.35f), 7, new Color("ead2a2"));
        DrawCircle(at + new Vector2(6, -r * 1.3f), 6, new Color("c49a63"));
    }

    private static float Chance(int k) => (uint)(k * 2654435761L) % 991 / 991f;

    private void Splash(float x, float y, float z, Color c, int seed)
    {
        for (int k = 0; k < 5; k++) Disc(P(x + (Chance(seed + k) - 0.5f) * 1.3f, y + (Chance(seed * 3 + k + 7) - 0.5f) * 1.3f, z), 6 + 15 * Chance(seed * 7 + k), new Color(c, 0.75f));
    }

    public override void _Draw()
    {
        if (_sim.IsComplete) return;
        RimRope();
        // Deux passerelles descendent du plateau au fond du fossé, dès que le talus est dégagé.
        if (Line(_paws, FaceWork.Cut) < 1.2f) { Gangway(new(26.5f, -27f, 3.6f), new(28.5f, -15.6f, 0.1f)); Gangway(new(35f, -26f, 1.9f), new(36f, -16.5f, 0.05f)); }
        if (_sim.FacadeDone) return;
        var (middle, towers, ground) = Heights();
        FrontScaffold(middle, towers, ground);
        // Au pied des pattes, une fois le fossé à fond : la palette des peintres, les paniers d'éclats.
        if (ground > 0.3f || Line(_paws, FaceWork.Cut) > 0.3f) return;
        if (_painting)
            for (int k = 0; k < 10; k++)
            {
                float x = k < 5 ? 38.9f + 0.8f * Chance(k) : 23.5f + 2.9f * (k - 5) + Chance(k), y = k < 5 ? -2.9f + 1.4f * k : 12.1f + 0.9f * Chance(k * 3);
                Splash(x + 0.7f, y + 0.5f, 0, Paints[k % 5], 11 + k);
                Pot(P(x, y, 0), Paints[k % 5]);
            }
        foreach (var (x, y) in new[] { (39.4f, 5.6f), (39.6f, -8.6f), (22.5f, 13.2f) }) Basket(P(x, y, 0), 26);
    }

    private void FrontScaffold(float middle, float towers, float ground)
    {
        float half = Terrace(ground);
        float Top(int k) => k is 0 or 1 or 7 or 8 ? towers : middle;
        bool Stands(int k) => Mathf.Abs(Posts[k]) < half - 0.4f && Top(k) - Foot(Posts[k], ground) > 1.2f;
        // Du fond vers l'avant : perches contre la roche, planchers du bas vers le haut, puis perches de devant.
        for (int k = 0; k < Posts.Length; k++) if (Stands(k)) Pole(P(Back, Posts[k], Seen(Posts[k], ground)), P(Back, Posts[k], Top(k) + 1.1f));
        for (int k = 0; k + 1 < Posts.Length; k++)
        {
            if (!Stands(k) || !Stands(k + 1)) continue;
            float low = Mathf.Max(Seen(Posts[k], ground), Seen(Posts[k + 1], ground)), top = Mathf.Min(Top(k), Top(k + 1));
            var levels = new List<float>();
            for (float z = top; z > low + 0.9f; z -= Storey) levels.Insert(0, z);
            foreach (float z in levels)
            {
                bool deck = z == top || k is 0 or 7;
                if (deck) Deck(Posts[k], Posts[k + 1], z);
                else Pole(P(Front, Posts[k], z), P(Front, Posts[k + 1], z), 9);
            }
            if (k % 2 == 1 && top - low > 2)
            {
                float up = Mathf.Min(top, low + 4.5f);
                Pole(P(Front, Posts[k], low), P(Front, Posts[k + 1], up), 7);
                Pole(P(Front, Posts[k + 1], low), P(Front, Posts[k], up), 7);
            }
        }
        for (int k = 0; k < Posts.Length; k++)
        {
            if (!Stands(k)) continue;
            float low = Seen(Posts[k], ground);
            Pole(P(Front, Posts[k], low), P(Front, Posts[k], Top(k) + 1.1f));
            for (float z = Top(k); z > low + 0.9f; z -= Storey) { DrawCircle(P(Front, Posts[k], z), 12, Dark); DrawCircle(P(Front, Posts[k], z), 9, Rope); }
        }
        if (middle - ground > 2 && Stands(5) && Stands(6))
        {
            Ladder(P(Front + 1.6f, 4.7f, Foot(4.7f, ground)), P(Front + 0.1f, 4.7f, middle + 0.9f));
            for (int k = 0; k < 4; k++)
            {
                var at = P(Front - 0.5f, -5.6f + 3.2f * k, middle);
                if (_painting && k % 2 == 1) Pot(at, Paints[k]); else Basket(at, 21);
            }
        }
        foreach (int k in new[] { 0, 7 })
            if (Stands(k) && Stands(k + 1))
            {
                float y = (Posts[k] + Posts[k + 1]) / 2, low = Mathf.Max(Seen(Posts[k], ground), Seen(Posts[k + 1], ground));
                if (towers - low > 2) Ladder(P(Front + 1.2f, y, k == 0 ? low : ground), P(Front + 0.1f, y, towers - Storey * Mathf.Floor((towers - low - 0.9f) / Storey / 2) + 0.7f));
                if (_painting) { Pot(P(Front - 0.5f, y - 0.4f, towers), Paints[1], 20); Pot(P(Front - 0.5f, y + 0.5f, towers), Paints[2], 20); }
            }
    }

    private void Gangway(Vector3 high, Vector3 low)
    {
        const float wide = 0.95f;
        Vector2 At(float t, float side) { var m = high.Lerp(low, t); return P(m.X + side, m.Y, m.Z + 0.35f * Mathf.Sin(t * Mathf.Pi) + 0.15f); }
        // Des tréteaux dessous, des madriers en long, des tasseaux pour les pieds.
        foreach (float t in new[] { 0.25f, 0.5f, 0.75f }) foreach (float side in new[] { -wide, wide }) Pole(At(t, side), At(t, side) + new Vector2(0, 38), 9);
        for (int k = 0; k < 8; k++)
        {
            float t = k / 8f, u = (k + 1) / 8f;
            DrawColoredPolygon(new[] { At(t, -wide), At(t, wide), At(u, wide), At(u, -wide) }, Plank);
            DrawLine(At(t, 0), At(u, 0), new Color(Dark, 0.5f), 3);
            foreach (float side in new[] { -wide, wide }) { DrawLine(At(t, side), At(u, side), Dark, 10); DrawLine(At(t, side), At(u, side), Light, 6); }
        }
        for (int k = 1; k < 16; k++) DrawLine(At(k / 16f, -wide), At(k / 16f, wide), Dark, 5);
    }

    // Le plateau au nord du fossé, un peu en retrait du bord, sur le rocher : x, y, hauteur lue dans l'image du plateau.
    private static readonly (float X, float Y, float Z)[] North =
    {
        (-40, -30.4f, 7.1f), (-34, -30.4f, 7.2f), (-28, -30.4f, 6.8f), (-22, -30.4f, 6.5f), (-16, -30.4f, 6.6f), (-10, -30.4f, 6.6f), (-4, -30.4f, 6.7f), (2, -30.4f, 6.7f),
        (8, -30.4f, 6.7f), (14, -30.4f, 6.6f), (20, -30.4f, 5.9f), (26, -30.4f, 4.7f), (32, -30.4f, 3.4f), (38, -30.4f, 2.2f), (44, -30.4f, 1.0f),
    };

    private void RimRope()
    {
        Span(North);
        // Au sud, le cordeau s'ouvre pour laisser passer les hommes et les traîneaux.
        foreach (var (from, to) in new[] { (-38f, -30f), (-25f, -8f), (-3f, 14f) })
            Span(Enumerable.Range(0, 4).Select(k => (Mathf.Lerp(from, to, k / 3f), 36.6f, 0f)).ToArray());
    }

    private void Span((float X, float Y, float Z)[] posts)
    {
        const float high = 1.1f;
        Vector2? last = null;
        foreach (var (x, y, z) in posts)
        {
            Vector2 foot = P(x, y, z), head = P(x, y, z + high);
            Disc(foot + new Vector2(8, 2), 13, new Color(0.2f, 0.1f, 0.05f, 0.3f));
            Pole(foot, head, 11);
            var tie = P(x, y, z + high * 0.8f);
            if (last is { } from)
            {
                var points = Enumerable.Range(0, 9).Select(k => k / 8f).Select(t => from.Lerp(tie, t) + new Vector2(0, 4 * 26 * t * (1 - t))).ToArray();
                DrawPolyline(points, new Color("6f5433"), 7);
                DrawPolyline(points, Rope, 4);
            }
            DrawCircle(tie, 8, Rope);
            last = tie;
        }
    }

    /// <summary>L'ouvrage a avancé : on remonte ou on descend les planchers.</summary>
    public void Changed()
    {
        _painting = !_sim.FacadeDone && Enumerable.Range(0, _sim.Bands).Any(b => _sim.LineAt(b, FaceWork.Carve) < _sim.LineAt(b, FaceWork.Paint) - 0.5f && _sim.RowsDone(b, FaceWork.Carve) > 0);
        foreach (var p in _piles) p.Show(_sim.StonesInAll == 0 ? 0 : 1 - _sim.StonesLaid / (float)_sim.StonesInAll, _sim.Started(_chest));
        QueueRedraw();
    }

    public void Refresh(float delta)
    {
        _time += delta * Math.Min(_sim.Speed, 3);
        var (middle, towers, ground) = Heights();
        bool paint = Line(_chest, FaceWork.Carve) <= 6;
        string trade = paint ? "peintre_paint" : "tailleur_chisel";
        var clip = SpriteBank.Clip(trade);
        int way = Clip.Direction(-1, 0);
        for (int k = 0; k < _men.Count; k++)
        {
            var (s, y) = _men[k];
            s.Visible = !_sim.OnStrike && !_sim.IsComplete && middle - Foot(y, ground) > 1.2f && Mathf.Abs(y) + 1.6f < Terrace(ground);
            if (!s.Visible) continue;
            SpriteBank.Show(s, clip.Frame(way, (int)(_time * (paint ? 5 : 7) + k * 2.3f)), Clip.Mirrored(way));
            s.Position = P(Back + 0.7f, y, middle);
        }
    }

    /// <summary>Blocs équarris rangés au bord du chantier ; le tas baisse à mesure que le temple monte.</summary>
    private partial class Pile : Node2D
    {
        public int Seed, Full;
        public Texture2D Grain = null!;
        private int _left = -1;

        public override void _Ready() => TextureRepeat = TextureRepeatEnum.Enabled;

        public void Show(float share, bool open)
        {
            int left = open ? Mathf.CeilToInt(Full * Mathf.Clamp(share, 0, 1)) : 0;
            if (left == _left) return;
            _left = left;
            Visible = left > 0;
            QueueRedraw();
        }

        public override void _Draw()
        {
            // Un rang de blocs au sol, un second dessus, en retrait.
            int below = (Full * 2 + 2) / 3;
            for (int k = 0; k < _left; k++)
            {
                bool up = k >= below;
                int n = up ? k - below : k, row = n % 2;
                float x = n / 2 * 1.75f - 2.4f + (up ? 0.8f : 0) + 0.2f * Chance(Seed + k), y = row * 1.35f - 1.2f + (up ? 0.15f : 0), z = up ? 0.95f : 0, tone = 0.95f + 0.13f * Chance(Seed * 5 + k);
                Masonry.Prism(this, Masonry.Box(x, y, 1.5f, 1.1f), z, z + 0.95f, new Color(0.93f * tone, 0.82f * tone, 0.6f * tone), Grain, 4);
            }
        }
    }
}
