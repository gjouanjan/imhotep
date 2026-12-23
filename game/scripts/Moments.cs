using Godot;
using Imhotep.Simulation.Supply;
using Imhotep.Simulation.World;

namespace Imhotep.Game;

/// <summary>
/// Joue les courts événements du décor (data/evenements.json) sur un chantier ou dans une tombe : une ligne en bas de l'écran,
/// quelque chose qui passe, puis plus rien. Ni pause, ni bouton, ni effet sur la simulation.
/// Capture : « --evenement id », avec « --evenement-t 12 » pour choisir l'instant.
/// </summary>
public partial class Moments : Node2D
{
    /// <summary>Ce que la scène prête aux événements.</summary>
    public sealed record Stage(uint Seed, bool Tomb, Func<ReignDate?> Date, Func<int> Speed, Func<float> Pace, Func<Rect2> View, Func<bool> Quiet, Node2D Entities);

    private static SiteMoments? _book;
    public static SiteMoments Book => _book ??= SiteMoments.FromJson(Godot.FileAccess.GetFileAsString("res://data/evenements.json"));

    private Stage _stage = null!;
    private Simulation.Simulation? _site;
    private Surroundings? _around;
    private Vector2[] _apron = Array.Empty<Vector2>();
    private Vector2 _mouth;
    private SiteMoments.Moment? _now;
    private Action<float, float> _play = (_, _) => { };
    private readonly List<Node> _props = new();
    private string _last = "";
    private int _month = -1;
    private float _age, _time;
    private double _since;
    private Label? _caption;

    /// <summary>Force du vent, de 0 à 1 : l'ambiance sonore la suit.</summary>
    public float Wind { get; private set; }

    public void Init(Stage stage, Simulation.Simulation site, Surroundings? around) => (_stage, _site, _around) = (stage, site, around);

    /// <param name="apron">Cases du parvis, dans le monde.</param>
    /// <param name="mouth">Haut de la descente.</param>
    public void Init(Stage stage, Vector2[] apron, Vector2 mouth) => (_stage, _apron, _mouth) = (stage, apron, mouth);

    public override void _Ready()
    {
        ZIndex = 60;
        _since = Book.Gap / 2; // le premier événement n'attend pas trop
    }

    /// <summary>Montre un événement tout de suite, déjà commencé depuis tant de secondes (captures).</summary>
    public void Show(string id, float from)
    {
        if (Book.Moments.Find(m => m.Id == id && m.For == (_stage.Tomb ? "tombe" : "pyramide")) is not { } m) return;
        Begin(m);
        for (float t = 0; t < from; t += 0.05f) Step(0.05f, 1);
    }

    public override void _Process(double delta)
    {
        _since += delta;
        if (_now != null) { Step(_stage.Speed() == 0 ? 0 : (float)delta, Math.Min(_stage.Pace(), 3)); return; }
        if (_stage.Date() is not { } date) return;
        int month = SiteMoments.MonthOf(date);
        if (month == _month) return;
        bool opening = _month < 0;
        _month = month;
        if (!opening && _since >= Book.Gap && !_stage.Quiet() && Book.In(date, _stage.Seed, _stage.Tomb) is { } m && m.Id != _last) Begin(m); // jamais deux fois de suite le même
    }

    private void Begin(SiteMoments.Moment m)
    {
        (_now, _age, _last) = (m, 0, m.Id);
        _play = m.Sight switch { "vent" => Sand(), "nuit" => Night(), "ibis" => Ibis(), "barques" => Fleet(), "anes" => Donkeys(), "chauves_souris" => Bats(), "souffle" => Draught(), "scribe" => Visit(("scribe_stand", "scribe_write")), "porteurs_eau" => Visit(("porteur_eau_walk", "porteur_eau_pour"), ("porteur_eau_walk", "porteur_eau_stand"), ("porteur_eau_walk", "porteur_eau_stand")), "garde" => Visit(("garde_stand", "garde_stand"), ("chien_trot", "chien_sit")), _ => Rain() };
        Caption(m.Text);
    }

    private void Step(float dt, float pace)
    {
        _age += dt;
        _time += dt;
        Visible = !_stage.Quiet();
        if (_age < _now!.Seconds) { _play(dt, dt * pace); return; }
        foreach (var n in _props) n.QueueFree();
        _props.Clear();
        (_now, Wind, _since) = (null, 0, 0);
    }

    /// <summary>Monte au début, tient, redescend à la fin.</summary>
    private float Swell(float rise) => Mathf.SmoothStep(0, 1, Math.Min(_age / rise, (_now!.Seconds - _age) / rise));

    private T Prop<T>(T node, Node? parent = null) where T : Node
    {
        (parent ?? this).AddChild(node);
        _props.Add(node);
        return node;
    }

    // ------------------------------------------------------------------ la ligne

    private void Caption(string text)
    {
        var layer = Prop(new CanvasLayer { Layer = 9 });
        var frame = HudFrame.On(layer);
        _caption = KnowledgeTheme.Label(text, 23, KnowledgeTheme.PapyrusLight, KnowledgeTheme.ItalicFont);
        _caption.AddThemeColorOverride("font_outline_color", new Color(0.12f, 0.07f, 0.03f, 0.9f));
        _caption.AddThemeConstantOverride("outline_size", 8);
        (_caption.AnchorLeft, _caption.AnchorRight, _caption.AnchorTop, _caption.AnchorBottom, _caption.OffsetTop) = (0.5f, 0.5f, 1, 1, -SiteDock.Tall - 62);
        (_caption.GrowHorizontal, _caption.MouseFilter, _caption.Modulate) = (Control.GrowDirection.Both, Control.MouseFilterEnum.Ignore, Colors.Transparent);
        frame.AddChild(_caption);
        var t = _caption.CreateTween();
        t.TweenProperty(_caption, "modulate", Colors.White, 0.8);
        t.TweenInterval(6.5);
        t.TweenProperty(_caption, "modulate", Colors.Transparent, 1.5);
    }

    // ------------------------------------------------------------------ au grand air

    /// <summary>Un voile qui couvre toute la vue, où qu'aille la caméra.</summary>
    private (Polygon2D Veil, ShaderMaterial Material) Veil(string shader)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>($"res://shaders/{shader}.gdshader") };
        return (Prop(new Polygon2D { Material = material }), material);
    }

    private void Cover(Polygon2D veil)
    {
        var r = _stage.View().Grow(400);
        veil.Polygon = new[] { r.Position, new Vector2(r.End.X, r.Position.Y), r.End, new Vector2(r.Position.X, r.End.Y) };
    }

    private Action<float, float> Sand()
    {
        var (veil, material) = Veil("vent");
        var noise = new FastNoiseLite { Seed = 11, Frequency = 0.02f, FractalOctaves = 4 }.GetSeamlessImage(256, 256);
        noise.GenerateMipmaps();
        material.SetShaderParameter("bruit", ImageTexture.CreateFromImage(noise));
        return (_, _) =>
        {
            Cover(veil);
            Wind = Swell(8);
            material.SetShaderParameter("force", Wind);
            material.SetShaderParameter("temps", _time);
            material.SetShaderParameter("maille", 1600 / Math.Max(1, _stage.View().Size.X));
        };
    }

    /// <summary>La nuit tombe et chaque maison allume son feu : la pénombre des appartements souterrains, en plein air.</summary>
    private Action<float, float> Night()
    {
        const int most = 48; // MAX de lampes.gdshader
        var (veil, material) = Veil("lampes");
        var plan = _site!.Plan;
        // Pas de feu derrière le monument : sa lueur passerait au travers.
        var homes = _site.Camp.Where(b => b.Kind != "pyramide" && !(b.X < plan.TileX0 + plan.TileW && b.Y < plan.TileY0 + plan.TileD)).Select(b => Iso.ToScreen(b.X + b.Width + 0.35f, b.Y + b.Depth + 0.35f)).ToList();
        // Des torches aussi autour du monument : c'est lui que l'on regarde.
        for (int k = 0; k <= 4; k++)
        {
            homes.Insert(0, Iso.ToScreen(plan.TileX0 + plan.TileW * k / 4f, plan.TileY0 + plan.TileD + 1.2f));
            if (k < 4) homes.Insert(0, Iso.ToScreen(plan.TileX0 + plan.TileW + 1.2f, plan.TileY0 + plan.TileD * k / 4f));
        }
        if (homes.Count > most) homes.RemoveRange(most, homes.Count - most);
        var lamps = homes.Select(p => new Vector3(p.X, p.Y, 210)).Concat(Enumerable.Repeat(Vector3.Zero, most - homes.Count)).ToArray();
        material.SetShaderParameter("lampes", lamps);
        material.SetShaderParameter("nombre", homes.Count);
        var frames = SpriteBank.Frames("fx_campfire");
        var add = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        var fires = homes.Select(p =>
        {
            var glow = Prop(new Sprite2D { Texture = TombArt.Glow(), Material = add, Position = p, Scale = Vector2.One * 1.5f });
            var fire = Prop(SpriteBank.NewSprite("fx_campfire_0", p));
            fire.Scale = Vector2.One * Scenery.SizeOf("fx_campfire") * 2f;
            return (glow, fire);
        }).ToList();
        // Au loin, la ville : une lueur par cour, sans flamme.
        var town = (_around?.Places ?? Array.Empty<Surroundings.Placed>()).Where(p => p.District.Kind is "maisons" or "baraquements" or "boulangeries" or "ateliers" or "port")
            .SelectMany(p => Enumerable.Range(0, (p.X1 - p.X0 + 1) * (p.Y1 - p.Y0 + 1) / 5).Select(k => Iso.ToScreen(p.X0 + Fraction(k * 0.7549f) * (p.X1 - p.X0 + 1), p.Y0 + Fraction(k * 0.5698f) * (p.Y1 - p.Y0 + 1))))
            .Select(at => Prop(new Sprite2D { Texture = TombArt.Glow(), Material = add, Position = at, Scale = new Vector2(1.5f, 1.05f) })).ToList();
        return (_, _) =>
        {
            Cover(veil);
            float dark = Swell(7);
            for (int k = 0; k < town.Count; k++) town[k].Modulate = new Color(1, 0.72f, 0.4f, Mathf.Clamp(dark * 1.9f - (k * 53 % 31) / 31f, 0, 0.85f));
            material.SetShaderParameter("penombre", dark * 0.92f);
            material.SetShaderParameter("temps", _time);
            for (int k = 0; k < fires.Count; k++)
            {
                // On n'allume pas tous les feux au même instant.
                float lit = Mathf.Clamp(dark * 1.7f - (k * 37 % 20) / 28f, 0, 1);
                fires[k].fire.Modulate = new Color(1, 1, 1, lit);
                fires[k].glow.Modulate = new Color(1, 0.75f, 0.45f, lit * (0.5f + 0.07f * Mathf.Sin(_time * 9 + k * 2)));
                SpriteBank.Show(fires[k].fire, frames[(int)(_time * 8 + k * 3) % frames.Length]);
            }
        };
    }

    private static float Fraction(float x) => x - MathF.Floor(x);

    private Action<float, float> Ibis()
    {
        var frames = SpriteBank.Frames("fx_bird_ibis");
        var birds = Enumerable.Range(0, 31).Select(k => Prop(SpriteBank.NewSprite("fx_bird_ibis_0", Vector2.Zero))).ToList();
        foreach (var b in birds) b.Scale = Vector2.One * Math.Max(Scenery.SizeOf("fx_bird_ibis"), _stage.View().Size.X * 0.014f / birds[0].RegionRect.Size.X); // ils volent bien plus près de nous que du sol
        var view = _stage.View(); // ils traversent ce que le joueur regardait en les voyant venir
        var (from, to) = (new Vector2(view.Position.X - view.Size.X * 0.25f, view.Position.Y + view.Size.Y * 0.42f), new Vector2(view.End.X + view.Size.X * 0.3f, view.Position.Y + view.Size.Y * 0.2f));
        float gap = view.Size.X * 0.017f;
        return (_, _) =>
        {
            var lead = from.Lerp(to, _age / _now!.Seconds);
            for (int k = 0; k < birds.Count; k++)
            {
                int rank = (k + 1) / 2, side = k % 2 == 0 ? 1 : -1;
                float drift = Mathf.Sin(_time * 0.7f + k * 1.3f) * gap * 0.35f;
                birds[k].Position = lead + new Vector2(-rank * gap * 1.15f + drift, rank * gap * (side > 0 ? 0.42f : -0.3f) + drift * 0.6f);
                SpriteBank.Show(birds[k], frames[(int)(_time * 7 + k * 1.7f) % frames.Length]);
            }
        };
    }

    private Action<float, float> Fleet()
    {
        var site = _site!.Site;
        string[] kinds = { "cargo_rowing", "cargo_sail", "cargo_sail", "cargo_sail", "cargo_rowing", "skiff" };
        // Le cortège entre dans l'image par le nord et passe devant le quai en descendant le courant.
        float y = site.EntryY + 11;
        var boats = kinds.Select((kind, k) => (Sprite: Prop(SpriteBank.NewSprite($"boat_{kind}_ne", Vector2.Zero), _stage.Entities), Kind: kind, Lag: k * 4f)).ToList();
        foreach (var b in boats) b.Sprite.Scale = Vector2.One * Scenery.SizeOf($"boat_{b.Kind}_ne") * (b == boats[1] ? 2.2f : 1.5f); // la barque retrouvée au pied de Khéops mesure 43 m
        return (_, moved) =>
        {
            y -= moved * 0.55f;
            foreach (var (sprite, kind, lag) in boats)
            {
                sprite.Visible = Visible;
                sprite.Position = Iso.ToScreen(site.NileX0 + 5.6f, y + lag) + new Vector2(0, 2 * Mathf.Sin(_time * 1.4f + lag));
                sprite.Modulate = new Color(1, 1, 1, Swell(3));
            }
        };
    }

    /// <summary>Le chemin des ânes du village, au bord des pistes : aucun traîneau n'y passe.</summary>
    private Action<float, float> Donkeys()
    {
        var site = _site!.Site;
        int quayY = Math.Max(site.EntryY + 6, _site.Plan.TileY0 + _site.Plan.TileD + 2), vy = site.YardTiles.Y1 + 11, ex = site.EntryX;
        Vector2[] path = { new(site.QuayTiles.X0 - 1, quayY + 2.8f), new(ex + 8, vy + 1), new(ex - 10, vy + 1) };
        var walk = SpriteBank.Clip("ane_pack_walk");
        var line = Enumerable.Range(0, 9).Select(k => Prop(SpriteBank.NewSprite(), _stage.Entities)).ToList();
        foreach (var s in line) s.Scale = Vector2.One * Scenery.SizeOf("ane_pack_walk");
        float gone = 0;
        return (_, moved) =>
        {
            gone += moved * 1.3f * Iso.Figure;
            for (int k = 0; k < line.Count; k++)
            {
                float left = gone + (4 - k) * 2.4f * Iso.Figure; // la moitié du convoi a déjà quitté le quai
                line[k].Visible = Visible && left > 0;
                int leg = 0;
                for (; leg < path.Length - 2 && left > path[leg].DistanceTo(path[leg + 1]); leg++) left -= path[leg].DistanceTo(path[leg + 1]);
                var way = (path[leg + 1] - path[leg]).Normalized();
                var at = path[leg] + way * Math.Max(0, left);
                int dir = Clip.Direction(way.X, way.Y);
                line[k].Position = Iso.ToScreen(at.X, at.Y);
                line[k].Modulate = new Color(1, 1, 1, Swell(3));
                SpriteBank.Show(line[k], walk.Frame(dir, (int)(_time * 9 + k * 2) % walk.Length), Clip.Mirrored(dir));
            }
        };
    }

    // ------------------------------------------------------------------ dans une tombe

    /// <summary>
    /// Des visiteurs viennent du bord du parvis, s'arrêtent près de la descente, puis repartent. Pour chacun, le dessin de la
    /// marche et celui de l'arrêt. Celui qui n'a pas de marche dessinée se tient déjà là.
    /// </summary>
    private Action<float, float> Visit(params (string Walk, string Stay)[] who)
    {
        var from = _apron.MaxBy(p => p.DistanceSquaredTo(_mouth));
        var middle = _apron.Aggregate((a, b) => a + b) / _apron.Length;
        // Une place par visiteur, sur le parvis, pas trop près de l'escalier où passent les porteurs.
        var spots = _apron.OrderBy(p => p.DistanceSquaredTo(_mouth.Lerp(middle, 0.6f))).ToArray();
        var folk = who.Select((w, k) => (Sprite: Prop(SpriteBank.NewSprite(), _stage.Entities), Walk: SpriteBank.Clip(w.Walk), Stay: SpriteBank.Clip(w.Stay), Still: w.Walk == w.Stay || w.Walk.EndsWith("_stand"), Spot: spots[Math.Min(k * 3, spots.Length - 1)], Lag: k * 1.1f)).ToList();
        float speed = 1.35f * new Vector2(Iso.TileW, Iso.TileH).Length() / 2; // un mètre et demi par seconde, dans le dessin
        return (_, _) =>
        {
            foreach (var f in folk)
            {
                float way = from.DistanceTo(f.Spot), walk = way / speed, t = _age - f.Lag, back = _now!.Seconds - 1 - walk - f.Lag;
                bool going = t < walk, leaving = _age > back;
                var at = f.Still ? f.Spot : going ? from.Lerp(f.Spot, Mathf.Clamp(t / walk, 0, 1)) : leaving ? f.Spot.Lerp(from, Mathf.Clamp((_age - back) / walk, 0, 1)) : f.Spot;
                bool moves = !f.Still && (going || leaving);
                var look = moves ? (leaving ? from - f.Spot : f.Spot - from) : _mouth - f.Spot;
                var (gx, gy) = (look.X / Iso.TileW + look.Y / Iso.TileH, look.Y / Iso.TileH - look.X / Iso.TileW);
                int dir = Clip.Direction(gx, gy);
                var clip = moves ? f.Walk : f.Stay;
                f.Sprite.Position = at;
                f.Sprite.Visible = Visible;
                f.Sprite.Modulate = new Color(1, 1, 1, f.Still ? Swell(1.5f) : Mathf.Clamp(Math.Min(t, _now.Seconds - f.Lag - _age) / 0.8f, 0, 1));
                SpriteBank.Show(f.Sprite, clip.Frame(dir, (int)(_time * (moves ? 9 : 5)) % clip.Length), Clip.Mirrored(dir));
            }
        };
    }

    /// <summary>Dessin refait à chaque image, au-dessus de la tombe.</summary>
    private sealed partial class Sketch : Node2D
    {
        public Action<Sketch> Paint = _ => { };
        public override void _Draw() => Paint(this);
    }

    private Action<float, float> Bats()
    {
        var from = _mouth;
        var sketch = Prop(new Sketch());
        sketch.Paint = d =>
        {
            for (int k = 0; k < 26; k++)
            {
                float t = _age - k * 0.11f, own = k * 2.399f;
                if (t < 0) continue;
                // Elles jaillissent en paquet, puis chacune prend son chemin.
                var at = from + new Vector2(-46 + 34 * Mathf.Cos(own), -62 + 20 * Mathf.Sin(own)) * t + new Vector2(Mathf.Sin(t * 5.1f + own) * 16, Mathf.Cos(t * 6.7f + own * 2) * 11) * Math.Min(1, t);
                float wing = 11f, beat = Mathf.Sin(t * 24 + own) * 8;
                var ink = new Color(0.10f, 0.07f, 0.08f, Mathf.Clamp(5.5f - t, 0, 0.95f));
                d.DrawColoredPolygon(new[] { at + new Vector2(0, 3f), at + new Vector2(-wing * 0.5f, -beat * 0.6f - 2), at + new Vector2(-wing, -beat + 2), at + new Vector2(-wing * 0.55f, 2) }, ink);
                d.DrawColoredPolygon(new[] { at + new Vector2(0, 3f), at + new Vector2(wing * 0.5f, -beat * 0.6f - 2), at + new Vector2(wing, -beat + 2), at + new Vector2(wing * 0.55f, 2) }, ink);
            }
        };
        return (_, _) => sketch.QueueRedraw();
    }

    /// <summary>Le noir presque complet, deux fois, puis la lumière revient.</summary>
    private Action<float, float> Draught()
    {
        var (veil, material) = Veil("lampes");
        material.SetShaderParameter("nombre", 0);
        return (_, _) =>
        {
            Cover(veil);
            float gust = Mathf.Exp(-Mathf.Pow((_age - 2.4f) / 0.9f, 2)) + 0.75f * Mathf.Exp(-Mathf.Pow((_age - 5f) / 0.7f, 2));
            float flicker = 0.8f + 0.2f * Mathf.Sin(_time * 23) * Mathf.Sin(_time * 7.3f);
            material.SetShaderParameter("penombre", Mathf.Clamp(gust * flicker, 0, 0.93f));
        };
    }

    private Action<float, float> Rain()
    {
        var cells = _apron;
        var sketch = Prop(new Sketch());
        var rng = new Random(5);
        var middle = cells.Aggregate((a, b) => a + b) / cells.Length;
        var shade = new[] { cells.MinBy(p => p.Y), cells.MaxBy(p => p.X), cells.MaxBy(p => p.Y), cells.MinBy(p => p.X) }.Select(p => middle + (p - middle) * 1.07f).ToArray();
        sketch.Paint = d =>
        {
            float force = Swell(4);
            d.DrawColoredPolygon(shade, new Color(0.10f, 0.13f, 0.24f, 0.42f * force));
            // Un éclair, deux fois.
            foreach (float when in new[] { 7f, 15.5f }) if (_age - when is > 0 and < 0.35f) d.DrawColoredPolygon(shade, new Color(0.9f, 0.94f, 1, 0.5f * (1 - (_age - when) / 0.35f)));
            for (int k = 0; k < (int)(cells.Length * 1.2f * force); k++)
            {
                var foot = cells[rng.Next(cells.Length)] + new Vector2(rng.NextSingle() * 40 - 20, rng.NextSingle() * 20 - 10);
                float high = rng.NextSingle() * 170;
                d.DrawLine(foot - new Vector2(-high * 0.18f, high), foot - new Vector2(-(high + 44) * 0.18f, high + 44), new Color(0.78f, 0.85f, 0.95f, 0.55f), 2f);
                if (k % 3 == 0) d.DrawArc(foot, 3.5f, Mathf.Pi, Mathf.Tau, 6, new Color(0.85f, 0.9f, 1, 0.5f), 1);
            }
        };
        return (dt, _) => { if (dt > 0) sketch.QueueRedraw(); };
    }
}
