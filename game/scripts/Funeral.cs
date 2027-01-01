using System.Text.Json;
using Godot;

namespace Imhotep.Game;

/// <summary>
/// Le cortège du roi. Chaque roi a le sien : ce qui le porte, qui le tire, qui le suit, d'où il vient et à quelle heure (<see cref="Form"/>).
/// Tout se déduit de la seconde du passage : on peut l'arrêter ou le remonter. Figures : outils/recit/cortege.py ; véhicules : funerailles3d.py.
/// </summary>
public partial class Funeral : Node
{
    private const float Meter = 0.1f, Pace = 0.30f; // tuiles de 10 m ; tuiles par seconde
    private const string Dir = "res://assets/recit/cortege/";

    /// <summary>Quelqu'un, ou une charge portée à deux. « Back » : mètres derrière le roi ; « Side » : mètres sur le côté.</summary>
    private sealed class Walker
    {
        public Node2D Node = null!;
        public Action<float, int, bool>? Pose;   // seconde, direction du dessin, retourné
        public float Back, Side, Beat;
        public bool Still;                       // au bord du chemin : il regarde passer le cortège
        public bool Incense;
        public Vector2? Torch;                   // flamme, depuis les pieds
    }

    private readonly List<Walker> _all = new();
    private readonly List<(float Back, float Side, float High)> _pulled = new(); // où vont les cordes
    private Node2D _entities = null!, _rope = null!;
    private Sprite2D _ride = null!;
    private Texture2D _figures = null!;
    private Dictionary<string, float[]> _cells = null!, _rides = null!;
    private string _form = "", _heading = "";
    private bool _shown;
    private float _free = 99;

    // La lumière du moment, par-dessus tout le lieu.
    private Polygon2D _veil = null!;
    private ShaderMaterial _night = null!, _evening = null!;
    private CanvasItemMaterial _dawn = null!;
    private Node2D _fires = null!, _smoke = null!;
    private float _clock, _glow;

    public void Init(Node2D entities, string monument)
    {
        (_entities, _form) = (entities, monument);
        _figures = GD.Load<Texture2D>(Dir + "figures.webp");
        _cells = Read("cortege");
        _rides = Read("cortege_vehicules");
        _ride = new Sprite2D { Centered = false, TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps, Visible = false };
        entities.AddChild(_ride);
        _rope = new Node2D { Visible = false };
        _rope.Draw += Ropes;
        entities.AddChild(_rope);
        _night = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/lampes.gdshader") };
        _evening = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/couchant.gdshader") };
        _dawn = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Mul };
        _smoke = new Node2D { Visible = false, ZIndex = 1 };
        _smoke.Draw += Smoke;
        AddChild(_smoke);
        _veil = new Polygon2D { Visible = false, ZIndex = 2 };
        AddChild(_veil);
        _fires = new Node2D { Visible = false, ZIndex = 3, Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add } };
        _fires.Draw += Fires;
        AddChild(_fires);
    }

    private static Dictionary<string, float[]> Read(string name) => JsonSerializer.Deserialize<Dictionary<string, float[]>>(Godot.FileAccess.GetFileAsString($"res://data/recit/{name}.json"))!;

    // ------------------------------------------------------------------ qui marche, et où

    private Walker Add(Node2D node, float back, float side, Action<float, int, bool>? pose)
    {
        node.Visible = false;
        _entities.AddChild(node);
        var w = new Walker { Node = node, Back = back, Side = side, Beat = _all.Count * 0.37f % 1, Pose = pose };
        _all.Add(w);
        return w;
    }

    /// <summary>Un marcheur de l'atlas du jeu.</summary>
    private Walker Man(string clip, float back, float side, float speed = 8)
    {
        var s = SpriteBank.NewSprite();
        var c = SpriteBank.Clip(clip);
        float beat = _all.Count * 0.37f % 1;
        return Add(s, back, side, (t, dir, _) => SpriteBank.Show(s, c.Frame(dir, (int)(t * speed + beat * c.Length)), Imhotep.Game.Clip.Mirrored(dir)));
    }

    private Sprite2D Piece(string name)
    {
        var s = new Sprite2D { Texture = _figures, RegionEnabled = true, Centered = false, TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps };
        Cut(s, name);
        return s;
    }

    private void Cut(Sprite2D s, string name)
    {
        var c = _cells[name];
        s.RegionRect = new Rect2(c[0], c[1], c[2], c[3]);
        s.Offset = new Vector2(-c[4], -c[5]);
    }

    /// <summary>Une figure du cortège, dessinée une seule fois par direction : sa robe cache ses pas, elle se balance à peine.</summary>
    private Walker Figure(string name, float back, float side)
    {
        float k = Iso.Figure / 2, beat = _all.Count * 0.37f % 1;
        var s = Piece(name + "_ne");
        Walker w = null!;
        w = Add(s, back, side, (t, dir, flip) =>
        {
            Cut(s, name + (dir is 0 or 1 or 7 ? "_se" : "_ne"));
            float step = (t * 1.15f + beat) * Mathf.Pi;
            s.Scale = new Vector2(flip ? -k : k, k * (w.Still ? 1 : 1 + 0.012f * MathF.Abs(MathF.Sin(step))));
            s.Rotation = w.Still ? 0 : 0.022f * MathF.Sin(step);
        });
        w.Incense = name == "encenseur";
        return w;
    }

    /// <summary>Un porteur, sa charge sur la tête.</summary>
    private Walker Porter(string load, float back, float side)
    {
        float k = Iso.Figure / 2, beat = _all.Count * 0.37f % 1;
        var s = Piece("porteur_ne_0");
        if (load.Length > 0) { var o = Piece(load); o.Position = new Vector2(0, -132); s.AddChild(o); }
        return Add(s, back, side, (t, dir, flip) =>
        {
            Cut(s, $"porteur_{(dir is 0 or 1 or 7 ? "se" : "ne")}_{(int)(t * 7 + beat * 6) % 6}");
            s.Scale = new Vector2(flip ? -k : k, k);
        });
    }

    /// <summary>Un prêtre et son long bâton ; au bout, une enseigne ou une torche.</summary>
    private Walker Staff(string? top, float back, float side)
    {
        var w = Man("architecte_walk", back, side, 6);
        var tip = new Vector2(13.6f, -57);
        if (top == "torche") { w.Torch = tip; return w; }
        var o = Piece(top!);
        w.Node.AddChild(o);
        o.Scale = Vector2.One * 0.46f;
        var pose = w.Pose!;
        w.Pose = (t, dir, flip) => { pose(t, dir, flip); o.Position = new Vector2(flip ? -tip.X : tip.X, tip.Y); };
        return w;
    }

    /// <summary>Une charge sur un brancard, entre deux hommes.</summary>
    private void Litter(string load, float back, float side)
    {
        Man("ouvrier_walk", back - 1.25f, side);
        var n = new Node2D();
        var heading = Vector2.Zero;
        float high = 0.86f * (Iso.PxPerMeter ?? 40);
        n.Draw += () =>
        {
            foreach (float s in new[] { -0.24f, 0.24f })
            {
                var (a, b) = (On(-1.45f, s, heading), On(1.45f, s, heading));
                n.DrawLine(a, b, new Color("5a3920"), 0.75f, true);
            }
        };
        var o = Piece(load);
        o.Scale = Vector2.One * Iso.Figure / 2;
        n.AddChild(o);
        Add(n, back, side, (t, dir, flip) =>
        {
            var h = Toward(_heading);
            if (h != heading) { heading = h; n.QueueRedraw(); }
            o.Position = new Vector2(0, -high + 0.35f * MathF.Sin(t * 7));
        });
        Man("ouvrier_walk", back + 1.25f, side);

        Vector2 On(float along, float across, Vector2 h) => Iso.ToScreen(h.X * along * Meter - h.Y * across * Meter, h.Y * along * Meter + h.X * across * Meter) - new Vector2(0, high);
    }

    private void Haulers(int men, float first, float gap, float half = 0.5f, string clip = "tireur_pull")
    {
        for (int k = 0; k < men; k++) Man(clip, -first - k / 2 * gap, k % 2 == 0 ? half : -half);
        foreach (float s in new[] { half, -half }) _pulled.Add((first + (men / 2 - 1) * gap, s, clip == "tireur_pull" ? 1.05f : 1.15f));
    }

    /// <summary>La composition de chaque cortège. Le roi est au point 0.</summary>
    private void Form()
    {
        switch (_form)
        {
            case "kheops":
                // La famille, puis les meubles dorés ; les femmes en blanc.
                Figure("encenseur", -19.5f, 0.55f); Figure("encenseur", -19.5f, -0.55f); Figure("sem", -17.4f, 0);
                Haulers(14, 4.2f, 1.7f);
                Figure("reine", 4.6f, 0); Figure("garcon", 5.9f, 0.55f); Figure("fillette", 5.9f, -0.35f);
                Man("architecte_walk", 7.6f, -0.8f, 6); Man("architecte_walk", 7.9f, 0.7f, 6); Figure("mere", 9.3f, 0);
                Litter("fauteuil", 12.6f, 0); Litter("coffre_bois", 17, 0.9f); Litter("plateau_vases", 17.6f, -1);
                for (int k = 0; k < 8; k++) Figure("pleureuse_blanche", 21 + k / 2 * 1.5f + k % 2 * 0.5f, k % 2 == 0 ? 0.9f : -0.9f);
                Litter("coffre_bois", 29, 0);
                for (int k = 0; k < 6; k++) Porter(new[] { "coffre", "vase_haut", "figues" }[k % 3], 32 + k / 2 * 1.9f, k % 2 == 0 ? 0.9f : -0.9f);
                break;
            case "rhomboidale":
                // Quatre bœufs, tout un pays qui marche derrière, et les ânes.
                Figure("encenseur", -13.2f, 0.9f); Figure("sem", -12.6f, -0.6f); Man("porteur_eau_walk", -10.8f, 0);
                Haulers(4, 4.6f, 3.2f, 0.85f, "boeuf_pull"); Man("contremaitre_order", -6.3f, 2.1f, 5);
                Figure("ancien", 4.4f, 0.2f); Man("ouvrier_walk", 4.9f, -0.6f); Figure("ancien", 6.8f, -0.7f); Figure("mere", 7.4f, 0.8f); Figure("garcon", 8.6f, 0);
                for (int k = 0; k < 8; k++) Porter(new[] { "pains", "legumes", "jarre", "figues" }[k % 4], 10.5f + k / 2 * 2, k % 2 == 0 ? 0.9f : -0.9f);
                for (int k = 0; k < 6; k++) Man("ane_pack_walk", 20 + k * 2.9f, k % 2 == 0 ? 0.5f : -0.4f, 7);
                Man("chien_trot", 18.3f, 1.7f, 9);
                for (int k = 0; k < 7; k++) Man("ouvrier_walk", 38 + k / 2 * 1.8f, k % 2 == 0 ? 0.8f : -0.9f);
                // Au bord du chemin, les gens du chantier.
                string[] folk = { "mere", "ancien", "fillette", "porteuse_jarre", "garcon", "ancien", "mere", "fillette", "pleureuse_blanche", "garcon", "porteuse_jarre", "ancien" };
                for (int k = 0; k < folk.Length; k++) Figure(folk[k], -30 + k * 2.6f + k % 3 * 0.9f, -3.6f - k % 2 * 0.8f).Still = true;
                break;
            case "pyramide_rouge":
                // Les enseignes de chaque côté, le dais, et les pleureuses en bleu.
                Figure("sem", -25.4f, 0); Figure("encenseur", -23.6f, 0.6f); Figure("encenseur", -23.6f, -0.6f);
                Haulers(20, 4.3f, 1.7f, 0.55f);
                for (int k = 0; k < 8; k++) Staff("faucon", -17 + k / 2 * 6, k % 2 == 0 ? 2.3f : -2.3f);
                for (int k = 0; k < 14; k++) Figure("pleureuse", 5 + k / 2 * 1.5f + k % 2 * 0.6f, k % 2 == 0 ? 0.9f + k % 3 * 0.25f : -0.9f - k % 4 * 0.15f);
                Litter("coffre_bois", 19, 0.9f); Litter("jarres", 19.6f, -1); Litter("fauteuil", 24, 0);
                for (int k = 0; k < 8; k++) Porter(new[] { "coffre", "pains", "vase_rond", "jarre" }[k % 4], 27.4f + k / 2 * 2, k % 2 == 0 ? 0.9f : -0.9f);
                break;
            case "khephren":
                // La nuit : une double file de torches, et le roi sur l'épaule des prêtres.
                for (int k = 0; k < 16; k++) Staff("torche", -9 - k / 2 * 3.3f, k % 2 == 0 ? 1.15f : -1.15f);
                Figure("sem", -5.6f, 0);
                foreach (float a in new[] { -2.8f, -1.75f, 1.75f, 2.8f }) foreach (float s in new[] { -0.56f, 0.56f }) Porter("", a, s);
                Staff("torche", 0.2f, 2.3f); Staff("torche", -0.2f, -2.3f);
                foreach (float a in new[] { -5.4f, 5.9f }) { Staff("torche", a, 1.9f); Staff("torche", a + 0.4f, -1.9f); }
                Man("architecte_walk", 5.8f, 0, 6); Figure("reine", 7.8f, 0.5f);
                for (int k = 0; k < 18; k++) Staff("torche", 10 + k / 2 * 3.3f, k % 2 == 0 ? 1.15f : -1.15f);
                break;
            default:
                // Djéser : à l'aube, les vases de pierre par dizaines.
                Figure("sem", -17.2f, 0); Figure("encenseur", -15.4f, 0.6f); Figure("encenseur", -15.4f, -0.6f);
                Haulers(12, 3.6f, 1.7f);
                Figure("reine", 3.6f, 0); Man("architecte_walk", 5.3f, 0.6f, 6); Man("architecte_walk", 5.3f, -0.6f, 6);
                Litter("plateau_vases", 8.6f, 0);
                string[] vases = { "vase_haut", "vase_rond", "jarre", "vase_rond", "vase_haut" };
                for (int k = 0; k < 18; k++) { if (k % 5 == 3) Figure("porteuse_jarre", 11.6f + k / 2 * 1.8f, k % 2 == 0 ? 0.95f : -0.95f); else Porter(vases[k % 5], 11.6f + k / 2 * 1.8f, k % 2 == 0 ? 0.95f : -0.95f); }
                Litter("plateau_vases", 29.4f, 0.1f);
                break;
        }
    }

    /// <summary>La foule qui attend la barque sur le quai, face au fleuve.</summary>
    private void Quay()
    {
        Figure("reine", 0, 0); Figure("garcon", 0.9f, 0.9f); Figure("fillette", 0.7f, -1); Figure("sem", -1.2f, 3.1f); Figure("encenseur", -0.6f, 4.4f); Figure("encenseur", -0.6f, -3.6f); Figure("mere", 1.6f, -2.2f);
        Man("architecte_stand", 1.2f, 2); Man("scribe_stand", 1.9f, 5.6f);
        for (int k = 0; k < 9; k++) Figure("pleureuse_blanche", 3.4f + k % 2 * 1.1f, -6.5f + k * 1.5f);
        for (int k = 0; k < 7; k++) Man("tireur_stand", 6.2f + k % 2 * 1.2f, -4.5f + k * 1.5f);
        foreach (var w in _all) w.Still = true;
    }

    // ------------------------------------------------------------------ à chaque image

    /// <summary>Place du roi à l'écran du chantier.</summary>
    public Vector2 Here { get; private set; }

    private static Vector2 Toward(string heading) => heading switch { "nord" => new Vector2(0, -1), "sud" => new Vector2(0, 1), "barque" => new Vector2(1, 0), _ => new Vector2(-1, 0) };

    private void Gather(string heading)
    {
        if (_heading == heading) return;
        foreach (var w in _all) w.Node.QueueFree();
        _all.Clear();
        _pulled.Clear();
        _heading = heading;
        if (heading == "barque") Quay(); else Form();
        string ride = heading == "barque" ? "barque_s" : _form switch { "kheops" => heading == "sud" ? "kheops_s" : "kheops_o", "rhomboidale" => "boeufs_n", "pyramide_rouge" => "dais_o", "khephren" => "civiere_o", _ => "djeser_o" };
        var at = _rides[ride];
        _ride.Texture = GD.Load<Texture2D>($"{Dir}{ride}.webp");
        _ride.Offset = new Vector2(-at[0], -at[1]);
        _ride.Scale = Vector2.One / at[2];
        foreach (var c in _ride.GetChildren()) c.QueueFree();
        if (heading == "barque") Crew();
        _rope.QueueRedraw();
    }

    /// <summary>Sur le pont de la barque : le pilote, les prêtres et les rameurs. Le dessin de la barque est réduit : eux sont agrandis d'autant.</summary>
    private void Crew()
    {
        float k = Iso.Figure / 2 / _ride.Scale.X, px = (Iso.PxPerMeter ?? 40) / _ride.Scale.X;
        (string Name, float Along, float Across)[] deck = { ("encenseur", 10.6f, 0.2f), ("sem", 3.2f, 0.2f), ("porteur", 7.6f, 1.9f), ("porteur", 5.8f, 2f), ("porteur", 4.1f, 2.1f), ("reine", 2.3f, -0.9f), ("pleureuse_blanche", 1.7f, 0.9f), ("ancien", -11.6f, 0) };
        foreach (var (name, along, across) in deck.OrderBy(d => d.Along + d.Across))
        {
            var s = Piece(name == "porteur" ? "porteur_se_0" : name + "_se");
            s.Scale = Vector2.One * k;
            s.Position = Iso.ToScreen(across * Meter, along * Meter) / _ride.Scale.X - new Vector2(0, 1.25f * px);
            _ride.AddChild(s);
        }
    }

    /// <param name="seconds">Seconde du passage.</param>
    /// <param name="start">Place du roi au début du passage, en pixels du chantier ; pour la barque, sa place à quai.</param>
    /// <param name="heading">ouest, nord ou sud ; « barque » : elle arrive du sud et accoste.</param>
    /// <param name="light">aube, couchant, torches, ou rien.</param>
    /// <param name="wall">Face de l'enceinte, en tuiles : ce qui l'a passée est dans la porte et ne se voit plus.</param>
    public void Tell(bool shown, float seconds = 0, Vector2 start = default, string heading = "ouest", string light = "", float since = 0, float wall = float.MinValue)
    {
        if (shown) Gather(heading);
        if (_shown != shown)
        {
            _shown = _ride.Visible = _rope.Visible = _smoke.Visible = shown;
            if (!shown) { _veil.Visible = _fires.Visible = false; foreach (var w in _all) w.Node.Visible = false; }
        }
        if (!shown) return;
        _clock = seconds;
        var h = Toward(heading);
        bool boat = heading == "barque";
        if (boat)
        {
            // Elle glisse le long du quai, puis s'arrête.
            float u = Mathf.Clamp(seconds / 9.5f, 0, 1), left = 5.2f * MathF.Pow(1 - u, 2.2f);
            Here = start;
            _ride.Position = start + Iso.ToScreen(0, left) + new Vector2(0, 0.25f * MathF.Sin(seconds * 1.1f));
        }
        else
        {
            Here = start + Iso.ToScreen(h.X * seconds * Pace, h.Y * seconds * Pace);
            _ride.Position = Here + new Vector2(0, _form == "khephren" ? 0.3f * MathF.Sin(seconds * 6) : 0);
        }
        _rope.Position = Here;
        float x = Iso.ToGrid(Here).X, ahead = (x - wall) / Meter;
        _ride.Visible = boat || x > wall;
        _rope.Visible = !boat && ahead > 3.5f;
        if (Math.Min(ahead, 99) != _free) { _free = Math.Min(ahead, 99); _rope.QueueRedraw(); }
        int dir = Clip.Direction(h.X, h.Y);
        foreach (var w in _all)
        {
            Vector2 at;
            if (boat) at = start + Iso.ToScreen(-1.75f - w.Back * Meter, w.Side * Meter);
            else if (w.Still) at = start + Iso.ToScreen(-h.X * w.Back * Meter - h.Y * w.Side * Meter, -h.Y * w.Back * Meter + h.X * w.Side * Meter);
            else at = Here + Iso.ToScreen(-h.X * w.Back * Meter + h.Y * w.Side * Meter, -h.Y * w.Back * Meter - h.X * w.Side * Meter);
            w.Node.Position = at;
            bool seen = boat || w.Still || x + w.Back * Meter > wall;
            if (w.Node.Visible != seen) w.Node.Visible = seen;
            // Au bord du chemin, on regarde vers lui : de face pour nous.
            int look = w.Still ? 1 : dir;
            w.Pose?.Invoke(seconds, look, Clip.Mirrored(look));
        }
        Light(light, Mathf.Clamp(since / 1.8f, 0, 1));
        _smoke.QueueRedraw();
    }

    private void Light(string light, float force)
    {
        _veil.Visible = light.Length > 0;
        _fires.Visible = light == "torches";
        if (!_veil.Visible) return;
        var view = GetViewport().GetCanvasTransform().AffineInverse() * new Rect2(Vector2.Zero, GetViewport().GetVisibleRect().Size);
        view = view.Grow(view.Size.X * 0.5f);
        _veil.Polygon = new[] { view.Position, new Vector2(view.End.X, view.Position.Y), view.End, new Vector2(view.Position.X, view.End.Y) };
        _glow = force;
        switch (light)
        {
            case "aube":
                _veil.Material = _dawn;
                _veil.Color = Colors.White.Lerp(new Color(0.95f, 0.83f, 0.84f), force);
                break;
            case "couchant":
                _veil.Material = _evening;
                _evening.SetShaderParameter("soir", 0.60f * force);
                break;
            case "torches":
                _veil.Material = _night;
                var lamps = Torches().Select(p => new Vector3(p.Foot.X, p.Foot.Y, 58)).Take(48).ToList();
                int count = lamps.Count;
                while (lamps.Count < 48) lamps.Add(Vector3.Zero);
                _night.SetShaderParameter("lampes", lamps.ToArray());
                _night.SetShaderParameter("nombre", count);
                _night.SetShaderParameter("temps", _clock);
                _night.SetShaderParameter("penombre", force);
                _fires.QueueRedraw();
                break;
        }
    }

    private IEnumerable<(Vector2 Foot, Vector2 Flame, float Beat)> Torches()
    {
        float flip = Clip.Mirrored(Clip.Direction(Toward(_heading).X, Toward(_heading).Y)) ? -1 : 1;
        foreach (var w in _all)
            if (w.Torch is { } t && w.Node.Visible) yield return (w.Node.Position, w.Node.Position + new Vector2(t.X * flip, t.Y) * Iso.Figure, w.Beat * 7);
    }

    private static readonly Texture2D Halo = TombArt.Glow();

    private void Fires()
    {
        float k = Iso.Figure;
        foreach (var (_, at, beat) in Torches())
        {
            float w = 1 + 0.12f * MathF.Sin(_clock * 11 + beat) + 0.08f * MathF.Sin(_clock * 17 + beat * 3);
            var halo = new Vector2(150, 130) * k * w;
            _fires.DrawTextureRect(Halo, new Rect2(at - halo / 2, halo), false, new Color(1, 0.8f, 0.55f, 0.9f * _glow));
            float lean = MathF.Sin(_clock * 7 + beat) * 2;
            // Dessinée en grand, puis réduite : à sa vraie taille, la flamme mesure moins d'un pixel du monde.
            _fires.DrawSetTransform(at, 0, Vector2.One * k);
            foreach (var (wide, high, tone) in new[] { (5f, 17f, new Color(1, 0.42f, 0.08f)), (3.2f, 11f, new Color(1, 0.72f, 0.22f)), (1.6f, 6f, new Color(1, 0.95f, 0.7f)) })
            {
                _fires.DrawCircle(Vector2.Zero, wide, new Color(tone, _glow));
                _fires.DrawPrimitive(new[] { new Vector2(-wide, 0), new Vector2(lean, -high * w), new Vector2(wide, 0) }, new[] { new Color(tone, _glow), new Color(tone, 0.3f * _glow), new Color(tone, _glow) }, new Vector2[3]);
            }
            _fires.DrawSetTransform(Vector2.Zero);
        }
    }

    /// <summary>La fumée de l'encens traîne derrière ceux qui le portent.</summary>
    private void Smoke()
    {
        float k = Iso.Figure;
        var back = _heading == "barque" ? new Vector2(0.4f, 0) : Iso.ToScreen(-Toward(_heading).X, -Toward(_heading).Y).Normalized();
        foreach (var w in _all)
        {
            if (w.Node is not Sprite2D s || !w.Node.Visible || s.Texture != _figures || !w.Incense) continue;
            for (int p = 0; p < 9; p++)
            {
                float age = Mathf.PosMod(_clock * 0.34f + p / 9f + w.Beat, 1);
                var at = w.Node.Position + new Vector2(s.Scale.X < 0 ? -15 : 15, -36) * k + (back * 34 * age + new Vector2(MathF.Sin(age * 7 + p) * 4, -44 * age)) * k;
                _smoke.DrawCircle(at, (2.2f + 8 * age) * k, new Color(0.96f, 0.94f, 0.90f, 0.34f * (1 - age) * Math.Min(1, age * 6)), true, -1, true);
            }
        }
    }

    private void Ropes()
    {
        if (_heading == "barque") return;
        var tone = new Color("6d4b28");
        var h = Toward(_heading);
        float px = Iso.PxPerMeter ?? 40;
        foreach (var (far, side, high) in _pulled)
        {
            Vector2 At(float ahead, float up) => Iso.ToScreen((h.X * ahead + h.Y * side) * Meter, (h.Y * ahead - h.X * side) * Meter) - new Vector2(0, up * px);
            float end = Math.Min(far, _free);
            if (end > 3.5f) _rope.DrawPolyline(new[] { At(1.7f, 0.2f), At(3.4f, high - 0.1f), At(end, high) }, tone, 0.5f, true);
        }
    }
}
