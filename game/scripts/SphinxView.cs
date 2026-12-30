using System.Text.Json;
using Godot;
using Imhotep.Simulation.Excavation;

namespace Imhotep.Game;

/// <summary>
/// Le Sphinx, de la butte brute au lion peint, le temple qui monte devant ses pattes et les traîneaux qui portent ses pierres. Les images
/// viennent d'un modèle en volume (outils/sphinx) ; l'ombreur les assemble d'après l'avancement de chaque colonne et les choix du joueur.
/// </summary>
public partial class SphinxView : Node2D
{
    private const string Dir = "res://assets/sphinx/";
    private TombSimulation _sim = null!;
    private ShaderMaterial _rock = null!;
    private Scaffolds _scaffolds = null!;
    private SphinxCamp? _camp;
    private readonly Dictionary<int, Sprite2D> _chips = new();
    private readonly List<Stone> _stones = new();
    private readonly List<Pillar> _pillars = new();
    private readonly List<Sledge> _sledges = new();
    private PlateauDecor? _around;
    private float _redraw;
    private int _shown = -1;
    private string _look = "";
    private static Dictionary<string, float[]>? _plan;

    /// <summary>Épaule d'un haleur, à l'écran : là où passe la corde.</summary>
    public Func<int, Vector2>? Shoulder;

    private static float[] Place(string name) => (_plan ??= JsonSerializer.Deserialize<Dictionary<string, float[]>>(Godot.FileAccess.GetFileAsString(Dir + "plan.json"))!)[name];
    private static Texture2D Image(string name) => GD.Load<Texture2D>($"{Dir}{name}.webp");

    /// <summary>La statue du roi sur son traîneau, posée sur ce point du sol.</summary>
    public static void ShowKing(Sprite2D s, bool alongY, float lift)
    {
        var p = Place(alongY ? "roi_y" : "roi_x");
        (s.Texture, s.RegionEnabled, s.RegionRect, s.Centered) = (Image("roi"), true, new Rect2(p[0], p[1], p[2], p[3]), false);
        s.Scale = Vector2.One * p[6];
        s.Offset = new Vector2(-p[4], -p[5] - lift / p[6]);
    }

    public void Init(TombSimulation sim, Node2D entities)
    {
        _sim = sim;
        Position = Iso.ToScreen(sim.Plan.FacadeAt.X, sim.Plan.FacadeAt.Y);
        if (!sim.Today) // TodayTemple pose le plateau d'aujourd'hui
        {
            AddChild(_around = new PlateauDecor { Name = "Plateau" });
            _around.Init(sim, entities, Position);
        }

        ShaderMaterial Shaded(string shader) => new() { Shader = GD.Load<Shader>($"res://shaders/{shader}.gdshader") };
        var far = Shaded("falaise_loin");
        _rock = Shaded("sphinx");
        foreach (var m in new[] { far, _rock }) m.SetShaderParameter("roche", TombArt.Ground(3));
        far.SetShaderParameter("brut", Image("loin"));
        far.SetShaderParameter("bords", 2200f); // le plateau continue au-delà de l'image : elle s'y fond
        foreach (string s in new[] { "brut", "degrossi", "sculpte", "peint", "habille", "sculpte_barbe", "peint_barbe", "sculpte_brise", "peint_brise" }) _rock.SetShaderParameter(s, Image(s));
        if (sim.Today) _rock.SetShaderParameter("sculpte", Image("aujourdhui"));
        _rock.SetShaderParameter("colonnes", sim.Bands);
        AddChild(new Polygon2D { Material = far, ZIndex = -26, Polygon = Corners(Frame(far, "cadre", "loin")) });
        AddChild(new Polygon2D { Material = _rock, ZIndex = -25, Polygon = Corners(Frame(_rock, "cadre", "brut")) });
        Frame(_rock, "cadre_statue", "sculpte"); Frame(_rock, "cadre_barbe", "peint_barbe"); Frame(_rock, "cadre_brise", "peint_brise");

        AddChild(_scaffolds = new Scaffolds { Sim = sim, Rise = Rise, ZIndex = -12 });
        if (!sim.Today) { AddChild(_camp = new SphinxCamp { Name = "Chantier" }); _camp.Init(sim, entities); }
        for (int b = 0; b < sim.Bands; b++)
        {
            int c = sim.ChipCell(b);
            var s = SpriteBank.NewSprite();
            s.Position = Iso.ToScreen(c % sim.Plan.Width + 0.5f, c / sim.Plan.Width + 0.35f);
            s.Visible = false;
            entities.AddChild(s);
            _chips[b] = s;
        }
        var grain = TombArt.Ground(3, 0.55f);
        var foot = new Vector2(sim.Plan.FacadeAt.X, sim.Plan.FacadeAt.Y);
        for (int k = 0; k < sim.Stones.Count; k++)
        {
            var s = sim.Stones[k];
            if (s.Pillar)
            {
                var p = new Pillar { Sim = sim, Order = k, Shape = s, Grain = grain };
                p.Put(foot);
                entities.AddChild(p);
                _pillars.Add(p);
                continue;
            }
            var stone = new Stone { Shape = s, Order = k, Grain = grain, Visible = false };
            stone.Put(foot);
            entities.AddChild(stone);
            _stones.Add(stone);
        }
        for (int k = 0; k < sim.SledgeCount; k++)
        {
            var s = new Sledge { View = this, Team = k, Grain = grain };
            entities.AddChild(s);
            _sledges.Add(s);
        }
        Lines();
    }

    private static Vector2[] Corners(Rect2 r) => new[] { r.Position, new Vector2(r.End.X, r.Position.Y), r.End, new Vector2(r.Position.X, r.End.Y) };

    private static Rect2 Frame(ShaderMaterial m, string parameter, string image)
    {
        var p = Place(image);
        m.SetShaderParameter(parameter, new Vector4(p[0], p[1], p[2] * p[4], p[3] * p[4]));
        return new Rect2(p[0], p[1], p[2] * p[4], p[3] * p[4]);
    }

    /// <summary>Point de l'écran d'un endroit du chantier, en mètres depuis le pied de la statue.</summary>
    public Vector2 At(float x, float y, float z) => Position + Iso.ToScreen(x, y) - new Vector2(0, z * TombRenderer.DepthPx);

    /// <summary>Tout le chantier : la statue, le fossé et le temple.</summary>
    public Rect2 Site() => Around((-40, 34, 0), (-40, -15, 15), (92, -21, 0), (92, 34, 0), (13, 0, 25));
    /// <summary>La statue seule.</summary>
    public Rect2 Statue() => Around((-37, 20, 0), (-30, -10, 14), (38, 12, 0), (38, -12, 0), (13, 0, 25));
    /// <summary>La statue et, derrière elle, les pyramides déjà bâties.</summary>
    public Rect2 Plateau() => Around(PlateauDecor.Corners).Merge(Site());
    private Rect2 Around(params (float X, float Y, float Z)[] points)
    {
        var r = new Rect2(At(points[0].X, points[0].Y, points[0].Z), Vector2.Zero);
        foreach (var (x, y, z) in points) r = r.Expand(At(x, y, z));
        return r;
    }

    /// <summary>
    /// La simulation compte des rangs d'un mètre jusqu'à vingt et un ; au-dessus du dos, chacun est étiré pour loger la tête, plus grande que la vraie.
    /// Même formule que « monte » dans outils/sphinx/statue.py et « rang » dans sphinx.gdshader.
    /// </summary>
    public static float Rise(float z) => z <= 11 ? z : 11 + (z - 11) * 1.45f;

    private void Lines()
    {
        var lines = new Vector3[40];
        // Une colonne intacte garde toute sa roche, avec ses bosses.
        for (int b = 0; b < _sim.Bands; b++) lines[b] = new Vector3(Rise(_sim.LineAt(b, FaceWork.Cut) + (_sim.Started(b) ? 0 : 5f)), Rise(_sim.LineAt(b, FaceWork.Carve)), Rise(_sim.LineAt(b, FaceWork.Paint)));
        _rock.SetShaderParameter("lignes", lines);
        // Aujourd'hui, une seule image : barbe, couleurs et parement sont tombés, quels qu'aient été les choix du joueur.
        bool then = !_sim.Today;
        _rock.SetShaderParameter("brise", then && _sim.ColossusBroken);
        _rock.SetShaderParameter("barbe", then && _sim.Looks("barbe"));
        _rock.SetShaderParameter("pare", then && _sim.Looks("habille"));
        _rock.SetShaderParameter("nu", then && _sim.Looks("nu"));
        _rock.SetShaderParameter("comble", then && _sim.Looks("comble"));
        foreach (var (b, s) in _chips)
        {
            int level = Math.Min(4, (_sim.ChipsAt(b) + 3) / 4);
            s.Visible = level > 0;
            if (level > 0) SpriteBank.Show(s, SpriteBank.Get($"stock_rubble_1x1_lvl{level}"));
        }
        _scaffolds.QueueRedraw();
        _camp?.Changed();
        string look = _sim.Looks("granit") ? "granit" : _sim.Looks("calcaire") ? "calcaire" : "";
        bool faced = look != "" && _sim.RoomDone(_sim.Plan.Pillars.Values.First());
        if (_shown == _sim.StonesLaid && _look == look + faced) return;
        // Le parement vient quand les murs et la cour sont faits : jusque-là, le calcaire du fossé reste brut.
        var color = _sim.Today ? new Color("c39f74") : !faced || !_sim.StonesDone ? Masonry.Rough : look == "granit" ? Masonry.Granite : Masonry.Limestone;
        foreach (var s in _stones) s.Set(s.Order < _sim.StonesLaid && !(_sim.Today && s.Gone), color);
        foreach (var p in _pillars) p.Set(p.Order < _sim.StonesLaid, color);
        (_shown, _look) = (_sim.StonesLaid, look + faced);
    }

    /// <summary>Une salle a changé : les piliers taillés dans le roc de la cour se dégagent avec elle.</summary>
    public void RoomChanged() { foreach (var p in _pillars) p.Check(); _sim.FacadeChanged = true; }

    public void Refresh(double delta)
    {
        _around?.Refresh((float)delta);
        _camp?.Refresh((float)delta);
        foreach (var s in _sledges) s.Move();
        if ((_redraw -= (float)delta) > 0 || !_sim.FacadeChanged) return;
        (_redraw, _sim.FacadeChanged) = (0.1f, false);
        Lines();
    }

    // ------------------------------------------------------------------ pierres, piliers, traîneaux

    private partial class Stone : Node2D
    {
        public TempleStone Shape;
        public int Order;
        public Texture2D Grain = null!;
        private Color _color = Masonry.Rough;
        private float _shift;
        /// <summary>Emportée depuis : les murs s'arrêtent à des hauteurs inégales, sans pierre en l'air.</summary>
        public bool Gone => Shape.Z + Shape.High > 3.2f + 3.6f * MathF.Abs(MathF.Sin(Shape.X * 0.21f + 1) * MathF.Cos(Shape.Y * 0.17f));

        /// <summary>Une assise passe devant celle qui la porte : la clé de tri monte avec elle, le dessin redescend d'autant.</summary>
        public void Put(Vector2 foot)
        {
            _shift = Shape.Z / Shape.High * 60;
            var middle = foot + new Vector2(Shape.X + Shape.Wide / 2, Shape.Y + Shape.Deep / 2);
            Position = Iso.ToScreen(middle.X, middle.Y) + new Vector2(0, _shift);
            TextureRepeat = TextureRepeatEnum.Enabled;
        }

        public void Set(bool laid, Color color)
        {
            Visible = laid;
            if (color == _color) return;
            _color = color;
            QueueRedraw();
        }

        public override void _Draw()
        {
            DrawSetTransform(new Vector2(0, -_shift));
            float tone = 0.94f + 0.12f * ((uint)(Order * 2654435761L) % 97 / 97f);
            Masonry.Prism(this, Masonry.Box(-Shape.Wide / 2, -Shape.Deep / 2, Shape.Wide, Shape.Deep), Shape.Z, Shape.Z + Shape.High, new Color(_color.R * tone, _color.G * tone, _color.B * tone), Grain, 4);
        }
    }

    private partial class Pillar : Node2D
    {
        public TombSimulation Sim = null!;
        public TempleStone Shape;
        public int Order;
        public Texture2D Grain = null!;
        private Color _color = Masonry.Rough;
        private bool _laid, _cut;
        private int[] _near = Array.Empty<int>();
        private float _deep, _shift;

        public void Put(Vector2 foot)
        {
            var plan = Sim.Plan;
            int x = (int)(foot.X + Shape.X), y = (int)(foot.Y + Shape.Y), w = plan.Width;
            _near = new[] { y * w + x + 2, (y + 2) * w + x, (y + 1) * w + x + 2, (y + 2) * w + x + 1 }.Select(c => plan.CellAt[c]).Where(c => c >= 0).ToArray();
            _deep = _near.Length > 0 ? plan.Cells[_near[0]].Depth : 2.5f;
            _shift = _deep * WorkerRenderer.SortPerLayer;
            Position = Iso.ToScreen(foot.X + Shape.X + Shape.Wide / 2, foot.Y + Shape.Y + Shape.Deep / 2) - new Vector2(0, _shift);
            TextureRepeat = TextureRepeatEnum.Enabled;
            Check();
        }

        public void Check()
        {
            bool cut = _near.Any(c => Sim.Stage[c] != CellStage.Rock);
            if (cut != _cut) { _cut = cut; QueueRedraw(); }
        }

        public void Set(bool laid, Color color)
        {
            if (laid == _laid && color == _color) return;
            (_laid, _color) = (laid, color);
            QueueRedraw();
        }

        public override void _Draw()
        {
            if (!_cut) return;
            DrawSetTransform(new Vector2(0, _shift));
            var box = Masonry.Box(-Shape.Wide / 2, -Shape.Deep / 2, Shape.Wide, Shape.Deep);
            Masonry.Prism(this, box, -_deep, -0.02f, _laid ? _color : Masonry.Rough, Grain, 4);
            float high = Sim.Today ? Shape.High * (0.12f + 0.55f * MathF.Abs(MathF.Sin(Order * 2.3f))) : Shape.High;
            if (_laid) Masonry.Prism(this, box, 0, high, _color, Grain, 4);
        }
    }

    /// <summary>Un traîneau, sa pierre et ses cordes. La taille de la pierre est celle d'un bloc du mur : une quinzaine de tonnes.</summary>
    private partial class Sledge : Node2D
    {
        public SphinxView View = null!;
        public int Team;
        public Texture2D Grain = null!;
        private (float X, float Y, float Dx, float Dy, bool Loaded, bool Moving) _at;

        public override void _Ready() => TextureRepeat = TextureRepeatEnum.Enabled;

        public void Move()
        {
            _at = View._sim.SledgeOf(Team);
            var foot = View._sim.Plan.FacadeAt;
            Position = Iso.ToScreen(foot.X + _at.X, foot.Y + _at.Y);
            Visible = !View._sim.IsComplete;
            QueueRedraw();
        }

        public override void _Draw()
        {
            var way = new Vector2(_at.Dx, _at.Dy);
            var across = new Vector2(-way.Y, way.X);
            foreach (float side in new[] { across.X + across.Y > 0 ? -0.62f : 0.62f, across.X + across.Y > 0 ? 0.62f : -0.62f })
                Masonry.Prism(this, Masonry.Turned(across * side, way, 3.7f, 0.22f), 0, 0.26f, Masonry.Wood, null, 2);
            foreach (float at in new[] { -1.3f, 0f, 1.3f })
                Masonry.Prism(this, Masonry.Turned(way * at, way, 0.24f, 1.5f), 0.26f, 0.4f, Masonry.Wood, null, 2);
            if (_at.Loaded) Masonry.Prism(this, Masonry.Turned(Vector2.Zero, way, 3f, 1.6f), 0.4f, 1.6f, Masonry.Rough, Grain, 4);
            if (View.Shoulder is not { } shoulder) return;
            // Deux cordes, de la traverse à la première épaule, puis d'épaule en épaule.
            var sim = View._sim;
            var bar = Masonry.P(way * 1.85f, 0.35f);
            Vector2[] last = { bar + Iso.ToScreen(across.X, across.Y) * 0.5f, bar - Iso.ToScreen(across.X, across.Y) * 0.5f };
            int n = 0;
            foreach (int i in sim.MenOf(Team))
            {
                if (sim.Workers.State[i] != Simulation.Agents.WorkerState.InTeam) continue;
                var to = shoulder(i) - Position;
                int side = n++ % 2;
                if (to.DistanceTo(last[side]) < 420)
                {
                    DrawLine(last[side], to, new Color("5b4226"), 7);
                    DrawLine(last[side], to, new Color("d8bd86"), 4);
                }
                last[side] = to;
            }
        }
    }
}
