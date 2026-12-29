using Godot;
using Imhotep.Simulation.Agents;

namespace Imhotep.Game;

/// <summary>
/// Évite à l'écran que les personnages se marchent dessus, sans que personne ne glisse :
/// - un attelage et un bloc que l'on pousse suivent exactement la simulation, qui les tient déjà à distance ;
/// - celui qui marche contourne les autres, d'un petit décalage qui ne change qu'au fil de ses pas ;
/// - celui qui travaille ne bouge pas ; celui qui attend ne s'écarte que devant une charge, et il le fait en marchant.
/// La simulation n'en sait rien : ni les trajets, ni le rythme du chantier, ni les sauvegardes ne changent.
/// </summary>
public sealed class Crowd
{
    private const float WorkerRadius = 0.22f, LoadRadius = 0.42f, Cell = 1f;
    private const float StepAside = 1.1f; // vitesse de celui qui s'écarte, en tuiles par seconde

    private enum Kind : byte { Absent, Heavy, Working, Waiting, Walking }

    private readonly WorkerStore _workers;
    private readonly SledgeStore? _sledges;
    private readonly Func<int, bool>? _elevated;
    private readonly float _limit;
    private readonly Vector2[] _offset, _push, _at, _step;
    private readonly Kind[] _kind;
    private readonly int[] _next;
    private readonly Dictionary<int, int> _heads = new();
    private bool _settled;

    /// <summary>« limit » : décalage maximal en tuiles ; « elevated » : ouvriers en hauteur, tenus plus serrés.</summary>
    public Crowd(WorkerStore workers, SledgeStore? sledges, float limit, Func<int, bool>? elevated = null)
    {
        _workers = workers; _sledges = sledges; _limit = limit; _elevated = elevated;
        int n = workers.Count + (sledges?.Count ?? 0);
        _offset = new Vector2[n]; _push = new Vector2[n]; _at = new Vector2[n]; _step = new Vector2[n];
        _kind = new Kind[n]; _next = new int[n];
    }

    public Vector2 WorkerOffset(int i) => _offset[i];

    /// <summary>Pas de côté d'un ouvrier au repos qui laisse passer une charge ; nul sinon.</summary>
    public Vector2 SteppingAside(int i) => _kind[i] == Kind.Waiting ? _step[i] : Vector2.Zero;

    private static int Key(int x, int y) => y * 4096 + x;

    private Kind KindOf(int i, int level)
    {
        var w = _workers;
        if (w.Level[i] != level) return Kind.Absent;
        if (w.State[i] is WorkerState.InTeam or WorkerState.Pushing) return Kind.Heavy;
        if (w.State[i] is >= WorkerState.ToPit and <= WorkerState.EmptyingPit) return Kind.Absent; // l'équipe du puits a ses places, serrées sur quelques mètres
        if (w.IsMoving(i)) return Kind.Walking;
        return w.State[i] is WorkerState.Idle or WorkerState.Receiving ? Kind.Waiting : Kind.Working;
    }

    public void Update(float delta, int level)
    {
        // À l'ouverture, on répartit tout le monde avant la première image.
        for (int pass = _settled ? 1 : 40; pass > 0; pass--) Relax(Math.Min(delta, 0.05f), level, !_settled);
        _settled = true;
    }

    private void Relax(float delta, int level, bool settling)
    {
        int nw = _workers.Count, n = _offset.Length;
        _heads.Clear();
        for (int i = 0; i < n; i++)
        {
            int k = i - nw;
            _kind[i] = k >= 0 ? level == 0 ? Kind.Heavy : Kind.Absent : KindOf(i, level);
            _push[i] = _step[i] = Vector2.Zero;
            if (_kind[i] is Kind.Absent or Kind.Heavy) _offset[i] = Vector2.Zero;
            if (_kind[i] == Kind.Absent) continue;
            _at[i] = (k >= 0 ? new Vector2(_sledges!.X[k], _sledges.Y[k]) : new Vector2(_workers.X[i], _workers.Y[i])) + _offset[i];
            int key = Key(Mathf.FloorToInt(_at[i].X / Cell), Mathf.FloorToInt(_at[i].Y / Cell));
            _next[i] = _heads.TryGetValue(key, out int head) ? head : -1;
            _heads[key] = i;
        }
        for (int i = 0; i < nw; i++)
        {
            if (_kind[i] != Kind.Walking && _kind[i] != Kind.Waiting && !settling || _kind[i] is Kind.Absent or Kind.Heavy) continue;
            int cx = Mathf.FloorToInt(_at[i].X / Cell), cy = Mathf.FloorToInt(_at[i].Y / Cell);
            for (int y = cy - 1; y <= cy + 1; y++)
                for (int x = cx - 1; x <= cx + 1; x++)
                    for (int j = _heads.TryGetValue(Key(x, y), out int h) ? h : -1; j >= 0; j = _next[j])
                        if (j != i && (_kind[i] == Kind.Walking || settling || _kind[j] == Kind.Heavy)) Avoid(i, j, nw);
        }
        float ease = 1f - Mathf.Exp(-10f * delta), fade = Mathf.Exp(-0.9f * delta);
        for (int i = 0; i < nw; i++)
        {
            if (_kind[i] is Kind.Absent or Kind.Heavy) continue;
            float limit = _elevated != null && _elevated(i) ? _limit * 0.7f : _limit;
            var before = _offset[i];
            if (settling) _offset[i] = (before + _push[i] * 0.5f).LimitLength(limit);
            else if (_kind[i] == Kind.Walking) _offset[i] = ((before + (_push[i] * ease).LimitLength(StepAside * delta)) * fade).LimitLength(limit);
            else if (_kind[i] == Kind.Waiting && _push[i].Length() > 0.03f) _offset[i] = (before + _push[i].LimitLength(StepAside * delta)).LimitLength(limit);
            _step[i] = _offset[i] - before;
        }
    }

    private void Avoid(int i, int j, int nw)
    {
        float reach = WorkerRadius + (j >= nw ? LoadRadius : WorkerRadius);
        var d = _at[i] - _at[j];
        float len2 = d.LengthSquared();
        if (len2 >= reach * reach) return;
        float len = Mathf.Sqrt(len2);
        // Exactement au même endroit : chacun part de son côté, dans une direction propre à la paire.
        var dir = len > 0.01f ? d / len : Vector2.FromAngle((Math.Min(i, j) * 7 + Math.Max(i, j) * 13) % 63 / 10f) * (i < j ? 1f : -1f);
        _push[i] += dir * (reach - len) * (_kind[j] == Kind.Walking ? 0.5f : 1f);
    }
}
