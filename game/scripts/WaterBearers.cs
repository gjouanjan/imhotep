using Godot;
using Imhotep.Simulation.World;

namespace Imhotep.Game;

/// <summary>
/// Verseurs d'eau : comme sur la peinture de la tombe de Djéhoutihotep, un homme mouille le sable devant les patins
/// des traîneaux chargés. Il marche devant l'attelage, s'arrête pour vider sa jarre, laisse passer, puis repart.
/// Purement visuel : la simulation n'en sait rien, ni l'effectif ni le rythme du chantier ne changent.
/// </summary>
public partial class WaterBearers : Node
{
    private const int OneSledgeIn = 2;                  // un attelage sur deux a son verseur, sinon la file devient une foule
    private const float Ahead = 1.75f, Side = 0.55f;    // place du verseur, en tuiles, depuis le traîneau
    private const float WalkSpeed = 3f, PourTime = 1.4f, DryTime = 14f;

    private sealed class Bearer
    {
        public Sprite2D Sprite = null!;
        public Vector2 At, PouredFor;
        public float Pour = -1f, Alpha, Step;
        public int Dir;
        public bool Wetted, Placed;
    }

    private Simulation.Simulation _sim = null!;
    private WorkerRenderer _workers = null!;
    private readonly Clip _walk = SpriteBank.Clip("porteur_eau_walk"), _pour = SpriteBank.Clip("porteur_eau_pour"), _stand = SpriteBank.Clip("porteur_eau_stand");
    private Bearer[] _bearers = Array.Empty<Bearer>();
    private readonly Sprite2D[] _wet = new Sprite2D[96];
    private readonly float[] _wetAge = new float[96];
    private int _nextWet;

    public void Init(Simulation.Simulation sim, WorkerRenderer workers, Node2D ySortParent)
    {
        _sim = sim;
        _workers = workers;
        for (int k = 0; k < _wet.Length; k++)
        {
            _wet[k] = SpriteBank.NewSprite("sable_mouille", Vector2.Zero, k % 2 == 0);
            _wet[k].ZIndex = -6;
            _wet[k].Visible = false;
            AddChild(_wet[k]);
        }
        _bearers = new Bearer[(sim.Sledges.Count + OneSledgeIn - 1) / OneSledgeIn];
        for (int k = 0; k < _bearers.Length; k++)
        {
            _bearers[k] = new Bearer { Sprite = SpriteBank.NewSprite(), Step = k * 0.7f };
            _bearers[k].Sprite.Visible = false;
            ySortParent.AddChild(_bearers[k].Sprite);
        }
    }

    public void UpdateSprites(float alpha, double delta, Rect2 visibleWorldRect, bool surface, int gameSpeed)
    {
        float dt = Mathf.Min((float)delta, 0.1f) * gameSpeed;
        for (int k = 0; k < _wet.Length; k++)
        {
            if (_wetAge[k] <= 0f) continue;
            _wetAge[k] -= dt;
            _wet[k].Visible = surface && _wetAge[k] > 0f;
            // L'eau s'étale vite puis le sable sèche lentement.
            float age = DryTime - _wetAge[k];
            _wet[k].Scale = Vector2.One * Iso.Figure * Mathf.Min(1f, 0.45f + age * 0.8f);
            _wet[k].Modulate = new Color(1, 1, 1, Mathf.Clamp(_wetAge[k] / (DryTime * 0.6f), 0f, 1f));
        }
        var cull = visibleWorldRect.Grow(96);
        for (int k = 0; k < _bearers.Length; k++) Update(_bearers[k], k * OneSledgeIn, alpha, dt, cull, surface);
    }

    private void Update(Bearer b, int s, float alpha, float dt, Rect2 cull, bool surface)
    {
        var sl = _sim.Sledges;
        var sledge = new Vector2(Mathf.Lerp(sl.PrevX[s], sl.X[s], alpha), Mathf.Lerp(sl.PrevY[s], sl.Y[s], alpha));
        var ahead = new Vector2(sl.DirX[s], sl.DirY[s]);
        // Toujours du côté éloigné du spectateur, pour ne cacher ni la pierre ni les cordes.
        var side = new Vector2(-ahead.Y, ahead.X);
        if (side.X + side.Y > 0) side = -side;
        var target = sledge + (ahead * Ahead + side * Side) * Iso.Figure;

        int block = sl.Block[s];
        bool wanted = block >= 0 && _sim.Blocks.State[block] == BlockState.Hauling && ahead != Vector2.Zero && sl.Z[s] < 0.02f
            && OnSand(target) && OnSand(target - side * Side * Iso.Figure) && Free(s, target);
        if (wanted && (!b.Placed || b.Alpha <= 0f || b.At.DistanceTo(target) > 5f))
        {
            b.At = target;
            b.PouredFor = sledge - ahead * 9f;
            b.Pour = -1f;
            b.Alpha = b.Placed ? 0f : 1f;
            b.Dir = Clip.Direction(ahead.X, ahead.Y);
            b.Placed = true;
        }
        if (dt > 0f) b.Alpha = Mathf.MoveToward(b.Alpha, wanted ? 1f : 0f, dt * 2.5f);

        SpriteCell cell;
        if (b.Pour >= 0f)
        {
            b.Pour += dt;
            int frame = Mathf.Min((int)(b.Pour / PourTime * _pour.Length), _pour.Length - 1);
            if (frame >= 1 && !b.Wetted)
            {
                b.Wetted = true;
                Wet(b.At + PourDirection(b.Dir) * 0.55f * Iso.Figure);
            }
            cell = _pour.Frame(b.Dir, frame);
            if (b.Pour >= PourTime) b.Pour = -1f;
        }
        else
        {
            var to = target - b.At;
            float gap = to.Length();
            if (wanted && gap > 0.12f * Iso.Figure)
            {
                b.At += to / gap * Mathf.Min(gap, WalkSpeed * dt);
                if (Clip.ShouldTurn(b.Dir, to.X, to.Y)) b.Dir = Clip.Direction(to.X, to.Y);
                b.Step += dt * 10f;
                cell = _walk.Frame(b.Dir, (int)b.Step % _walk.Length);
            }
            else
            {
                // Traîneau à l'arrêt dans la file : inutile de vider une autre jarre au même endroit.
                if (wanted && dt > 0f && sledge.DistanceTo(b.PouredFor) > 1f)
                {
                    b.PouredFor = sledge;
                    b.Pour = 0f;
                    b.Wetted = false;
                    var aim = ahead * 0.4f - side;
                    b.Dir = Clip.Direction(aim.X, aim.Y);
                }
                cell = _stand.Frame(b.Dir, 0);
            }
        }

        var ground = Iso.ToScreen(b.At.X, b.At.Y);
        b.Sprite.Visible = surface && b.Alpha > 0f && cull.HasPoint(ground);
        if (!b.Sprite.Visible) return;
        b.Sprite.Position = ground;
        b.Sprite.Modulate = new Color(1, 1, 1, b.Alpha);
        SpriteBank.Show(b.Sprite, cell, Clip.Mirrored(b.Dir));
    }

    /// <summary>Direction de la grille correspondant à une image (0 à 7) : l'inverse de <see cref="Clip.Direction"/>.</summary>
    private static Vector2 PourDirection(int dir) => Vector2.FromAngle(Mathf.Pi / 4f - dir * Mathf.Pi / 4f);

    /// <summary>Le verseur laisse la place quand un autre attelage passe tout près.</summary>
    private bool Free(int s, Vector2 at)
    {
        var sl = _sim.Sledges;
        for (int o = 0; o < sl.Count; o++)
            if (o != s && (at.DistanceTo(new Vector2(sl.X[o], sl.Y[o])) < 0.8f || sl.CrewCount(o) > 0 && at.DistanceTo(new Vector2(sl.LeadX[o], sl.LeadY[o])) < 0.7f)) return false;
        return true;
    }

    /// <summary>On ne mouille que le sable et la piste : ni le dallage du quai, ni la rampe, ni la maçonnerie.</summary>
    private bool OnSand(Vector2 p)
    {
        int x = Mathf.FloorToInt(p.X), y = Mathf.FloorToInt(p.Y);
        return _sim.Grid.InBounds(x, y) && _sim.Grid.Get(x, y, Grid.Surface) is (Terrain.Sand or Terrain.Road);
    }

    private void Wet(Vector2 at)
    {
        int k = _nextWet;
        _nextWet = (_nextWet + 1) % _wet.Length;
        _wet[k].Position = Iso.ToScreen(at.X, at.Y);
        _wetAge[k] = DryTime;
    }
}
