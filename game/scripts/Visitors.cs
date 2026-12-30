using Godot;

namespace Imhotep.Game;

/// <summary>
/// Visiteurs et gardiens d'aujourd'hui (assets/aujourdhui/visiteurs.png, voir outils/aujourdhui/visiteurs.py) : ils suivent une allée,
/// s'arrêtent, regardent en l'air, la main en visière, puis repartent.
/// </summary>
public partial class Visitors : Node2D
{
    private const int Wide = 48, High = 88, Looks = 8, Guard = 6;
    private static Texture2D? _sheet;

    private sealed class Walker
    {
        public Sprite2D Sprite = null!;
        public Vector2[] Path = Array.Empty<Vector2>();
        public Vector2 At, Aside;
        public int Next, Dir, Look, Shown = -1;
        public float Pause, Speed, Phase;
        public int Gaze;
    }

    private readonly List<Walker> _all = new();
    private readonly RandomNumberGenerator _dice = new() { Seed = 7 };
    private float _time;

    /// <summary>Place à l'écran d'un point de la grille.</summary>
    public Func<Vector2, Vector2> Ground { get; init; } = p => Iso.ToScreen(p.X, p.Y);
    /// <summary>Profondeur du sol sous ce point, en mètres, au fond d'une tombe.</summary>
    public Func<Vector2, float>? Deep { get; init; }
    /// <summary>Vrai là où un mur cache le visiteur.</summary>
    public Func<Vector2, bool>? Hidden { get; init; }
    private static float Meter => Iso.PxPerMeter is > 40 ? 1 : 0.1f;

    public Visitors() => YSortEnabled = true;

    public static void Release() => _sheet = null;

    /// <summary>Un groupe qui se promène le long de ce chemin (en cases), chacun à son pas.</summary>
    /// <param name="spread">Écart de chacun au milieu de l'allée, en mètres.</param>
    /// <param name="gaze">Direction regardée à l'arrêt (0 = bas de l'écran, puis dans le sens s, se, e, ne, n…).</param>
    public void Stroll(Vector2[] path, int count, float spread, int gaze)
    {
        for (int k = 0; k < count; k++)
        {
            var w = Add(_dice.RandiRange(0, Looks - 1) is var l && l == Guard ? 0 : l);
            w.Path = path;
            w.Next = _dice.RandiRange(0, path.Length - 1);
            w.At = path[Mathf.PosMod(w.Next - 1, path.Length)].Lerp(path[w.Next], _dice.Randf());
            w.Aside = new Vector2(_dice.RandfRange(-spread, spread), _dice.RandfRange(-spread, spread)) * Meter;
            w.Speed = _dice.RandfRange(0.8f, 1.25f) * Meter;
            w.Gaze = gaze;
            if (_dice.Randf() < 0.4f) w.Pause = _dice.RandfRange(1, 14);
        }
    }

    /// <summary>Quelqu'un qui reste là : un gardien, ou un visiteur en contemplation.</summary>
    public void Stand(float x, float y, int gaze, bool guard = false)
    {
        var w = Add(guard ? Guard : _dice.RandiRange(0, 5));
        (w.At, w.Gaze, w.Pause, w.Path) = (new Vector2(x, y), gaze, float.MaxValue, Array.Empty<Vector2>());
    }

    private Walker Add(int look)
    {
        var s = new Sprite2D { Texture = _sheet ??= GD.Load<Texture2D>("res://assets/aujourdhui/visiteurs.png"), RegionEnabled = true, Centered = false, Offset = new Vector2(-24, -80), Scale = Vector2.One * Iso.Figure * _dice.RandfRange(0.94f, 1.04f) };
        AddChild(s);
        var w = new Walker { Sprite = s, Look = look, Phase = _dice.RandfRange(0, 6) };
        _all.Add(w);
        return w;
    }

    public void Refresh(float delta, Rect2 view)
    {
        delta = Math.Min(delta, 0.1f);
        _time += delta;
        view = view.Grow(120);
        foreach (var w in _all)
        {
            bool walking = w.Pause <= 0;
            if (!walking) w.Pause -= delta;
            else
            {
                var way = w.Path[w.Next] - w.At;
                float step = w.Speed * delta;
                if (way.Length() <= step)
                {
                    w.At = w.Path[w.Next];
                    w.Next = (w.Next + 1) % w.Path.Length;
                    if (_dice.Randf() < 0.6f) w.Pause = _dice.RandfRange(3, 12);
                }
                else
                {
                    w.At += way.Normalized() * step;
                    if (Clip.ShouldTurn(w.Dir, way.X, way.Y)) w.Dir = Clip.Direction(way.X, way.Y);
                    if (_dice.Randf() < delta * 0.03f) w.Pause = _dice.RandfRange(3, 9);
                }
            }
            var at = w.At + w.Aside;
            float deep = Deep?.Invoke(at) ?? 0, lift = deep * (TombRenderer.DepthPx + WorkerRenderer.SortPerLayer);
            w.Sprite.Position = Ground(at) - new Vector2(0, deep * WorkerRenderer.SortPerLayer);
            if (Deep != null) w.Sprite.Offset = new Vector2(-24, -80 + lift / w.Sprite.Scale.Y);
            bool seen = view.HasPoint(w.Sprite.Position + new Vector2(0, lift)) && Hidden?.Invoke(at) != true;
            w.Sprite.Visible = seen;
            if (!seen) continue;
            int dir = walking ? w.Dir : w.Gaze, frame = walking ? Mathf.PosMod(Mathf.FloorToInt((_time + w.Phase) * 8), 6) : 6 + Mathf.PosMod(Mathf.FloorToInt((_time + w.Phase) * 1.6f), 6);
            int key = dir * 12 + frame;
            if (key == w.Shown) continue;
            w.Shown = key;
            int drawn = dir > 4 ? 8 - dir : dir;
            w.Sprite.FlipH = dir > 4;
            w.Sprite.RegionRect = new Rect2((w.Look % 4 * 12 + frame) * Wide, (w.Look / 4 * 5 + drawn) * High, Wide, High);
        }
    }
}
