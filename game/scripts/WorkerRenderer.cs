using Godot;
using Imhotep.Simulation.Agents;
using Imhotep.Simulation.World;

namespace Imhotep.Game;

/// <summary>
/// Personnages : un Sprite2D par ouvrier, tous dans l'atlas commun (<see cref="SpriteBank"/>).
/// Le métier et la tâche choisissent l'animation, le déplacement choisit une des huit directions.
/// Position interpolée entre deux ticks de simulation, hauteur (rampe, assises) comprise.
///
/// Tri en profondeur : la clé de tri (position Y du nœud) d'un personnage perché à la hauteur z est
/// décalée de z × 16 px, comme un bloc de l'assise z ; le sprite est remonté d'autant à l'affichage.
///
/// Niveaux de détail (§17) :
/// - hors écran : sprite masqué, aucune mise à jour ;
/// - vue éloignée (zoom &lt; 0,35) : animation mise à jour 1 image sur 3, par tiers d'ouvriers ;
/// - vue proche : animation complète à chaque image.
/// </summary>
public partial class WorkerRenderer : Node
{
    /// <summary>Décalage de tri par assise : un bloc de l'assise z se trie comme s'il était z cases plus en avant.</summary>
    public const float SortPerLayer = Iso.BlockTopH / 2f;

    private WorkerStore _workers = null!;
    private SledgeStore? _sledges;
    private Sprite2D[] _sprites = Array.Empty<Sprite2D>();
    // Derniers états envoyés au moteur : un appel C# vers Godot n'est fait que si la valeur change.
    private bool[] _shown = Array.Empty<bool>();
    private float[] _lift = Array.Empty<float>();
    private int[] _dir = Array.Empty<int>();
    private (Clip? clip, int dir, int frame)[] _image = Array.Empty<(Clip?, int, int)>();
    private float _time;
    private long _frameIndex;

    private static Clip C(string name) => SpriteBank.Clip(name);
    private readonly Clip _walk = C("ouvrier_walk"), _carry = C("porteur_carry"), _pull = C("tireur_pull"), _pullStand = C("tireur_stand"),
        _idle = C("ouvrier_idle"), _eat = C("ouvrier_eat"), _sleep = C("ouvrier_sleep"), _pound = C("tailleur_pound"), _chisel = C("tailleur_chisel"),
        _lever = C("ouvrier_lever"), _mortar = C("ouvrier_mortar"), _trowel = C("ouvrier_trowel"), _load = C("porteur_load"), _unload = C("porteur_unload"),
        _dig = C("excavateur_dig"), _scoop = C("excavateur_scoop"), _paint = C("peintre_paint"), _knead = C("boulanger_knead"), _celebrate = C("ouvrier_celebrate"),
        _tailorStand = C("tailleur_stand"), _porterStand = C("porteur_stand"), _diggerStand = C("excavateur_stand"), _painterStand = C("peintre_stand");

    public int VisibleCount { get; private set; }
    private readonly HashSet<int> _high = new();
    public int AnimatedCount { get; private set; }
    public bool Underground { get; set; }
    /// <summary>Pixels par unité de hauteur : une assise de pierre, ou un mètre dans une tombe.</summary>
    public float LayerPx { get; set; } = Iso.BlockLayerH;
    /// <summary>De la hauteur comptée par la simulation à celle qu'on dessine, quand elles diffèrent.</summary>
    public Func<float, float>? Rise { get; set; }
    /// <summary>Hauteur dessinée du sol à un endroit donné, si elle diffère de celle de la simulation (pente de la rampe).</summary>
    public Func<float, float, float?>? Slope { get; set; }
    /// <summary>Hauteur propre à un homme (indice, hauteur de la simulation) : échelle et fond du puits, vus dans les appartements.</summary>
    public Func<int, float, float>? Aloft { get; set; }
    /// <summary>Cet homme tire sur sa corde en ce moment (équipe du puits).</summary>
    public Func<int, bool>? Pulling { get; set; }
    /// <summary>Ce qui se tient sur la partie retirée du monument ouvert n'est pas dessiné (x, y, hauteur).</summary>
    public Func<float, float, float, bool>? Hidden { get; set; }
    /// <summary>Hauteur du sol sous un ouvrier perché : il se trie avec ce qui l'entoure au lieu de passer devant tout (salle à colonnes).</summary>
    public Func<int, float>? Perch { get; set; }
    /// <summary>Écarte les personnages qui se superposent.</summary>
    public Crowd Crowd { get; private set; } = null!;
    /// <summary>Chantier achevé : les ouvriers libres font la fête.</summary>
    public bool Celebrate { get; set; }
    /// <summary>Ouvrier choisi d'un clic, -1 sinon ; une pointe dorée le suit.</summary>
    public int Selected { get; set; } = -1;
    private Polygon2D _mark = null!;

    public void Init(WorkerStore workers, Node2D ySortParent, SledgeStore? sledges = null, float spread = 0.6f, Func<int, bool>? elevated = null)
    {
        _workers = workers;
        _sledges = sledges;
        Crowd = new Crowd(workers, sledges, spread, elevated);
        int n = workers.Count;
        _sprites = new Sprite2D[n];
        _shown = new bool[n];
        _lift = new float[n];
        _dir = new int[n];
        _image = new (Clip?, int, int)[n];
        for (int i = 0; i < n; i++)
        {
            _dir[i] = (i * 5 + 1) % 3 is var d && d == 2 ? 7 : d; // au repos, on fait face au spectateur
            _sprites[i] = SpriteBank.NewSprite();
            _sprites[i].Visible = false;
            ySortParent.AddChild(_sprites[i]);
        }
        _mark = new Polygon2D { Polygon = new Vector2[] { new(-9, -15), new(9, -15), new(0, 0) }, Color = new Color("f7c948"), ZIndex = 50, Visible = false };
        _mark.AddChild(new Line2D { Points = new Vector2[] { new(-9, -15), new(9, -15), new(0, 0) }, Closed = true, Width = 3, DefaultColor = WoodStyle.Dark });
        ySortParent.AddChild(_mark);
    }

    /// <summary>L'ouvrier affiché le plus près de ce point, ou -1. De loin, on peut viser à « slack » près.</summary>
    public int At(Vector2 world, float alpha, float slack)
    {
        int best = -1;
        float nearest = float.MaxValue;
        var body = new Vector2(20, Tall / 2) * Iso.Figure + new Vector2(slack, slack);
        for (int i = 0; i < _workers.Count; i++)
        {
            if (!_shown[i]) continue;
            var (ground, z) = Interpolated(i, alpha);
            var d = world - ground + new Vector2(0, z * LayerPx + Tall / 2 * Iso.Figure);
            if (Mathf.Abs(d.X) > body.X || Mathf.Abs(d.Y) > body.Y || d.LengthSquared() >= nearest) continue;
            (best, nearest) = (i, d.LengthSquared());
        }
        return best;
    }

    /// <summary>Hauteur d'un ouvrier dessiné au pixel près.</summary>
    private const float Tall = 76;

    /// <summary>Position écran interpolée d'un ouvrier : (point au sol projeté, hauteur en assises).</summary>
    public (Vector2 ground, float z) Interpolated(int i, float alpha)
    {
        var w = _workers;
        bool same = w.Level[i] == w.PrevLevel[i];
        float x = same ? Mathf.Lerp(w.PrevX[i], w.X[i], alpha) : w.X[i];
        float y = same ? Mathf.Lerp(w.PrevY[i], w.Y[i], alpha) : w.Y[i];
        float z = same ? Mathf.Lerp(w.PrevZ[i], w.Z[i], alpha) : w.Z[i];
        if (Rise != null) z = Rise(z);
        var o = Crowd.WorkerOffset(i);
        if (Aloft != null) z = Aloft(i, z);
        if (Slope != null && w.Level[i] == (Underground ? Grid.Underground : Grid.Surface)) z = Slope(x + o.X, y) ?? z;
        return (Iso.ToScreen(x + o.X, y + o.Y), z);
    }

    // Point de l'épaule où la corde quitte le haleur, en pixels depuis ses pieds, pour s, se, e, ne, n (en marche puis à l'arrêt).
    private static readonly Vector2[] PullShoulder = { new(-8, -55), new(-12, -55), new(1, -54), new(4, -53), new(8, -54) };
    private static readonly Vector2[] StandShoulder = { new(-10, -51), new(-5, -53), new(-6, -52), new(3, -53), new(9, -52) };

    /// <summary>Épaule d'un haleur à l'écran : c'est là que sa corde est tenue.</summary>
    public Vector2 RopeShoulder(int i, float alpha)
    {
        var (ground, z) = Interpolated(i, alpha);
        int dir = _dir[i];
        var p = (_image[i].clip == _pull ? PullShoulder : StandShoulder)[dir > 4 ? 8 - dir : dir];
        return ground + new Vector2(Clip.Mirrored(dir) ? -p.X : p.X, p.Y) * Iso.Figure - new Vector2(0, z * LayerPx);
    }

    /// <summary>Animation, cadence (images par seconde) et direction imposée (-1 = garder celle de la marche).</summary>
    private (Clip clip, float fps, int dir) Choose(int i)
    {
        var w = _workers;
        var role = w.Role[i];
        bool loaded = w.Carry[i] == -2;
        if (w.State[i] == WorkerState.Pushing) return (_pull, 8f, -1); // penché en avant, il pousse
        if (w.State[i] == WorkerState.InTeam && _sledges != null && w.Task[i] >= 0 && _sledges.State[w.Task[i]] == SledgeState.Unloading && (w.X[i] != w.PrevX[i] || w.Y[i] != w.PrevY[i]))
            return (_walk, 10f, -1); // il fait le tour du traîneau, corde lâchée
        if (Crowd.SteppingAside(i) != Vector2.Zero) return (_walk, 8f, -1);
        if (w.State[i] == WorkerState.InTeam)
            return w.X[i] != w.PrevX[i] || w.Y[i] != w.PrevY[i] ? (_pull, 10f, -1) : (_pullStand, 1f, -1);
        if (w.State[i] is WorkerState.OnLadder or WorkerState.Sinking or WorkerState.Hoisting) return PitGear.Pose(w, i, Pulling?.Invoke(i) ?? false);
        if (w.State[i] == WorkerState.PitRest) return i % 3 == 0 ? (_eat, 4f, i % 2) : i % 3 == 1 ? (_idle, 4f, 2) : (_diggerStand, 1f, 2);
        // Dans une galerie, ceux qui ne creusent pas font passer les paniers de main en main.
        if (role == Role.Digger && Underground && w.State[i] == WorkerState.Idle) return ((int)(_time / 1.6f) + i) % 2 == 0 ? (_load, 4f, -1) : (_unload, 5f, -1);
        if (w.IsMoving(i)) return loaded ? (_carry, 10f, -1) : (_walk, 10f, -1);
        switch (w.State[i])
        {
            case WorkerState.Extracting: return (i % 2 == 0 ? _pound : _lever, 7f, 1);
            case WorkerState.Dressing: return (_chisel, 8f, 1);
            case WorkerState.Adjusting: return (_mortar, 6f, 1);
            case WorkerState.Finishing: return (_trowel, 6f, 1);
            case WorkerState.Digging: case WorkerState.Excavating: case WorkerState.Clearing: return (_dig, 7f, -1);
            case WorkerState.Filling: case WorkerState.LoadingRubble: return (role == Role.Digger ? _scoop : _load, 4f, -1);
            case WorkerState.Baking: return i % 4 == 0 ? (_load, 4f, -1) : (_knead, 5f, 1 + i % 2 * 6);
            case WorkerState.Leveling: return i % 3 == 0 ? (_chisel, 7f, 1) : (_pound, 6f, i % 3 == 1 ? 1 : 7);
            case WorkerState.CliffWork: // face à la falaise, qui est au fond
                return role switch { Role.WallDresser => (i % 2 == 0 ? _chisel : _pound, 7f, 3), Role.Painter => (_paint, 5f, 3), _ => (_dig, 7f, 3) };
            case WorkerState.TakingSupplies: return (_load, 4f, -1);
            case WorkerState.Tipping: case WorkerState.Unloading: case WorkerState.Dumping: case WorkerState.EmptyingPit: return (_unload, 5f, -1);
            // Un essai : on soulève, on frappe, on tire, on attend le verdict.
            case WorkerState.Trial: return (w.Task[i] % 4) switch { 0 => (_lever, 6f, 1), 1 => (_pound, 7f, 7), 2 => (_mortar, 6f, 1), _ => (_pullStand, 3f, 7) };
            case WorkerState.WallWork:
                return role switch { Role.Digger => (i % 3 == 0 ? _paint : i % 3 == 1 ? _trowel : _mortar, 5f, WallSide(i)), Role.Painter => (_paint, 5f, WallSide(i)), Role.Plasterer => (_mortar, 6f, WallSide(i)), _ => (_dig, 7f, WallSide(i)) };
        }
        if (Celebrate && i % 3 != 0) return (_celebrate, 6f, -1);
        if (role == Role.Reserve && i % 5 == 0) return (_eat, 4f, i % 2);
        if (role == Role.Reserve && i % 11 == 0) return (_sleep, 2f, i % 2);
        return (role switch
        {
            Role.Hauler or Role.Boatman => _pullStand, Role.Quarryman or Role.WallDresser => _tailorStand, Role.RampBuilder or Role.RubblePorter => _porterStand,
            Role.Digger => _diggerStand, Role.Painter => _painterStand, _ => _idle,
        }, 4f, -1);
    }

    /// <summary>Dans une tombe, on travaille la paroi du fond : à gauche ou à droite, vu de trois quarts dos.</summary>
    private static int WallSide(int i) => i % 2 == 0 ? 3 : 5;

    /// <summary>« gameSpeed » règle la cadence des gestes, qui s'arrêtent en pause ; « pace », la vitesse des déplacements.</summary>
    public void UpdateSprites(float alpha, double delta, Rect2 visibleWorldRect, float zoom, int gameSpeed = 1, float? pace = null)
    {
        _time += (float)delta * Math.Min(gameSpeed, 3);
        _frameIndex++;
        bool farView = zoom * Iso.Figure < (Iso.Figure < 1f ? 0.12f : 0.35f);
        int visible = 0, animated = 0;
        var w = _workers;
        var cull = visibleWorldRect.Grow(96 * Math.Max(1f, Iso.Figure));
        int level = Underground ? Grid.Underground : Grid.Surface;
        if (gameSpeed > 0) Crowd.Update((float)delta * (pace ?? gameSpeed), level);

        for (int i = 0; i < w.Count; i++)
        {
            var s = _sprites[i];
            if (w.Level[i] != level || w.State[i] == WorkerState.Aboard) // embarqué : il n'est plus sur le chantier
            {
                if (_shown[i]) { _shown[i] = false; s.Visible = false; }
                continue;
            }
            var (ground, z) = Interpolated(i, alpha);
            if (!cull.HasPoint(ground - new Vector2(0, z * LayerPx)) || Hidden != null && Hidden(w.X[i], w.Y[i], z))
            {
                if (_shown[i]) { _shown[i] = false; s.Visible = false; }
                continue;
            }
            if (!_shown[i]) { _shown[i] = true; s.Visible = true; }
            bool high = w.State[i] is WorkerState.Climbing or WorkerState.OnCliff or WorkerState.CliffWork; // sur la falaise : devant les colosses, que l'on trie avec les hommes
            float sort = Underground && Aloft != null ? 0 : high && Perch != null ? Perch(i) : z; // sous terre, tout se trie d'après le plan
            high &= Perch == null;
            if (_high.Contains(i) != high) { if (high) _high.Add(i); else _high.Remove(i); s.ZIndex = high ? 1 : 0; }
            float lift = z * LayerPx + sort * SortPerLayer;
            s.Position = ground + new Vector2(0, sort * SortPerLayer);
            visible++;

            if (!farView || (_frameIndex + i) % 3 == 0)
            {
                animated++;
                TurnToward(i);
                var (clip, fps, forced) = Choose(i);
                int dir = forced >= 0 ? forced : _dir[i];
                int frame = (int)(_time * fps + i * 0.61f * clip.Length) % clip.Length;
                if (_image[i] != (clip, dir, frame) || lift != _lift[i])
                {
                    _image[i] = (clip, dir, frame);
                    _lift[i] = lift;
                    SpriteBank.Show(s, clip.Frame(dir, frame), Clip.Mirrored(dir), lift);
                }
            }
            else if (lift != _lift[i] && _image[i].clip is { } shown)
            {
                _lift[i] = lift;
                SpriteBank.Show(s, shown.Frame(_image[i].dir, _image[i].frame), Clip.Mirrored(_image[i].dir), lift);
            }
        }
        _mark.Visible = Selected >= 0 && _shown[Selected];
        if (_mark.Visible)
        {
            var (ground, z) = Interpolated(Selected, alpha);
            _mark.Position = ground - new Vector2(0, z * LayerPx + (Tall + 4) * Iso.Figure);
            _mark.Scale = Vector2.One / zoom; // même taille à l'écran à tous les zooms
        }
        VisibleCount = visible;
        AnimatedCount = animated;
    }

    private void TurnToward(int i)
    {
        var w = _workers;
        float dx = w.X[i] - w.PrevX[i], dy = w.Y[i] - w.PrevY[i];
        if (_sledges != null && w.State[i] == WorkerState.InTeam && w.Task[i] >= 0 && Mathf.Abs(dx) + Mathf.Abs(dy) < 0.02f)
        {
            dx = _sledges.HeadX[w.Task[i]]; dy = _sledges.HeadY[w.Task[i]];
        }
        if (Crowd.SteppingAside(i) is var aside && aside != Vector2.Zero) { dx = aside.X; dy = aside.Y; }
        if (Mathf.Abs(dx) + Mathf.Abs(dy) < 0.004f) return;
        if (Clip.ShouldTurn(_dir[i], dx, dy)) _dir[i] = Clip.Direction(dx, dy);
    }
}
