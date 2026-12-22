using Godot;
using Imhotep.Simulation.Agents;

namespace Imhotep.Game;

/// <summary>
/// Écarte à l'écran les personnages et les attelages qui se marchent dessus. Chaque corps reçoit un petit décalage,
/// en tuiles, qui grandit tant qu'un voisin est trop près puis se résorbe. La simulation n'en sait rien :
/// ni les trajets, ni le rythme du chantier, ni les sauvegardes ne changent.
/// </summary>
public sealed class Crowd
{
    private const float WorkerRadius = 0.22f, SledgeRadius = 0.5f, Cell = 1f;

    private readonly WorkerStore _workers;
    private readonly SledgeStore? _sledges;
    private readonly Func<int, bool>? _elevated;
    private readonly float _limit;
    private readonly Vector2[] _offset;
    private readonly Vector2[] _push;
    private readonly Vector2[] _at;
    private readonly bool[] _active;
    private readonly int[] _next;
    private readonly Dictionary<int, int> _heads = new();

    /// <summary>« limit » : décalage maximal en tuiles ; « elevated » : ouvriers en hauteur, tenus plus serrés.</summary>
    public Crowd(WorkerStore workers, SledgeStore? sledges, float limit, Func<int, bool>? elevated = null)
    {
        _workers = workers; _sledges = sledges; _limit = limit; _elevated = elevated;
        int n = workers.Count + (sledges?.Count ?? 0);
        _offset = new Vector2[n]; _push = new Vector2[n]; _at = new Vector2[n];
        _active = new bool[n]; _next = new int[n];
    }

    /// <summary>Décalage d'un ouvrier ; un haleur au travail suit celui de son traîneau.</summary>
    public Vector2 WorkerOffset(int i) =>
        _sledges != null && _workers.State[i] == WorkerState.InTeam && _workers.Task[i] >= 0 ? _offset[_workers.Count + _workers.Task[i]] : _offset[i];

    public Vector2 SledgeOffset(int s) => _offset[_workers.Count + s];

    private static int Key(int x, int y) => y * 4096 + x;

    public void Update(float delta, int level)
    {
        delta = Math.Min(delta, 0.05f);
        int nw = _workers.Count, n = _offset.Length;
        _heads.Clear();
        for (int i = 0; i < n; i++)
        {
            bool sledge = i >= nw;
            int k = i - nw;
            _active[i] = sledge ? level == 0 : _workers.Level[i] == level && _workers.State[i] != WorkerState.InTeam;
            _push[i] = Vector2.Zero;
            if (!_active[i]) { _offset[i] = Vector2.Zero; continue; }
            _at[i] = (sledge ? new Vector2(_sledges!.X[k], _sledges.Y[k]) : new Vector2(_workers.X[i], _workers.Y[i])) + _offset[i];
            // Un attelage pèse aussi à l'emplacement de ses haleurs, devant lui.
            if (sledge) _at[i] += new Vector2(_sledges!.DirX[k], _sledges.DirY[k]) * 0.3f;
            int key = Key(Mathf.FloorToInt(_at[i].X / Cell), Mathf.FloorToInt(_at[i].Y / Cell));
            _next[i] = _heads.TryGetValue(key, out int head) ? head : -1;
            _heads[key] = i;
        }
        for (int i = 0; i < n; i++)
        {
            if (!_active[i]) continue;
            int cx = Mathf.FloorToInt(_at[i].X / Cell), cy = Mathf.FloorToInt(_at[i].Y / Cell);
            for (int y = cy - 1; y <= cy + 1; y++)
                for (int x = cx - 1; x <= cx + 1; x++)
                    for (int j = _heads.TryGetValue(Key(x, y), out int h) ? h : -1; j >= 0; j = _next[j])
                        if (j > i) Repel(i, j, nw);
        }
        float ease = 1f - Mathf.Exp(-10f * delta), fade = Mathf.Exp(-0.9f * delta);
        for (int i = 0; i < n; i++)
        {
            if (!_active[i]) continue;
            float limit = i >= nw ? _limit * 0.7f : _elevated != null && _elevated(i) ? _limit * 0.7f : _limit;
            _offset[i] = ((_offset[i] + _push[i] * ease) * fade).LimitLength(limit);
        }
    }

    private void Repel(int i, int j, int nw)
    {
        float reach = (i >= nw ? SledgeRadius : WorkerRadius) + (j >= nw ? SledgeRadius : WorkerRadius);
        var d = _at[i] - _at[j];
        float len2 = d.LengthSquared();
        if (len2 >= reach * reach) return;
        float len = Mathf.Sqrt(len2);
        // Exactement au même endroit : chacun part de son côté, dans une direction propre à la paire.
        var dir = len > 0.01f ? d / len : Vector2.FromAngle((i * 7 + j * 13) % 63 / 10f);
        var push = dir * (reach - len);
        // Un attelage est lourd : c'est le piéton qui s'écarte.
        float share = i >= nw == j >= nw ? 0.5f : i >= nw ? 0.08f : 0.92f;
        _push[i] += push * share;
        _push[j] -= push * (1f - share);
    }
}
